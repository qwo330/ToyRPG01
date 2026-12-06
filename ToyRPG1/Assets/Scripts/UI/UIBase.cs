using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using UnityEngine;

[RequireComponent(typeof(CanvasGroup))]
public abstract class UIBase : MonoBehaviour
{
    public bool IsCompleted => _currentPhase == UIShowPhase.Completed;
    public bool IsPassedPhase(UIShowPhase phase) => phase >= UIShowPhase.Initialize && (_currentPhase > phase || IsCompleted);
    protected bool IsOpen => _currentPhase >= UIShowPhase.BindData;
    private protected bool IsCurrentPhase(UIShowPhase phase) => _currentPhase == phase;
    private protected bool IsInClosePhase => _currentPhase is >= UIShowPhase.Closing and <= UIShowPhase.Closed;
    private bool IsCovered => UIManager.HasInstance && UIManager.Instance.IsCovered(this);

    private protected UIViewData _viewData;
    private protected UIShowPhase _currentPhase;
    private CanvasGroup _canvasGroup;
    
    private float _visibleAlpha;
    private bool _visibleInteractable;
    private bool _visibleBlocksRaycasts;
    
    private bool _placementReady = true;
    private bool _isInitialized;
    private uint _activationVersion;
    private CancellationTokenSource _showCancellation;

    protected virtual void OnInitialize() { }
    protected virtual void OnBindData() { }
    protected virtual void OnPrepareShow() { }
    protected virtual UniTask OnShowAsync(CancellationToken cancellationToken) => UniTask.CompletedTask;
    protected virtual void OnAfterShow() { }
    protected virtual UniTask OnHideAsync(CancellationToken cancellationToken) => UniTask.CompletedTask;
    protected virtual void OnClose() { }
    protected virtual void Dispose() => Destroy(gameObject);
    
    private void OnEnable()
    {
        if (IsCurrentPhase(UIShowPhase.PrepareShow))
            ResumeShowOnNextFrameAsync(_activationVersion).Forget();
    }

    private void OnDisable()
    {
        _activationVersion++;
    }

    protected virtual void OnDestroy()
    {
        if (UIManager.HasInstance)
            UIManager.Instance.SetCovered(this, false);
    }

    public void Close()
    {
        if (IsInClosePhase)
            return;

        var wasOpen = IsOpen;
        var wasShowing = _currentPhase >= UIShowPhase.Show;
        _currentPhase = UIShowPhase.Closing;
        RunCloseAsync(wasOpen, wasShowing).Forget();
    }
    
    public void Hide()
    {
        SetCovered(true);
    }

    public void SetCovered(bool covered)
    {
        if (!IsOpen)
            return;

        var uiManager = UIManager.Instance;
        if (uiManager != null && uiManager.SetCovered(this, covered))
            RefreshVisibility();
    }

    private protected void EnterPhase(UIShowPhase phase)
    {
        _currentPhase = phase;
        
        switch (phase)
        {
            case UIShowPhase.Initialize:
                if (TryInitializePhase())
                    EnterPhase(UIShowPhase.BindData);
                break;

            case UIShowPhase.BindData:
                if (TryBindDataPhase())
                    EnterPhase(UIShowPhase.PrepareShow);
                break;

            case UIShowPhase.PrepareShow:
                OnPrepareShow();
                TryFinishPrepareShow();
                break;

            case UIShowPhase.Show:
                RunShowAsync().Forget();
                break;

            case UIShowPhase.AfterShow:
                if (TryAfterShowPhase())
                    EnterPhase(UIShowPhase.Completed);
                break;
        }
    }

    private bool TryInitializePhase()
    {
        try
        {
            if (!_isInitialized)
            {
                CacheCanvasGroup();
                OnInitialize();
                _isInitialized = true;
            }

            if (!IsCurrentPhase(UIShowPhase.Initialize))
                return false;

            SetVisible(false);
            return true;
        }
        catch
        {
            if (IsCurrentPhase(UIShowPhase.Initialize))
            {
                _viewData = null;
                _currentPhase = UIShowPhase.None;
            }

            throw;
        }
    }

    private bool TryBindDataPhase()
    {
        OnBindData();
        if (!IsCurrentPhase(UIShowPhase.BindData))
            return false;

        gameObject.SetActive(true);
        return IsCurrentPhase(UIShowPhase.BindData);
    }

    private void TryFinishPrepareShow()
    {
        if (!IsCurrentPhase(UIShowPhase.PrepareShow) || !isActiveAndEnabled || !_placementReady)
            return;

        EnterPhase(UIShowPhase.Show);
    }

    private async UniTask RunShowAsync()
    {
        using var showCancellation = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
        _showCancellation = showCancellation;
        var cancellationToken = showCancellation.Token;

        try
        {
            RefreshVisibility();
            if (cancellationToken.IsCancellationRequested)
                return;

            try
            {
                await OnShowAsync(cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                Debug.LogException(exception, this);
            }

            if (!cancellationToken.IsCancellationRequested && IsCurrentPhase(UIShowPhase.Show) && isActiveAndEnabled)
                EnterPhase(UIShowPhase.AfterShow);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            if (_showCancellation == showCancellation)
                _showCancellation = null;
        }
    }

    private bool TryAfterShowPhase()
    {
        OnAfterShow();
        return IsCurrentPhase(UIShowPhase.AfterShow) && isActiveAndEnabled;
    }

    private async UniTask RunCloseAsync(bool wasOpen, bool wasShowing)
    {
        var destroyToken = destroyCancellationToken;

        try
        {
            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }

            _showCancellation?.Cancel();

            if (wasShowing && !destroyToken.IsCancellationRequested && isActiveAndEnabled
                && _canvasGroup != null && _canvasGroup.alpha > 0f)
                await OnHideAsync(destroyToken);
        }
        finally
        {
            _currentPhase = UIShowPhase.Closed;

            try
            {
                if (!destroyToken.IsCancellationRequested && this != null)
                {
                    if (UIManager.HasInstance)
                        UIManager.Instance.SetCovered(this, false);

                    gameObject.SetActive(false);
                    if (wasOpen)
                        OnClose();
                }
            }
            finally
            {
                _viewData = null;
                if (!destroyToken.IsCancellationRequested && this != null)
                    Dispose();
            }
        }
    }

    private async UniTask ResumeShowOnNextFrameAsync(uint version)
    {
        // 다른 컴포넌트의 OnEnable이 배치 상태를 갱신한 뒤 한 번만 확인한다.
        var canceled = await UniTask.NextFrame(destroyCancellationToken).SuppressCancellationThrow();
        if (canceled || version != _activationVersion)
            return;

        TryFinishPrepareShow();
    }

    private void RefreshVisibility()
    {
        SetVisible(_currentPhase >= UIShowPhase.Show && _placementReady && !IsCovered);
    }

    private void SetVisible(bool visible)
    {
        _canvasGroup.alpha = visible ? _visibleAlpha : 0f;
        _canvasGroup.interactable = visible && _visibleInteractable;
        _canvasGroup.blocksRaycasts = visible && _visibleBlocksRaycasts;
    }

    internal void SetPlacementReady(bool ready)
    {
        if (_placementReady == ready)
            return;

        _placementReady = ready;
        
        if (_currentPhase >= UIShowPhase.Show)
            RefreshVisibility();
        else if (ready)
            TryFinishPrepareShow();
    }
    
    private void CacheCanvasGroup()
    {
        if (_canvasGroup != null)
            return;

        if (!TryGetComponent(out _canvasGroup))
            _canvasGroup = gameObject.AddComponent<CanvasGroup>();

        _visibleAlpha = _canvasGroup.alpha;
        _visibleInteractable = _canvasGroup.interactable;
        _visibleBlocksRaycasts = _canvasGroup.blocksRaycasts;
    }
}

public abstract class UIBase<T> : UIBase where T : UIViewData
{
    protected T CurrentViewData => (T)_viewData;

    public void Open(T viewData)
    {
        if (IsInClosePhase)
            return;

        if (!IsCurrentPhase(UIShowPhase.None))
        {
            Refresh(viewData);
            return;
        }

        _viewData = viewData ?? throw new ArgumentNullException(nameof(viewData));
        EnterPhase(UIShowPhase.Initialize);
    }

    public void Refresh(T viewData)
    {
        if (viewData == null)
            throw new ArgumentNullException(nameof(viewData));

        if (IsCurrentPhase(UIShowPhase.None) || IsInClosePhase)
            return;

        _viewData = viewData;

        if (IsPassedPhase(UIShowPhase.BindData))
            ApplyViewData(viewData);
    }

    protected sealed override void OnBindData()
    {
        ApplyViewData(CurrentViewData);
    }

    protected abstract void ApplyViewData(T viewData);
}

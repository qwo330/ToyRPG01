using UnityEngine;
using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;

public abstract class UIBasePopup<T> : UIBase<T> where T : UIViewData
{
    private const float TweenDuration = 1f;

    [SerializeField] private RectTransform _showRect;
    [SerializeField] private RectTransform _hideRect;

    public Action ShowAction;
    public Action CloseAction;

    private Vector3 _showPosition, _hidePosition;

    protected override void OnInitialize()
    {
        _showPosition = _showRect.position;
        _hidePosition = _hideRect.position;
    }

    protected override void OnPrepareShow()
    {
        transform.position = _hidePosition;
    }

    protected override UniTask OnShowAsync(CancellationToken cancellationToken)
        => MoveAsync(_showPosition, cancellationToken, ShowAction);

    protected override void OnAfterShow()
    {
        transform.position = _showPosition;
    }

    protected override UniTask OnHideAsync(CancellationToken cancellationToken)
        => MoveAsync(_hidePosition, cancellationToken);

    protected override void OnClose()
    {
        transform.position = _hidePosition;
        CloseAction?.Invoke();
    }

    private async UniTask MoveAsync(Vector3 position, CancellationToken cancellationToken, Action onStarted = null)
    {
        var tween = transform.DOMove(position, TweenDuration);
        var completion = new UniTaskCompletionSource();
        tween.OnComplete(LFOnTweenFinished).OnKill(LFOnTweenFinished);

        using (var registration = cancellationToken.Register(LFKillPendingTween))
        {
            try
            {
                onStarted?.Invoke();
                await completion.Task;
            }
            finally
            {
                LFKillPendingTween();
            }
        }

        void LFOnTweenFinished() => completion.TrySetResult();

        void LFKillPendingTween()
        {
            if (completion.Task.Status == UniTaskStatus.Pending)
                tween.Kill();
        }
    }
}

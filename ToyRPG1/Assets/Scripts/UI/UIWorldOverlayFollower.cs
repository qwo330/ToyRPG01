using UnityEngine;

// CameraController.LateUpdate 이후에 화면 위치를 계산한다.
[DefaultExecutionOrder(100)]
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform), typeof(CanvasGroup))]
public class UIWorldOverlayFollower : MonoBehaviour
{
    [SerializeField, Tooltip("이 UI가 따라갈 월드 오브젝트")]
    private GameObject _target;

    [SerializeField, Tooltip("월드를 촬영하는 카메라. 비워두면 Main Camera를 사용한다.")]
    private Camera _worldCamera;

    [SerializeField, Tooltip("타겟 위치에 더할 월드 좌표 오프셋. 타겟의 회전이나 스케일에 영향을 받지 않는다.")]
    private Vector3 _worldOffset;

    public GameObject Target => _target;
    public Camera WorldCamera => _worldCamera != null ? _worldCamera : _mainCamera;
    public Vector3 WorldOffset => _worldOffset;

    private RectTransform _rectTransform;
    private RectTransform _parentRect;
    private Canvas _rootCanvas;
    private CanvasGroup _canvasGroup;
    private Camera _mainCamera;
    private UIBase _view;
    private bool _hierarchyDirty;
    private bool _isHidden;
    private float _visibleAlpha;
    private bool _blocksRaycasts;

    private void Awake()
    {
        _rectTransform = GetComponent<RectTransform>();
        _canvasGroup = GetComponent<CanvasGroup>();
        TryGetComponent(out _view);
    }

    private void OnEnable()
    {
        _hierarchyDirty = true;
        SetVisible(false);
    }

    private void OnDisable()
    {
        if (_view != null)
            _view.SetPlacementReady(false);
        else
            SetVisible(true);
    }

    private void LateUpdate()
    {
        if (_hierarchyDirty)
        {
            // 부모 변경 알림 안에서 다시 부모를 바꾸지 않도록 배치를 프레임 끝에서 처리한다.
            if (!TryPlaceUnderWorldOverlayCanvas())
            {
                SetVisible(false);
                return;
            }

            _hierarchyDirty = false;
        }

        UpdatePosition();
    }

    private void OnTransformParentChanged()
    {
        _hierarchyDirty = true;
    }

    private void OnCanvasHierarchyChanged()
    {
        _hierarchyDirty = true;
    }

    public void SetTarget(GameObject target)
    {
        _target = target;
        if (_view != null)
            _view.SetPlacementReady(false);
    }

    private bool TryPlaceUnderWorldOverlayCanvas()
    {
        if (!UIManager.HasInstance)
            return false;

        var worldOverlayCanvas = UIManager.Instance.WorldOverlayCanvas;
        if (worldOverlayCanvas == null)
            return false;

        var worldOverlayRoot = worldOverlayCanvas.transform;
        if (worldOverlayRoot == transform || worldOverlayRoot.IsChildOf(transform))
            return false;

        if (!transform.IsChildOf(worldOverlayRoot))
            transform.SetParent(worldOverlayRoot, false);

        _parentRect = transform.parent as RectTransform;
        var canvas = GetComponentInParent<Canvas>();
        _rootCanvas = canvas != null ? canvas.rootCanvas : null;
        return _parentRect != null && _rootCanvas != null;
    }

    private void UpdatePosition()
    {
        if (_target == null || !_target.activeInHierarchy || _parentRect == null || _rootCanvas == null)
        {
            SetVisible(false);
            return;
        }

        if (_worldCamera == null && _mainCamera == null)
        {
            _mainCamera = Camera.main;
        }

        var worldCamera = WorldCamera;
        if (worldCamera == null || !worldCamera.isActiveAndEnabled)
        {
            SetVisible(false);
            return;
        }

        var screenPosition = worldCamera.WorldToScreenPoint(_target.transform.position + _worldOffset);
        if (screenPosition.z < worldCamera.nearClipPlane ||
            screenPosition.z > worldCamera.farClipPlane ||
            !worldCamera.pixelRect.Contains(new Vector2(screenPosition.x, screenPosition.y)))
        {
            SetVisible(false);
            return;
        }

        var uiCamera = _rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _rootCanvas.worldCamera;
        if (_rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay && uiCamera == null)
        {
            SetVisible(false);
            return;
        }

        // 부모의 평면으로 변환해 CanvasScaler와 중첩된 UI 계층을 반영한다.
        if (!RectTransformUtility.ScreenPointToWorldPointInRectangle(_parentRect, screenPosition, uiCamera, out var position))
        {
            SetVisible(false);
            return;
        }

        _rectTransform.position = position;
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        if (_view != null)
        {
            _view.SetPlacementReady(visible);
            return;
        }

        if (_canvasGroup == null || _isHidden == !visible)
        {
            return;
        }

        _isHidden = !visible;
        if (_isHidden)
        {
            _visibleAlpha = _canvasGroup.alpha;
            _blocksRaycasts = _canvasGroup.blocksRaycasts;
            _canvasGroup.alpha = 0f;
            _canvasGroup.blocksRaycasts = false;
            return;
        }

        _canvasGroup.alpha = _visibleAlpha;
        _canvasGroup.blocksRaycasts = _blocksRaycasts;
    }
}

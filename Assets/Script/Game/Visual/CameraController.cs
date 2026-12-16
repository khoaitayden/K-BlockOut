using UnityEngine;

public class CameraController : MonoBehaviour
{
    private Camera _camera;
    [SerializeField] private RectTransform _gameView;
    [SerializeField] private float _padding = 1f;
    [SerializeField] private float _minOrthographicSize = 3f;
    [SerializeField] private Vector2 _viewOffset = Vector2.zero;

    private BoardView _targetBoardView;
    private BoardState _targetBoard;

    private readonly Vector3[] _corners = new Vector3[4];
    private Rect _lastViewportRect = new Rect(0f, 0f, 1f, 1f);
    private bool _hasValidViewport;

    private float _lastAspect;
    private int _lastScreenWidth;
    private int _lastScreenHeight;
    private Rect _lastPanelRect;

    private void Awake()
    {
        EnsureCamera();
    }

    private void LateUpdate()
    {
        if (_targetBoardView == null || _targetBoard == null)
            return;

        EnsureCamera();
        if (_camera == null)
            return;

        bool aspectChanged = !Mathf.Approximately(_lastAspect, _camera.aspect);
        bool screenChanged = Screen.width != _lastScreenWidth || Screen.height != _lastScreenHeight;
        bool panelChanged = _gameView != null && _gameView.gameObject.activeInHierarchy && _gameView.rect != _lastPanelRect;

        if (aspectChanged || screenChanged || panelChanged)
            ApplyFraming();
    }

    public void FocusOnBoard(BoardView boardView, BoardState board)
    {
        _targetBoardView = boardView;
        _targetBoard = board;

        if (_targetBoardView == null || _targetBoard == null)
            return;

        ApplyFraming();
    }

    private void EnsureCamera()
    {
        if (_camera == null)
            _camera = GetComponent<Camera>();

        if (_camera == null)
            _camera = Camera.main;
    }

    private void ApplyFraming()
    {
        EnsureCamera();
        if (_camera == null)
            return;

        Bounds bounds = _targetBoardView.GetWorldBounds(_targetBoard);
        Rect viewport = GetTargetViewportRect();

        float aspect = Mathf.Max(0.01f, _camera.aspect);
        float vpWidth = Mathf.Max(0.01f, viewport.width);
        float vpHeight = Mathf.Max(0.01f, viewport.height);

        float halfHeight = bounds.extents.y + _padding;
        float halfWidth = bounds.extents.x + _padding;

        float orthoSize = Mathf.Max(
            _minOrthographicSize,
            halfHeight / vpHeight,
            halfWidth / (vpWidth * aspect));

        _camera.orthographic = true;
        _camera.orthographicSize = orthoSize;

        float offsetX = (viewport.center.x - 0.5f) * (2f * orthoSize * aspect);
        float offsetY = (viewport.center.y - 0.5f) * (2f * orthoSize);

        Vector3 camPos = _camera.transform.position;
        _camera.transform.position = new Vector3(
            bounds.center.x + _viewOffset.x - offsetX,
            bounds.center.y + _viewOffset.y - offsetY,
            camPos.z);

        _lastAspect = aspect;
        _lastScreenWidth = Screen.width;
        _lastScreenHeight = Screen.height;
        _lastPanelRect = _gameView != null ? _gameView.rect : default;
    }

    private Rect GetTargetViewportRect()
    {
        if (_gameView == null)
            return new Rect(0f, 0f, 1f, 1f);

        if (!_gameView.gameObject.activeInHierarchy)
            return _hasValidViewport ? _lastViewportRect : new Rect(0f, 0f, 1f, 1f);

        Canvas.ForceUpdateCanvases();
        _gameView.GetWorldCorners(_corners);

        Canvas canvas = _gameView.GetComponentInParent<Canvas>();
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay
            ? (canvas.worldCamera != null ? canvas.worldCamera : _camera)
            : null;

        float minX = float.PositiveInfinity;
        float minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float maxY = float.NegativeInfinity;

        for (int i = 0; i < 4; i++)
        {
            Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, _corners[i]);
            if (screenPoint.x < minX) minX = screenPoint.x;
            if (screenPoint.y < minY) minY = screenPoint.y;
            if (screenPoint.x > maxX) maxX = screenPoint.x;
            if (screenPoint.y > maxY) maxY = screenPoint.y;
        }

        Rect camPixelRect = _camera.pixelRect;
        float camWidth = Mathf.Max(1f, camPixelRect.width);
        float camHeight = Mathf.Max(1f, camPixelRect.height);

        float xMin = Mathf.Clamp01((minX - camPixelRect.xMin) / camWidth);
        float yMin = Mathf.Clamp01((minY - camPixelRect.yMin) / camHeight);
        float xMax = Mathf.Clamp01((maxX - camPixelRect.xMin) / camWidth);
        float yMax = Mathf.Clamp01((maxY - camPixelRect.yMin) / camHeight);

        float width = xMax - xMin;
        float height = yMax - yMin;

        if (width <= 0.001f || height <= 0.001f)
            return _hasValidViewport ? _lastViewportRect : new Rect(0f, 0f, 1f, 1f);

        Rect viewport = new Rect(xMin, yMin, width, height);
        _lastViewportRect = viewport;
        _hasValidViewport = true;
        return viewport;
    }
}

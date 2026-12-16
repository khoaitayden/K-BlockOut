using UnityEngine;

public class CameraController : MonoBehaviour
{
    private Camera _camera;
    [SerializeField] private float _padding = 1f;
    [SerializeField] private float _minOrthographicSize = 3f;
    [SerializeField] private Vector2 _viewOffset = Vector2.zero;

    private BoardView _targetBoardView;
    private BoardState _targetBoard;
    private float _lastAspect;

    private void Awake()
    {
        if (_camera == null)
            _camera = Camera.main;
    }

    private void LateUpdate()
    {
        if (_targetBoardView == null || _targetBoard == null)
            return;

        if (!Mathf.Approximately(_lastAspect, _camera.aspect))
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

    private void ApplyFraming()
    {
        Bounds bounds = _targetBoardView.GetWorldBounds(_targetBoard);

        Vector3 camPos = _camera.transform.position;
        _camera.transform.position = new Vector3(
            bounds.center.x + _viewOffset.x,
            bounds.center.y + _viewOffset.y,
            camPos.z);

        float aspect = Mathf.Max(0.01f, _camera.aspect);
        float halfHeight = bounds.extents.y + _padding;
        float halfWidth = bounds.extents.x + _padding;

        _camera.orthographic = true;
        _camera.orthographicSize = Mathf.Max(_minOrthographicSize, halfHeight, halfWidth / aspect);
        _lastAspect = aspect;
    }
}

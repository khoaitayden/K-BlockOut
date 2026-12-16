using System;
using UnityEngine;

public class BlocksDragController : MonoBehaviour
{
    [SerializeField] private float _stepThreshold = 0.55f;

    private BoardState _board;
    private BoardView _boardView;
    private Func<int, MoveDirection, int, MoveResult> _tryMove;

    private int _draggedBlockId = -1;
    private Vector2 _dragOriginWorld;

    private void Start()
    {
        if (InputController.Instance == null)
            return;

        InputController.Instance.OnDragStart += HandleDragStart;
        InputController.Instance.OnDrag += HandleDrag;
        InputController.Instance.OnDragEnd += HandleDragEnd;
    }

    private void OnDestroy()
    {
        if (InputController.Instance == null)
            return;

        InputController.Instance.OnDragStart -= HandleDragStart;
        InputController.Instance.OnDrag -= HandleDrag;
        InputController.Instance.OnDragEnd -= HandleDragEnd;
    }

    public void Bind(BoardState board, BoardView boardView, Func<int, MoveDirection, int, MoveResult> tryMove)
    {
        ResetDrag();
        _board = board;
        _boardView = boardView;
        _tryMove = tryMove;
    }

    public void ResetDrag()
    {
        if (_draggedBlockId != -1 && _board != null && _boardView != null)
        {
            BlockData block = _board.GetBlock(_draggedBlockId);
            if (block != null)
                _boardView.SetBlockVisualOffset(_draggedBlockId, block.X, block.Y, Vector2.zero);
        }

        _draggedBlockId = -1;
    }

    private void HandleDragStart(Vector2 worldPos)
    {
        if (_board == null || _board.Status != GameStatus.Playing || _boardView == null)
            return;

        Vector2Int cell = _boardView.WorldToGrid(worldPos);
        _draggedBlockId = _board.GetBlockIdAt(cell.x, cell.y);
        _dragOriginWorld = worldPos;
    }

    private void HandleDrag(Vector2 worldPos)
    {
        if (_draggedBlockId == -1 || _board == null || _board.Status != GameStatus.Playing)
            return;

        BlockData block = _board.GetBlock(_draggedBlockId);
        if (block == null)
        {
            _draggedBlockId = -1;
            return;
        }

        Vector2 delta = worldPos - _dragOriginWorld;
        bool horizontal = Mathf.Abs(delta.x) >= Mathf.Abs(delta.y);
        float axisDelta = horizontal ? delta.x : delta.y;
        MoveDirection dir = GetDirection(horizontal, axisDelta);

        if (!CanSlide(_draggedBlockId, dir))
        {
            _dragOriginWorld = worldPos;
            _boardView.SetBlockVisualOffset(_draggedBlockId, block.X, block.Y, Vector2.zero);
            return;
        }

        float cellSize = _boardView.CellSize;
        if (Mathf.Abs(axisDelta) >= cellSize * _stepThreshold)
        {
            MoveResult result = _tryMove(_draggedBlockId, dir, 1);
            _dragOriginWorld = worldPos;

            if (result.ExitedBoard)
                _draggedBlockId = -1;

            return;
        }

        float clamped = Mathf.Clamp(axisDelta, -cellSize * 0.5f, cellSize * 0.5f);
        Vector2 offset = horizontal ? new Vector2(clamped, 0f) : new Vector2(0f, clamped);
        _boardView.SetBlockVisualOffset(_draggedBlockId, block.X, block.Y, offset);
    }

    private void HandleDragEnd(Vector2 worldPos)
    {
        ResetDrag();
    }

    private bool CanSlide(int blockId, MoveDirection dir)
    {
        return _board.GetMaxInsideSteps(blockId, dir) > 0 || _board.CanExit(blockId, dir);
    }

    private static MoveDirection GetDirection(bool horizontal, float axisDelta)
    {
        return horizontal
            ? (axisDelta >= 0f ? MoveDirection.Right : MoveDirection.Left)
            : (axisDelta >= 0f ? MoveDirection.Up : MoveDirection.Down);
    }
}

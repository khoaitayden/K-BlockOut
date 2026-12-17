using System;
using System.Collections.Generic;
using UnityEngine;

public class BlocksDragController : MonoBehaviour
{
    private BoardState _board;
    private BoardView _boardView;
    private Func<int, MoveDirection, int, MoveResult> _tryMove;
    private Action _onMoveCompleted;

    private int _draggedBlockId = -1;
    private Vector2 _dragStartPointerWorld;
    private Vector2Int _blockStartGrid;
    private List<SnapTarget> _reachableTargets;
    private bool _inputEnabled = true;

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

    public void Bind(BoardState board, BoardView boardView, Func<int, MoveDirection, int, MoveResult> tryMove, Action onMoveCompleted = null)
    {
        ResetDrag();
        _board = board;
        _boardView = boardView;
        _tryMove = tryMove;
        _onMoveCompleted = onMoveCompleted;
    }

    public void SetInputEnabled(bool isEnabled)
    {
        _inputEnabled = isEnabled;
        if (!isEnabled)
            ResetDrag();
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
        _reachableTargets = null;
    }

    private void HandleDragStart(Vector2 worldPos)
    {
        if (!_inputEnabled || _board == null || _board.Status != GameStatus.Playing || _boardView == null)
            return;

        Vector2Int cell = _boardView.WorldToGrid(worldPos);
        int blockId = _board.GetBlockIdAt(cell.x, cell.y);
        if (blockId == -1)
            return;

        BlockData block = _board.GetBlock(blockId);
        if (block == null || _board.IsBlockLocked(blockId))
            return;

        _draggedBlockId = blockId;
        _dragStartPointerWorld = worldPos;
        _blockStartGrid = new Vector2Int(block.X, block.Y);
        _reachableTargets = MathGrid.GetReachableTargets(_board, blockId);
    }

    private void HandleDrag(Vector2 worldPos)
    {
        if (_draggedBlockId == -1 || _board == null || _board.Status != GameStatus.Playing || _boardView == null)
            return;

        Vector2 worldDelta = worldPos - _dragStartPointerWorld;
        _boardView.SetBlockVisualOffset(_draggedBlockId, _blockStartGrid.x, _blockStartGrid.y, worldDelta);
    }

    private void HandleDragEnd(Vector2 worldPos)
    {
        if (_draggedBlockId == -1 || _board == null || _boardView == null || _tryMove == null)
        {
            ResetDrag();
            return;
        }

        Vector2 worldDelta = worldPos - _dragStartPointerWorld;
        float floatGridX = _blockStartGrid.x + worldDelta.x / _boardView.CellSize;
        float floatGridY = _blockStartGrid.y + worldDelta.y / _boardView.CellSize;

        SnapTarget target = MathGrid.FindClosestTarget(_reachableTargets, floatGridX, floatGridY);
        bool movedOrExited = false;
        if (target != null)
        {
            for (int i = 0; i < target.Path.Count; i++)
            {
                MoveStep step = target.Path[i];
                MoveResult result = _tryMove(_draggedBlockId, step.Direction, step.Steps);
                if (!result.IsValid)
                    break;

                if (result.StepsMoved > 0 || result.ExitedBoard)
                    movedOrExited = true;

                if (result.ExitedBoard)
                    break;
            }
        }

        ResetDrag();

        if (movedOrExited && _board.Status == GameStatus.Playing)
            _onMoveCompleted?.Invoke();
    }
}

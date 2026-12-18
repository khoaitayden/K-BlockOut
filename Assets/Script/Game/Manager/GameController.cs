using System;
using UnityEngine;

public class GameController : MonoBehaviour
{
    [SerializeField] private LevelManager _levelManager;
    [SerializeField] private BoardView _boardView;
    [SerializeField] private BlocksDragController _blocksDragController;
    [SerializeField] private CameraController _cameraController;
    [SerializeField] private string _startLevelName;
    [SerializeField] private int _startLevelIndex = 0;

    public BoardState BoardState { get; private set; }
    public bool IsPaused { get; private set; }
    public bool HasNextLevel => _levelManager != null && _levelManager.HasNextLevel;

    public event Action<BoardState> OnLevelLoaded;
    public event Action OnGameWon;
    public event Action OnGameLost;

    private void Start()
    {
        if (_levelManager != null && _levelManager.LevelCount > 0)
        {
            if (!string.IsNullOrWhiteSpace(_startLevelName))
                LoadLevel(_startLevelName);
            else
                LoadLevel(_startLevelIndex);
        }
    }

    private void Update()
    {
        if (IsPaused || BoardState == null || BoardState.Status != GameStatus.Playing)
            return;

        GameStatus status = BoardState.TickTimer(Time.deltaTime);
        if (status == GameStatus.Lost)
        {
            if (_blocksDragController != null)
                _blocksDragController.ResetDrag();

            OnGameLost?.Invoke();
            Debug.Log("Level Lost: Time expired!");
        }
    }

    public void LoadLevel(int index)
    {
        StartLoadedLevel(_levelManager.LoadLevel(index));
    }

    public void LoadLevel(string levelName)
    {
        StartLoadedLevel(_levelManager.LoadLevel(levelName));
    }

    private void StartLoadedLevel(LevelData levelData)
    {
        SetPaused(false);
        BoardState = new BoardState(levelData);
        _boardView.Render(BoardState);

        if (_cameraController != null)
            _cameraController.FocusOnBoard(_boardView, BoardState);

        if (_blocksDragController != null)
            _blocksDragController.Bind(BoardState, _boardView, TryMoveBlock, HandleMoveCompleted);

        OnLevelLoaded?.Invoke(BoardState);
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        if (_blocksDragController != null)
            _blocksDragController.SetInputEnabled(!paused);
    }

    public void RestartLevel()
    {
        LoadLevel(_levelManager.CurrentLevelIndex);
    }

    public void NextLevel()
    {
        if (_levelManager.HasNextLevel)
            LoadLevel(_levelManager.CurrentLevelIndex + 1);
    }

    public MoveResult TryMoveBlock(int blockId, MoveDirection direction, int steps = 1)
    {
        if (BoardState == null)
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.GameAlreadyEnded);

        MoveResult result = BoardState.TryMove(blockId, direction, steps);
        _boardView.ApplyMove(result);
        if (result.ExitedBoard)
            {
            _boardView.RefreshBlockStates(BoardState);
            _boardView.RefreshExits(BoardState);
        }

        if (result.ResultingStatus == GameStatus.Won)
        {
            if (_blocksDragController != null)
                _blocksDragController.ResetDrag();

            OnGameWon?.Invoke();
            Debug.Log("Level Won!");
        }

        return result;
    }

    private void HandleMoveCompleted()
    {
        if (BoardState != null && BoardState.AdvanceGhostExits())
            _boardView.RefreshExits(BoardState);
    }
}

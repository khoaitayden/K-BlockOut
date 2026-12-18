using TMPro;
using UnityEngine;

public class LevelTester : MonoBehaviour
{
    [SerializeField] private LevelBuilder _levelBuilder;
    [SerializeField] private BoardView _boardView;
    [SerializeField] private BlocksDragController _blocksDragController;
    [SerializeField] private CameraController _cameraController;
    [SerializeField] private UnityEngine.UI.Button _replayButton;
    [SerializeField] private TMP_Text _timerText;
    [SerializeField] private bool _useTimer = true;

    private BoardState _boardState;
    private int _lastDisplayedSeconds = -1;

    private void OnEnable()
    {
        if (_replayButton != null)
            _replayButton.onClick.AddListener(StartTest);
    }

    private void OnDisable()
    {
        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(StartTest);
    }

    private void Start()
    {
        StartTest();
    }

    private void Update()
    {
        if (!_useTimer || _boardState == null || !_boardState.HasTimeLimit || _boardState.Status != GameStatus.Playing)
            return;

        GameStatus status = _boardState.TickTimer(Time.deltaTime);
        UpdateTimerDisplay();

        if (status == GameStatus.Lost)
        {
            if (_blocksDragController != null)
                _blocksDragController.ResetDrag();

            Debug.Log("Level Test Lost: Time expired!");
        }
    }

    public void SetUseTimer(bool useTimer)
    {
        _useTimer = useTimer;
        _lastDisplayedSeconds = -1;
        RefreshTimerVisibilityAndDisplay();
    }

    public void StartTest()
    {
        if (_levelBuilder == null || _boardView == null)
            return;

        if (!_levelBuilder.HasBlocks)
        {
            Debug.LogWarning("LevelTester: LevelBuilder has no blocks to test.");
            return;
        }

        _boardState = new BoardState(_levelBuilder.BuildLevelData());
        _lastDisplayedSeconds = -1;
        RefreshTimerVisibilityAndDisplay();

        _boardView.Render(_boardState);

        if (_cameraController != null)
            _cameraController.FocusOnBoard(_boardView, _boardState);

        if (_blocksDragController != null)
            _blocksDragController.Bind(_boardState, _boardView, TryMoveBlock, HandleMoveCompleted);
    }

    private void RefreshTimerVisibilityAndDisplay()
    {
        if (_timerText == null)
            return;

        bool showTimer = _useTimer && (_boardState == null || _boardState.HasTimeLimit);
        _timerText.gameObject.SetActive(showTimer);
        if (showTimer)
            UpdateTimerDisplay();
    }

    private void UpdateTimerDisplay()
    {
        if (_timerText == null || _boardState == null)
            return;

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, _boardState.RemainingTime));
        if (totalSeconds == _lastDisplayedSeconds)
            return;

        _lastDisplayedSeconds = totalSeconds;
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        _timerText.text = $"{minutes:00}:{seconds:00}";
    }

    private MoveResult TryMoveBlock(int blockId, MoveDirection direction, int steps)
    {
        if (_boardState == null)
            return MoveResult.Invalid(blockId, direction, MoveFailureReason.GameAlreadyEnded);

        MoveResult result = _boardState.TryMove(blockId, direction, steps);
        _boardView.ApplyMove(result);
        if (result.ExitedBoard)
        {
            _boardView.RefreshBlockStates(_boardState);
            _boardView.RefreshExits(_boardState);
        }

        if (result.ResultingStatus == GameStatus.Won)
        {
            if (_blocksDragController != null)
                _blocksDragController.ResetDrag();

            Debug.Log("Level Test Cleared!");
        }

        return result;
    }

    private void HandleMoveCompleted()
    {
        if (_boardState != null && _boardState.AdvanceGhostExits())
            _boardView.RefreshExits(_boardState);
    }
}

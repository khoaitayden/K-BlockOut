using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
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

    [Header("Runner")]
    [SerializeField, Min(0.01f)] private float _stepDuration = 0.5f;

    private BoardState _boardState;
    private BoardState _initialSnapshot;
    private int _lastDisplayedSeconds = -1;

    private SolveResult _solveResult;
    private readonly List<BoardState> _snapshots = new List<BoardState>();
    private int _currentStepIndex;

    private CancellationTokenSource _solveCts;
    private Task<SolveResult> _solveTask;
    private bool _isSolving;
    private bool _pendingPlayAfterSolve;
    private bool _pendingForwardAfterSolve;

    private bool _isPlaying;
    private bool _isAnimatingStep;
    private float _stepElapsed;
    private string _runnerStatus = "Idle";

    public float StepDuration
    {
        get => _stepDuration;
        set => _stepDuration = Mathf.Max(0.01f, value);
    }

    public bool IsSolving => _isSolving;
    public bool IsPlaying => _isPlaying;
    public bool HasSolution => _solveResult != null && _solveResult.Solved;
    public SolveResult LastSolveResult => _solveResult;
    public int CurrentStepIndex => _currentStepIndex;
    public int TotalSteps => HasSolution ? _solveResult.Steps.Count : 0;
    public string RunnerStatus => _runnerStatus;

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

    private void OnDestroy()
    {
        CancelPendingSolve();
    }

    private void Start()
    {
        StartTest();
    }

    private void Update()
    {
        PollSolveTask();

        if (_isPlaying && _isAnimatingStep)
        {
            UpdateStepPlayback(Time.deltaTime);
            return;
        }

        bool runnerActive = _isSolving || _isPlaying || HasSolution;
        if (runnerActive || !_useTimer || _boardState == null || !_boardState.HasTimeLimit || _boardState.Status != GameStatus.Playing)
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

        ResetRunnerState("Idle");

        _boardState = new BoardState(_levelBuilder.BuildLevelData());
        _initialSnapshot = _boardState.Clone();
        _lastDisplayedSeconds = -1;
        RefreshTimerVisibilityAndDisplay();

        _boardView.Render(_boardState, randomizeKeyLockColors: false, reuseKeyLockColors: false);

        if (_cameraController != null)
            _cameraController.FocusOnBoard(_boardView, _boardState);

        if (_blocksDragController != null)
        {
            _blocksDragController.SetInputEnabled(true);
            _blocksDragController.Bind(_boardState, _boardView, TryMoveBlock, HandleMoveCompleted);
        }
    }

    public void SolveShortestPath()
    {
        if (!Application.isPlaying || _levelBuilder == null || _boardView == null)
            return;

        if (!_levelBuilder.HasBlocks)
        {
            _runnerStatus = "No blocks to solve.";
            return;
        }

        if (_isSolving)
            return;

        PauseSequence();
        CancelPendingSolve();
        ClearSolutionData();

        LevelData levelData = _levelBuilder.BuildLevelData();
        _initialSnapshot = new BoardState(levelData);
        _isSolving = true;
        _runnerStatus = "Solving...";

        _solveCts = new CancellationTokenSource();
        CancellationToken token = _solveCts.Token;

#if UNITY_EDITOR || !UNITY_WEBGL
        _solveTask = Task.Run(() => LevelSolver.Solve(levelData, token), token);
#else
        _solveTask = Task.FromResult(LevelSolver.Solve(levelData, token));
#endif
    }

    public void StepBack()
    {
        if (!Application.isPlaying || _isSolving || !HasSolution || _currentStepIndex <= 0)
            return;

        PauseSequence();
        _currentStepIndex--;
        ApplySnapshot(_currentStepIndex);
    }

    public void StepForward()
    {
        if (!Application.isPlaying)
            return;

        if (_isSolving)
        {
            _pendingForwardAfterSolve = true;
            _pendingPlayAfterSolve = false;
            return;
        }

        if (!HasSolution)
        {
            _pendingForwardAfterSolve = true;
            _pendingPlayAfterSolve = false;
            SolveShortestPath();
            return;
        }

        PauseSequence();
        if (_currentStepIndex >= TotalSteps)
            return;

        _currentStepIndex++;
        ApplySnapshot(_currentStepIndex);
    }

    public void TogglePlay()
    {
        if (!Application.isPlaying)
            return;

        if (_isPlaying)
            PauseSequence();
        else
            PlaySequence();
    }

    public void PlaySequence()
    {
        if (!Application.isPlaying)
            return;

        if (_isSolving)
        {
            _pendingPlayAfterSolve = true;
            _pendingForwardAfterSolve = false;
            return;
        }

        if (!HasSolution)
        {
            _pendingPlayAfterSolve = true;
            _pendingForwardAfterSolve = false;
            SolveShortestPath();
            return;
        }

        if (_currentStepIndex >= TotalSteps)
        {
            _currentStepIndex = 0;
            ApplySnapshot(0);
        }

        if (TotalSteps == 0)
            return;

        _isPlaying = true;
        if (_blocksDragController != null)
            _blocksDragController.SetInputEnabled(false);

        BeginCurrentStepAnimation();
    }

    public void PauseSequence()
    {
        if (!_isPlaying && !_isAnimatingStep)
            return;

        _isPlaying = false;
        _isAnimatingStep = false;
        _stepElapsed = 0f;

        if (HasSolution && _currentStepIndex < _snapshots.Count)
            ApplySnapshot(_currentStepIndex);

        if (_blocksDragController != null)
            _blocksDragController.SetInputEnabled(true);
    }

    private void PollSolveTask()
    {
        if (!_isSolving || _solveTask == null || !_solveTask.IsCompleted)
            return;

        SolveResult result;
        try
        {
            result = _solveTask.Result;
        }
        catch (Exception ex)
        {
            result = new SolveResult(false, false, null, ex.Message, 0, 0);
        }

        _isSolving = false;
        _solveTask = null;
        _solveResult = result;

        if (!result.Solved)
        {
            _snapshots.Clear();
            _currentStepIndex = 0;
            _runnerStatus = string.IsNullOrEmpty(result.ErrorReason)
                ? "No solution found."
                : result.ErrorReason;
            _pendingPlayAfterSolve = false;
            _pendingForwardAfterSolve = false;
            Debug.LogWarning($"LevelTester Solver: {_runnerStatus}");
            return;
        }

        BuildSnapshots(result);
        _currentStepIndex = 0;
        ApplySnapshot(0);

        string optimalityTag = result.IsOptimal ? "Shortest" : "Solved";
        _runnerStatus = $"{optimalityTag}: {result.Steps.Count} step(s) ({result.ExpandedStates:N0} states, {result.ElapsedMs:F1} ms)";

        bool runPlay = _pendingPlayAfterSolve;
        bool runForward = _pendingForwardAfterSolve;
        _pendingPlayAfterSolve = false;
        _pendingForwardAfterSolve = false;

        if (runPlay)
            PlaySequence();
        else if (runForward && TotalSteps > 0)
            StepForward();
    }

    private void BuildSnapshots(SolveResult result)
    {
        _snapshots.Clear();
        BoardState state = _initialSnapshot.Clone();
        _snapshots.Add(state.Clone());

        for (int i = 0; i < result.Steps.Count; i++)
        {
            SolutionStep step = result.Steps[i];
            for (int p = 0; p < step.Path.Count; p++)
            {
                MoveStep ms = step.Path[p];
                MoveResult mr = state.TryMove(step.BlockId, ms.Direction, ms.Steps);
                if (!mr.IsValid || mr.ExitedBoard)
                    break;
            }

            if (state.Status == GameStatus.Playing)
                state.AdvanceGhostExits();

            _snapshots.Add(state.Clone());
        }
    }

    private void ApplySnapshot(int stepIndex)
    {
        if (stepIndex < 0 || stepIndex >= _snapshots.Count)
            return;

        _boardState = _snapshots[stepIndex].Clone();
        _boardView.Render(_boardState, randomizeKeyLockColors: false, reuseKeyLockColors: true);

        if (_blocksDragController != null)
        {
            _blocksDragController.Bind(_boardState, _boardView, TryMoveBlock, HandleMoveCompleted);
            _blocksDragController.SetInputEnabled(!_isPlaying);
        }
    }

    private void BeginCurrentStepAnimation()
    {
        if (_currentStepIndex >= TotalSteps)
        {
            _isPlaying = false;
            _isAnimatingStep = false;
            if (_blocksDragController != null)
                _blocksDragController.SetInputEnabled(true);
            return;
        }

        _isAnimatingStep = true;
        _stepElapsed = 0f;

        if (_stepDuration <= 0.0001f)
            CommitAnimatedStep();
    }

    private void UpdateStepPlayback(float deltaTime)
    {
        if (_currentStepIndex >= TotalSteps)
        {
            _isPlaying = false;
            _isAnimatingStep = false;
            if (_blocksDragController != null)
                _blocksDragController.SetInputEnabled(true);
            return;
        }

        SolutionStep step = _solveResult.Steps[_currentStepIndex];
        _stepElapsed += deltaTime;

        float duration = Mathf.Max(0.01f, _stepDuration);
        float u = Mathf.Clamp01(_stepElapsed / duration);

        Vector2 gridDelta = EvaluateStepGridDelta(step, u);
        _boardView.SetBlockVisualOffset(step.BlockId, step.FromX, step.FromY, gridDelta * _boardView.CellSize);

        if (u >= 1f)
            CommitAnimatedStep();
    }

    private void CommitAnimatedStep()
    {
        if (_currentStepIndex >= TotalSteps)
            return;

        SolutionStep step = _solveResult.Steps[_currentStepIndex];
        bool exited = false;

        for (int p = 0; p < step.Path.Count; p++)
        {
            MoveStep ms = step.Path[p];
            MoveResult mr = _boardState.TryMove(step.BlockId, ms.Direction, ms.Steps);
            _boardView.ApplyMove(mr);
            if (mr.ExitedBoard)
            {
                exited = true;
                break;
            }
        }

        if (exited)
            _boardView.RefreshBlockStates(_boardState);

        if (_boardState.Status == GameStatus.Playing && _boardState.AdvanceGhostExits())
            _boardView.RefreshExits(_boardState);
        else if (exited)
            _boardView.RefreshExits(_boardState);

        _currentStepIndex++;

        if (_currentStepIndex < TotalSteps)
        {
            BeginCurrentStepAnimation();
        }
        else
        {
            _isPlaying = false;
            _isAnimatingStep = false;
            if (_blocksDragController != null)
                _blocksDragController.SetInputEnabled(true);
        }
    }

    private static Vector2 EvaluateStepGridDelta(SolutionStep step, float u)
    {
        IReadOnlyList<MoveStep> path = step.Path;
        if (path == null || path.Count == 0)
            return Vector2.zero;

        float totalLength = 0f;
        for (int i = 0; i < path.Count; i++)
            totalLength += GetVisualSegmentLength(step, i);

        if (totalLength <= 0.0001f)
            return Vector2.zero;

        float targetDist = Mathf.Clamp01(u) * totalLength;
        float walked = 0f;
        Vector2 cursor = Vector2.zero;

        for (int i = 0; i < path.Count; i++)
        {
            float segLen = GetVisualSegmentLength(step, i);
            Vector2 dirVec = DirectionToVector(path[i].Direction);
            Vector2 nextCursor = cursor + dirVec * segLen;

            if (targetDist <= walked + segLen || i == path.Count - 1)
            {
                float segAlpha = segLen > 0.0001f ? Mathf.Clamp01((targetDist - walked) / segLen) : 1f;
                return Vector2.Lerp(cursor, nextCursor, segAlpha);
            }

            walked += segLen;
            cursor = nextCursor;
        }

        return cursor;
    }

    private static float GetVisualSegmentLength(SolutionStep step, int segmentIndex)
    {
        MoveStep seg = step.Path[segmentIndex];
        if (step.ExitedBoard && segmentIndex == step.Path.Count - 1)
            return Mathf.Max(0, seg.Steps - 1) + Mathf.Max(1, step.VisualExitSteps);

        return seg.Steps;
    }

    private static Vector2 DirectionToVector(MoveDirection direction)
    {
        return direction switch
        {
            MoveDirection.Up => Vector2.up,
            MoveDirection.Down => Vector2.down,
            MoveDirection.Left => Vector2.left,
            MoveDirection.Right => Vector2.right,
            _ => Vector2.zero
        };
    }

    private void ResetRunnerState(string status)
    {
        _isPlaying = false;
        _isAnimatingStep = false;
        _stepElapsed = 0f;
        _pendingPlayAfterSolve = false;
        _pendingForwardAfterSolve = false;
        CancelPendingSolve();
        ClearSolutionData();
        _runnerStatus = status;
    }

    private void ClearSolutionData()
    {
        _solveResult = null;
        _snapshots.Clear();
        _currentStepIndex = 0;
    }

    private void CancelPendingSolve()
    {
        if (_solveCts != null)
        {
            _solveCts.Cancel();
            _solveCts.Dispose();
            _solveCts = null;
        }
        _solveTask = null;
        _isSolving = false;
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

        if (HasSolution || _isPlaying)
        {
            _isPlaying = false;
            _isAnimatingStep = false;
            ClearSolutionData();
            _runnerStatus = "Manual move made. Solve again to replay.";
        }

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

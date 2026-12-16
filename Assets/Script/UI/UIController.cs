using UnityEngine;

public class UIController : MonoBehaviour
{
    [SerializeField] private GameController _gameController;
    [SerializeField] private UIHUDController _hudController;

    [Header("Panels")]
    [SerializeField] private GameObject _hudPanel;
    [SerializeField] private GameObject _winPanel;
    [SerializeField] private GameObject _losePanel;
    [SerializeField] private GameObject _menuPanel;

    private void OnEnable()
    {
        if (_gameController != null)
        {
            _gameController.OnLevelLoaded += HandleLevelLoaded;
            _gameController.OnGameWon += HandleGameWon;
            _gameController.OnGameLost += HandleGameLost;

            if (_gameController.BoardState != null)
                SyncToBoardState(_gameController.BoardState);
        }

        if (_hudController != null)
        {
            _hudController.OnReplayClicked += HandleReplayClicked;
            _hudController.OnMenuClicked += HandleMenuClicked;
        }
    }

    private void OnDisable()
    {
        if (_gameController != null)
        {
            _gameController.OnLevelLoaded -= HandleLevelLoaded;
            _gameController.OnGameWon -= HandleGameWon;
            _gameController.OnGameLost -= HandleGameLost;
        }

        if (_hudController != null)
        {
            _hudController.OnReplayClicked -= HandleReplayClicked;
            _hudController.OnMenuClicked -= HandleMenuClicked;
        }
    }

    private void Update()
    {
        if (_hudController == null || _gameController == null || _gameController.BoardState == null)
            return;

        _hudController.SetTimer(_gameController.BoardState.RemainingTime);
    }

    public void ShowHUD()
    {
        SetPanels(hud: true, win: false, lose: false, menu: false);
    }

    public void ShowWin()
    {
        SetPanels(hud: false, win: true, lose: false, menu: false);
    }

    public void ShowLose()
    {
        SetPanels(hud: false, win: false, lose: true, menu: false);
    }

    public void ToggleMenu()
    {
        if (_menuPanel == null)
        {
            Debug.Log("Menu panel placeholder.");
            return;
        }

        _menuPanel.SetActive(!_menuPanel.activeSelf);
    }

    private void HandleLevelLoaded(BoardState board)
    {
        if (_hudController != null)
        {
            _hudController.SetLevel(board.LevelNumber);
            _hudController.ResetTimerDisplay();
            _hudController.SetTimer(board.RemainingTime);
        }

        ShowHUD();
    }

    private void HandleGameWon() => ShowWin();
    private void HandleGameLost() => ShowLose();

    private void HandleReplayClicked()
    {
        if (_gameController != null)
            _gameController.RestartLevel();
    }

    private void HandleMenuClicked()
    {
        ToggleMenu();
    }

    private void SyncToBoardState(BoardState board)
    {
        if (_hudController != null)
        {
            _hudController.SetLevel(board.LevelNumber);
            _hudController.SetTimer(board.RemainingTime);
        }

        switch (board.Status)
        {
            case GameStatus.Won:
                ShowWin();
                break;
            case GameStatus.Lost:
                ShowLose();
                break;
            default:
                ShowHUD();
                break;
        }
    }

    private void SetPanels(bool hud, bool win, bool lose, bool menu)
    {
        if (_hudPanel != null) _hudPanel.SetActive(hud);
        if (_winPanel != null) _winPanel.SetActive(win);
        if (_losePanel != null) _losePanel.SetActive(lose);
        if (_menuPanel != null) _menuPanel.SetActive(menu);
    }
}

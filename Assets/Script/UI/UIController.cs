using UnityEngine;
using UnityEngine.SceneManagement;

public class UIController : MonoBehaviour
{
    [SerializeField] private GameController _gameController;
    [SerializeField] private UIHUDController _hudController;
    [SerializeField] private string _mainMenuSceneName = "MaiinMenuScene";

    [Header("Panels")]
    [SerializeField] private GameObject _hudPanel;
    [SerializeField] private UIWinPanel _winPanel;
    [SerializeField] private UILosePanel _losePanel;
    [SerializeField] private UIMenuPanel _menuPanel;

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

        if (_winPanel != null)
        {
            _winPanel.OnNextLevelClicked += HandleNextLevelClicked;
            _winPanel.OnReplayClicked += HandleReplayClicked;
            _winPanel.OnBackClicked += HandleBackToMainMenuClicked;
        }

        if (_losePanel != null)
        {
            _losePanel.OnRetryClicked += HandleReplayClicked;
            _losePanel.OnBackClicked += HandleBackToMainMenuClicked;
        }

        if (_menuPanel != null)
        {
            _menuPanel.OnResumeClicked += HandleResumeClicked;
            _menuPanel.OnReplayClicked += HandleReplayClicked;
            _menuPanel.OnBackClicked += HandleBackToMainMenuClicked;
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

        if (_winPanel != null)
        {
            _winPanel.OnNextLevelClicked -= HandleNextLevelClicked;
            _winPanel.OnReplayClicked -= HandleReplayClicked;
            _winPanel.OnBackClicked -= HandleBackToMainMenuClicked;
        }

        if (_losePanel != null)
        {
            _losePanel.OnRetryClicked -= HandleReplayClicked;
            _losePanel.OnBackClicked -= HandleBackToMainMenuClicked;
        }

        if (_menuPanel != null)
        {
            _menuPanel.OnResumeClicked -= HandleResumeClicked;
            _menuPanel.OnReplayClicked -= HandleReplayClicked;
            _menuPanel.OnBackClicked -= HandleBackToMainMenuClicked;
        }
    }

    private void Update()
    {
        if (_hudController == null || _gameController == null || _gameController.BoardState == null)
            return;

        if (_gameController.BoardState.HasTimeLimit)
            _hudController.SetTimer(_gameController.BoardState.RemainingTime);
    }

    public void ShowHUD()
    {
        SetPanels(hud: true, win: false, lose: false, menu: false);
    }

    public void ShowWin()
    {
        if (_winPanel != null)
        {
            _winPanel.SetNextLevelVisible(_gameController != null && _gameController.HasNextLevel);
            if (_gameController != null && _gameController.BoardState != null)
                _winPanel.SetTimeFinished(_gameController.BoardState.ElapsedTime);
        }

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

        if (_menuPanel.gameObject.activeSelf)
        {
            CloseMenu();
        }
        else
        {
            _menuPanel.gameObject.SetActive(true);
            if (_gameController != null)
                _gameController.SetPaused(true);
        }
    }

    public void CloseMenu()
    {
        if (_gameController != null)
            _gameController.SetPaused(false);

        if (_gameController != null && _gameController.BoardState != null)
            SyncToBoardState(_gameController.BoardState);
        else if (_menuPanel != null)
            _menuPanel.gameObject.SetActive(false);
    }

    private void HandleLevelLoaded(BoardState board)
    {
        if (_hudController != null)
        {
            _hudController.SetLevel(board.LevelName);
            _hudController.SetTimerVisible(board.HasTimeLimit);
            _hudController.ResetTimerDisplay();
            if (board.HasTimeLimit)
                _hudController.SetTimer(board.RemainingTime);
        }

        ShowHUD();
    }

    private void HandleGameWon() => ShowWin();
    private void HandleGameLost() => ShowLose();

    private void HandleNextLevelClicked()
    {
        if (_gameController != null)
            _gameController.NextLevel();
    }

    private void HandleReplayClicked()
    {
        if (_gameController != null)
            _gameController.RestartLevel();
    }

    private void HandleMenuClicked()
    {
        ToggleMenu();
    }

    private void HandleResumeClicked()
    {
        CloseMenu();
    }

    private void HandleBackToMainMenuClicked()
    {
        Time.timeScale = 1f;
        if (!string.IsNullOrWhiteSpace(_mainMenuSceneName))
            SceneManager.LoadScene(_mainMenuSceneName);
    }

    private void SyncToBoardState(BoardState board)
    {
        if (_hudController != null)
        {
            _hudController.SetLevel(board.LevelName);
            _hudController.SetTimerVisible(board.HasTimeLimit);
            if (board.HasTimeLimit)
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
        if (_winPanel != null) _winPanel.gameObject.SetActive(win);
        if (_losePanel != null) _losePanel.gameObject.SetActive(lose);
        if (_menuPanel != null) _menuPanel.gameObject.SetActive(menu);
    }
}

using UnityEngine;
using UnityEngine.SceneManagement;

public class UIMainMenu : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button _startButton;
    [SerializeField] private UnityEngine.UI.Button _exitButton;
    [SerializeField] private string _gameplaySceneName = "GamplayScene";

    private void OnEnable()
    {
        if (_startButton != null)
            _startButton.onClick.AddListener(StartGame);

        if (_exitButton != null)
            _exitButton.onClick.AddListener(ExitGame);
    }

    private void OnDisable()
    {
        if (_startButton != null)
            _startButton.onClick.RemoveListener(StartGame);

        if (_exitButton != null)
            _exitButton.onClick.RemoveListener(ExitGame);
    }

    public void StartGame()
    {
        if (!string.IsNullOrWhiteSpace(_gameplaySceneName))
            SceneManager.LoadScene(_gameplaySceneName);
    }

    public void ExitGame()
    {
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}

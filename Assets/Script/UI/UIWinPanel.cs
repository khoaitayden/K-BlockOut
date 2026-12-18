using System;
using TMPro;
using UnityEngine;

public class UIWinPanel : MonoBehaviour
{
    [SerializeField] private TMP_Text _timeFinishedText;
    [SerializeField] private UnityEngine.UI.Button _nextLevelButton;
    [SerializeField] private UnityEngine.UI.Button _replayButton;
    [SerializeField] private UnityEngine.UI.Button _backButton;

    public event Action OnNextLevelClicked;
    public event Action OnReplayClicked;
    public event Action OnBackClicked;

    private void OnEnable()
    {
        if (_nextLevelButton != null)
            _nextLevelButton.onClick.AddListener(HandleNextLevelClicked);

        if (_replayButton != null)
            _replayButton.onClick.AddListener(HandleReplayClicked);

        if (_backButton != null)
            _backButton.onClick.AddListener(HandleBackClicked);
    }

    private void OnDisable()
    {
        if (_nextLevelButton != null)
            _nextLevelButton.onClick.RemoveListener(HandleNextLevelClicked);

        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(HandleReplayClicked);

        if (_backButton != null)
            _backButton.onClick.RemoveListener(HandleBackClicked);
    }

    public void SetNextLevelVisible(bool visible)
    {
        if (_nextLevelButton != null)
            _nextLevelButton.gameObject.SetActive(visible);
    }

    public void SetTimeFinished(float elapsedSeconds)
    {
        if (_timeFinishedText == null)
            return;

        int totalSeconds = Mathf.FloorToInt(Mathf.Max(0f, elapsedSeconds));
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        _timeFinishedText.text = $"Time: {minutes:00}:{seconds:00}";
    }

    private void HandleNextLevelClicked() => OnNextLevelClicked?.Invoke();
    private void HandleReplayClicked() => OnReplayClicked?.Invoke();
    private void HandleBackClicked() => OnBackClicked?.Invoke();
}

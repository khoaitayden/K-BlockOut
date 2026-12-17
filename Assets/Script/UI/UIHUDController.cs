using System;
using TMPro;
using UnityEngine;

public class UIHUDController : MonoBehaviour
{
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _timerText;
    [SerializeField] private UnityEngine.UI.Button _replayButton;
    [SerializeField] private UnityEngine.UI.Button _menuButton;

    public event Action OnReplayClicked;
    public event Action OnMenuClicked;

    private int _lastDisplayedSeconds = -1;

    private void OnEnable()
    {
        if (_replayButton != null)
            _replayButton.onClick.AddListener(HandleReplayClicked);

        if (_menuButton != null)
            _menuButton.onClick.AddListener(HandleMenuClicked);
    }

    private void OnDisable()
    {
        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(HandleReplayClicked);

        if (_menuButton != null)
            _menuButton.onClick.RemoveListener(HandleMenuClicked);
    }

    public void SetLevel(int levelNumber)
    {
        if (_levelText != null)
            _levelText.text = $"Level {levelNumber}";
    }

    public void SetTimerVisible(bool visible)
    {
        if (_timerText != null)
            _timerText.gameObject.SetActive(visible);
    }

    public void SetTimer(float remainingSeconds)
    {
        if (_timerText == null)
            return;

        int totalSeconds = Mathf.CeilToInt(Mathf.Max(0f, remainingSeconds));
        if (totalSeconds == _lastDisplayedSeconds)
            return;

        _lastDisplayedSeconds = totalSeconds;
        int minutes = totalSeconds / 60;
        int seconds = totalSeconds % 60;
        _timerText.text = $"{minutes:00}:{seconds:00}";
    }

    public void ResetTimerDisplay()
    {
        _lastDisplayedSeconds = -1;
    }

    private void HandleReplayClicked() => OnReplayClicked?.Invoke();
    private void HandleMenuClicked() => OnMenuClicked?.Invoke();
}

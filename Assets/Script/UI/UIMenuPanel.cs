using System;
using UnityEngine;

public class UIMenuPanel : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button _resumeButton;
    [SerializeField] private UnityEngine.UI.Button _replayButton;
    [SerializeField] private UnityEngine.UI.Button _backButton;

    public event Action OnResumeClicked;
    public event Action OnReplayClicked;
    public event Action OnBackClicked;

    private void OnEnable()
    {
        if (_resumeButton != null)
            _resumeButton.onClick.AddListener(HandleResumeClicked);

        if (_replayButton != null)
            _replayButton.onClick.AddListener(HandleReplayClicked);

        if (_backButton != null)
            _backButton.onClick.AddListener(HandleBackClicked);
    }

    private void OnDisable()
    {
        if (_resumeButton != null)
            _resumeButton.onClick.RemoveListener(HandleResumeClicked);

        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(HandleReplayClicked);

        if (_backButton != null)
            _backButton.onClick.RemoveListener(HandleBackClicked);
    }

    private void HandleResumeClicked() => OnResumeClicked?.Invoke();
    private void HandleReplayClicked() => OnReplayClicked?.Invoke();
    private void HandleBackClicked() => OnBackClicked?.Invoke();
}

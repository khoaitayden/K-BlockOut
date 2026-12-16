using System;
using UnityEngine;
using UnityEngine.UI;

public class UIMenuPanel : MonoBehaviour
{
    [SerializeField] private Button _resumeButton;
    [SerializeField] private Button _replayButton;

    public event Action OnResumeClicked;
    public event Action OnReplayClicked;

    private void OnEnable()
    {
        if (_resumeButton != null)
            _resumeButton.onClick.AddListener(HandleResumeClicked);

        if (_replayButton != null)
            _replayButton.onClick.AddListener(HandleReplayClicked);
    }

    private void OnDisable()
    {
        if (_resumeButton != null)
            _resumeButton.onClick.RemoveListener(HandleResumeClicked);

        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(HandleReplayClicked);
    }

    private void HandleResumeClicked() => OnResumeClicked?.Invoke();
    private void HandleReplayClicked() => OnReplayClicked?.Invoke();
}

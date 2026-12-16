using System;
using UnityEngine;
using UnityEngine.UI;
public class UIWinPanel : MonoBehaviour
{
    [SerializeField] private Button _nextLevelButton;
    [SerializeField] private Button _replayButton;

    public event Action OnNextLevelClicked;
    public event Action OnReplayClicked;

    private void OnEnable()
    {
        if (_nextLevelButton != null)
            _nextLevelButton.onClick.AddListener(HandleNextLevelClicked);

        if (_replayButton != null)
            _replayButton.onClick.AddListener(HandleReplayClicked);
    }

    private void OnDisable()
    {
        if (_nextLevelButton != null)
            _nextLevelButton.onClick.RemoveListener(HandleNextLevelClicked);

        if (_replayButton != null)
            _replayButton.onClick.RemoveListener(HandleReplayClicked);
    }

    public void SetNextLevelVisible(bool visible)
    {
        if (_nextLevelButton != null)
            _nextLevelButton.gameObject.SetActive(visible);
    }

    private void HandleNextLevelClicked() => OnNextLevelClicked?.Invoke();
    private void HandleReplayClicked() => OnReplayClicked?.Invoke();
}

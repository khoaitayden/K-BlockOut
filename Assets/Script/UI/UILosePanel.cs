using System;
using UnityEngine;

public class UILosePanel : MonoBehaviour
{
    [SerializeField] private UnityEngine.UI.Button _retryButton;
    [SerializeField] private UnityEngine.UI.Button _backButton;

    public event Action OnRetryClicked;
    public event Action OnBackClicked;

    private void OnEnable()
    {
        if (_retryButton != null)
            _retryButton.onClick.AddListener(HandleRetryClicked);

        if (_backButton != null)
            _backButton.onClick.AddListener(HandleBackClicked);
    }

    private void OnDisable()
    {
        if (_retryButton != null)
            _retryButton.onClick.RemoveListener(HandleRetryClicked);

        if (_backButton != null)
            _backButton.onClick.RemoveListener(HandleBackClicked);
    }

    private void HandleRetryClicked() => OnRetryClicked?.Invoke();
    private void HandleBackClicked() => OnBackClicked?.Invoke();
}

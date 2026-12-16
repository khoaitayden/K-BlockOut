using System;
using UnityEngine;
using UnityEngine.UI;

public class UILosePanel : MonoBehaviour
{
    [SerializeField] private Button _retryButton;

    public event Action OnRetryClicked;
    public event Action OnMenuClicked;

    private void OnEnable()
    {
        if (_retryButton != null)
            _retryButton.onClick.AddListener(HandleRetryClicked);
    }

    private void OnDisable()
    {
        if (_retryButton != null)
            _retryButton.onClick.RemoveListener(HandleRetryClicked);
    }

    private void HandleRetryClicked() => OnRetryClicked?.Invoke();
}

using System;
using UnityEngine;
using UnityEngine.InputSystem;

public class InputController : MonoBehaviour, InputSystem_Actions.IGameplayActions
{
    public static InputController Instance { get; private set; }

    private InputSystem_Actions _actions;

    public bool IsDragging { get; private set; }
    public Vector2 PointerWorldPosition { get; private set; }

    public event Action<Vector2> OnDragStart;
    public event Action<Vector2> OnDrag;
    public event Action<Vector2> OnDragEnd;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        _actions = new InputSystem_Actions();
        _actions.Gameplay.SetCallbacks(this);
    }

    private void OnEnable()
    {
        _actions?.Gameplay.Enable();
    }

    private void OnDisable()
    {
        _actions?.Gameplay.Disable();
        IsDragging = false;
    }

    private void OnDestroy()
    {
        _actions?.Gameplay.SetCallbacks(null);
        _actions?.Dispose();

        if (Instance == this)
            Instance = null;
    }

    public void OnPointerPosition(InputAction.CallbackContext context)
    {
        if (!IsDragging)
            return;

        PointerWorldPosition = ScreenToWorld(context.ReadValue<Vector2>());
        OnDrag?.Invoke(PointerWorldPosition);
    }

    public void OnPointerPress(InputAction.CallbackContext context)
    {
        if (context.started)
        {
            IsDragging = true;
            PointerWorldPosition = ReadCurrentWorldPosition();
            OnDragStart?.Invoke(PointerWorldPosition);
        }
        else if (context.canceled && IsDragging)
        {
            IsDragging = false;
            PointerWorldPosition = ReadCurrentWorldPosition();
            OnDragEnd?.Invoke(PointerWorldPosition);
        }
    }

    private Vector2 ReadCurrentWorldPosition()
    {
        Vector2 screenPos = _actions.Gameplay.PointerPosition.ReadValue<Vector2>();
        return ScreenToWorld(screenPos);
    }

    private static Vector2 ScreenToWorld(Vector2 screenPos)
    {
        Camera cam = Camera.main;
        if (cam == null)
            return screenPos;

        Vector3 world = cam.ScreenToWorldPoint(new Vector3(screenPos.x, screenPos.y, -cam.transform.position.z));
        return new Vector2(world.x, world.y);
    }
}

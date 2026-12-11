using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;

/// <summary>
/// Gestor de entrada unificado para teclado/ratón, gamepad y touch (móvil).
/// Soporta esquema de control estilo GTA: movimiento, cámara, vehículos, combate.
/// </summary>
public class InputManager : MonoBehaviour
{
    [Header("References")]
    public PlayerInput PlayerInput;
    public Camera MainCamera;

    [Header("Touch Controls (Mobile)")]
    public GameObject TouchControlsUI;
    public JoystickUI LeftJoystick;
    public JoystickUI RightJoystick;
    public TouchButtonUI[] ActionButtons;

    [Header("Settings")]
    public float MouseSensitivity = 1f;
    public float GamepadSensitivity = 1f;
    public bool InvertYAxis = false;
    public float DeadZone = 0.15f;

    // Input Actions
    private InputAction _moveAction;
    private InputAction _lookAction;
    private InputAction _sprintAction;
    private InputAction _jumpAction;
    private InputAction _crouchAction;
    private InputAction _interactAction;
    private InputAction _attackAction;
    private InputAction _aimAction;
    private InputAction _reloadAction;
    private InputAction _weaponWheelAction;
    private InputAction _vehicleEnterExitAction;
    private InputAction _vehicleAccelerateAction;
    private InputAction _vehicleBrakeAction;
    private InputAction _vehicleSteerAction;
    private InputAction _vehicleHandbrakeAction;
    private InputAction _vehicleLookAction;
    private InputAction _pauseAction;
    private InputAction _phoneAction;
    private InputAction _mapAction;

    // Current Input Values
    public Vector2 MoveInput { get; private set; }
    public Vector2 LookInput { get; private set; }
    public bool SprintHeld { get; private set; }
    public bool JumpPressed { get; private set; }
    public bool CrouchHeld { get; private set; }
    public bool InteractPressed { get; private set; }
    public bool AttackHeld { get; private set; }
    public bool AimHeld { get; private set; }
    public bool ReloadPressed { get; private set; }
    public bool WeaponWheelHeld { get; private set; }
    public float WeaponWheelAxis { get; private set; }
    public bool VehicleEnterExitPressed { get; private set; }
    public float VehicleAccelerate { get; private set; }
    public float VehicleBrake { get; private set; }
    public float VehicleSteer { get; private set; }
    public bool VehicleHandbrakeHeld { get; private set; }
    public Vector2 VehicleLookInput { get; private set; }
    public bool PausePressed { get; private set; }
    public bool PhonePressed { get; private set; }
    public bool MapPressed { get; private set; }

    // Device Detection
    public bool IsUsingGamepad { get; private set; }
    public bool IsUsingTouch { get; private set; }
    public bool IsUsingKeyboardMouse { get; private set; }

    private void Awake()
    {
        PlayerInput = GetComponent<PlayerInput>();
        if (PlayerInput == null) PlayerInput = gameObject.AddComponent<PlayerInput>();

        SetupInputActions();
        DetectInputDevice();
    }

    private void SetupInputActions()
    {
        var actions = PlayerInput.actions;

        _moveAction = actions["Move"];
        _lookAction = actions["Look"];
        _sprintAction = actions["Sprint"];
        _jumpAction = actions["Jump"];
        _crouchAction = actions["Crouch"];
        _interactAction = actions["Interact"];
        _attackAction = actions["Attack"];
        _aimAction = actions["Aim"];
        _reloadAction = actions["Reload"];
        _weaponWheelAction = actions["WeaponWheel"];
        _vehicleEnterExitAction = actions["VehicleEnterExit"];
        _vehicleAccelerateAction = actions["VehicleAccelerate"];
        _vehicleBrakeAction = actions["VehicleBrake"];
        _vehicleSteerAction = actions["VehicleSteer"];
        _vehicleHandbrakeAction = actions["VehicleHandbrake"];
        _vehicleLookAction = actions["VehicleLook"];
        _pauseAction = actions["Pause"];
        _phoneAction = actions["Phone"];
        _mapAction = actions["Map"];

        // Enable all actions
        foreach (var action in actions)
        {
            action.Enable();
        }
    }

    private void Update()
    {
        ReadInputs();
        DetectInputDevice();
        UpdateTouchUI();
    }

    private void ReadInputs()
    {
        // Movement & Look
        MoveInput = ReadVector2(_moveAction);
        LookInput = ReadVector2(_lookAction);

        // Apply sensitivity
        if (IsUsingGamepad)
        {
            LookInput *= GamepadSensitivity;
        }
        else if (IsUsingKeyboardMouse)
        {
            LookInput *= MouseSensitivity;
        }

        if (InvertYAxis) LookInput.y = -LookInput.y;

        // Actions
        SprintHeld = _sprintAction.IsPressed();
        JumpPressed = _jumpAction.WasPressedThisFrame();
        CrouchHeld = _crouchAction.IsPressed();
        InteractPressed = _interactAction.WasPressedThisFrame();
        AttackHeld = _attackAction.IsPressed();
        AimHeld = _aimAction.IsPressed();
        ReloadPressed = _reloadAction.WasPressedThisFrame();
        WeaponWheelHeld = _weaponWheelAction.IsPressed();
        WeaponWheelAxis = _weaponWheelAction.ReadValue<float>();

        // Vehicle
        VehicleEnterExitPressed = _vehicleEnterExitAction.WasPressedThisFrame();
        VehicleAccelerate = _vehicleAccelerateAction.ReadValue<float>();
        VehicleBrake = _vehicleBrakeAction.ReadValue<float>();
        VehicleSteer = _vehicleSteerAction.ReadValue<float>();
        VehicleHandbrakeHeld = _vehicleHandbrakeAction.IsPressed();
        VehicleLookInput = ReadVector2(_vehicleLookAction);

        // UI
        PausePressed = _pauseAction.WasPressedThisFrame();
        PhonePressed = _phoneAction.WasPressedThisFrame();
        MapPressed = _mapAction.WasPressedThisFrame();

        // Apply deadzone
        MoveInput = ApplyDeadzone(MoveInput);
        LookInput = ApplyDeadzone(LookInput);
        VehicleLookInput = ApplyDeadzone(VehicleLookInput);
    }

    private Vector2 ReadVector2(InputAction action)
    {
        if (action == null) return Vector2.zero;
        return action.ReadValue<Vector2>();
    }

    private Vector2 ApplyDeadzone(Vector2 input)
    {
        if (input.magnitude < DeadZone) return Vector2.zero;
        return input.normalized * ((input.magnitude - DeadZone) / (1f - DeadZone));
    }

    private void DetectInputDevice()
    {
        var currentScheme = PlayerInput.currentControlScheme;

        IsUsingGamepad = currentScheme == "Gamepad";
        IsUsingTouch = currentScheme == "Touch";
        IsUsingKeyboardMouse = currentScheme == "KeyboardMouse" || currentScheme == "Keyboard&Mouse";

        // Show/hide touch controls
        if (TouchControlsUI != null)
        {
            TouchControlsUI.SetActive(IsUsingTouch);
        }
    }

    private void UpdateTouchUI()
    {
        if (!IsUsingTouch) return;

        if (LeftJoystick != null)
        {
            MoveInput = LeftJoystick.Value;
        }

        if (RightJoystick != null)
        {
            LookInput = RightJoystick.Value;
        }

        // Action buttons mapping
        if (ActionButtons != null && ActionButtons.Length > 0)
        {
            // Button 0: Attack/Shoot
            if (ActionButtons.Length > 0) AttackHeld = ActionButtons[0].IsPressed;
            // Button 1: Jump
            if (ActionButtons.Length > 1) JumpPressed = ActionButtons[1].WasPressedThisFrame;
            // Button 2: Interact/Enter Vehicle
            if (ActionButtons.Length > 2)
            {
                InteractPressed = ActionButtons[2].WasPressedThisFrame;
                VehicleEnterExitPressed = ActionButtons[2].WasPressedThisFrame;
            }
            // Button 3: Aim
            if (ActionButtons.Length > 3) AimHeld = ActionButtons[3].IsPressed;
            // Button 4: Sprint
            if (ActionButtons.Length > 4) SprintHeld = ActionButtons[4].IsPressed;
            // Button 5: Reload
            if (ActionButtons.Length > 5) ReloadPressed = ActionButtons[5].WasPressedThisFrame;
        }
    }

    public bool GetPauseDown() => PausePressed;

    public Vector3 GetWorldMoveDirection()
    {
        if (MainCamera == null) MainCamera = Camera.main;
        if (MainCamera == null) return Vector3.zero;

        Vector3 forward = MainCamera.transform.forward;
        Vector3 right = MainCamera.transform.right;

        forward.y = 0;
        right.y = 0;
        forward.Normalize();
        right.Normalize();

        return (forward * MoveInput.y + right * MoveInput.x).normalized;
    }

    public Vector3 GetVehicleWorldDirection()
    {
        if (MainCamera == null) MainCamera = Camera.main;
        if (MainCamera == null) return Vector3.forward;

        Vector3 forward = MainCamera.transform.forward;
        forward.y = 0;
        forward.Normalize();
        return forward;
    }

    // Vibration
    public void TriggerVibration(float lowFrequency, float highFrequency, float duration)
    {
        if (!GameManager.Instance.Settings.Vibration) return;

        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(lowFrequency, highFrequency);
            StartCoroutine(StopVibrationAfter(duration));
        }
#if UNITY_ANDROID && !UNITY_EDITOR
        Handheld.Vibrate();
#endif
    }

    private System.Collections.IEnumerator StopVibrationAfter(float duration)
    {
        yield return new WaitForSecondsRealtime(duration);
        if (Gamepad.current != null)
        {
            Gamepad.current.SetMotorSpeeds(0, 0);
        }
    }

    // Contextual prompts
    public void ShowInteractionPrompt(string text, Transform target)
    {
        // Implement UI prompt display
    }

    public void HideInteractionPrompt()
    {
        // Hide UI prompt
    }
}

// Touch UI Components
[System.Serializable]
public class JoystickUI
{
    public RectTransform Background;
    public RectTransform Handle;
    public float HandleRange = 50f;
    public bool IsDynamic = true;

    private Vector2 _startPos;
    private int _pointerId = -1;

    public Vector2 Value { get; private set; }

    public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (!IsDynamic) return;
        _pointerId = eventData.pointerId;
        _startPos = eventData.position;
        Background.position = eventData.position;
        Background.gameObject.SetActive(true);
    }

    public void OnDrag(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (eventData.pointerId != _pointerId) return;

        Vector2 direction = eventData.position - _startPos;
        float distance = Mathf.Min(direction.magnitude, HandleRange);
        direction = direction.normalized * distance;

        Handle.anchoredPosition = direction;
        Value = direction / HandleRange;
    }

    public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData)
    {
        if (eventData.pointerId != _pointerId) return;
        _pointerId = -1;
        Handle.anchoredPosition = Vector2.zero;
        Value = Vector2.zero;
        if (IsDynamic) Background.gameObject.SetActive(false);
    }
}

[System.Serializable]
public class TouchButtonUI
{
    public UnityEngine.UI.Button Button;
    public string ActionName;

    public bool IsPressed { get; private set; }
    public bool WasPressedThisFrame { get; private set; }

    private bool _wasPressedLastFrame;

    public void OnPointerDown()
    {
        IsPressed = true;
    }

    public void OnPointerUp()
    {
        IsPressed = false;
    }

    public void LateUpdate()
    {
        WasPressedThisFrame = IsPressed && !_wasPressedLastFrame;
        _wasPressedLastFrame = IsPressed;
    }
}
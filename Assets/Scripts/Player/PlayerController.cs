using UnityEngine;
using System.Collections;

/// <summary>
/// Controlador del jugador estilo GTA: movimiento a pie, vehículos, combate, interacciones.
/// Soporta transiciones suaves entre estados (idle, walk, run, sprint, crouch, prone, vehicle).
/// </summary>
[RequireComponent(typeof(CharacterController))]
[RequireComponent(typeof(Animator))]
public class PlayerController : MonoBehaviour
{
    [Header("References")]
    public Camera PlayerCamera;
    public Transform CameraPivot;
    public InputManager InputManager;
    public Animator Animator;

    [Header("Movement Settings")]
    public float WalkSpeed = 2.5f;
    public float RunSpeed = 6f;
    public float SprintSpeed = 10f;
    public float CrouchSpeed = 1.5f;
    public float ProneSpeed = 0.8f;
    public float Acceleration = 15f;
    public float Deceleration = 20f;
    public float AirControl = 0.3f;
    public float Gravity = -30f;
    public float JumpHeight = 2f;
    public float TerminalVelocity = -50f;

    [Header("Camera Settings")]
    public float CameraDistance = 4f;
    public float CameraHeight = 1.5f;
    public float CameraPitchMin = -30f;
    public float CameraPitchMax = 60f;
    public float CameraSmoothTime = 0.1f;

    [Header("Combat")]
    public Transform AimPivot;
    public LayerMask AimMask;
    public float AimRange = 100f;
    public float AutoAimRadius = 5f;
    public float AutoAimStrength = 0.5f;

    [Header("Vehicle")]
    public VehicleController CurrentVehicle;
    public Transform VehicleExitPoint;
    public float EnterVehicleRange = 2.5f;
    public float EnterVehicleCooldown = 0.5f;

    [Header("Health/Stamina")]
    public float MaxHealth = 100f;
    public float MaxStamina = 100f;
    public float StaminaRegenRate = 15f;
    public float StaminaRegenDelay = 2f;

    // State
    public PlayerState CurrentState { get; private set; } = PlayerState.Idle;
    public MovementMode MoveMode { get; private set; } = MovementMode.Walk;
    public bool IsGrounded { get; private set; }
    public bool IsAiming { get; private set; }
    public bool IsInVehicle => CurrentVehicle != null;
    public Vector3 Velocity { get; private set; }
    public Vector3 MoveDirection { get; private set; }

    // Components
    private CharacterController _controller;
    private CapsuleCollider _collider;
    private Vector3 _cameraVelocity;
    private float _cameraPitch;
    private float _staminaRegenTimer;
    private float _enterVehicleTimer;
    private Coroutine _vehicleEnterRoutine;

    // Animation Hashes
    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashIsGrounded = Animator.StringToHash("IsGrounded");
    private static readonly int HashVerticalSpeed = Animator.StringToHash("VerticalSpeed");
    private static readonly int HashMoveMode = Animator.StringToHash("MoveMode");
    private static readonly int HashIsAiming = Animator.StringToHash("IsAiming");
    private static readonly int HashIsInVehicle = Animator.StringToHash("IsInVehicle");
    private static readonly int HashVehicleType = Animator.StringToHash("VehicleType");

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _collider = GetComponent<CapsuleCollider>();
        Animator = GetComponent<Animator>();

        if (PlayerCamera == null) PlayerCamera = Camera.main;
        if (InputManager == null) InputManager = FindFirstObjectByType<InputManager>();

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    private void Start()
    {
        // Initialize stats from GameManager
        if (GameManager.Instance != null)
        {
            GameManager.Instance.PlayerStats.MaxHealth = MaxHealth;
            GameManager.Instance.PlayerStats.MaxStamina = MaxStamina;
        }
    }

    private void Update()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;

        HandleStateTransitions();

        if (IsInVehicle)
        {
            UpdateVehicle();
        }
        else
        {
            UpdateOnFoot();
        }

        UpdateCamera();
        UpdateStamina();
        UpdateAnimator();
    }

    private void HandleStateTransitions()
    {
        // Vehicle enter/exit
        if (InputManager.VehicleEnterExitPressed && _enterVehicleTimer <= 0)
        {
            if (IsInVehicle)
            {
                ExitVehicle();
            }
            else
            {
                TryEnterVehicle();
            }
            _enterVehicleTimer = EnterVehicleCooldown;
        }

        if (_enterVehicleTimer > 0) _enterVehicleTimer -= Time.deltaTime;

        // Aim toggle
        if (InputManager.AimHeld != IsAiming && !IsInVehicle)
        {
            SetAiming(InputManager.AimHeld);
        }

        // Crouch/Prone
        if (InputManager.CrouchHeld && CurrentState != PlayerState.Crouching && CurrentState != PlayerState.Prone)
        {
            SetState(PlayerState.Crouching);
        }
        else if (!InputManager.CrouchHeld && (CurrentState == PlayerState.Crouching || CurrentState == PlayerState.Prone))
        {
            if (CanStandUp()) SetState(PlayerState.Idle);
        }
    }

    private void UpdateOnFoot()
    {
        // Determine movement mode
        DetermineMoveMode();

        // Get input direction
        Vector3 inputDir = InputManager.GetWorldMoveDirection();
        bool hasInput = inputDir.magnitude > 0.1f;

        // Calculate target speed
        float targetSpeed = GetCurrentSpeed();
        MoveDirection = hasInput ? inputDir : Vector3.zero;

        // Acceleration/Deceleration
        float accel = hasInput ? Acceleration : Deceleration;
        Vector3 targetVelocity = MoveDirection * targetSpeed;
        targetVelocity.y = Velocity.y;

        Velocity = Vector3.Lerp(Velocity, targetVelocity, accel * Time.deltaTime);

        // Jump
        if (InputManager.JumpPressed && IsGrounded && CurrentState != PlayerState.Crouching && CurrentState != PlayerState.Prone)
        {
            Jump();
        }

        // Gravity
        if (!IsGrounded)
        {
            Velocity.y += Gravity * Time.deltaTime;
            Velocity.y = Mathf.Max(Velocity.y, TerminalVelocity);
        }
        else if (Velocity.y < 0)
        {
            Velocity.y = -2f; // Small downward force to stay grounded
        }

        // Move
        _controller.Move(Velocity * Time.deltaTime);
        IsGrounded = _controller.isGrounded;

        // Stamina drain for sprint
        if (MoveMode == MovementMode.Sprint && hasInput)
        {
            DrainStamina(20f * Time.deltaTime);
        }
    }

    private void DetermineMoveMode()
    {
        bool hasInput = InputManager.MoveInput.magnitude > 0.1f;

        if (!hasInput)
        {
            MoveMode = MovementMode.Idle;
        }
        else if (InputManager.SprintHeld && GameManager.Instance.PlayerStats.Stamina > 10 && CurrentState != PlayerState.Crouching)
        {
            MoveMode = MovementMode.Sprint;
        }
        else if (CurrentState == PlayerState.Crouching)
        {
            MoveMode = MovementMode.Crouch;
        }
        else if (CurrentState == PlayerState.Prone)
        {
            MoveMode = MovementMode.Prone;
        }
        else
        {
            MoveMode = MovementMode.Run;
        }
    }

    private float GetCurrentSpeed()
    {
        return MoveMode switch
        {
            MovementMode.Idle => 0f,
            MovementMode.Walk => WalkSpeed,
            MovementMode.Run => RunSpeed,
            MovementMode.Sprint => SprintSpeed,
            MovementMode.Crouch => CrouchSpeed,
            MovementMode.Prone => ProneSpeed,
            _ => WalkSpeed
        };
    }

    private void Jump()
    {
        Velocity.y = Mathf.Sqrt(JumpHeight * -2f * Gravity);
        IsGrounded = false;
        SetState(PlayerState.Jumping);

        if (GameManager.Instance?.Settings.Vibration == true)
            InputManager.TriggerVibration(0.3f, 0.5f, 0.1f);
    }

    private void UpdateVehicle()
    {
        // Vehicle input is handled by VehicleController
        // Just sync camera
        if (CurrentVehicle != null)
        {
            transform.position = CurrentVehicle.transform.position;
            transform.rotation = CurrentVehicle.transform.rotation;
        }
    }

    private void UpdateCamera()
    {
        if (PlayerCamera == null) return;

        if (IsInVehicle && CurrentVehicle != null)
        {
            CurrentVehicle.UpdateCamera();
            return;
        }

        // Orbit camera around player
        Vector2 lookInput = InputManager.LookInput;
        _cameraPitch -= lookInput.y;
        _cameraPitch = Mathf.Clamp(_cameraPitch, CameraPitchMin, CameraPitchMax);

        float yaw = transform.eulerAngles.y + lookInput.x;
        Quaternion targetRotation = Quaternion.Euler(_cameraPitch, yaw, 0);

        Vector3 targetPosition = transform.position + Vector3.up * CameraHeight - targetRotation * Vector3.forward * CameraDistance;

        // Collision check
        RaycastHit hit;
        if (Physics.Linecast(transform.position + Vector3.up * CameraHeight, targetPosition, out hit, ~LayerMask.GetMask("Player")))
        {
            targetPosition = hit.point + hit.normal * 0.2f;
        }

        PlayerCamera.transform.position = Vector3.SmoothDamp(PlayerCamera.transform.position, targetPosition, ref _cameraVelocity, CameraSmoothTime);
        PlayerCamera.transform.rotation = Quaternion.Slerp(PlayerCamera.transform.rotation, targetRotation, 10f * Time.deltaTime);

        // Aim pivot
        if (AimPivot != null)
        {
            AimPivot.position = PlayerCamera.transform.position + PlayerCamera.transform.forward * 2f;
            AimPivot.rotation = PlayerCamera.transform.rotation;
        }
    }

    private void UpdateStamina()
    {
        var stats = GameManager.Instance?.PlayerStats;
        if (stats == null) return;

        if (MoveMode == MovementMode.Sprint && InputManager.MoveInput.magnitude > 0.1f)
        {
            _staminaRegenTimer = StaminaRegenDelay;
        }
        else
        {
            _staminaRegenTimer -= Time.deltaTime;
            if (_staminaRegenTimer <= 0)
            {
                stats.Stamina = Mathf.Min(stats.Stamina + StaminaRegenRate * Time.deltaTime, MaxStamina);
            }
        }
    }

    private void UpdateAnimator()
    {
        if (Animator == null) return;

        float animSpeed = MoveMode == MovementMode.Idle ? 0f :
                         MoveMode == MovementMode.Walk ? 0.5f :
                         MoveMode == MovementMode.Run ? 1f :
                         MoveMode == MovementMode.Sprint ? 1.5f :
                         MoveMode == MovementMode.Crouch ? 0.3f : 0.1f;

        Animator.SetFloat(HashSpeed, animSpeed, 0.1f, Time.deltaTime);
        Animator.SetBool(HashIsGrounded, IsGrounded);
        Animator.SetFloat(HashVerticalSpeed, Velocity.y);
        Animator.SetInteger(HashMoveMode, (int)MoveMode);
        Animator.SetBool(HashIsAiming, IsAiming);
        Animator.SetBool(HashIsInVehicle, IsInVehicle);
        Animator.SetInteger(HashVehicleType, IsInVehicle ? (int)CurrentVehicle.VehicleType : 0);
    }

    public void SetAiming(bool aiming)
    {
        IsAiming = aiming;
        if (aiming)
        {
            SetState(PlayerState.Aiming);
        }
        else if (CurrentState == PlayerState.Aiming)
        {
            SetState(InputManager.MoveInput.magnitude > 0.1f ? PlayerState.Moving : PlayerState.Idle);
        }
    }

    public void SetState(PlayerState newState)
    {
        if (CurrentState == newState) return;

        // Validate transition
        if (!CanTransitionTo(newState)) return;

        CurrentState = newState;

        // Handle state entry
        switch (newState)
        {
            case PlayerState.Crouching:
                _controller.height = 1f;
                _controller.center = new Vector3(0, 0.5f, 0);
                break;
            case PlayerState.Prone:
                _controller.height = 0.5f;
                _controller.center = new Vector3(0, 0.25f, 0);
                break;
            default:
                _controller.height = 1.8f;
                _controller.center = new Vector3(0, 0.9f, 0);
                break;
        }
    }

    private bool CanTransitionTo(PlayerState newState)
    {
        // Can't crouch/prone in vehicle
        if (IsInVehicle && (newState == PlayerState.Crouching || newState == PlayerState.Prone))
            return false;

        // Can't go prone while moving fast
        if (newState == PlayerState.Prone && Velocity.magnitude > 2f)
            return false;

        return true;
    }

    private bool CanStandUp()
    {
        // Check headroom
        RaycastHit hit;
        return !Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.4f, Vector3.up, out hit, 1.5f, ~LayerMask.GetMask("Player"));
    }

    private void TryEnterVehicle()
    {
        Collider[] hits = Physics.OverlapSphere(transform.position, EnterVehicleRange, LayerMask.GetMask("Vehicle"));
        VehicleController closest = null;
        float closestDist = float.MaxValue;

        foreach (var hit in hits)
        {
            var vehicle = hit.GetComponent<VehicleController>();
            if (vehicle != null && vehicle.CanEnter(this))
            {
                float dist = Vector3.Distance(transform.position, vehicle.transform.position);
                if (dist < closestDist)
                {
                    closestDist = dist;
                    closest = vehicle;
                }
            }
        }

        if (closest != null)
        {
            EnterVehicle(closest);
        }
    }

    public void EnterVehicle(VehicleController vehicle)
    {
        CurrentVehicle = vehicle;
        vehicle.EnterVehicle(this);
        SetState(PlayerState.InVehicle);

        // Disable character controller
        _controller.enabled = false;
        _collider.enabled = false;

        // Hide player model, show vehicle camera
        GetComponentInChildren<SkinnedMeshRenderer>()?.gameObject.SetActive(false);
    }

    public void ExitVehicle()
    {
        if (CurrentVehicle == null) return;

        Vector3 exitPos = VehicleExitPoint != null ? VehicleExitPoint.position :
                         CurrentVehicle.transform.position + CurrentVehicle.transform.right * 2f;

        CurrentVehicle.ExitVehicle(this);
        CurrentVehicle = null;

        // Re-enable character controller
        _controller.enabled = true;
        _collider.enabled = true;
        transform.position = exitPos;

        GetComponentInChildren<SkinnedMeshRenderer>()?.gameObject.SetActive(true);
        SetState(PlayerState.Idle);
    }

    public void TakeDamage(float damage, Vector3 forceDirection, float forceMagnitude)
    {
        if (GameManager.Instance?.PlayerStats == null) return;

        GameManager.Instance.PlayerStats.ModifyHealth(-damage);
        Velocity += forceDirection * forceMagnitude;

        // Hit reaction
        StartCoroutine(HitReaction());

        if (GameManager.Instance.Settings.Vibration)
            InputManager.TriggerVibration(0.5f, 0.8f, 0.2f);
    }

    private IEnumerator HitReaction()
    {
        SetState(PlayerState.Hit);
        yield return new WaitForSeconds(0.3f);
        if (CurrentState == PlayerState.Hit) SetState(PlayerState.Idle);
    }

    public void AddStamina(float amount)
    {
        GameManager.Instance.PlayerStats.Stamina = Mathf.Min(GameManager.Instance.PlayerStats.Stamina + amount, MaxStamina);
    }

    public void DrainStamina(float amount)
    {
        GameManager.Instance.PlayerStats.Stamina = Mathf.Max(GameManager.Instance.PlayerStats.Stamina - amount, 0);
    }

    public Vector3 GetAimTarget()
    {
        if (IsAiming && AimPivot != null)
        {
            Ray ray = new Ray(AimPivot.position, AimPivot.forward);
            if (Physics.Raycast(ray, out RaycastHit hit, AimRange, AimMask))
            {
                return hit.point;
            }
            return AimPivot.position + AimPivot.forward * AimRange;
        }
        return transform.position + transform.forward * 10f;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, EnterVehicleRange);

        if (AimPivot != null)
        {
            Gizmos.color = Color.red;
            Gizmos.DrawRay(AimPivot.position, AimPivot.forward * AimRange);
        }
    }
}

public enum PlayerState
{
    Idle,
    Moving,
    Walking,
    Running,
    Sprinting,
    Crouching,
    Prone,
    Jumping,
    Falling,
    Aiming,
    Shooting,
    Reloading,
    Melee,
    Interacting,
    EnteringVehicle,
    ExitingVehicle,
    InVehicle,
    Hit,
    Dead,
    Ragdoll
}

public enum MovementMode
{
    Idle,
    Walk,
    Run,
    Sprint,
    Crouch,
    Prone
}
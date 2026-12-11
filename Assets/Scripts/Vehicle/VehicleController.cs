using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Controlador de vehículos estilo GTA: física arcade, entrada/salida, cámara, daño, audio.
/// Soporta coches, motos, camiones, helicópteros, barcos.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(AudioSource))]
public class VehicleController : MonoBehaviour
{
    [Header("Vehicle Type")]
    public VehicleType VehicleType = VehicleType.Car;
    public VehicleClass VehicleClass = VehicleClass.Standard;

    [Header("Physics - Car")]
    public WheelCollider[] WheelColliders;
    public Transform[] WheelMeshes;
    public float MaxMotorTorque = 400f;
    public float MaxBrakeTorque = 500f;
    public float MaxSteerAngle = 35f;
    public float Downforce = 100f;
    public float CenterOfMassOffset = -0.5f;

    [Header("Physics - Bike")]
    public float BikeBalanceTorque = 500f;
    public float BikeLeanAngle = 45f;
    public float BikeLeanSpeed = 5f;

    [Header("Physics - Aircraft")]
    public float LiftCoefficient = 0.5f;
    public float DragCoefficient = 0.02f;
    public float ThrustForce = 10000f;
    public float PitchTorque = 5000f;
    public float YawTorque = 3000f;
    public float RollTorque = 4000f;

    [Header("Physics - Boat")]
    public float BuoyancyForce = 50f;
    public float WaterDrag = 2f;
    public Transform[] BuoyancyPoints;

    [Header("General")]
    public float MaxSpeed = 60f; // m/s
    public float ReverseSpeed = 15f;
    public float Mass = 1500f;
    public float Drag = 0.3f;
    public float AngularDrag = 5f;

    [Header("Entry/Exit")]
    public Transform[] EntryPoints;
    public Transform DriverSeat;
    public Transform[] PassengerSeats;
    public float EnterExitTime = 1f;

    [Header("Damage")]
    public float MaxHealth = 1000f;
    public float CurrentHealth;
    public float ExplosionRadius = 10f;
    public float ExplosionForce = 1000f;
    public GameObject ExplosionEffect;
    public AudioClip ExplosionSound;

    [Header("Audio")]
    public AudioClip EngineStartClip;
    public AudioClip EngineIdleClip;
    public AudioClip EngineRevClip;
    public AudioClip[] CrashClips;
    public AudioClip HornClip;
    public AudioClip SirenClip;

    [Header("Lights")]
    public Light[] Headlights;
    public Light[] BrakeLights;
    public Light[] ReverseLights;
    public Light[] SirenLights;
    public bool HasSiren = false;

    [Header("Visual")]
    public ParticleSystem[] ExhaustParticles;
    public ParticleSystem[] WheelSmokeParticles;
    public TrailRenderer[] TireTrails;

    // State
    public float CurrentSpeed { get; private set; }
    public float EngineRPM { get; private set; }
    public int CurrentGear { get; private set; } = 1;
    public bool IsEngineOn { get; private set; }
    public bool IsPlayerDriver { get; private set; }
    public PlayerController Driver { get; private set; }
    public List<PlayerController> Passengers = new List<PlayerController>();

    // Input
    private float _throttleInput;
    private float _brakeInput;
    private float _steerInput;
    private bool _handbrakeInput;
    private Vector2 _lookInput;
    private bool _hornInput;
    private bool _sirenInput;
    private bool _lightsInput;

    // Components
    private Rigidbody _rb;
    private AudioSource _audioSource;
    private AudioSource _engineAudioSource;
    private bool _isGrounded;
    private float _engineStartTime;
    private Coroutine _enterExitRoutine;

    // Camera
    private Camera _vehicleCamera;
    private Vector3 _cameraOffset;
    private float _cameraPitch;
    private float _cameraYaw;

    // Gears
    private float[] _gearRatios = { 3.5f, 2.5f, 1.8f, 1.3f, 1f, 0.8f };
    private float _finalDrive = 3.5f;

    private void Awake()
    {
        _rb = GetComponent<Rigidbody>();
        _audioSource = GetComponent<AudioSource>();

        // Setup rigidbody
        _rb.mass = Mass;
        _rb.drag = Drag;
        _rb.angularDrag = AngularDrag;
        _rb.centerOfMass = new Vector3(0, CenterOfMassOffset, 0);

        CurrentHealth = MaxHealth;

        // Create engine audio source
        _engineAudioSource = gameObject.AddComponent<AudioSource>();
        _engineAudioSource.spatialBlend = 1f;
        _engineAudioSource.loop = true;
        _engineAudioSource.playOnAwake = false;

        // Camera setup
        _vehicleCamera = Camera.main;
        _cameraOffset = new Vector3(0, 3f, -6f);
    }

    private void Start()
    {
        UpdateWheelPositions();
        SetupLights(false);
    }

    private void Update()
    {
        CurrentSpeed = _rb.linearVelocity.magnitude * 3.6f; // km/h

        if (IsPlayerDriver)
        {
            ReadPlayerInput();
            HandlePlayerInput();
        }
        else
        {
            HandleAIInput();
        }

        UpdateEngineAudio();
        UpdateVisuals();
        UpdateCamera();

        if (InputManager.Instance != null && InputManager.Instance.GetPauseDown())
        {
            // Pause handled by GameManager
        }
    }

    private void FixedUpdate()
    {
        ApplyPhysics();
        CheckGrounded();
        ApplyDownforce();
    }

    private void ReadPlayerInput()
    {
        var input = InputManager.Instance;
        if (input == null) return;

        _throttleInput = input.VehicleAccelerate;
        _brakeInput = input.VehicleBrake;
        _steerInput = input.VehicleSteer;
        _handbrakeInput = input.VehicleHandbrakeHeld;
        _lookInput = input.VehicleLookInput;
        _hornInput = input.InteractPressed; // Reuse interact for horn
        _sirenInput = input.ReloadPressed;  // Reuse reload for siren
    }

    private void HandlePlayerInput()
    {
        // Engine toggle
        if (InputManager.Instance != null && InputManager.Instance.VehicleEnterExitPressed)
        {
            if (IsEngineOn) TurnOffEngine();
            else TurnOnEngine();
        }

        // Horn
        if (_hornInput) _audioSource.PlayOneShot(HornClip);

        // Siren
        if (_sirenInput && HasSiren)
        {
            ToggleSiren();
        }

        // Lights
        if (InputManager.Instance != null && InputManager.Instance.MapPressed)
        {
            ToggleLights();
        }
    }

    private void HandleAIInput()
    {
        // Simple AI for traffic - implemented in TrafficSystem
    }

    private void ApplyPhysics()
    {
        switch (VehicleType)
        {
            case VehicleType.Car:
            case VehicleType.Truck:
            case VehicleType.SUV:
                ApplyCarPhysics();
                break;
            case VehicleType.Motorcycle:
            case VehicleType.Bicycle:
                ApplyBikePhysics();
                break;
            case VehicleType.Helicopter:
            case VehicleType.Plane:
                ApplyAircraftPhysics();
                break;
            case VehicleType.Boat:
            case VehicleType.JetSki:
                ApplyBoatPhysics();
                break;
        }

        UpdateWheels();
        UpdateGears();
    }

    private void ApplyCarPhysics()
    {
        if (!IsEngineOn) return;

        float motorTorque = 0f;
        float brakeTorque = 0f;

        // Throttle
        if (_throttleInput > 0)
        {
            motorTorque = _throttleInput * MaxMotorTorque * _gearRatios[Mathf.Clamp(CurrentGear - 1, 0, _gearRatios.Length - 1)] * _finalDrive;
        }
        else if (_throttleInput < 0)
        {
            // Reverse
            motorTorque = _throttleInput * MaxMotorTorque * _gearRatios[0] * _finalDrive * 0.5f;
        }

        // Brake
        if (_brakeInput > 0 || (_throttleInput == 0 && CurrentSpeed > 1))
        {
            brakeTorque = _brakeInput * MaxBrakeTorque;
            if (_throttleInput == 0 && CurrentSpeed > 1) brakeTorque = MaxBrakeTorque * 0.3f; // Engine braking
        }

        // Handbrake
        if (_handbrakeInput)
        {
            brakeTorque = MaxBrakeTorque * 2f; // Stronger on rear
        }

        // Apply to wheels
        foreach (var wheel in WheelColliders)
        {
            if (wheel.transform.localPosition.z > 0) // Front wheels
            {
                wheel.motorTorque = motorTorque;
                wheel.steerAngle = _steerInput * MaxSteerAngle * GetSteerAngleMultiplier();
            }
            else // Rear wheels
            {
                wheel.motorTorque = motorTorque;
            }

            wheel.brakeTorque = brakeTorque;
        }
    }

    private float GetSteerAngleMultiplier()
    {
        // Reduce steer angle at high speed
        float speedFactor = Mathf.InverseLerp(0, MaxSpeed / 3.6f, _rb.linearVelocity.magnitude);
        return Mathf.Lerp(1f, 0.3f, speedFactor);
    }

    private void ApplyBikePhysics()
    {
        if (!IsEngineOn) return;

        // Motor
        float motorTorque = _throttleInput * MaxMotorTorque;
        foreach (var wheel in WheelColliders)
        {
            wheel.motorTorque = motorTorque;
            wheel.brakeTorque = _brakeInput * MaxBrakeTorque;
        }

        // Steering + Lean
        float targetLean = -_steerInput * BikeLeanAngle;
        float currentLean = transform.localEulerAngles.z > 180 ? transform.localEulerAngles.z - 360 : transform.localEulerAngles.z;
        float newLean = Mathf.LerpAngle(currentLean, targetLean, BikeLeanSpeed * Time.fixedDeltaTime);
        transform.localEulerAngles = new Vector3(transform.localEulerAngles.x, transform.localEulerAngles.y, newLean);

        // Balance torque (keep upright when moving)
        if (CurrentSpeed > 5)
        {
            Vector3 balanceTorque = Vector3.Cross(transform.up, Vector3.up) * BikeBalanceTorque;
            _rb.AddTorque(balanceTorque);
        }

        // Steer front wheel
        if (WheelColliders.Length > 0)
        {
            WheelColliders[0].steerAngle = _steerInput * MaxSteerAngle;
        }
    }

    private void ApplyAircraftPhysics()
    {
        if (!IsEngineOn) return;

        Vector3 localVel = transform.InverseTransformDirection(_rb.linearVelocity);
        float forwardSpeed = localVel.z;

        // Thrust
        Vector3 thrust = transform.forward * _throttleInput * ThrustForce;
        _rb.AddForce(thrust);

        // Lift (planes only)
        if (VehicleType == VehicleType.Plane)
        {
            float lift = forwardSpeed * forwardSpeed * LiftCoefficient;
            _rb.AddForce(transform.up * lift);
        }

        // Drag
        Vector3 drag = -_rb.linearVelocity * _rb.linearVelocity.magnitude * DragCoefficient;
        _rb.AddForce(drag);

        // Control surfaces
        float pitch = -_lookInput.y * PitchTorque;
        float yaw = _lookInput.x * YawTorque;
        float roll = -_steerInput * RollTorque;

        _rb.AddTorque(transform.right * pitch + transform.up * yaw + transform.forward * roll);

        // Helicopter hover
        if (VehicleType == VehicleType.Helicopter)
        {
            if (_throttleInput > 0)
            {
                _rb.AddForce(Vector3.up * ThrustForce * _throttleInput * 0.5f);
            }
        }
    }

    private void ApplyBoatPhysics()
    {
        if (!IsEngineOn) return;

        // Buoyancy
        foreach (var point in BuoyancyPoints)
        {
            float waterHeight = GetWaterHeight(point.position);
            if (point.position.y < waterHeight)
            {
                float depth = waterHeight - point.position.y;
                Vector3 buoyancy = Vector3.up * BuoyancyForce * depth;
                _rb.AddForceAtPosition(buoyancy, point.position);

                // Water drag
                Vector3 drag = -_rb.GetPointVelocity(point.position) * WaterDrag;
                _rb.AddForceAtPosition(drag, point.position);
            }
        }

        // Propulsion
        Vector3 thrust = transform.forward * _throttleInput * ThrustForce;
        _rb.AddForce(thrust);

        // Steering (rudder)
        float yawTorque = _steerInput * YawTorque;
        _rb.AddTorque(Vector3.up * yawTorque);
    }

    private float GetWaterHeight(Vector3 position)
    {
        // Simple water plane at y=0, replace with actual water system
        return 0f;
    }

    private void UpdateGears()
    {
        if (VehicleType != VehicleType.Car && VehicleType != VehicleType.Truck && VehicleType != VehicleType.SUV) return;

        float rpm = EngineRPM;
        if (rpm > 5500 && CurrentGear < _gearRatios.Length) CurrentGear++;
        else if (rpm < 2000 && CurrentGear > 1) CurrentGear--;
    }

    private void UpdateWheels()
    {
        for (int i = 0; i < WheelColliders.Length; i++)
        {
            WheelColliders[i].GetWorldPose(out Vector3 pos, out Quaternion rot);
            if (i < WheelMeshes.Length && WheelMeshes[i] != null)
            {
                WheelMeshes[i].position = pos;
                WheelMeshes[i].rotation = rot;
            }
        }
    }

    private void CheckGrounded()
    {
        _isGrounded = false;
        foreach (var wheel in WheelColliders)
        {
            if (wheel.isGrounded)
            {
                _isGrounded = true;
                break;
            }
        }
    }

    private void ApplyDownforce()
    {
        if (VehicleType == VehicleType.Car || VehicleType == VehicleType.Truck || VehicleType == VehicleType.SUV)
        {
            float speed = _rb.linearVelocity.magnitude;
            float downforce = speed * speed * Downforce;
            _rb.AddForce(Vector3.down * downforce);
        }
    }

    private void UpdateEngineAudio()
    {
        if (!IsEngineOn)
        {
            if (_engineAudioSource.isPlaying) _engineAudioSource.Stop();
            return;
        }

        if (!_engineAudioSource.isPlaying && EngineStartClip != null)
        {
            _engineAudioSource.clip = EngineStartClip;
            _engineAudioSource.Play();
            _engineStartTime = Time.time;
        }
        else if (Time.time - _engineStartTime > (EngineStartClip?.length ?? 1f) && EngineIdleClip != null)
        {
            _engineAudioSource.clip = EngineIdleClip;
            _engineAudioSource.Play();
        }

        // Pitch based on RPM
        EngineRPM = Mathf.Lerp(800, 7000, Mathf.InverseLerp(0, MaxSpeed / 3.6f, _rb.linearVelocity.magnitude));
        if (_throttleInput > 0) EngineRPM += 1000 * _throttleInput;
        EngineRPM = Mathf.Clamp(EngineRPM, 800, 8000);

        _engineAudioSource.pitch = Mathf.Lerp(0.8f, 1.5f, Mathf.InverseLerp(800, 8000, EngineRPM));
    }

    private void UpdateVisuals()
    {
        // Brake lights
        foreach (var light in BrakeLights)
        {
            light.enabled = _brakeInput > 0 || _handbrakeInput;
        }

        // Reverse lights
        foreach (var light in ReverseLights)
        {
            light.enabled = _throttleInput < 0;
        }

        // Exhaust
        foreach (var ps in ExhaustParticles)
        {
            var emission = ps.emission;
            emission.rateOverTime = Mathf.Lerp(0, 20, Mathf.InverseLerp(0, MaxSpeed / 3.6f, _rb.linearVelocity.magnitude));
        }

        // Wheel smoke on drift
        bool isDrifting = _handbrakeInput && CurrentSpeed > 20;
        foreach (var trail in TireTrails)
        {
            trail.emitting = isDrifting;
        }
    }

    private void UpdateCamera()
    {
        if (!IsPlayerDriver || _vehicleCamera == null) return;

        _cameraYaw += _lookInput.x * 2f;
        _cameraPitch -= _lookInput.y * 2f;
        _cameraPitch = Mathf.Clamp(_cameraPitch, -20f, 40f);

        Quaternion rotation = Quaternion.Euler(_cameraPitch, _cameraYaw, 0);
        Vector3 targetPos = transform.position + rotation * _cameraOffset;

        // Collision
        RaycastHit hit;
        if (Physics.Linecast(transform.position + Vector3.up * 2f, targetPos, out hit, ~LayerMask.GetMask("Vehicle")))
        {
            targetPos = hit.point + hit.normal * 0.5f;
        }

        _vehicleCamera.transform.position = Vector3.Lerp(_vehicleCamera.transform.position, targetPos, 10f * Time.deltaTime);
        _vehicleCamera.transform.rotation = Quaternion.Slerp(_vehicleCamera.transform.rotation, rotation, 10f * Time.deltaTime);
    }

    public bool CanEnter(PlayerController player)
    {
        return Driver == null && CurrentHealth > 0;
    }

    public void EnterVehicle(PlayerController player)
    {
        Driver = player;
        IsPlayerDriver = true;
        player.CurrentVehicle = this;

        // Position player
        if (DriverSeat != null)
        {
            player.transform.position = DriverSeat.position;
            player.transform.rotation = DriverSeat.rotation;
        }

        TurnOnEngine();

        // Disable player controller
        player.GetComponent<CharacterController>().enabled = false;

        // Camera will be handled by vehicle
    }

    public void ExitVehicle(PlayerController player)
    {
        if (Driver != player) return;

        Driver = null;
        IsPlayerDriver = false;
        player.CurrentVehicle = null;

        TurnOffEngine();
    }

    public void TurnOnEngine()
    {
        if (CurrentHealth <= 0) return;
        IsEngineOn = true;
        _engineAudioSource.PlayOneShot(EngineStartClip);
    }

    public void TurnOffEngine()
    {
        IsEngineOn = false;
        _engineAudioSource.Stop();
    }

    public void ToggleSiren()
    {
        HasSiren = !HasSiren;
        foreach (var light in SirenLights)
        {
            light.enabled = HasSiren;
        }
        if (HasSiren && SirenClip != null)
        {
            _audioSource.clip = SirenClip;
            _audioSource.loop = true;
            _audioSource.Play();
        }
        else
        {
            _audioSource.Stop();
        }
    }

    public void ToggleLights()
    {
        foreach (var light in Headlights)
        {
            light.enabled = !light.enabled;
        }
    }

    public void TakeDamage(float damage, Vector3 hitPoint, Vector3 hitDirection)
    {
        CurrentHealth -= damage;

        // Visual feedback
        if (CrashClips.Length > 0)
        {
            _audioSource.PlayOneShot(CrashClips[Random.Range(0, CrashClips.Length)]);
        }

        // Spawn particles at hit point
        // TODO: Add damage particles

        if (CurrentHealth <= 0)
        {
            Explode();
        }
        else if (CurrentHealth < MaxHealth * 0.3f)
        {
            // Smoke effect
            foreach (var ps in ExhaustParticles)
            {
                var main = ps.main;
                main.startColor = Color.gray;
            }
        }
    }

    private void Explode()
    {
        if (ExplosionEffect != null)
        {
            Instantiate(ExplosionEffect, transform.position, Quaternion.identity);
        }

        if (ExplosionSound != null)
        {
            AudioSource.PlayClipAtPoint(ExplosionSound, transform.position);
        }

        // Explosion force
        Collider[] colliders = Physics.OverlapSphere(transform.position, ExplosionRadius);
        foreach (var col in colliders)
        {
            Rigidbody rb = col.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.AddExplosionForce(ExplosionForce, transform.position, ExplosionRadius);
            }
        }

        // Kill occupants
        if (Driver != null)
        {
            Driver.TakeDamage(1000, Vector3.up, 0);
        }

        // Disable vehicle
        IsEngineOn = false;
        _rb.isKinematic = true;
        GetComponent<Collider>().enabled = false;

        // Respawn/destroy after delay
        Destroy(gameObject, 5f);
    }

    private void SetupLights(bool on)
    {
        foreach (var light in Headlights) light.enabled = on;
        foreach (var light in BrakeLights) light.enabled = false;
        foreach (var light in ReverseLights) light.enabled = false;
        foreach (var light in SirenLights) light.enabled = false;
    }

    private void OnCollisionEnter(Collision collision)
    {
        float impactForce = collision.impulse.magnitude / Time.fixedDeltaTime;
        if (impactForce > 5000 && CrashClips.Length > 0)
        {
            _audioSource.PlayOneShot(CrashClips[Random.Range(0, CrashClips.Length)]);
        }

        // Damage based on impact
        TakeDamage(impactForce * 0.01f, collision.contacts[0].point, collision.contacts[0].normal);
    }
}

public enum VehicleType
{
    Car,
    Truck,
    SUV,
    Motorcycle,
    Bicycle,
    Helicopter,
    Plane,
    Boat,
    JetSki,
    Tank
}

public enum VehicleClass
{
    Compact,
    Standard,
    Sports,
    Super,
    Muscle,
    Offroad,
    Utility,
    Commercial,
    Emergency,
    Military
}
using UnityEngine;

/// <summary>
/// Sistema de entrada/salida de vehículos con animaciones, validación de asientos, jacking.
/// </summary>
public class VehicleEntrySystem : MonoBehaviour
{
    [Header("Entry Settings")]
    public float EntryRange = 2.5f;
    public float EntryCooldown = 1f;
    public LayerMask VehicleLayer;

    [Header("Animation")]
    public float EntryAnimationTime = 1.5f;
    public AnimationCurve EntryCurve;

    [Header("Jacking")]
    public bool AllowJacking = true;
    public float JackingRange = 3f;
    public float JackingSuccessChance = 0.7f;

    // State
    private float _entryCooldownTimer;
    private VehicleController _targetVehicle;
    private int _targetSeatIndex = 0;
    private bool _isEntering;
    private PlayerController _player;

    private void Awake()
    {
        _player = GetComponent<PlayerController>();
    }

    private void Update()
    {
        if (_entryCooldownTimer > 0) _entryCooldownTimer -= Time.deltaTime;

        HandleVehicleEntry();
    }

    private void HandleVehicleEntry()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;
        if (_player == null) return;

        // Check for vehicle entry input
        if (InputManager.Instance?.VehicleEnterExitPressed == true && _entryCooldownTimer <= 0)
        {
            if (_player.IsInVehicle)
            {
                RequestExitVehicle();
            }
            else
            {
                RequestEnterVehicle();
            }
        }
    }

    private void RequestEnterVehicle()
    {
        // Find nearest enterable vehicle
        Collider[] hits = Physics.OverlapSphere(_player.transform.position, EntryRange, VehicleLayer);
        VehicleController bestVehicle = null;
        int bestSeat = -1;
        float bestDistance = float.MaxValue;

        foreach (var hit in hits)
        {
            var vehicle = hit.GetComponent<VehicleController>();
            if (vehicle == null) continue;

            // Check each seat
            for (int i = 0; i < vehicle.EntryPoints.Length; i++)
            {
                if (vehicle.EntryPoints[i] == null) continue;

                float dist = Vector3.Distance(_player.transform.position, vehicle.EntryPoints[i].position);
                if (dist < bestDistance && vehicle.CanEnterSeat(_player, i))
                {
                    bestDistance = dist;
                    bestVehicle = vehicle;
                    bestSeat = i;
                }
            }
        }

        if (bestVehicle != null && bestSeat >= 0)
        {
            StartEnterVehicle(bestVehicle, bestSeat);
        }
    }

    private void StartEnterVehicle(VehicleController vehicle, int seatIndex)
    {
        _targetVehicle = vehicle;
        _targetSeatIndex = seatIndex;
        _isEntering = true;
        _entryCooldownTimer = EntryCooldown;

        // Disable player control
        _player.SetState(PlayerState.EnteringVehicle);
        _player.GetComponent<CharacterController>().enabled = false;

        // Start entry animation/coroutine
        StartCoroutine(EnterVehicleRoutine());
    }

    private System.Collections.IEnumerator EnterVehicleRoutine()
    {
        if (_targetVehicle == null || _targetVehicle.EntryPoints.Length <= _targetSeatIndex)
        {
            CancelEntry();
            yield break;
        }

        Transform entryPoint = _targetVehicle.EntryPoints[_targetSeatIndex];
        Vector3 startPos = _player.transform.position;
        Quaternion startRot = _player.transform.rotation;
        Vector3 targetPos = entryPoint.position;
        Quaternion targetRot = entryPoint.rotation;

        float elapsed = 0f;

        // Play entry animation
        _player.Animator?.SetTrigger("EnterVehicle");

        while (elapsed < EntryAnimationTime)
        {
            elapsed += Time.deltaTime;
            float t = EntryCurve.Evaluate(elapsed / EntryAnimationTime);

            _player.transform.position = Vector3.Lerp(startPos, targetPos, t);
            _player.transform.rotation = Quaternion.Slerp(startRot, targetRot, t);

            yield return null;
        }

        // Complete entry
        _player.transform.position = targetPos;
        _player.transform.rotation = targetRot;

        _targetVehicle.EnterVehicle(_player, _targetSeatIndex);
        _player.CurrentVehicle = _targetVehicle;
        _player.SetState(PlayerState.InVehicle);

        // Hide player model (show driver model in vehicle)
        var renderer = _player.GetComponentInChildren<SkinnedMeshRenderer>();
        if (renderer != null) renderer.enabled = false;

        _isEntering = false;
        _targetVehicle = null;
    }

    private void RequestExitVehicle()
    {
        if (_player.CurrentVehicle == null) return;

        StartExitVehicle();
    }

    private void StartExitVehicle()
    {
        _isEntering = true;
        var vehicle = _player.CurrentVehicle;

        // Determine exit point
        Transform exitPoint = vehicle.VehicleExitPoint != null ? vehicle.VehicleExitPoint :
                             vehicle.transform.position + vehicle.transform.right * 2f;

        StartCoroutine(ExitVehicleRoutine(exitPoint.position, exitPoint.rotation));
    }

    private System.Collections.IEnumerator ExitVehicleRoutine(Vector3 exitPos, Quaternion exitRot)
    {
        // Play exit animation
        _player.Animator?.SetTrigger("ExitVehicle");

        // Show player model
        var renderer = _player.GetComponentInChildren<SkinnedMeshRenderer>();
        if (renderer != null) renderer.enabled = true;

        Vector3 startPos = _player.transform.position;
        Quaternion startRot = _player.transform.rotation;

        float elapsed = 0f;
        while (elapsed < EntryAnimationTime)
        {
            elapsed += Time.deltaTime;
            float t = EntryCurve.Evaluate(elapsed / EntryAnimationTime);

            _player.transform.position = Vector3.Lerp(startPos, exitPos, t);
            _player.transform.rotation = Quaternion.Slerp(startRot, exitRot, t);

            yield return null;
        }

        _player.transform.position = exitPos;
        _player.transform.rotation = exitRot;

        // Exit vehicle
        vehicle.ExitVehicle(_player);
        _player.CurrentVehicle = null;
        _player.GetComponent<CharacterController>().enabled = true;
        _player.SetState(PlayerState.Idle);

        _isEntering = false;
    }

    private void CancelEntry()
    {
        _isEntering = false;
        _targetVehicle = null;
        _player.GetComponent<CharacterController>().enabled = true;
        _player.SetState(PlayerState.Idle);
    }

    // Jacking System (stealing occupied vehicles)
    public bool TryJackVehicle(VehicleController vehicle)
    {
        if (!AllowJacking) return false;
        if (vehicle.Driver != null && vehicle.Driver != _player)
        {
            // Check if player can jack
            float dist = Vector3.Distance(_player.transform.position, vehicle.transform.position);
            if (dist <= JackingRange)
            {
                if (Random.value < JackingSuccessChance)
                {
                    // Success - pull driver out
                    PullOutDriver(vehicle);
                    return true;
                }
            }
        }
        return false;
    }

    private void PullOutDriver(VehicleController vehicle)
    {
        var driver = vehicle.Driver;
        if (driver == null) return;

        // Force driver out
        driver.ExitVehicle();

        // Player enters
        StartEnterVehicle(vehicle, 0); // Driver seat
    }
}

// Extension for VehicleController
public static class VehicleControllerExtensions
{
    public bool CanEnterSeat(this VehicleController vehicle, PlayerController player, int seatIndex)
    {
        if (seatIndex >= vehicle.EntryPoints.Length) return false;
        if (vehicle.EntryPoints[seatIndex] == null) return false;

        // Check if seat occupied
        if (seatIndex == 0) return vehicle.Driver == null;
        if (seatIndex - 1 < vehicle.PassengerSeats.Length)
        {
            // Check passenger seat
            return true; // Simplified
        }

        return false;
    }

    public void EnterVehicle(this VehicleController vehicle, PlayerController player, int seatIndex)
    {
        if (seatIndex == 0)
        {
            vehicle.EnterVehicle(player);
        }
        else
        {
            // Passenger entry
            vehicle.Passengers.Add(player);
        }
    }

    public void ExitVehicle(this VehicleController vehicle, PlayerController player)
    {
        if (vehicle.Driver == player)
        {
            vehicle.ExitVehicle(player);
        }
        else
        {
            vehicle.Passengers.Remove(player);
        }
    }
}
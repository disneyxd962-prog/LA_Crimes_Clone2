using UnityEngine;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// Sistema de policía estilo GTA: nivel de búsqueda, persecución, refuerzos, helicópteros, SWAT, FBI, Ejército.
/// </summary>
public class PoliceSystem : MonoBehaviour
{
    public static PoliceSystem Instance { get; private set; }

    [Header("Wanted Levels")]
    public WantedLevelData[] WantedLevels = new WantedLevelData[6]; // 0-5 stars

    [Header("Response")]
    public float SpawnCheckInterval = 2f;
    public float MaxSpawnDistance = 100f;
    public float MinSpawnDistance = 30f;
    public int MaxActiveUnits = 20;
    public float HelicopterSpawnDelay = 30f;
    public float SwatSpawnDelay = 60f;

    [Header("Prefabs")]
    public GameObject PoliceCarPrefab;
    public GameObject PoliceBikePrefab;
    public GameObject SWATVanPrefab;
    public GameObject HelicopterPrefab;
    public GameObject BoatPrefab;
    public GameObject RhinoTankPrefab;
    public GameObject FBIVehiclePrefab;

    [Header("Behavior")]
    public float PursuitRange = 150f;
    public float SearchDuration = 60f;
    public float LineOfSightCheckInterval = 1f;
    public LayerMask ObstacleMask;

    // State
    private int _currentWantedLevel = 0;
    private float _wantedLevelTimer;
    private bool _isSearching = false;
    private float _searchTimer;
    private Vector3 _lastKnownPlayerPosition;
    private List<PoliceUnit> _activeUnits = new List<PoliceUnit>();
    private Coroutine _spawnRoutine;
    private Coroutine _helicopterRoutine;
    private GameObject _activeHelicopter;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeWantedLevels();
    }

    private void Start()
    {
        GameManager.Instance.OnStatsChanged += OnStatsChanged;
    }

    private void InitializeWantedLevels()
    {
        // 0 stars
        WantedLevels[0] = new WantedLevelData { Stars = 0, ResponseType = PoliceResponse.None, MaxUnits = 0, SpawnInterval = 0 };

        // 1 star - Patrol cars
        WantedLevels[1] = new WantedLevelData
        {
            Stars = 1,
            ResponseType = PoliceResponse.Patrol,
            MaxUnits = 3,
            SpawnInterval = 10f,
            VehiclePrefabs = new[] { PoliceCarPrefab },
            UnitTypes = new[] { PoliceUnitType.Officer },
            UseHelicopter = false,
            UseRoadblocks = false
        };

        // 2 stars - More units, motorcycles
        WantedLevels[2] = new WantedLevelData
        {
            Stars = 2,
            ResponseType = PoliceResponse.Pursuit,
            MaxUnits = 5,
            SpawnInterval = 8f,
            VehiclePrefabs = new[] { PoliceCarPrefab, PoliceBikePrefab },
            UnitTypes = new[] { PoliceUnitType.Officer, PoliceUnitType.Motorcycle },
            UseHelicopter = false,
            UseRoadblocks = true,
            RoadblockChance = 0.2f
        };

        // 3 stars - Helicopter, roadblocks, better aim
        WantedLevels[3] = new WantedLevelData
        {
            Stars = 3,
            ResponseType = PoliceResponse.Helicopter,
            MaxUnits = 8,
            SpawnInterval = 6f,
            VehiclePrefabs = new[] { PoliceCarPrefab, PoliceBikePrefab },
            UnitTypes = new[] { PoliceUnitType.Officer, PoliceUnitType.Motorcycle, PoliceUnitType.Helicopter },
            UseHelicopter = true,
            HelicopterSpawnDelay = 20f,
            UseRoadblocks = true,
            RoadblockChance = 0.4f,
            AccuracyBonus = 0.2f
        };

        // 4 stars - SWAT, noose
        WantedLevels[4] = new WantedLevelData
        {
            Stars = 4,
            ResponseType = PoliceResponse.SWAT,
            MaxUnits = 12,
            SpawnInterval = 5f,
            VehiclePrefabs = new[] { PoliceCarPrefab, SWATVanPrefab },
            UnitTypes = new[] { PoliceUnitType.Officer, PoliceUnitType.SWAT, PoliceUnitType.Helicopter },
            UseHelicopter = true,
            HelicopterSpawnDelay = 15f,
            UseRoadblocks = true,
            RoadblockChance = 0.6f,
            AccuracyBonus = 0.3f,
            ArmorBonus = 50f
        };

        // 5 stars - FBI, heavy weapons
        WantedLevels[5] = new WantedLevelData
        {
            Stars = 5,
            ResponseType = PoliceResponse.FBI,
            MaxUnits = 15,
            SpawnInterval = 4f,
            VehiclePrefabs = new[] { FBIVehiclePrefab, SWATVanPrefab, RhinoTankPrefab },
            UnitTypes = new[] { PoliceUnitType.FBI, PoliceUnitType.SWAT, PoliceUnitType.Helicopter },
            UseHelicopter = true,
            HelicopterSpawnDelay = 10f,
            UseRoadblocks = true,
            RoadblockChance = 0.8f,
            AccuracyBonus = 0.4f,
            ArmorBonus = 100f
        };
    }

    private void OnStatsChanged(PlayerStats stats)
    {
        if (stats.WantedLevel != _currentWantedLevel)
        {
            SetWantedLevel(stats.WantedLevel);
        }
    }

    public void SetWantedLevel(int level)
    {
        level = Mathf.Clamp(level, 0, 5);
        _currentWantedLevel = level;
        GameManager.Instance.PlayerStats.WantedLevel = level;

        if (level == 0)
        {
            ClearWanted();
        }
        else
        {
            EscalateWanted(level);
        }

        HUDController.Instance?.OnWantedLevelChanged(level);
        MinimapController.Instance?.AddBlip("wanted_center", GameManager.Instance.PlayerController.transform.position, BlipCategory.Police, $"Wanted: {level} Stars", true);
    }

    public void AddWantedLevel(int amount)
    {
        SetWantedLevel(_currentWantedLevel + amount);
    }

    public void ReduceWantedLevel(int amount)
    {
        if (!_isSearching)
        {
            _isSearching = true;
            _searchTimer = WantedLevels[_currentWantedLevel].SearchDuration;
            _lastKnownPlayerPosition = GameManager.Instance.PlayerController.transform.position;
        }
        SetWantedLevel(Mathf.Max(0, _currentWantedLevel - amount));
    }

    private void EscalateWanted(int level)
    {
        if (_spawnRoutine != null) StopCoroutine(_spawnRoutine);
        _spawnRoutine = StartCoroutine(SpawnRoutine(level));

        if (WantedLevels[level].UseHelicopter && _helicopterRoutine == null)
        {
            _helicopterRoutine = StartCoroutine(HelicopterRoutine(level));
        }
    }

    private IEnumerator SpawnRoutine(int level)
    {
        var data = WantedLevels[level];

        while (_currentWantedLevel == level)
        {
            yield return new WaitForSeconds(data.SpawnInterval);

            if (_activeUnits.Count < data.MaxUnits)
            {
                SpawnUnit(level);
            }
        }
    }

    private IEnumerator HelicopterRoutine(int level)
    {
        var data = WantedLevels[level];
        yield return new WaitForSeconds(data.HelicopterSpawnDelay);

        if (_currentWantedLevel >= level && _activeHelicopter == null)
        {
            SpawnHelicopter();
        }

        _helicopterRoutine = null;
    }

    private void SpawnUnit(int level)
    {
        var data = WantedLevels[level];
        var player = GameManager.Instance.PlayerController;
        if (player == null) return;

        // Find spawn position around player
        Vector3 spawnPos = FindSpawnPosition(player.transform.position);
        if (spawnPos == Vector3.zero) return;

        GameObject vehiclePrefab = data.VehiclePrefabs[Random.Range(0, data.VehiclePrefabs.Length)];
        GameObject vehicleObj = Instantiate(vehiclePrefab, spawnPos, Quaternion.identity);

        var aiController = vehicleObj.GetComponent<AIVehicleController>();
        if (aiController == null) aiController = vehicleObj.AddComponent<AIVehicleController>();

        var policeUnit = vehicleObj.GetComponent<PoliceUnit>();
        if (policeUnit == null) policeUnit = vehicleObj.AddComponent<PoliceUnit>();

        // Configure unit based on level
        PoliceUnitType unitType = data.UnitTypes[Random.Range(0, data.UnitTypes.Length)];
        policeUnit.Initialize(this, unitType, data);

        _activeUnits.Add(policeUnit);
    }

    private void SpawnHelicopter()
    {
        if (HelicopterPrefab == null) return;

        var player = GameManager.Instance.PlayerController;
        if (player == null) return;

        Vector3 spawnPos = player.transform.position + Vector3.up * 50f + Random.insideUnitSphere * 50f;
        spawnPos.y = 50f;

        _activeHelicopter = Instantiate(HelicopterPrefab, spawnPos, Quaternion.identity);
        var heliAI = _activeHelicopter.GetComponent<HelicopterAI>();
        if (heliAI == null) heliAI = _activeHelicopter.AddComponent<HelicopterAI>();
        heliAI.Initialize(this);
    }

    private void SpawnRoadblock(Vector3 position)
    {
        // Spawn police cars blocking the road
        // TODO: Implement roadblock logic
    }

    private Vector3 FindSpawnPosition(Vector3 center)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 randomDir = Random.insideUnitSphere;
            randomDir.y = 0;
            randomDir.Normalize();

            float distance = Random.Range(MinSpawnDistance, MaxSpawnDistance);
            Vector3 candidate = center + randomDir * distance;

            // Check if on NavMesh
            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidate, out hit, 10f, NavMesh.AllAreas))
            {
                // Check line of sight to player
                if (!Physics.Linecast(center + Vector3.up * 2f, hit.position + Vector3.up * 2f, ObstacleMask))
                {
                    return hit.position;
                }
            }
        }
        return Vector3.zero;
    }

    private void ClearWanted()
    {
        _isSearching = false;
        _searchTimer = 0f;

        if (_spawnRoutine != null)
        {
            StopCoroutine(_spawnRoutine);
            _spawnRoutine = null;
        }

        if (_helicopterRoutine != null)
        {
            StopCoroutine(_helicopterRoutine);
            _helicopterRoutine = null;
        }

        // Despawn units gradually
        foreach (var unit in _activeUnits)
        {
            unit.Despawn();
        }
        _activeUnits.Clear();

        if (_activeHelicopter != null)
        {
            Destroy(_activeHelicopter);
            _activeHelicopter = null;
        }

        MinimapController.Instance?.RemoveBlip("wanted_center");
    }

    private void Update()
    {
        if (_currentWantedLevel == 0) return;

        // Search mode timer
        if (_isSearching)
        {
            _searchTimer -= Time.deltaTime;
            if (_searchTimer <= 0)
            {
                _isSearching = false;
                // Reduce wanted level if player hidden
                if (!HasLineOfSightToPlayer())
                {
                    ReduceWantedLevel(1);
                }
            }
        }

        // Update last known position if seen
        if (HasLineOfSightToPlayer())
        {
            _lastKnownPlayerPosition = GameManager.Instance.PlayerController.transform.position;
            _isSearching = false;
        }

        // Cleanup dead units
        for (int i = _activeUnits.Count - 1; i >= 0; i--)
        {
            if (_activeUnits[i] == null || _activeUnits[i].IsDead)
            {
                _activeUnits.RemoveAt(i);
            }
        }
    }

    private bool HasLineOfSightToPlayer()
    {
        var player = GameManager.Instance.PlayerController;
        if (player == null) return false;

        Vector3 playerPos = player.transform.position + Vector3.up * 1.5f;
        Vector3 dir = (playerPos - _lastKnownPlayerPosition).normalized;
        float dist = Vector3.Distance(_lastKnownPlayerPosition, playerPos);

        return !Physics.Raycast(_lastKnownPlayerPosition, dir, dist, ObstacleMask);
    }

    public void ReportCrime(Vector3 position, CrimeType type, float severity)
    {
        if (_currentWantedLevel == 0)
        {
            // Add wanted based on crime
            int stars = Mathf.CeilToInt(severity * 2);
            AddWantedLevel(stars);
        }
    }

    public void UnitDestroyed(PoliceUnit unit)
    {
        _activeUnits.Remove(unit);
    }

    public void HelicopterDestroyed()
    {
        _activeHelicopter = null;
        // Respawn after delay
        if (_currentWantedLevel >= 3)
        {
            _helicopterRoutine = StartCoroutine(HelicopterRoutine(_currentWantedLevel));
        }
    }
}

[System.Serializable]
public class WantedLevelData
{
    public int Stars;
    public PoliceResponse ResponseType;
    public int MaxUnits;
    public float SpawnInterval;
    public GameObject[] VehiclePrefabs;
    public PoliceUnitType[] UnitTypes;
    public bool UseHelicopter;
    public float HelicopterSpawnDelay;
    public bool UseRoadblocks;
    public float RoadblockChance;
    public float AccuracyBonus;
    public float ArmorBonus;
    public float SearchDuration = 60f;
}

public enum PoliceResponse
{
    None,
    Patrol,
    Pursuit,
    Helicopter,
    SWAT,
    FBI,
    Military
}

public enum PoliceUnitType
{
    Officer,
    Motorcycle,
    SWAT,
    Helicopter,
    FBI,
    Army
}

public enum CrimeType
{
    Assault,
    Murder,
    VehicleTheft,
    Robbery,
    Vandalism,
    Speeding,
    HitAndRun,
    WeaponDischarge,
    Explosion,
    Terrorism
}

// Police Unit AI
public class PoliceUnit : MonoBehaviour
{
    [Header("Unit Settings")]
    public PoliceUnitType UnitType;
    public float Health = 100f;
    public float Armor = 0f;
    public float Accuracy = 0.6f;
    public float ReactionTime = 0.5f;
    public float EngagementRange = 30f;

    [Header("Weapons")]
    public WeaponData PrimaryWeapon;
    public WeaponData SecondaryWeapon;

    // State
    public bool IsDead { get; private set; }
    private PoliceSystem _policeSystem;
    private WantedLevelData _wantedData;
    private AIVehicleController _vehicleAI;
    private VehicleController _vehicle;
    private Transform _playerTransform;
    private PoliceUnitState _state = PoliceUnitState.Patrolling;
    private float _lastShotTime;
    private Vector3 _lastKnownPlayerPos;

    public void Initialize(PoliceSystem system, PoliceUnitType type, WantedLevelData data)
    {
        _policeSystem = system;
        UnitType = type;
        _wantedData = data;

        _vehicle = GetComponent<VehicleController>();
        _vehicleAI = GetComponent<AIVehicleController>();
        _playerTransform = GameManager.Instance.PlayerController.transform;

        Accuracy += data.AccuracyBonus;
        Armor += data.ArmorBonus;

        // Equip weapons based on type
        EquipWeapons();

        ChangeState(PoliceUnitState.Pursuing);
    }

    private void EquipWeapons()
    {
        switch (UnitType)
        {
            case PoliceUnitType.Officer:
                PrimaryWeapon = CreateWeapon("Pistol", WeaponType.Pistol, 30, 20f, 15f);
                break;
            case PoliceUnitType.SWAT:
                PrimaryWeapon = CreateWeapon("Carbine Rifle", WeaponType.Rifle, 120, 35f, 50f);
                Armor = 100f;
                break;
            case PoliceUnitType.FBI:
                PrimaryWeapon = CreateWeapon("Carbine Rifle", WeaponType.Rifle, 120, 40f, 60f);
                Accuracy = 0.8f;
                break;
            case PoliceUnitType.Army:
                PrimaryWeapon = CreateWeapon("Advanced MG", WeaponType.Heavy, 200, 50f, 80f);
                Armor = 200f;
                break;
        }
    }

    private WeaponData CreateWeapon(string name, WeaponType type, int ammo, float damage, float range)
    {
        return new WeaponData { Name = name, Type = type, Ammo = ammo, MaxAmmo = ammo, Damage = damage, Range = range };
    }

    private void Update()
    {
        if (IsDead) return;

        UpdateState();
        UpdateBehavior();
    }

    private void UpdateState()
    {
        float distToPlayer = Vector3.Distance(transform.position, _playerTransform.position);

        switch (_state)
        {
            case PoliceUnitState.Patrolling:
                if (distToPlayer < EngagementRange) ChangeState(PoliceUnitState.Pursuing);
                break;

            case PoliceUnitState.Pursuing:
                if (distToPlayer > _policeSystem.WantedLevels[_policeSystem._currentWantedLevel].MaxUnits * 20f)
                    ChangeState(PoliceUnitState.Searching);
                break;

            case PoliceUnitState.Engaging:
                if (distToPlayer > EngagementRange * 1.5f)
                    ChangeState(PoliceUnitState.Pursuing);
                break;

            case PoliceUnitState.Searching:
                // Search last known position
                break;
        }
    }

    private void UpdateBehavior()
    {
        switch (_state)
        {
            case PoliceUnitState.Pursuing:
            case PoliceUnitState.Engaging:
                if (_vehicleAI != null)
                {
                    _vehicleAI._currentTarget = _policeSystem.GetNearestNode(_playerTransform.position);
                }
                TryShoot();
                break;

            case PoliceUnitState.Searching:
                // Move to last known position
                if (_vehicleAI != null && _lastKnownPlayerPos != Vector3.zero)
                {
                    _vehicleAI._currentTarget = _policeSystem.GetNearestNode(_lastKnownPlayerPos);
                }
                break;
        }
    }

    private void TryShoot()
    {
        if (_playerTransform == null) return;

        float dist = Vector3.Distance(transform.position, _playerTransform.position);
        if (dist > PrimaryWeapon.Range) return;

        if (Time.time - _lastShotTime < PrimaryWeapon.FireRate) return;

        // Check line of sight
        Vector3 shootOrigin = transform.position + Vector3.up * 1.5f;
        Vector3 targetPos = _playerTransform.position + Vector3.up * 1.5f;
        Vector3 direction = (targetPos - shootOrigin).normalized;

        if (Physics.Raycast(shootOrigin, direction, out RaycastHit hit, PrimaryWeapon.Range, ~LayerMask.GetMask("Police")))
        {
            if (hit.transform == _playerTransform || hit.transform.IsChildOf(_playerTransform))
            {
                Shoot(shootOrigin, direction);
            }
        }
    }

    private void Shoot(Vector3 origin, Vector3 direction)
    {
        _lastShotTime = Time.time;

        // Apply accuracy
        Vector3 actualDir = direction + Random.insideUnitSphere * (1f - Accuracy);

        // Raycast damage
        if (Physics.Raycast(origin, actualDir, out RaycastHit hit, PrimaryWeapon.Range))
        {
            var player = hit.transform.GetComponent<PlayerController>();
            if (player != null)
            {
                player.TakeDamage(PrimaryWeapon.Damage, actualDir, 5f);
            }
        }

        // Muzzle flash, sound
        // TODO: Visual effects
    }

    public void TakeDamage(float damage)
    {
        if (Armor > 0)
        {
            float armorDamage = Mathf.Min(damage, Armor);
            Armor -= armorDamage;
            damage -= armorDamage;
        }

        Health -= damage;

        if (Health <= 0)
        {
            Die();
        }
    }

    private void Die()
    {
        IsDead = true;
        _policeSystem.UnitDestroyed(this);

        // Ragdoll, explosion, etc.
        Destroy(gameObject, 10f);
    }

    public void Despawn()
    {
        if (_vehicleAI != null) _vehicleAI.enabled = false;
        if (_vehicle != null) _vehicle.TurnOffEngine();

        // Drive away and despawn
        StartCoroutine(DespawnRoutine());
    }

    private IEnumerator DespawnRoutine()
    {
        yield return new WaitForSeconds(5f);
        Destroy(gameObject);
    }

    private void ChangeState(PoliceUnitState newState)
    {
        _state = newState;
        // Update behavior parameters
    }

    private void OnDestroy()
    {
        _policeSystem?.UnitDestroyed(this);
    }
}

public enum PoliceUnitState
{
    Patrolling,
    Pursuing,
    Engaging,
    Searching,
    Retreating
}

// Helicopter AI
public class HelicopterAI : MonoBehaviour
{
    private PoliceSystem _policeSystem;
    private Transform _playerTransform;
    private VehicleController _heliVehicle;
    private float _orbitRadius = 30f;
    private float _orbitHeight = 40f;
    private float _orbitAngle;

    public void Initialize(PoliceSystem system)
    {
        _policeSystem = system;
        _playerTransform = GameManager.Instance.PlayerController.transform;
        _heliVehicle = GetComponent<VehicleController>();
        _heliVehicle.TurnOnEngine();
    }

    private void Update()
    {
        if (_playerTransform == null) return;

        OrbitPlayer();
        TrackPlayer();
    }

    private void OrbitPlayer()
    {
        _orbitAngle += Time.deltaTime * 20f; // degrees per second

        Vector3 targetPos = _playerTransform.position;
        targetPos.y = _orbitHeight;

        Vector3 orbitPos = targetPos + Quaternion.Euler(0, _orbitAngle, 0) * Vector3.forward * _orbitRadius;

        // Move towards orbit position
        Vector3 dir = (orbitPos - transform.position).normalized;
        _heliVehicle._throttleInput = 1f;
        _heliVehicle._steerInput = Vector3.SignedAngle(transform.forward, dir, Vector3.up) / 45f;
    }

    private void TrackPlayer()
    {
        // Rotate turret/camera to track player
        // TODO: Implement turret tracking
    }

    public void OnDestroyed()
    {
        _policeSystem.HelicopterDestroyed();
    }
}
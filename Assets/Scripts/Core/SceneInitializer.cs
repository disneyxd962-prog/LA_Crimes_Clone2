using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

/// <summary>
/// Inicializador de la escena de gameplay: configura todos los sistemas, spawns, NavMesh, etc.
/// </summary>
public class SceneInitializer : MonoBehaviour
{
    [Header("Scene References")]
    public Transform PlayerSpawnPoint;
    public Terrain MainTerrain;
    public NavMeshSurface NavMeshSurface;

    [Header("System Prefabs")]
    public GameObject PlayerPrefab;
    public GameObject MinimapPrefab;
    public GameObject HUDPrefab;
    public GameObject[] VehiclePrefabs;
    public GameObject[] PedestrianPrefabs;

    [Header("Zone Setup")]
    public ZoneData[] Zones;

    [Header("Traffic")]
    public Transform[] TrafficSpawnPoints;
    public Transform[] TrafficDespawnPoints;
    public TrafficNode[] TrafficNodes;
    public TrafficLight[] TrafficLights;

    [Header("Pedestrian Spawners")]
    public PedestrianSpawner[] PedestrianSpawners;

    private bool _initialized = false;

    private void Awake()
    {
        // Ensure this runs first
        DontDestroyOnLoad(gameObject);
    }

    private void Start()
    {
        InitializeScene();
    }

    public void InitializeScene()
    {
        if (_initialized) return;
        _initialized = true;

        Debug.Log("[SceneInitializer] Initializing gameplay scene...");

        // 1. Initialize GameManager systems
        InitializeGameManager();

        // 2. Setup Player
        SetupPlayer();

        // 3. Build NavMesh
        BuildNavMesh();

        // 4. Setup Traffic System
        SetupTrafficSystem();

        // 5. Setup Pedestrian Spawners
        SetupPedestrianSpawners();

        // 6. Setup Zones
        SetupZones();

        // 7. Initialize Time & Weather
        InitializeTimeWeather();

        // 8. Setup Audio
        InitializeAudio();

        // 9. Start Game Systems
        StartGameSystems();

        Debug.Log("[SceneInitializer] Scene initialization complete!");
    }

    private void InitializeGameManager()
    {
        var gm = GameManager.Instance;
        if (gm == null) return;

        gm.MissionManager = FindFirstObjectByType<MissionManager>();
        gm.Minimap = FindFirstObjectByType<MinimapController>();
        gm.AudioManager = FindFirstObjectByType<AudioManager>();
        gm.SaveSystem = FindFirstObjectByType<SaveSystem>();
        gm.TimeSystem = FindFirstObjectByType<TimeOfDaySystem>();
        gm.WeatherSystem = FindFirstObjectByType<WeatherSystem>();
        gm.TrafficSystem = FindFirstObjectByType<TrafficSystem>();
        gm.PoliceSystem = FindFirstObjectByType<PoliceSystem>();

        // Load save if continuing
        if (gm.CurrentState == GameState.Playing)
        {
            gm.LoadGame();
        }
    }

    private void SetupPlayer()
    {
        if (PlayerPrefab == null)
        {
            Debug.LogError("[SceneInitializer] PlayerPrefab not assigned!");
            return;
        }

        Vector3 spawnPos = PlayerSpawnPoint != null ? PlayerSpawnPoint.position : Vector3.up;
        GameObject playerObj = Instantiate(PlayerPrefab, spawnPos, Quaternion.identity);
        playerObj.name = "Player";

        var playerController = playerObj.GetComponent<PlayerController>();
        if (playerController != null)
        {
            // Camera will be assigned by PlayerController
        }

        // Notify GameManager
        GameManager.Instance.PlayerController = playerController;
    }

    private void BuildNavMesh()
    {
        if (NavMeshSurface == null)
        {
            NavMeshSurface = FindFirstObjectByType<NavMeshSurface>();
        }

        if (NavMeshSurface != null)
        {
            Debug.Log("[SceneInitializer] Building NavMesh...");
            NavMeshSurface.BuildNavMesh();
            Debug.Log("[SceneInitializer] NavMesh built successfully");
        }
        else
        {
            Debug.LogWarning("[SceneInitializer] No NavMeshSurface found!");
        }
    }

    private void SetupTrafficSystem()
    {
        var trafficSystem = TrafficSystem.Instance;
        if (trafficSystem == null) return;

        trafficSystem.SpawnPoints = TrafficSpawnPoints;
        trafficSystem.DespawnPoints = TrafficDespawnPoints;
        trafficSystem.TrafficNodes = TrafficNodes;
        trafficSystem.TrafficLights = TrafficLights;
        trafficSystem.VehiclePrefabs = VehiclePrefabs;

        // Register nodes
        foreach (var node in TrafficNodes)
        {
            node.FindConnections(TrafficNodes);
        }
    }

    private void SetupPedestrianSpawners()
    {
        foreach (var spawner in PedestrianSpawners)
        {
            spawner.PedestrianPrefabs = PedestrianPrefabs;
            spawner.Initialize();
        }
    }

    private void SetupZones()
    {
        var minimap = MinimapController.Instance;
        if (minimap == null) return;

        // Zones are initialized in MinimapController's InitializeZoneData
        // But we can override with scene-specific zones
        if (Zones.Length > 0)
        {
            // Apply custom zones
        }
    }

    private void InitializeTimeWeather()
    {
        var timeSystem = TimeOfDaySystem.Instance;
        if (timeSystem != null)
        {
            timeSystem.StartCycle();
        }

        var weatherSystem = WeatherSystem.Instance;
        if (weatherSystem != null)
        {
            // Start with clear weather
            weatherSystem.SetWeather(WeatherType.Clear, true);
        }
    }

    private void InitializeAudio()
    {
        var audioManager = AudioManager.Instance;
        if (audioManager != null)
        {
            audioManager.PlayMusic(MusicType.Gameplay);
        }
    }

    private void StartGameSystems()
    {
        // Start traffic
        TrafficSystem.Instance?.SpawnInitialTraffic();

        // Start pedestrian spawners
        foreach (var spawner in PedestrianSpawners)
        {
            spawner.StartSpawning();
        }

        // Initialize mission manager
        MissionManager.Instance?.Initialize();
    }

    // Called when returning from menu or loading save
    public void OnSceneLoadedAfterSave()
    {
        // Restore player position
        if (GameManager.Instance != null && GameManager.Instance.PlayerController != null)
        {
            var player = GameManager.Instance.PlayerController;
            if (PlayerSpawnPoint != null)
            {
                player.transform.position = PlayerSpawnPoint.position;
            }
        }

        // Rebuild NavMesh if needed
        if (NavMeshSurface != null)
        {
            NavMeshSurface.BuildNavMesh();
        }
    }

    private void OnDestroy()
    {
        _initialized = false;
    }
}

// Pedestrian Spawner Component
public class PedestrianSpawner : MonoBehaviour
{
    public static PedestrianSpawner Instance { get; private set; }

    [Header("Spawning")]
    public GameObject[] PedestrianPrefabs;
    public int MaxPedestrians = 50;
    public float SpawnRadius = 100f;
    public float SpawnInterval = 2f;
    public float DespawnRadius = 150f;

    [Header("Zone Weights")]
    public AnimationCurve TimeOfDayCurve; // X = hour (0-24), Y = spawn rate multiplier

    // State
    private List<PedestrianController> _activePedestrians = new List<PedestrianController>();
    private float _spawnTimer;
    private Transform _playerTransform;

    private void Awake()
    {
        Instance = this;
    }

    private void Start()
    {
        _playerTransform = GameManager.Instance?.PlayerController?.transform;
        StartSpawning();
    }

    public void Initialize()
    {
        // Called by SceneInitializer
    }

    public void StartSpawning()
    {
        _spawnTimer = 0f;
    }

    private void Update()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;
        if (_playerTransform == null) return;

        _spawnTimer -= Time.deltaTime;

        // Cleanup distant pedestrians
        CleanupDistant();

        // Spawn new
        if (_spawnTimer <= 0 && _activePedestrians.Count < MaxPedestrians)
        {
            SpawnPedestrian();
            _spawnTimer = SpawnInterval / GetSpawnRateMultiplier();
        }
    }

    private float GetSpawnRateMultiplier()
    {
        if (TimeOfDaySystem.Instance == null) return 1f;
        float hour = TimeOfDaySystem.Instance.CurrentTime;
        return TimeOfDayCurve.Evaluate(hour / 24f);
    }

    private void SpawnPedestrian()
    {
        if (PedestrianPrefabs.Length == 0 || _playerTransform == null) return;

        // Find spawn position around player
        for (int i = 0; i < 10; i++)
        {
            Vector3 randomDir = Random.insideUnitSphere;
            randomDir.y = 0;
            randomDir.Normalize();

            float distance = Random.Range(30f, SpawnRadius);
            Vector3 candidate = _playerTransform.position + randomDir * distance;

            NavMeshHit hit;
            if (NavMesh.SamplePosition(candidate, out hit, 5f, NavMesh.AllAreas))
            {
                // Check line of sight
                if (!Physics.Linecast(_playerTransform.position + Vector3.up * 2f, hit.position + Vector3.up * 2f, LayerMask.GetMask("Building")))
                {
                    GameObject prefab = PedestrianPrefabs[Random.Range(0, PedestrianPrefabs.Length)];
                    GameObject pedObj = Instantiate(prefab, hit.position, Quaternion.Euler(0, Random.Range(0f, 360f), 0f));

                    var ped = pedObj.GetComponent<PedestrianController>();
                    if (ped != null)
                    {
                        _activePedestrians.Add(ped);
                    }
                    break;
                }
            }
        }
    }

    private void CleanupDistant()
    {
        if (_playerTransform == null) return;

        for (int i = _activePedestrians.Count - 1; i >= 0; i--)
        {
            var ped = _activePedestrians[i];
            if (ped == null || ped.Health.CurrentHealth <= 0)
            {
                _activePedestrians.RemoveAt(i);
                continue;
            }

            float dist = Vector3.Distance(_playerTransform.position, ped.transform.position);
            if (dist > DespawnRadius)
            {
                _activePedestrians.RemoveAt(i);
                Destroy(ped.gameObject);
            }
        }
    }

    public void SetDensity(float density)
    {
        MaxPedestrians = Mathf.RoundToInt(50 * density);
    }

    public void OnWeatherChanged(WeatherType weather)
    {
        // Adjust behavior based on weather
    }
}
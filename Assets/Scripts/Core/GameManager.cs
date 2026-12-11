using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

/// <summary>
/// Singleton principal que gestiona el estado global del juego.
/// Persiste entre escenas y coordina todos los sistemas.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Game State")]
    public GameState CurrentState = GameState.MainMenu;
    public bool IsPaused = false;

    [Header("Player Data")]
    public PlayerStats PlayerStats = new PlayerStats();
    public PlayerInventory Inventory = new PlayerInventory();
    public PlayerProgress Progress = new PlayerProgress();

    [Header("Systems")]
    public InputManager InputManager;
    public MissionManager MissionManager;
    public MinimapController Minimap;
    public AudioManager AudioManager;
    public SaveSystem SaveSystem;
    public TimeOfDaySystem TimeSystem;
    public WeatherSystem WeatherSystem;
    public TrafficSystem TrafficSystem;
    public PoliceSystem PoliceSystem;

    [Header("Settings")]
    public GameSettings Settings = new GameSettings();

    // Events
    public System.Action<GameState> OnStateChanged;
    public System.Action OnGamePaused;
    public System.Action OnGameResumed;
    public System.Action<PlayerStats> OnStatsChanged;

    private AsyncOperation _loadingOperation;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        InitializeSystems();
    }

    private void Start()
    {
        Application.targetFrameRate = 60;
        Screen.sleepTimeout = SleepTimeout.NeverSleep;
        LoadGame();
        ChangeState(GameState.MainMenu);
    }

    private void InitializeSystems()
    {
        // Buscar o crear sistemas
        InputManager = FindFirstObjectByType<InputManager>();
        MissionManager = FindFirstObjectByType<MissionManager>();
        Minimap = FindFirstObjectByType<MinimapController>();
        AudioManager = FindFirstObjectByType<AudioManager>();
        SaveSystem = FindFirstObjectByType<SaveSystem>();
        TimeSystem = FindFirstObjectByType<TimeOfDaySystem>();
        WeatherSystem = FindFirstObjectByType<WeatherSystem>();
        TrafficSystem = FindFirstObjectByType<TrafficSystem>();
        PoliceSystem = FindFirstObjectByType<PoliceSystem>();
    }

    public void ChangeState(GameState newState)
    {
        if (CurrentState == newState) return;

        GameState previousState = CurrentState;
        CurrentState = newState;

        switch (newState)
        {
            case GameState.Playing:
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                break;
            case GameState.Paused:
                Time.timeScale = 0f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                OnGamePaused?.Invoke();
                break;
            case GameState.MainMenu:
                Time.timeScale = 1f;
                Cursor.lockState = CursorLockMode.None;
                Cursor.visible = true;
                break;
            case GameState.Loading:
                Time.timeScale = 1f;
                break;
        }

        OnStateChanged?.Invoke(newState);
        Debug.Log($"[GameManager] State: {previousState} -> {newState}");
    }

    public void TogglePause()
    {
        if (CurrentState == GameState.Playing) ChangeState(GameState.Paused);
        else if (CurrentState == GameState.Paused) ChangeState(GameState.Playing);
    }

    public void StartNewGame()
    {
        PlayerStats = new PlayerStats();
        Inventory = new PlayerInventory();
        Progress = new PlayerProgress();
        LoadScene("Gameplay");
    }

    public void LoadScene(string sceneName)
    {
        ChangeState(GameState.Loading);
        _loadingOperation = SceneManager.LoadSceneAsync(sceneName);
        _loadingOperation.completed += OnSceneLoaded;
    }

    private void OnSceneLoaded(AsyncOperation obj)
    {
        if (SceneManager.GetActiveScene().name == "Gameplay")
        {
            ChangeState(GameState.Playing);
            MissionManager?.Initialize();
            TrafficSystem?.SpawnInitialTraffic();
            TimeSystem?.StartCycle();
        }
        _loadingOperation = null;
    }

    public void SaveGame()
    {
        SaveSystem?.SaveGame(this);
    }

    public void LoadGame()
    {
        SaveSystem?.LoadGame(this);
    }

    public void QuitGame()
    {
        SaveGame();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Update()
    {
        if (InputManager != null && InputManager.GetPauseDown() && CurrentState != GameState.Loading)
        {
            TogglePause();
        }
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && CurrentState == GameState.Playing)
        {
            ChangeState(GameState.Paused);
        }
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus && CurrentState == GameState.Playing)
        {
            ChangeState(GameState.Paused);
        }
    }
}

public enum GameState
{
    MainMenu,
    Loading,
    Playing,
    Paused,
    GameOver,
    MissionComplete,
    Cutscene
}

[System.Serializable]
public class PlayerStats
{
    public float Health = 100f;
    public float MaxHealth = 100f;
    public float Armor = 0f;
    public float MaxArmor = 100f;
    public int Money = 5000;
    public int Respect = 0;
    public int WantedLevel = 0;
    public float Stamina = 100f;
    public float Oxygen = 100f;

    public void ModifyHealth(float amount)
    {
        Health = Mathf.Clamp(Health + amount, 0, MaxHealth);
        GameManager.Instance?.OnStatsChanged?.Invoke(this);
    }

    public void ModifyArmor(float amount)
    {
        Armor = Mathf.Clamp(Armor + amount, 0, MaxArmor);
        GameManager.Instance?.OnStatsChanged?.Invoke(this);
    }

    public void AddMoney(int amount)
    {
        Money += amount;
        GameManager.Instance?.OnStatsChanged?.Invoke(this);
    }

    public void SetWantedLevel(int level)
    {
        WantedLevel = Mathf.Clamp(level, 0, 5);
        GameManager.Instance?.OnStatsChanged?.Invoke(this);
    }
}

[System.Serializable]
public class PlayerInventory
{
    public List<WeaponData> Weapons = new List<WeaponData>();
    public int CurrentWeaponIndex = 0;
    public Dictionary<string, int> Items = new Dictionary<string, int>();

    public WeaponData CurrentWeapon => Weapons.Count > 0 && CurrentWeaponIndex < Weapons.Count ? Weapons[CurrentWeaponIndex] : null;

    public void AddWeapon(WeaponData weapon)
    {
        if (!Weapons.Contains(weapon)) Weapons.Add(weapon);
    }

    public void RemoveWeapon(WeaponData weapon)
    {
        Weapons.Remove(weapon);
        CurrentWeaponIndex = Mathf.Clamp(CurrentWeaponIndex, 0, Weapons.Count - 1);
    }
}

[System.Serializable]
public class WeaponData
{
    public string Name;
    public WeaponType Type;
    public int Ammo;
    public int MaxAmmo;
    public float Damage;
    public float FireRate;
    public float Range;
    public GameObject ModelPrefab;
    public AudioClip FireSound;
    public AudioClip ReloadSound;
}

public enum WeaponType
{
    Melee,
    Pistol,
    SMG,
    Rifle,
    Shotgun,
    Sniper,
    Heavy,
    Thrown,
    Special
}

[System.Serializable]
public class PlayerProgress
{
    public List<string> CompletedMissions = new List<string>();
    public List<string> UnlockedAreas = new List<string>();
    public List<string> OwnedVehicles = new List<string>();
    public List<string> OwnedProperties = new List<string>();
    public Dictionary<string, int> MissionScores = new Dictionary<string, int>();
    public float PlayTime = 0f;
    public int TotalKills = 0;
    public int TotalDeaths = 0;
    public float DistanceTraveled = 0f;
}

[System.Serializable]
public class GameSettings
{
    public float MasterVolume = 1f;
    public float MusicVolume = 0.7f;
    public float SFXVolume = 1f;
    public float VoiceVolume = 1f;
    public bool Vibration = true;
    public float CameraSensitivity = 1f;
    public bool InvertYAxis = false;
    public bool AutoAim = true;
    public float AutoAimStrength = 0.5f;
    public GraphicsQuality Quality = GraphicsQuality.High;
    public bool ShowMinimap = true;
    public bool ShowHUD = true;
    public ControlScheme Controls = ControlScheme.Touch;
}

public enum GraphicsQuality
{
    Low,
    Medium,
    High,
    Ultra
}

public enum ControlScheme
{
    Touch,
    Gamepad,
    KeyboardMouse
}
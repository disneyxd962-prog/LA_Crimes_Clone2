using UnityEngine;
using System.IO;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;

/// <summary>
/// Sistema de guardado/carga con encriptación, versionado y slots múltiples.
/// Compatible con móvil (Application.persistentDataPath) y PC.
/// </summary>
public class SaveSystem : MonoBehaviour
{
    public static SaveSystem Instance { get; private set; }

    [Header("Settings")]
    public string SaveFileName = "lacrimes_save";
    public string BackupFileName = "lacrimes_backup";
    public int MaxSaveSlots = 5;
    public bool EncryptSaves = true;
    public string EncryptionKey = "LA_Crimes_2024_SecureKey_ChangeInProduction";

    [Header("Auto Save")]
    public bool AutoSaveEnabled = true;
    public float AutoSaveInterval = 300f; // 5 minutes

    private string _saveDirectory;
    private float _autoSaveTimer;
    private SaveData _currentSaveData;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _saveDirectory = Path.Combine(Application.persistentDataPath, "Saves");
        if (!Directory.Exists(_saveDirectory))
            Directory.CreateDirectory(_saveDirectory);
    }

    private void Update()
    {
        if (AutoSaveEnabled && GameManager.Instance?.CurrentState == GameState.Playing)
        {
            _autoSaveTimer += Time.unscaledDeltaTime;
            if (_autoSaveTimer >= AutoSaveInterval)
            {
                _autoSaveTimer = 0f;
                SaveGame(GameManager.Instance, 0, true);
            }
        }
    }

    public void SaveGame(GameManager gameManager, int slot = 0, bool isAutoSave = false)
    {
        if (gameManager == null) return;

        _currentSaveData = new SaveData
        {
            Version = Application.version,
            SaveDate = System.DateTime.Now.ToBinary(),
            IsAutoSave = isAutoSave,
            Slot = slot,

            // Player Stats
            Health = gameManager.PlayerStats.Health,
            MaxHealth = gameManager.PlayerStats.MaxHealth,
            Armor = gameManager.PlayerStats.Armor,
            MaxArmor = gameManager.PlayerStats.MaxArmor,
            Money = gameManager.PlayerStats.Money,
            Respect = gameManager.PlayerStats.Respect,
            WantedLevel = gameManager.PlayerStats.WantedLevel,
            Stamina = gameManager.PlayerStats.Stamina,

            // Inventory
            Weapons = new List<WeaponSaveData>(),
            CurrentWeaponIndex = gameManager.Inventory.CurrentWeaponIndex,
            Items = new Dictionary<string, int>(gameManager.Inventory.Items),

            // Progress
            CompletedMissions = new List<string>(gameManager.Progress.CompletedMissions),
            UnlockedAreas = new List<string>(gameManager.Progress.UnlockedAreas),
            OwnedVehicles = new List<string>(gameManager.Progress.OwnedVehicles),
            OwnedProperties = new List<string>(gameManager.Progress.OwnedProperties),
            MissionScores = new Dictionary<string, int>(gameManager.Progress.MissionScores),
            PlayTime = gameManager.Progress.PlayTime + Time.unscaledTime,
            TotalKills = gameManager.Progress.TotalKills,
            TotalDeaths = gameManager.Progress.TotalDeaths,
            DistanceTraveled = gameManager.Progress.DistanceTraveled,

            // World State
            PlayerPosition = gameManager.transform.position,
            PlayerRotation = gameManager.transform.rotation.eulerAngles,
            CurrentScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
            TimeOfDay = TimeOfDaySystem.Instance?.CurrentTime ?? 12f,
            WeatherType = WeatherSystem.Instance?.CurrentWeather ?? WeatherType.Clear,

            // Settings
            Settings = gameManager.Settings
        };

        // Weapons
        foreach (var weapon in gameManager.Inventory.Weapons)
        {
            _currentSaveData.Weapons.Add(new WeaponSaveData
            {
                Name = weapon.Name,
                Type = weapon.Type,
                Ammo = weapon.Ammo,
                MaxAmmo = weapon.MaxAmmo
            });
        }

        // Serialize
        string json = JsonUtility.ToJson(_currentSaveData, true);

        if (EncryptSaves)
        {
            json = Encrypt(json);
        }

        string filePath = GetSavePath(slot);
        File.WriteAllText(filePath, json, Encoding.UTF8);

        // Backup
        if (!isAutoSave)
        {
            string backupPath = GetBackupPath(slot);
            File.Copy(filePath, backupPath, true);
        }

        Debug.Log($"[SaveSystem] Game saved to slot {slot} {(isAutoSave ? "(Auto)" : "")}");
    }

    public bool LoadGame(GameManager gameManager, int slot = 0)
    {
        string filePath = GetSavePath(slot);

        if (!File.Exists(filePath))
        {
            Debug.LogWarning($"[SaveSystem] Save file not found: {filePath}");
            return false;
        }

        try
        {
            string json = File.ReadAllText(filePath, Encoding.UTF8);

            if (EncryptSaves)
            {
                json = Decrypt(json);
            }

            _currentSaveData = JsonUtility.FromJson<SaveData>(json);

            if (_currentSaveData == null)
            {
                Debug.LogError("[SaveSystem] Failed to deserialize save data");
                return false;
            }

            // Apply to GameManager
            ApplySaveData(gameManager);

            Debug.Log($"[SaveSystem] Game loaded from slot {slot} (v{_currentSaveData.Version})");
            return true;
        }
        catch (System.Exception e)
        {
            Debug.LogError($"[SaveSystem] Load failed: {e.Message}");
            // Try backup
            return LoadBackup(gameManager, slot);
        }
    }

    private bool LoadBackup(GameManager gameManager, int slot)
    {
        string backupPath = GetBackupPath(slot);
        if (!File.Exists(backupPath)) return false;

        try
        {
            string json = File.ReadAllText(backupPath, Encoding.UTF8);
            if (EncryptSaves) json = Decrypt(json);
            _currentSaveData = JsonUtility.FromJson<SaveData>(json);
            ApplySaveData(gameManager);
            Debug.Log($"[SaveSystem] Loaded from backup slot {slot}");
            return true;
        }
        catch
        {
            return false;
        }
    }

    private void ApplySaveData(GameManager gm)
    {
        // Stats
        gm.PlayerStats.Health = _currentSaveData.Health;
        gm.PlayerStats.MaxHealth = _currentSaveData.MaxHealth;
        gm.PlayerStats.Armor = _currentSaveData.Armor;
        gm.PlayerStats.MaxArmor = _currentSaveData.MaxArmor;
        gm.PlayerStats.Money = _currentSaveData.Money;
        gm.PlayerStats.Respect = _currentSaveData.Respect;
        gm.PlayerStats.WantedLevel = _currentSaveData.WantedLevel;
        gm.PlayerStats.Stamina = _currentSaveData.Stamina;

        // Inventory
        gm.Inventory.Weapons.Clear();
        foreach (var w in _currentSaveData.Weapons)
        {
            gm.Inventory.Weapons.Add(new WeaponData
            {
                Name = w.Name,
                Type = w.Type,
                Ammo = w.Ammo,
                MaxAmmo = w.MaxAmmo
            });
        }
        gm.Inventory.CurrentWeaponIndex = _currentSaveData.CurrentWeaponIndex;
        gm.Inventory.Items = new Dictionary<string, int>(_currentSaveData.Items);

        // Progress
        gm.Progress.CompletedMissions = new List<string>(_currentSaveData.CompletedMissions);
        gm.Progress.UnlockedAreas = new List<string>(_currentSaveData.UnlockedAreas);
        gm.Progress.OwnedVehicles = new List<string>(_currentSaveData.OwnedVehicles);
        gm.Progress.OwnedProperties = new List<string>(_currentSaveData.OwnedProperties);
        gm.Progress.MissionScores = new Dictionary<string, int>(_currentSaveData.MissionScores);
        gm.Progress.PlayTime = _currentSaveData.PlayTime;
        gm.Progress.TotalKills = _currentSaveData.TotalKills;
        gm.Progress.TotalDeaths = _currentSaveData.TotalDeaths;
        gm.Progress.DistanceTraveled = _currentSaveData.DistanceTraveled;

        // Settings
        gm.Settings = _currentSaveData.Settings;

        // Notify
        gm.OnStatsChanged?.Invoke(gm.PlayerStats);
    }

    public List<SaveSlotInfo> GetSaveSlotsInfo()
    {
        var slots = new List<SaveSlotInfo>();

        for (int i = 0; i < MaxSaveSlots; i++)
        {
            string path = GetSavePath(i);
            var info = new SaveSlotInfo { Slot = i, Exists = File.Exists(path) };

            if (info.Exists)
            {
                try
                {
                    string json = File.ReadAllText(path, Encoding.UTF8);
                    if (EncryptSaves) json = Decrypt(json);
                    var data = JsonUtility.FromJson<SaveData>(json);
                    info.SaveDate = System.DateTime.FromBinary(data.SaveDate);
                    info.IsAutoSave = data.IsAutoSave;
                    info.PlayTime = data.PlayTime;
                    info.Money = data.Money;
                    info.Health = data.Health;
                    info.SceneName = data.CurrentScene;
                    info.Version = data.Version;
                }
                catch { }
            }

            slots.Add(info);
        }

        return slots;
    }

    public void DeleteSave(int slot)
    {
        string path = GetSavePath(slot);
        string backup = GetBackupPath(slot);

        if (File.Exists(path)) File.Delete(path);
        if (File.Exists(backup)) File.Delete(backup);

        Debug.Log($"[SaveSystem] Deleted slot {slot}");
    }

    private string GetSavePath(int slot) => Path.Combine(_saveDirectory, $"{SaveFileName}_slot{slot}.json");
    private string GetBackupPath(int slot) => Path.Combine(_saveDirectory, $"{BackupFileName}_slot{slot}.json");

    // Simple XOR encryption (para producción usar AES)
    private string Encrypt(string plainText)
    {
        byte[] data = Encoding.UTF8.GetBytes(plainText);
        byte[] key = Encoding.UTF8.GetBytes(EncryptionKey);
        byte[] encrypted = new byte[data.Length];

        for (int i = 0; i < data.Length; i++)
        {
            encrypted[i] = (byte)(data[i] ^ key[i % key.Length]);
        }

        return System.Convert.ToBase64String(encrypted);
    }

    private string Decrypt(string cipherText)
    {
        byte[] data = System.Convert.FromBase64String(cipherText);
        byte[] key = Encoding.UTF8.GetBytes(EncryptionKey);
        byte[] decrypted = new byte[data.Length];

        for (int i = 0; i < data.Length; i++)
        {
            decrypted[i] = (byte)(data[i] ^ key[i % key.Length]);
        }

        return Encoding.UTF8.GetString(decrypted);
    }
}

[System.Serializable]
public class SaveData
{
    public string Version;
    public long SaveDate;
    public bool IsAutoSave;
    public int Slot;

    // Stats
    public float Health;
    public float MaxHealth;
    public float Armor;
    public float MaxArmor;
    public int Money;
    public int Respect;
    public int WantedLevel;
    public float Stamina;

    // Inventory
    public List<WeaponSaveData> Weapons;
    public int CurrentWeaponIndex;
    public Dictionary<string, int> Items;

    // Progress
    public List<string> CompletedMissions;
    public List<string> UnlockedAreas;
    public List<string> OwnedVehicles;
    public List<string> OwnedProperties;
    public Dictionary<string, int> MissionScores;
    public float PlayTime;
    public int TotalKills;
    public int TotalDeaths;
    public float DistanceTraveled;

    // World
    public Vector3 PlayerPosition;
    public Vector3 PlayerRotation;
    public string CurrentScene;
    public float TimeOfDay;
    public WeatherType WeatherType;

    // Settings
    public GameSettings Settings;
}

[System.Serializable]
public class WeaponSaveData
{
    public string Name;
    public WeaponType Type;
    public int Ammo;
    public int MaxAmmo;
}

[System.Serializable]
public class SaveSlotInfo
{
    public int Slot;
    public bool Exists;
    public System.DateTime SaveDate;
    public bool IsAutoSave;
    public float PlayTime;
    public int Money;
    public float Health;
    public string SceneName;
    public string Version;
}

public enum WeatherType
{
    Clear,
    Cloudy,
    Rain,
    Thunderstorm,
    Fog,
    Smog
}
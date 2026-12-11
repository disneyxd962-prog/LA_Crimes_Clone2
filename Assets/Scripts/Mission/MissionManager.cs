using UnityEngine;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Sistema de misiones estilo GTA: misiones principales, secundarias, actividades, extraños y frikis.
/// Soporta objetivos encadenados, waypoints, recompensas, checkpoints, fallos.
/// </summary>
public class MissionManager : MonoBehaviour
{
    [Header("Settings")]
    public float MissionTriggerRange = 3f;
    public float WaypointReachRange = 5f;
    public float CheckpointSaveInterval = 30f;

    [Header("Mission Database")]
    public List<MissionData> AllMissions = new List<MissionData>();

    [Header("UI")]
    public GameObject MissionMarkerPrefab;
    public Transform MissionMarkersContainer;

    // State
    private MissionBase _currentMission;
    private int _currentObjectiveIndex = 0;
    private List<MissionBase> _activeMissions = new List<MissionBase>();
    private List<MissionBase> _availableMissions = new List<MissionBase>();
    private Dictionary<string, MissionBase> _missionInstances = new Dictionary<string, MissionBase>();
    private float _checkpointTimer;

    // Events
    public System.Action<MissionBase> OnMissionStarted;
    public System.Action<MissionBase, bool> OnMissionEnded; // bool = success
    public System.Action<ObjectiveBase> OnObjectiveStarted;
    public System.Action<ObjectiveBase> OnObjectiveCompleted;
    public System.Action<MissionBase> OnMissionFailed;

    private void Awake()
    {
        // Load all mission scripts from Resources
        LoadMissionDatabase();
    }

    private void Start()
    {
        InitializeAvailableMissions();
        SpawnMissionMarkers();
    }

    private void Update()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;

        UpdateCurrentMission();
        UpdateAvailableMissions();
        UpdateCheckpointTimer();
    }

    private void LoadMissionDatabase()
    {
        // Load from Resources/Missions
        var missionAssets = Resources.LoadAll<MissionData>("Missions");
        AllMissions.AddRange(missionAssets);

        // Create instances
        foreach (var data in AllMissions)
        {
            var mission = CreateMissionInstance(data);
            if (mission != null)
            {
                _missionInstances[data.MissionID] = mission;
            }
        }
    }

    private MissionBase CreateMissionInstance(MissionData data)
    {
        System.Type missionType = System.Type.GetType(data.MissionClassName);
        if (missionType == null || !typeof(MissionBase).IsAssignableFrom(missionType))
        {
            Debug.LogError($"[MissionManager] Invalid mission class: {data.MissionClassName}");
            return null;
        }

        var mission = (MissionBase)System.Activator.CreateInstance(missionType);
        mission.Initialize(data, this);
        return mission;
    }

    private void InitializeAvailableMissions()
    {
        _availableMissions.Clear();

        foreach (var mission in _missionInstances.Values)
        {
            if (mission.CanStart())
            {
                _availableMissions.Add(mission);
            }
        }
    }

    private void SpawnMissionMarkers()
    {
        if (MissionMarkerPrefab == null || MissionMarkersContainer == null) return;

        foreach (Transform child in MissionMarkersContainer) Destroy(child.gameObject);

        foreach (var mission in _availableMissions)
        {
            if (mission.Data.ShowMarker)
            {
                GameObject marker = Instantiate(MissionMarkerPrefab, MissionMarkersContainer);
                marker.transform.position = mission.Data.StartPosition;
                marker.name = $"Marker_{mission.Data.MissionID}";

                var trigger = marker.GetComponent<MissionTrigger>();
                if (trigger == null) trigger = marker.AddComponent<MissionTrigger>();
                trigger.Mission = mission;
            }
        }
    }

    private void UpdateCurrentMission()
    {
        if (_currentMission == null) return;

        _currentMission.Update();

        // Check objective completion
        if (_currentObjectiveIndex < _currentMission.Objectives.Count)
        {
            var currentObjective = _currentMission.Objectives[_currentObjectiveIndex];
            if (currentObjective.IsComplete)
            {
                CompleteObjective(currentObjective);
            }
        }
        else
        {
            // All objectives complete
            CompleteMission(true);
        }
    }

    private void UpdateAvailableMissions()
    {
        // Check for newly available missions
        foreach (var mission in _missionInstances.Values)
        {
            if (!_availableMissions.Contains(mission) && !_activeMissions.Contains(mission) && mission.CanStart())
            {
                _availableMissions.Add(mission);
                SpawnMissionMarker(mission);
            }
        }
    }

    private void SpawnMissionMarker(MissionBase mission)
    {
        if (MissionMarkerPrefab == null || MissionMarkersContainer == null) return;

        GameObject marker = Instantiate(MissionMarkerPrefab, MissionMarkersContainer);
        marker.transform.position = mission.Data.StartPosition;
        marker.name = $"Marker_{mission.Data.MissionID}";

        var trigger = marker.GetComponent<MissionTrigger>();
        if (trigger == null) trigger = marker.AddComponent<MissionTrigger>();
        trigger.Mission = mission;
    }

    private void UpdateCheckpointTimer()
    {
        if (_currentMission == null) return;

        _checkpointTimer += Time.deltaTime;
        if (_checkpointTimer >= CheckpointSaveInterval)
        {
            _checkpointTimer = 0f;
            SaveCheckpoint();
        }
    }

    public void StartMission(string missionID)
    {
        if (!_missionInstances.TryGetValue(missionID, out var mission))
        {
            Debug.LogError($"[MissionManager] Mission not found: {missionID}");
            return;
        }

        if (_currentMission != null)
        {
            Debug.LogWarning("[MissionManager] Mission already in progress");
            return;
        }

        _currentMission = mission;
        _currentObjectiveIndex = 0;
        _activeMissions.Add(mission);
        _availableMissions.Remove(mission);

        // Remove marker
        var marker = MissionMarkersContainer.Find($"Marker_{missionID}");
        if (marker != null) Destroy(marker.gameObject);

        // Start first objective
        if (mission.Objectives.Count > 0)
        {
            StartObjective(mission.Objectives[0]);
        }

        // Notify
        OnMissionStarted?.Invoke(mission);

        // Minimap GPS
        if (mission.Data.StartObjectivePosition != Vector3.zero)
        {
            MinimapController.Instance?.SetGPSDestination(mission.Data.StartObjectivePosition);
        }

        // HUD notification
        HUDController.Instance?.ShowMissionStarted(mission.Data.Title);

        Debug.Log($"[MissionManager] Started mission: {mission.Data.Title}");
    }

    private void StartObjective(ObjectiveBase objective)
    {
        objective.Start();
        OnObjectiveStarted?.Invoke(objective);

        // Create waypoint if needed
        if (objective is WaypointObjective wp)
        {
            MinimapController.Instance?.SetGPSDestination(wp.TargetPosition);
            MinimapController.Instance?.AddBlip($"obj_{objective.GetHashCode()}", wp.TargetPosition, BlipCategory.Mission, objective.Description, true, true);
        }
    }

    private void CompleteObjective(ObjectiveBase objective)
    {
        objective.Complete();
        OnObjectiveCompleted?.Invoke(objective);

        // Remove waypoint blip
        MinimapController.Instance?.RemoveBlip($"obj_{objective.GetHashCode()}");

        _currentObjectiveIndex++;

        if (_currentObjectiveIndex < _currentMission.Objectives.Count)
        {
            StartObjective(_currentMission.Objectives[_currentObjectiveIndex]);
        }
    }

    public void CompleteMission(bool success)
    {
        if (_currentMission == null) return;

        MinimapController.Instance?.ClearGPS();

        _currentMission.Complete(success);
        _activeMissions.Remove(_currentMission);

        // Rewards
        if (success)
        {
            GrantRewards(_currentMission.Data);
            GameManager.Instance.Progress.CompletedMissions.Add(_currentMission.Data.MissionID);
            UnlockContent(_currentMission.Data);
        }

        OnMissionEnded?.Invoke(_currentMission, success);

        HUDController.Instance?.ShowMissionComplete(_currentMission.Data.Title, success);

        _currentMission = null;
        _currentObjectiveIndex = 0;
    }

    public void FailMission(string reason = "")
    {
        if (_currentMission == null) return;

        MinimapController.Instance?.ClearGPS();

        _currentMission.Fail(reason);
        _activeMissions.Remove(_currentMission);

        OnMissionFailed?.Invoke(_currentMission);
        OnMissionEnded?.Invoke(_currentMission, false);

        HUDController.Instance?.ShowMissionFailed(reason);

        // Reload checkpoint or restart
        if (_currentMission.Data.HasCheckpoints)
        {
            LoadLastCheckpoint();
        }
        else
        {
            _currentMission = null;
            _currentObjectiveIndex = 0;
        }
    }

    private void GrantRewards(MissionData data)
    {
        GameManager.Instance.PlayerStats.AddMoney(data.MoneyReward);
        GameManager.Instance.PlayerStats.Respect += data.RespectReward;

        // Unlock weapons, vehicles, etc.
        foreach (var unlock in data.Unlocks)
        {
            UnlockItem(unlock);
        }
    }

    private void UnlockContent(MissionData data)
    {
        foreach (var area in data.UnlockAreas)
        {
            if (!GameManager.Instance.Progress.UnlockedAreas.Contains(area))
                GameManager.Instance.Progress.UnlockedAreas.Add(area);
        }

        foreach (var vehicle in data.UnlockVehicles)
        {
            if (!GameManager.Instance.Progress.OwnedVehicles.Contains(vehicle))
                GameManager.Instance.Progress.OwnedVehicles.Add(vehicle);
        }
    }

    private void UnlockItem(string itemID)
    {
        // Implement item unlocking logic
    }

    private void SaveCheckpoint()
    {
        if (_currentMission == null) return;

        var checkpoint = new MissionCheckpoint
        {
            MissionID = _currentMission.Data.MissionID,
            ObjectiveIndex = _currentObjectiveIndex,
            PlayerPosition = GameManager.Instance.transform.position,
            PlayerHealth = GameManager.Instance.PlayerStats.Health,
            PlayerArmor = GameManager.Instance.PlayerStats.Armor,
            Time = Time.time,
            CustomData = _currentMission.GetCheckpointData()
        };

        _currentMission.Checkpoints.Add(checkpoint);
    }

    private void LoadLastCheckpoint()
    {
        if (_currentMission == null || _currentMission.Checkpoints.Count == 0) return;

        var checkpoint = _currentMission.Checkpoints[^1];

        // Restore player
        GameManager.Instance.transform.position = checkpoint.PlayerPosition;
        GameManager.Instance.PlayerStats.Health = checkpoint.PlayerHealth;
        GameManager.Instance.PlayerStats.Armor = checkpoint.PlayerArmor;

        // Restore mission state
        _currentObjectiveIndex = checkpoint.ObjectiveIndex;
        _currentMission.RestoreCheckpoint(checkpoint);

        // Restart current objective
        if (_currentObjectiveIndex < _currentMission.Objectives.Count)
        {
            StartObjective(_currentMission.Objectives[_currentObjectiveIndex]);
        }
    }

    public MissionBase GetCurrentMission() => _currentMission;
    public List<MissionBase> GetActiveMissions() => _activeMissions;
    public List<MissionBase> GetAvailableMissions() => _availableMissions;
    public bool IsMissionActive(string missionID) => _activeMissions.Any(m => m.Data.MissionID == missionID);
    public bool IsMissionCompleted(string missionID) => GameManager.Instance.Progress.CompletedMissions.Contains(missionID);
}

// Mission Trigger Component
public class MissionTrigger : MonoBehaviour
{
    public MissionBase Mission;
    private bool _playerInRange;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerInRange = true;
            HUDController.Instance?.ShowMissionPrompt(Mission.Data.Title, Mission.Data.Description);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Player"))
        {
            _playerInRange = false;
            HUDController.Instance?.HideMissionPrompt();
        }
    }

    private void Update()
    {
        if (_playerInRange && InputManager.Instance?.InteractPressed == true)
        {
            MissionManager.Instance.StartMission(Mission.Data.MissionID);
        }
    }
}
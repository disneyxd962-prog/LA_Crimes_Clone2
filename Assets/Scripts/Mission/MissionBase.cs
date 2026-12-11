using UnityEngine;
using System.Collections.Generic;
using System;

/// <summary>
/// Base classes for mission system: MissionData, MissionBase, ObjectiveBase, and concrete objectives.
/// </summary>

[CreateAssetMenu(fileName = "MissionData", menuName = "LA Crimes/Mission Data")]
public class MissionData : ScriptableObject
{
    public string MissionID;
    public string Title;
    public string Description;
    public MissionType Type;
    public MissionDifficulty Difficulty;

    public Vector3 StartPosition;
    public Vector3 StartObjectivePosition;
    public bool ShowMarker = true;
    public Sprite MarkerIcon;

    public int MoneyReward;
    public int RespectReward;
    public List<string> Unlocks = new List<string>();
    public List<string> UnlockAreas = new List<string>();
    public List<string> UnlockVehicles = new List<string>();

    public bool HasCheckpoints = true;
    public float TimeLimit = 0f; // 0 = no limit
    public bool FailOnDeath = true;
    public bool FailOnWanted = false;
    public int MaxWantedLevel = 3;

    public string MissionClassName; // Full class name for instantiation
    public List<ObjectiveData> ObjectivesData = new List<ObjectiveData>();

    // For Strangers & Freaks
    public string ContactName;
    public string ContactPhoneNumber;
    public bool IsRepeatable;
    public float CooldownTime = 0f;
}

public enum MissionType
{
    MainStory,
    SideMission,
    StrangersAndFreaks,
    RandomEvent,
    Activity,
    Race,
    Deathmatch,
    HeistSetup,
    HeistFinale
}

public enum MissionDifficulty
{
    Easy,
    Normal,
    Hard,
    VeryHard
}

[System.Serializable]
public class ObjectiveData
{
    public ObjectiveType Type;
    public string Description;
    public Vector3 TargetPosition;
    public string TargetTag;
    public int TargetCount = 1;
    public float TimeLimit = 0f;
    public float Radius = 5f;
    public List<string> Parameters = new List<string>();
}

public enum ObjectiveType
{
    GoTo,
    Follow,
    Kill,
    Destroy,
    Collect,
    Deliver,
    Escort,
    Defend,
    Survive,
    Hack,
    Stealth,
    Drive,
    Race,
    Photo,
    Investigate,
    Interrogate,
    Chase,
    LoseWanted,
    Wait,
    PhoneCall,
    Cutscene
}

[System.Serializable]
public class MissionCheckpoint
{
    public string MissionID;
    public int ObjectiveIndex;
    public Vector3 PlayerPosition;
    public float PlayerHealth;
    public float PlayerArmor;
    public float Time;
    public Dictionary<string, object> CustomData = new Dictionary<string, object>();
}

// Base Mission Class
public abstract class MissionBase : MonoBehaviour
{
    public MissionData Data { get; private set; }
    public MissionManager Manager { get; private set; }
    public List<ObjectiveBase> Objectives { get; protected set; } = new List<ObjectiveBase>();
    public List<MissionCheckpoint> Checkpoints { get; set; } = new List<MissionCheckpoint>();
    public MissionState State { get; protected set; } = MissionState.Inactive;
    public float StartTime { get; private set; }
    public float TimeRemaining { get; protected set; }

    public virtual void Initialize(MissionData data, MissionManager manager)
    {
        Data = data;
        Manager = manager;
        CreateObjectives();
    }

    protected virtual void CreateObjectives()
    {
        Objectives.Clear();
        foreach (var objData in Data.ObjectivesData)
        {
            var objective = CreateObjective(objData);
            if (objective != null) Objectives.Add(objective);
        }
    }

    protected virtual ObjectiveBase CreateObjective(ObjectiveData data)
    {
        return data.Type switch
        {
            ObjectiveType.GoTo => new GoToObjective(data),
            ObjectiveType.Follow => new FollowObjective(data),
            ObjectiveType.Kill => new KillObjective(data),
            ObjectiveType.Destroy => new DestroyObjective(data),
            ObjectiveType.Collect => new CollectObjective(data),
            ObjectiveType.Deliver => new DeliverObjective(data),
            ObjectiveType.Escort => new EscortObjective(data),
            ObjectiveType.Defend => new DefendObjective(data),
            ObjectiveType.Survive => new SurviveObjective(data),
            ObjectiveType.Drive => new DriveObjective(data),
            ObjectiveType.Race => new RaceObjective(data),
            ObjectiveType.LoseWanted => new LoseWantedObjective(data),
            ObjectiveType.Wait => new WaitObjective(data),
            _ => new GenericObjective(data)
        };
    }

    public virtual bool CanStart()
    {
        // Check prerequisites
        if (Data.Type == MissionType.MainStory)
        {
            // Check previous mission completed
        }
        return State == MissionState.Inactive;
    }

    public virtual void Start()
    {
        State = MissionState.Active;
        StartTime = Time.time;
        TimeRemaining = Data.TimeLimit;
        OnMissionStart();
    }

    public virtual void Update()
    {
        if (State != MissionState.Active) return;

        // Time limit
        if (Data.TimeLimit > 0)
        {
            TimeRemaining -= Time.deltaTime;
            if (TimeRemaining <= 0)
            {
                Manager.FailMission("Time ran out!");
                return;
            }
        }

        // Wanted level check
        if (Data.FailOnWanted && GameManager.Instance.PlayerStats.WantedLevel > Data.MaxWantedLevel)
        {
            Manager.FailMission("Wanted level too high!");
            return;
        }

        OnMissionUpdate();
    }

    public virtual void Complete(bool success)
    {
        State = success ? MissionState.Completed : MissionState.Failed;
        OnMissionComplete(success);
    }

    public virtual void Fail(string reason)
    {
        State = MissionState.Failed;
        OnMissionFail(reason);
    }

    public virtual Dictionary<string, object> GetCheckpointData()
    {
        return new Dictionary<string, object>();
    }

    public virtual void RestoreCheckpoint(MissionCheckpoint checkpoint)
    {
        // Override in derived classes
    }

    protected virtual void OnMissionStart() { }
    protected virtual void OnMissionUpdate() { }
    protected virtual void OnMissionComplete(bool success) { }
    protected virtual void OnMissionFail(string reason) { }
}

public enum MissionState
{
    Inactive,
    Active,
    Completed,
    Failed
}

// Base Objective Class
public abstract class ObjectiveBase
{
    public ObjectiveData Data { get; protected set; }
    public ObjectiveState State { get; protected set; } = ObjectiveState.Inactive;
    public float Progress { get; protected set; } = 0f;
    public bool IsComplete => State == ObjectiveState.Completed;
    public string Description => Data.Description;

    protected MissionBase _mission;
    protected float _startTime;
    protected float _timeRemaining;

    public ObjectiveBase(ObjectiveData data)
    {
        Data = data;
        _timeRemaining = data.TimeLimit;
    }

    public virtual void SetMission(MissionBase mission) => _mission = mission;

    public virtual void Start()
    {
        State = ObjectiveState.Active;
        _startTime = Time.time;
        _timeRemaining = Data.TimeLimit;
        OnStart();
    }

    public virtual void Update()
    {
        if (State != ObjectiveState.Active) return;

        if (Data.TimeLimit > 0)
        {
            _timeRemaining -= Time.deltaTime;
            if (_timeRemaining <= 0)
            {
                Fail("Time ran out");
                return;
            }
        }

        OnUpdate();
        CheckCompletion();
    }

    public virtual void Complete()
    {
        State = ObjectiveState.Completed;
        Progress = 1f;
        OnComplete();
    }

    public virtual void Fail(string reason)
    {
        State = ObjectiveState.Failed;
        OnFail(reason);
    }

    protected abstract void OnStart();
    protected abstract void OnUpdate();
    protected abstract void CheckCompletion();
    protected virtual void OnComplete() { }
    protected virtual void OnFail(string reason) { }
}

public enum ObjectiveState
{
    Inactive,
    Active,
    Completed,
    Failed
}

// Concrete Objectives

public class GoToObjective : ObjectiveBase
{
    public GoToObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        // GPS already set by MissionManager
    }

    protected override void OnUpdate() { }

    protected override void CheckCompletion()
    {
        float dist = Vector3.Distance(GameManager.Instance.transform.position, Data.TargetPosition);
        Progress = Mathf.InverseLerp(Data.Radius * 2, 0, dist);

        if (dist <= Data.Radius)
        {
            Complete();
        }
    }
}

public class FollowObjective : ObjectiveBase
{
    private Transform _target;

    public FollowObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _target = GameObject.FindWithTag(Data.TargetTag)?.transform;
        if (_target == null)
        {
            Fail("Target not found");
        }
    }

    protected override void OnUpdate()
    {
        if (_target != null)
        {
            MinimapController.Instance?.UpdateBlipPosition($"follow_{Data.TargetTag}", _target.position);
        }
    }

    protected override void CheckCompletion()
    {
        if (_target == null)
        {
            Complete(); // Target lost - could be fail instead
            return;
        }

        float dist = Vector3.Distance(GameManager.Instance.transform.position, _target.position);
        Progress = Mathf.InverseLerp(Data.Radius * 3, Data.Radius, dist);

        if (dist <= Data.Radius)
        {
            Complete();
        }
    }
}

public class KillObjective : ObjectiveBase
{
    private int _kills;
    private List<GameObject> _targets = new List<GameObject>();

    public KillObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _kills = 0;
        _targets.Clear();

        // Find targets
        if (!string.IsNullOrEmpty(Data.TargetTag))
        {
            _targets.AddRange(GameObject.FindGameObjectsWithTag(Data.TargetTag));
        }

        foreach (var t in _targets)
        {
            var health = t.GetComponent<HealthSystem>();
            if (health != null)
            {
                health.OnDeath += OnTargetKilled;
            }
        }
    }

    private void OnTargetKilled(GameObject victim, GameObject killer)
    {
        if (killer == GameManager.Instance.gameObject || killer == GameManager.Instance.PlayerController?.gameObject)
        {
            _kills++;
            Progress = (float)_kills / Data.TargetCount;

            if (_kills >= Data.TargetCount)
            {
                Complete();
            }
        }
    }

    protected override void OnUpdate() { }

    protected override void CheckCompletion() { } // Handled by event
}

public class DestroyObjective : ObjectiveBase
{
    private int _destroyed;
    private List<GameObject> _targets = new List<GameObject>();

    public DestroyObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _destroyed = 0;
        _targets.AddRange(GameObject.FindGameObjectsWithTag(Data.TargetTag));

        foreach (var t in _targets)
        {
            var destructible = t.GetComponent<DestructibleObject>();
            if (destructible != null)
            {
                destructible.OnDestroyed += OnTargetDestroyed;
            }
        }
    }

    private void OnTargetDestroyed(GameObject obj)
    {
        _destroyed++;
        Progress = (float)_destroyed / Data.TargetCount;

        if (_destroyed >= Data.TargetCount)
        {
            Complete();
        }
    }

    protected override void OnUpdate() { }
    protected override void CheckCompletion() { }
}

public class CollectObjective : ObjectiveBase
{
    private int _collected;

    public CollectObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart() { _collected = 0; }

    protected override void OnUpdate() { }

    protected override void CheckCompletion() { }

    public void CollectItem()
    {
        _collected++;
        Progress = (float)_collected / Data.TargetCount;
        if (_collected >= Data.TargetCount) Complete();
    }
}

public class DeliverObjective : ObjectiveBase
{
    private bool _hasPackage;

    public DeliverObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _hasPackage = true;
        // Spawn package visual
    }

    protected override void OnUpdate() { }

    protected override void CheckCompletion()
    {
        if (!_hasPackage) return;

        float dist = Vector3.Distance(GameManager.Instance.transform.position, Data.TargetPosition);
        Progress = Mathf.InverseLerp(Data.Radius * 2, 0, dist);

        if (dist <= Data.Radius)
        {
            _hasPackage = false;
            Complete();
        }
    }
}

public class EscortObjective : ObjectiveBase
{
    private Transform _vip;
    private float _vipHealth;

    public EscortObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _vip = GameObject.FindWithTag(Data.TargetTag)?.transform;
        if (_vip != null)
        {
            var health = _vip.GetComponent<HealthSystem>();
            _vipHealth = health?.CurrentHealth ?? 100f;
            health.OnDeath += OnVIPDied;
        }
    }

    private void OnVIPDied(GameObject victim, GameObject killer)
    {
        Fail("VIP died");
    }

    protected override void OnUpdate()
    {
        if (_vip != null)
        {
            float dist = Vector3.Distance(GameManager.Instance.transform.position, _vip.position);
            Progress = Mathf.InverseLerp(50f, 2f, dist); // Stay close
        }
    }

    protected override void CheckCompletion()
    {
        if (_vip == null) return;

        float dist = Vector3.Distance(_vip.position, Data.TargetPosition);
        if (dist <= Data.Radius)
        {
            Complete();
        }
    }
}

public class DefendObjective : ObjectiveBase
{
    private GameObject _target;
    private float _startHealth;

    public DefendObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _target = GameObject.FindWithTag(Data.TargetTag);
        if (_target != null)
        {
            var health = _target.GetComponent<HealthSystem>();
            _startHealth = health?.CurrentHealth ?? 100f;
            health.OnDamaged += OnTargetDamaged;
        }
    }

    private void OnTargetDamaged(float damage)
    {
        Progress = 1f - (_target.GetComponent<HealthSystem>().CurrentHealth / _startHealth);
    }

    protected override void OnUpdate() { }

    protected override void CheckCompletion()
    {
        if (_target == null)
        {
            Fail("Target destroyed");
            return;
        }

        if (Data.TimeLimit > 0 && _timeRemaining <= 0)
        {
            Complete(); // Survived the time
        }
    }
}

public class SurviveObjective : ObjectiveBase
{
    public SurviveObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart() { }

    protected override void OnUpdate() { }

    protected override void CheckCompletion()
    {
        Progress = 1f - (_timeRemaining / Data.TimeLimit);
        if (_timeRemaining <= 0)
        {
            Complete();
        }
    }
}

public class DriveObjective : ObjectiveBase
{
    private VehicleController _vehicle;

    public DriveObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        _vehicle = GameManager.Instance.PlayerController?.CurrentVehicle;
    }

    protected override void OnUpdate()
    {
        if (_vehicle != null)
        {
            float dist = Vector3.Distance(_vehicle.transform.position, Data.TargetPosition);
            Progress = Mathf.InverseLerp(100f, Data.Radius, dist);
        }
    }

    protected override void CheckCompletion()
    {
        if (_vehicle == null)
        {
            Fail("Vehicle lost");
            return;
        }

        float dist = Vector3.Distance(_vehicle.transform.position, Data.TargetPosition);
        if (dist <= Data.Radius)
        {
            Complete();
        }
    }
}

public class RaceObjective : ObjectiveBase
{
    private int _currentCheckpoint = 0;
    private List<Transform> _checkpoints = new List<Transform>();

    public RaceObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart()
    {
        // Find checkpoint objects
        var checkpointsObj = GameObject.Find(Data.Parameters.Count > 0 ? Data.Parameters[0] : "RaceCheckpoints");
        if (checkpointsObj != null)
        {
            _checkpoints.AddRange(checkpointsObj.GetComponentsInChildren<Transform>());
            _checkpoints.RemoveAt(0); // Remove parent
        }
    }

    protected override void OnUpdate()
    {
        if (_currentCheckpoint < _checkpoints.Count)
        {
            float dist = Vector3.Distance(GameManager.Instance.transform.position, _checkpoints[_currentCheckpoint].position);
            if (dist <= Data.Radius)
            {
                _currentCheckpoint++;
                Progress = (float)_currentCheckpoint / _checkpoints.Count;
                MinimapController.Instance?.SetGPSDestination(_checkpoints[_currentCheckpoint].position);
            }
        }
    }

    protected override void CheckCompletion()
    {
        if (_currentCheckpoint >= _checkpoints.Count)
        {
            Complete();
        }
    }
}

public class LoseWantedObjective : ObjectiveBase
{
    public LoseWantedObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart() { }

    protected override void OnUpdate()
    {
        int wanted = GameManager.Instance.PlayerStats.WantedLevel;
        Progress = wanted > 0 ? 1f - (wanted / 5f) : 1f;
    }

    protected override void CheckCompletion()
    {
        if (GameManager.Instance.PlayerStats.WantedLevel == 0)
        {
            Complete();
        }
    }
}

public class WaitObjective : ObjectiveBase
{
    public WaitObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart() { }

    protected override void OnUpdate() { }

    protected override void CheckCompletion()
    {
        Progress = 1f - (_timeRemaining / Data.TimeLimit);
        if (_timeRemaining <= 0)
        {
            Complete();
        }
    }
}

public class GenericObjective : ObjectiveBase
{
    public GenericObjective(ObjectiveData data) : base(data) { }

    protected override void OnStart() { }
    protected override void OnUpdate() { }
    protected override void CheckCompletion() { }
}

// Supporting Components

public class HealthSystem : MonoBehaviour
{
    public float MaxHealth = 100f;
    public float CurrentHealth { get; private set; }

    public System.Action<GameObject, GameObject> OnDeath;
    public System.Action<float> OnDamaged;

    private void Awake() => CurrentHealth = MaxHealth;

    public void TakeDamage(float damage, GameObject attacker)
    {
        CurrentHealth -= damage;
        OnDamaged?.Invoke(damage);

        if (CurrentHealth <= 0)
        {
            Die(attacker);
        }
    }

    private void Die(GameObject killer)
    {
        OnDeath?.Invoke(gameObject, killer);
        Destroy(gameObject);
    }
}

public class DestructibleObject : MonoBehaviour
{
    public float MaxHealth = 500f;
    public float CurrentHealth { get; private set; }
    public GameObject DestroyedPrefab;
    public AudioClip DestroySound;

    public System.Action<GameObject> OnDestroyed;

    private void Awake() => CurrentHealth = MaxHealth;

    public void TakeDamage(float damage)
    {
        CurrentHealth -= damage;
        if (CurrentHealth <= 0)
        {
            DestroyObject();
        }
    }

    private void DestroyObject()
    {
        if (DestroyedPrefab != null)
        {
            Instantiate(DestroyedPrefab, transform.position, transform.rotation);
        }
        if (DestroySound != null)
        {
            AudioSource.PlayClipAtPoint(DestroySound, transform.position);
        }
        OnDestroyed?.Invoke(gameObject);
        Destroy(gameObject);
    }
}
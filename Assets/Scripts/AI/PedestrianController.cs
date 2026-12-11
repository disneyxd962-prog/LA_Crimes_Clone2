using UnityEngine;
using UnityEngine.AI;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Controlador de peatones estilo GTA: navegación, comportamientos, reacciones, grupos.
/// </summary>
[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(Animator))]
[RequireComponent(typeof(CapsuleCollider))]
public class PedestrianController : MonoBehaviour
{
    [Header("Pedestrian Type")]
    public PedestrianType PedType = PedestrianType.Civilian;
    public PedestrianPersonality Personality = PedestrianPersonality.Normal;

    [Header("Movement")]
    public float WalkSpeed = 1.5f;
    public float RunSpeed = 4f;
    public float SprintSpeed = 6f;
    public float Acceleration = 8f;
    public float StoppingDistance = 0.5f;
    public float WanderRadius = 20f;
    public float WanderInterval = 10f;

    [Header("Detection")]
    public float ViewDistance = 20f;
    public float ViewAngle = 120f;
    public float HearDistance = 15f;
    public LayerMask ObstacleMask;
    public LayerMask PlayerMask;

    [Header("Behavior")]
    public float ReactionTime = 0.5f;
    public float FleeDistance = 30f;
    public float CombatDistance = 15f;
    public bool CanFight = false;
    public bool CanDrive = false;

    [Header("Groups")]
    public bool CanFormGroups = true;
    public float GroupRadius = 5f;
    public int MaxGroupSize = 4;

    [Header("Visual")]
    public SkinnedMeshRenderer BodyRenderer;
    public Material[] ClothingVariants;
    public GameObject[] Accessories;

    // State
    public PedestrianState CurrentState { get; private set; } = PedestrianState.Idle;
    public NavMeshAgent Agent { get; private set; }
    public Animator Animator { get; private set; }
    public HealthSystem Health { get; private set; }

    // Components
    private CapsuleCollider _collider;
    private Transform _playerTransform;
    private Vector3 _wanderTarget;
    private float _wanderTimer;
    private float _stateTimer;
    private PedestrianController _groupLeader;
    private List<PedestrianController> _groupMembers = new List<PedestrianController>();
    private Coroutine _behaviorRoutine;

    // Animation hashes
    private static readonly int HashSpeed = Animator.StringToHash("Speed");
    private static readonly int HashState = Animator.StringToHash("State");
    private static readonly int HashIsRunning = Animator.StringToHash("IsRunning");

    private void Awake()
    {
        Agent = GetComponent<NavMeshAgent>();
        Animator = GetComponent<Animator>();
        _collider = GetComponent<CapsuleCollider>();
        Health = GetComponent<HealthSystem>();
        if (Health == null) Health = gameObject.AddComponent<HealthSystem>();

        // Configure agent
        Agent.speed = WalkSpeed;
        Agent.acceleration = Acceleration;
        Agent.stoppingDistance = StoppingDistance;
        Agent.autoBraking = true;

        // Randomize appearance
        RandomizeAppearance();
    }

    private void Start()
    {
        _playerTransform = GameManager.Instance?.PlayerController?.transform;
        StartBehavior();
    }

    private void Update()
    {
        if (Health.CurrentHealth <= 0) return;

        UpdateState();
        UpdateAnimator();
        UpdateGroup();
    }

    private void StartBehavior()
    {
        if (_behaviorRoutine != null) StopCoroutine(_behaviorRoutine);
        _behaviorRoutine = StartCoroutine(BehaviorRoutine());
    }

    private IEnumerator BehaviorRoutine()
    {
        while (Health.CurrentHealth > 0)
        {
            yield return new WaitForSeconds(0.5f); // Think every 0.5s

            if (CurrentState == PedestrianState.Dead) break;

            MakeDecision();
        }
    }

    private void MakeDecision()
    {
        // Priority: Threats > Player interaction > Group > Wander
        if (CheckThreats()) return;
        if (CheckPlayerInteraction()) return;
        if (CheckGroupBehavior()) return;
        WanderBehavior();
    }

    private bool CheckThreats()
    {
        // Check for gunshots, explosions, fights nearby
        Collider[] threats = Physics.OverlapSphere(transform.position, HearDistance, PlayerMask);
        foreach (var threat in threats)
        {
            var player = threat.GetComponent<PlayerController>();
            if (player != null && (player.IsAiming || player.CurrentState == PlayerState.Shooting))
            {
                FleeFrom(player.transform.position);
                return true;
            }

            // Check for gunfire sound events
            // TODO: Implement sound event system
        }

        // Check for dead bodies
        Collider[] bodies = Physics.OverlapSphere(transform.position, ViewDistance);
        foreach (var body in bodies)
        {
            var ped = body.GetComponent<PedestrianController>();
            if (ped != null && ped.CurrentState == PedestrianState.Dead)
            {
                FleeFrom(ped.transform.position);
                return true;
            }
        }

        return false;
    }

    private bool CheckPlayerInteraction()
    {
        if (_playerTransform == null) return false;

        float dist = Vector3.Distance(transform.position, _playerTransform.position);

        // Player bumped into us
        if (dist < 2f && GameManager.Instance.PlayerController.Velocity.magnitude > 3f)
        {
            ReactToBump();
            return true;
        }

        // Player aiming at us
        if (dist < ViewDistance && GameManager.Instance.PlayerController.IsAiming)
        {
            Vector3 toPlayer = (_playerTransform.position - transform.position).normalized;
            if (Vector3.Dot(transform.forward, toPlayer) > 0.5f) // Looking at us
            {
                HandsUp();
                return true;
            }
        }

        // Player in vehicle hitting us
        if (GameManager.Instance.PlayerController.IsInVehicle)
        {
            var vehicle = GameManager.Instance.PlayerController.CurrentVehicle;
            if (vehicle != null && vehicle.CurrentSpeed > 20f && dist < 5f)
            {
                FleeFrom(_playerTransform.position);
                return true;
            }
        }

        return false;
    }

    private bool CheckGroupBehavior()
    {
        if (!CanFormGroups || _groupLeader != null) return false;

        // Look for nearby pedestrians to form group
        Collider[] nearby = Physics.OverlapSphere(transform.position, GroupRadius);
        foreach (var col in nearby)
        {
            var other = col.GetComponent<PedestrianController>();
            if (other != this && other._groupLeader == null && other._groupMembers.Count < MaxGroupSize)
            {
                FormGroup(other);
                return true;
            }
        }

        return false;
    }

    private void FormGroup(PedestrianController other)
    {
        _groupLeader = other;
        other._groupMembers.Add(this);
        ChangeState(PedestrianState.Following);
    }

    private void UpdateGroup()
    {
        if (_groupLeader != null)
        {
            if (_groupLeader.Health.CurrentHealth <= 0 || Vector3.Distance(transform.position, _groupLeader.transform.position) > GroupRadius * 2)
            {
                LeaveGroup();
            }
            else
            {
                Agent.SetDestination(_groupLeader.transform.position);
            }
        }

        // Update members
        for (int i = _groupMembers.Count - 1; i >= 0; i--)
        {
            if (_groupMembers[i] == null || _groupMembers[i].Health.CurrentHealth <= 0)
            {
                _groupMembers.RemoveAt(i);
            }
        }
    }

    private void LeaveGroup()
    {
        if (_groupLeader != null)
        {
            _groupLeader._groupMembers.Remove(this);
            _groupLeader = null;
        }
        ChangeState(PedestrianState.Idle);
    }

    private void WanderBehavior()
    {
        _wanderTimer -= Time.deltaTime;
        if (_wanderTimer <= 0 || Agent.remainingDistance < 1f)
        {
            _wanderTarget = GetRandomNavMeshPosition(transform.position, WanderRadius);
            Agent.SetDestination(_wanderTarget);
            _wanderTimer = WanderInterval + Random.Range(-2f, 2f);
            ChangeState(PedestrianState.Wandering);
        }
    }

    private Vector3 GetRandomNavMeshPosition(Vector3 center, float radius)
    {
        for (int i = 0; i < 10; i++)
        {
            Vector3 randomDir = Random.insideUnitSphere * radius;
            randomDir += center;
            NavMeshHit hit;
            if (NavMesh.SamplePosition(randomDir, out hit, radius, NavMesh.AllAreas))
            {
                return hit.position;
            }
        }
        return center;
    }

    private void UpdateState()
    {
        _stateTimer += Time.deltaTime;

        switch (CurrentState)
        {
            case PedestrianState.Fleeing:
                if (!Agent.pathPending && Agent.remainingDistance < 2f)
                {
                    ChangeState(PedestrianState.Cowering);
                }
                break;

            case PedestrianState.Cowering:
                if (_stateTimer > 5f && !IsThreatNearby())
                {
                    ChangeState(PedestrianState.Idle);
                }
                break;

            case PedestrianState.HandsUp:
                if (!GameManager.Instance.PlayerController.IsAiming || _stateTimer > 10f)
                {
                    ChangeState(PedestrianState.Fleeing);
                }
                break;

            case PedestrianState.Fighting:
                if (_playerTransform == null || Vector3.Distance(transform.position, _playerTransform.position) > CombatDistance * 2)
                {
                    ChangeState(PedestrianState.Fleeing);
                }
                break;
        }
    }

    private bool IsThreatNearby()
    {
        Collider[] threats = Physics.OverlapSphere(transform.position, HearDistance, PlayerMask);
        foreach (var t in threats)
        {
            var player = t.GetComponent<PlayerController>();
            if (player != null && (player.IsAiming || player.CurrentState == PlayerState.Shooting))
                return true;
        }
        return false;
    }

    private void FleeFrom(Vector3 threatPos)
    {
        Vector3 fleeDir = (transform.position - threatPos).normalized;
        Vector3 fleeTarget = transform.position + fleeDir * FleeDistance;

        NavMeshHit hit;
        if (NavMesh.SamplePosition(fleeTarget, out hit, FleeDistance, NavMesh.AllAreas))
        {
            Agent.SetDestination(hit.position);
            Agent.speed = SprintSpeed;
            ChangeState(PedestrianState.Fleeing);
        }
    }

    private void HandsUp()
    {
        Agent.ResetPath();
        Agent.speed = 0;
        ChangeState(PedestrianState.HandsUp);
    }

    private void ReactToBump()
    {
        // Play angry animation, shout
        ChangeState(PedestrianState.Angry);
        _stateTimer = 0f;
    }

    private void ChangeState(PedestrianState newState)
    {
        if (CurrentState == newState) return;
        CurrentState = newState;
        _stateTimer = 0f;

        switch (newState)
        {
            case PedestrianState.Idle:
                Agent.speed = WalkSpeed;
                break;
            case PedestrianState.Wandering:
                Agent.speed = WalkSpeed;
                break;
            case PedestrianState.Fleeing:
                Agent.speed = SprintSpeed;
                break;
            case PedestrianState.Cowering:
                Agent.speed = 0;
                Agent.ResetPath();
                break;
            case PedestrianState.HandsUp:
                Agent.speed = 0;
                Agent.ResetPath();
                break;
            case PedestrianState.Fighting:
                Agent.speed = RunSpeed;
                break;
            case PedestrianState.Angry:
                Agent.speed = 0;
                Agent.ResetPath();
                break;
            case PedestrianState.Dead:
                Agent.enabled = false;
                _collider.enabled = false;
                break;
        }

        Animator.SetInteger(HashState, (int)newState);
    }

    private void UpdateAnimator()
    {
        float speed = Agent.velocity.magnitude / Agent.speed;
        Animator.SetFloat(HashSpeed, speed, 0.1f, Time.deltaTime);
        Animator.SetBool(HashIsRunning, speed > 0.7f);
    }

    public void TakeDamage(float damage, Vector3 forceDirection, GameObject attacker)
    {
        Health.TakeDamage(damage, attacker);

        if (Health.CurrentHealth <= 0)
        {
            Die(attacker);
        }
        else
        {
            // React to damage
            if (attacker == GameManager.Instance.PlayerController?.gameObject)
            {
                if (CanFight && Personality == PedestrianPersonality.Aggressive && Random.value < 0.3f)
                {
                    ChangeState(PedestrianState.Fighting);
                }
                else
                {
                    FleeFrom(attacker.transform.position);
                }
            }
        }
    }

    private void Die(GameObject killer)
    {
        ChangeState(PedestrianState.Dead);
        Animator.SetTrigger("Die");

        // Ragdoll
        StartCoroutine(EnableRagdoll());

        // Notify mission system
        // TODO: Mission event

        // Drop loot
        DropLoot();
    }

    private IEnumerator EnableRagdoll()
    {
        yield return new WaitForSeconds(0.5f);
        // Enable ragdoll colliders/rigidbodies
        var rigidbodies = GetComponentsInChildren<Rigidbody>();
        foreach (var rb in rigidbodies)
        {
            rb.isKinematic = false;
        }
        var colliders = GetComponentsInChildren<Collider>();
        foreach (var col in colliders)
        {
            col.enabled = true;
        }
        Animator.enabled = false;
    }

    private void DropLoot()
    {
        // Random money drop
        int money = Random.Range(5, 50);
        // Spawn pickup
    }

    private void RandomizeAppearance()
    {
        if (BodyRenderer != null && ClothingVariants.Length > 0)
        {
            BodyRenderer.material = ClothingVariants[Random.Range(0, ClothingVariants.Length)];
        }

        foreach (var accessory in Accessories)
        {
            accessory.SetActive(Random.value < 0.3f);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, WanderRadius);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, ViewDistance);

        if (Agent != null && Agent.hasPath)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position, Agent.destination);
        }
    }
}

public enum PedestrianType
{
    Civilian,
    GangMember,
    Police,
    Medic,
    Firefighter,
    Business,
    Tourist,
    Homeless,
    Worker,
    Driver
}

public enum PedestrianPersonality
{
    Normal,
    Timid,
    Aggressive,
    Brave,
    Curious
}

public enum PedestrianState
{
    Idle,
    Wandering,
    Following,
    Fleeing,
    Cowering,
    HandsUp,
    Fighting,
    Angry,
    Dead,
    InVehicle,
    EnteringVehicle,
    ExitingVehicle
}
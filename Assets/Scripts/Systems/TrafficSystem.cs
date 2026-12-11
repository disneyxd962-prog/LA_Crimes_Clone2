using UnityEngine;
using UnityEngine.AI;
using System.Collections.Generic;
using System.Collections;

/// <summary>
/// Sistema de tráfico estilo GTA: spawning, waypoints, semáforos, comportamiento de vehículos IA.
/// </summary>
public class TrafficSystem : MonoBehaviour
{
    public static TrafficSystem Instance { get; private set; }

    [Header("Spawning")]
    public GameObject[] VehiclePrefabs;
    public Transform[] SpawnPoints;
    public Transform[] DespawnPoints;
    public int MaxVehicles = 30;
    public float SpawnInterval = 3f;
    public float SpawnRadius = 100f;
    public float DespawnRadius = 150f;

    [Header("Traffic Nodes")]
    public TrafficNode[] TrafficNodes;
    public TrafficLight[] TrafficLights;

    [Header("Settings")]
    public float MinSpeed = 10f;
    public float MaxSpeed = 50f;
    public float SafeDistance = 5f;
    public float ReactionTime = 0.5f;

    [Header("Police")]
    public GameObject PoliceVehiclePrefab;
    public float PoliceSpawnChance = 0.05f;

    // State
    private List<AIVehicleController> _activeVehicles = new List<AIVehicleController>();
    private float _spawnTimer;
    private Queue<Transform> _availableSpawnPoints = new Queue<Transform>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        InitializeSpawnPoints();
        BuildTrafficGraph();
    }

    private void Update()
    {
        if (GameManager.Instance?.CurrentState != GameState.Playing) return;

        UpdateSpawning();
        UpdateTrafficLights();
        CleanupDistantVehicles();
    }

    private void InitializeSpawnPoints()
    {
        foreach (var point in SpawnPoints)
        {
            _availableSpawnPoints.Enqueue(point);
        }
    }

    private void BuildTrafficGraph()
    {
        // Connect traffic nodes for pathfinding
        foreach (var node in TrafficNodes)
        {
            node.FindConnections(TrafficNodes);
        }
    }

    private void UpdateSpawning()
    {
        _spawnTimer -= Time.deltaTime;

        if (_spawnTimer <= 0 && _activeVehicles.Count < MaxVehicles)
        {
            if (_availableSpawnPoints.Count > 0 && ShouldSpawn())
            {
                SpawnVehicle();
            }
            _spawnTimer = SpawnInterval;
        }
    }

    private bool ShouldSpawn()
    {
        // Don't spawn if player is too close to spawn point
        var player = GameManager.Instance.PlayerController;
        if (player == null) return true;

        foreach (var point in _availableSpawnPoints)
        {
            if (Vector3.Distance(player.transform.position, point.position) < SpawnRadius)
            {
                return false;
            }
        }
        return true;
    }

    public void SpawnInitialTraffic()
    {
        for (int i = 0; i < MaxVehicles / 2; i++)
        {
            if (_availableSpawnPoints.Count > 0)
            {
                SpawnVehicle();
            }
        }
    }

    private void SpawnVehicle()
    {
        if (VehiclePrefabs.Length == 0 || _availableSpawnPoints.Count == 0) return;

        Transform spawnPoint = _availableSpawnPoints.Dequeue();
        GameObject prefab = VehiclePrefabs[Random.Range(0, VehiclePrefabs.Length)];

        // Occasionally spawn police
        if (Random.value < PoliceSpawnChance && PoliceVehiclePrefab != null)
        {
            prefab = PoliceVehiclePrefab;
        }

        GameObject vehicleObj = Instantiate(prefab, spawnPoint.position, spawnPoint.rotation);
        var aiController = vehicleObj.GetComponent<AIVehicleController>();
        if (aiController == null) aiController = vehicleObj.AddComponent<AIVehicleController>();

        aiController.Initialize(this, GetRandomDestination(spawnPoint));
        _activeVehicles.Add(aiController);

        // Return spawn point to queue after delay
        StartCoroutine(ReturnSpawnPoint(spawnPoint, 10f));
    }

    private IEnumerator ReturnSpawnPoint(Transform point, float delay)
    {
        yield return new WaitForSeconds(delay);
        _availableSpawnPoints.Enqueue(point);
    }

    private Transform GetRandomDestination(Transform from)
    {
        // Find furthest despawn point or random node
        if (DespawnPoints.Length > 0)
        {
            return DespawnPoints[Random.Range(0, DespawnPoints.Length)];
        }

        if (TrafficNodes.Length > 0)
        {
            return TrafficNodes[Random.Range(0, TrafficNodes.Length)].transform;
        }

        return from;
    }

    private void UpdateTrafficLights()
    {
        foreach (var light in TrafficLights)
        {
            light.UpdateLight();
        }
    }

    private void CleanupDistantVehicles()
    {
        var player = GameManager.Instance.PlayerController;
        if (player == null) return;

        for (int i = _activeVehicles.Count - 1; i >= 0; i--)
        {
            var vehicle = _activeVehicles[i];
            if (vehicle == null || vehicle.gameObject == null)
            {
                _activeVehicles.RemoveAt(i);
                continue;
            }

            float dist = Vector3.Distance(player.transform.position, vehicle.transform.position);
            if (dist > DespawnRadius)
            {
                _activeVehicles.RemoveAt(i);
                Destroy(vehicle.gameObject);
            }
        }
    }

    public void RegisterVehicle(AIVehicleController vehicle)
    {
        if (!_activeVehicles.Contains(vehicle))
        {
            _activeVehicles.Add(vehicle);
        }
    }

    public void UnregisterVehicle(AIVehicleController vehicle)
    {
        _activeVehicles.Remove(vehicle);
    }

    public TrafficNode GetNearestNode(Vector3 position)
    {
        TrafficNode nearest = null;
        float minDist = float.MaxValue;

        foreach (var node in TrafficNodes)
        {
            float dist = Vector3.Distance(position, node.transform.position);
            if (dist < minDist)
            {
                minDist = dist;
                nearest = node;
            }
        }

        return nearest;
    }

    public TrafficLight GetTrafficLightAt(Vector3 position, float radius = 10f)
    {
        foreach (var light in TrafficLights)
        {
            if (Vector3.Distance(position, light.transform.position) < radius)
            {
                return light;
            }
        }
        return null;
    }
}

// AI Vehicle Controller
public class AIVehicleController : MonoBehaviour
{
    [Header("AI Settings")]
    public float MaxSpeed = 30f;
    public float Acceleration = 5f;
    public float BrakeForce = 10f;
    public float SteerSpeed = 2f;
    public float WaypointReachDistance = 5f;
    public float ObstacleCheckDistance = 15f;
    public LayerMask ObstacleMask;

    [Header("Behavior")]
    public bool ObeyTrafficLights = true;
    public bool UseTurnSignals = true;
    public float Aggression = 0.5f; // 0 = cautious, 1 = aggressive

    // Components
    private VehicleController _vehicle;
    private TrafficSystem _trafficSystem;
    private TrafficNode _currentTarget;
    private List<TrafficNode> _path = new List<TrafficNode>();
    private int _currentPathIndex;
    private float _stuckTimer;
    private Vector3 _lastPosition;

    public void Initialize(TrafficSystem system, Transform destination)
    {
        _trafficSystem = system;
        _vehicle = GetComponent<VehicleController>();
        _vehicle.TurnOnEngine();

        // Set initial target
        _currentTarget = _trafficSystem.GetNearestNode(destination.position);
        CalculatePath(_currentTarget);
    }

    private void Update()
    {
        if (_vehicle == null || !_vehicle.IsEngineOn) return;

        UpdatePath();
        Drive();
        CheckStuck();
    }

    private void CalculatePath(TrafficNode target)
    {
        _path.Clear();
        _currentPathIndex = 0;

        // Simple A* or Dijkstra on traffic nodes
        var startNode = _trafficSystem.GetNearestNode(transform.position);
        if (startNode == null || target == null) return;

        _path = FindPath(startNode, target);
    }

    private List<TrafficNode> FindPath(TrafficNode start, TrafficNode goal)
    {
        // Simplified - in production use proper A*
        var openSet = new List<TrafficNode> { start };
        var cameFrom = new Dictionary<TrafficNode, TrafficNode>();
        var gScore = new Dictionary<TrafficNode, float> { [start] = 0 };
        var fScore = new Dictionary<TrafficNode, float> { [start] = Heuristic(start, goal) };

        while (openSet.Count > 0)
        {
            var current = openSet.OrderBy(n => fScore.GetValueOrDefault(n, float.MaxValue)).First();
            if (current == goal) return ReconstructPath(cameFrom, current);

            openSet.Remove(current);

            foreach (var neighbor in current.Connections)
            {
                float tentativeG = gScore[current] + Vector3.Distance(current.transform.position, neighbor.transform.position);
                if (tentativeG < gScore.GetValueOrDefault(neighbor, float.MaxValue))
                {
                    cameFrom[neighbor] = current;
                    gScore[neighbor] = tentativeG;
                    fScore[neighbor] = tentativeG + Heuristic(neighbor, goal);

                    if (!openSet.Contains(neighbor)) openSet.Add(neighbor);
                }
            }
        }

        return new List<TrafficNode> { start, goal }; // Fallback
    }

    private float Heuristic(TrafficNode a, TrafficNode b) => Vector3.Distance(a.transform.position, b.transform.position);

    private List<TrafficNode> ReconstructPath(Dictionary<TrafficNode, TrafficNode> cameFrom, TrafficNode current)
    {
        var path = new List<TrafficNode> { current };
        while (cameFrom.ContainsKey(current))
        {
            current = cameFrom[current];
            path.Add(current);
        }
        path.Reverse();
        return path;
    }

    private void UpdatePath()
    {
        if (_path.Count == 0) return;

        // Check if reached current waypoint
        if (_currentPathIndex < _path.Count)
        {
            float dist = Vector3.Distance(transform.position, _path[_currentPathIndex].transform.position);
            if (dist < WaypointReachDistance)
            {
                _currentPathIndex++;
            }
        }

        // Recalculate if at end or stuck
        if (_currentPathIndex >= _path.Count)
        {
            // Reached destination - get new one
            _currentTarget = _trafficSystem.GetNearestNode(_trafficSystem.DespawnPoints[Random.Range(0, _trafficSystem.DespawnPoints.Length)].position);
            CalculatePath(_currentTarget);
        }
    }

    private void Drive()
    {
        if (_currentPathIndex >= _path.Count) return;

        Vector3 targetPos = _path[_currentPathIndex].transform.position;
        Vector3 toTarget = (targetPos - transform.position).normalized;

        // Steering
        float targetAngle = Mathf.Atan2(toTarget.x, toTarget.z) * Mathf.Rad2Deg;
        float currentAngle = transform.eulerAngles.y;
        float angleDiff = Mathf.DeltaAngle(currentAngle, targetAngle);
        float steer = Mathf.Clamp(angleDiff / 45f, -1f, 1f);

        // Speed control
        float targetSpeed = MaxSpeed;
        bool shouldBrake = false;

        // Check traffic light
        var light = _trafficSystem.GetTrafficLightAt(transform.position);
        if (light != null && light.CurrentState == TrafficLightState.Red && ObeyTrafficLights)
        {
            float distToLight = Vector3.Distance(transform.position, light.transform.position);
            if (distToLight < 20f)
            {
                shouldBrake = true;
                targetSpeed = 0;
            }
        }

        // Obstacle avoidance
        RaycastHit hit;
        if (Physics.Raycast(transform.position + Vector3.up, transform.forward, out hit, ObstacleCheckDistance, ObstacleMask))
        {
            float dist = hit.distance;
            if (dist < SafeDistance)
            {
                shouldBrake = true;
                targetSpeed = 0;
            }
            else if (dist < SafeDistance * 2)
            {
                targetSpeed = MaxSpeed * 0.5f;
            }
        }

        // Apply inputs to vehicle
        _vehicle._throttleInput = shouldBrake ? 0 : Mathf.InverseLerp(0, MaxSpeed, targetSpeed);
        _vehicle._brakeInput = shouldBrake ? 1f : 0f;
        _vehicle._steerInput = steer;

        // Turn signals
        if (UseTurnSignals)
        {
            // TODO: Implement turn signal logic
        }
    }

    private void CheckStuck()
    {
        float distMoved = Vector3.Distance(transform.position, _lastPosition);
        if (distMoved < 0.1f)
        {
            _stuckTimer += Time.deltaTime;
            if (_stuckTimer > 5f)
            {
                // Try to unstuck - reverse
                _vehicle._throttleInput = -0.5f;
                _vehicle._steerInput = Random.Range(-1f, 1f);
            }
        }
        else
        {
            _stuckTimer = 0f;
        }
        _lastPosition = transform.position;
    }

    private void OnDestroy()
    {
        _trafficSystem?.UnregisterVehicle(this);
    }
}

// Traffic Node
public class TrafficNode : MonoBehaviour
{
    public List<TrafficNode> Connections = new List<TrafficNode>();
    public NodeType Type = NodeType.Road;
    public float SpeedLimit = 50f;
    public bool IsIntersection = false;

    public void FindConnections(TrafficNode[] allNodes)
    {
        Connections.Clear();
        foreach (var node in allNodes)
        {
            if (node != this && Vector3.Distance(transform.position, node.transform.position) < 50f)
            {
                // Check line of sight / road connection
                if (IsConnected(node))
                {
                    Connections.Add(node);
                }
            }
        }
    }

    private bool IsConnected(TrafficNode other)
    {
        // Raycast to check if road connects
        Vector3 dir = (other.transform.position - transform.position).normalized;
        float dist = Vector3.Distance(transform.position, other.transform.position);
        RaycastHit hit;
        return !Physics.Raycast(transform.position + Vector3.up, dir, out hit, dist, LayerMask.GetMask("Building"));
    }
}

public enum NodeType
{
    Road,
    Intersection,
    Highway,
    Parking,
    SpawnPoint
}

// Traffic Light
public class TrafficLight : MonoBehaviour
{
    [Header("Timing")]
    public float GreenTime = 30f;
    public float YellowTime = 3f;
    public float RedTime = 30f;
    public float Offset = 0f;

    [Header("Visual")]
    public Light RedLight;
    public Light YellowLight;
    public Light GreenLight;
    public Material RedMaterial;
    public Material YellowMaterial;
    public Material GreenMaterial;
    public Renderer LightRenderer;

    public TrafficLightState CurrentState { get; private set; }
    private float _timer;
    private float _cycleTime;

    private void Start()
    {
        _cycleTime = GreenTime + YellowTime + RedTime;
        _timer = Offset;
        SetState(TrafficLightState.Red);
    }

    public void UpdateLight()
    {
        _timer += Time.deltaTime;
        float cyclePos = _timer % _cycleTime;

        if (cyclePos < GreenTime)
        {
            SetState(TrafficLightState.Green);
        }
        else if (cyclePos < GreenTime + YellowTime)
        {
            SetState(TrafficLightState.Yellow);
        }
        else
        {
            SetState(TrafficLightState.Red);
        }
    }

    private void SetState(TrafficLightState state)
    {
        if (CurrentState == state) return;
        CurrentState = state;

        switch (state)
        {
            case TrafficLightState.Red:
                RedLight.enabled = true;
                YellowLight.enabled = false;
                GreenLight.enabled = false;
                if (LightRenderer && RedMaterial) LightRenderer.material = RedMaterial;
                break;
            case TrafficLightState.Yellow:
                RedLight.enabled = false;
                YellowLight.enabled = true;
                GreenLight.enabled = false;
                if (LightRenderer && YellowMaterial) LightRenderer.material = YellowMaterial;
                break;
            case TrafficLightState.Green:
                RedLight.enabled = false;
                YellowLight.enabled = false;
                GreenLight.enabled = true;
                if (LightRenderer && GreenMaterial) LightRenderer.material = GreenMaterial;
                break;
        }
    }
}

public enum TrafficLightState
{
    Red,
    Yellow,
    Green
}
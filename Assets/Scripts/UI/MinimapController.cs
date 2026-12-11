using UnityEngine;
using UnityEngine.UI;
using System.Collections.Generic;
using System.Linq;

/// <summary>
/// Minimapa estilo GTA 6: circular, rotativo con el jugador, blips dinámicos, GPS, nombres de calles, zoom.
/// </summary>
public class MinimapController : MonoBehaviour
{
    [Header("Map Settings")]
    public Texture2D MapTexture;
    public float WorldMapSize = 8000f; // World units covered by map texture
    public Vector2 WorldMapCenter = Vector2.zero;
    public float MinZoom = 50f;
    public float MaxZoom = 400f;
    public float DefaultZoom = 150f;

    [Header("UI References")]
    public RawImage MapBackground;
    public RectTransform MapMask;
    public RectTransform PlayerArrow;
    public RectTransform CompassRing;
    public Text StreetNameText;
    public Text ZoneNameText;
    public GameObject BlipPrefab;
    public Transform BlipContainer;
    public GameObject WaypointMarkerPrefab;
    public Transform WaypointContainer;

    [Header("GPS")]
    public LineRenderer GPSRouteLine;
    public Color GPSRouteColor = Color.yellow;
    public float GPSUpdateInterval = 0.5f;

    [Header("Settings")]
    public bool RotateWithPlayer = true;
    public bool ShowStreetNames = true;
    public bool ShowZoneNames = true;
    public bool AutoZoom = true;
    public float ZoomSpeed = 5f;

    // Blip System
    private Dictionary<string, BlipData> _blips = new Dictionary<string, BlipData>();
    private Dictionary<BlipCategory, Sprite> _blipSprites = new Dictionary<BlipCategory, Sprite>();
    private Dictionary<BlipCategory, Color> _blipColors = new Dictionary<BlipCategory, Color>();

    // GPS
    private List<Vector3> _gpsWaypoints = new List<Vector3>();
    private Vector3 _currentDestination;
    private bool _hasActiveRoute;
    private float _gpsUpdateTimer;
    private NavMeshPath _currentPath;

    // Zoom
    private float _currentZoom;
    private float _targetZoom;

    // Player reference
    private PlayerController _player;
    private Transform _playerTransform;

    // Street/Zone data
    private List<StreetData> _streets = new List<StreetData>();
    private List<ZoneData> _zones = new List<ZoneData>();

    private void Awake()
    {
        _currentZoom = DefaultZoom;
        _targetZoom = DefaultZoom;

        InitializeBlipStyles();
        InitializeStreetData();
        InitializeZoneData();
    }

    private void Start()
    {
        _player = FindFirstObjectByType<PlayerController>();
        if (_player != null) _playerTransform = _player.transform;

        if (MapBackground != null && MapTexture != null)
        {
            MapBackground.texture = MapTexture;
        }

        UpdateMapScale();
    }

    private void Update()
    {
        if (_playerTransform == null) return;

        UpdatePlayerPosition();
        UpdateRotation();
        UpdateZoom();
        UpdateBlips();
        UpdateGPS();
        UpdateStreetZoneNames();
    }

    private void InitializeBlipStyles()
    {
        // Default colors for categories (GTA-style)
        _blipColors[BlipCategory.Player] = Color.white;
        _blipColors[BlipCategory.Mission] = new Color(1f, 0.8f, 0f); // Gold
        _blipColors[BlipCategory.StrangersAndFreaks] = new Color(0.5f, 0f, 1f); // Purple
        _blipColors[BlipCategory.Police] = Color.blue;
        _blipColors[BlipCategory.Ambulance] = Color.red;
        _blipColors[BlipCategory.Fire] = new Color(1f, 0.4f, 0f); // Orange
        _blipColors[BlipCategory.Weapon] = Color.gray;
        _blipColors[BlipCategory.Vehicle] = Color.cyan;
        _blipColors[BlipCategory.Helicopter] = Color.yellow;
        _blipColors[BlipCategory.Boat] = Color.blue;
        _blipColors[BlipCategory.Safehouse] = Color.green;
        _blipColors[BlipCategory.Shop] = new Color(0f, 1f, 0.5f); // Teal
        _blipColors[BlipCategory.Garage] = new Color(0.6f, 0.3f, 0.1f); // Brown
        _blipColors[BlipCategory.StripClub] = new Color(1f, 0f, 0.5f); // Pink
        _blipColors[BlipCategory.Bar] = new Color(0.8f, 0.6f, 0f);
        _blipColors[BlipCategory.Restaurant] = new Color(0f, 0.8f, 0.3f);
        _blipColors[BlipCategory.Gym] = new Color(0.8f, 0.2f, 0.2f);
        _blipColors[BlipCategory.Tattoo] = new Color(0.3f, 0.1f, 0.4f);
        _blipColors[BlipCategory.Barber] = new Color(0.6f, 0.4f, 0.2f);
        _blipColors[BlipCategory.Clothing] = new Color(0.4f, 0.6f, 0.8f);
        _blipColors[BlipCategory.AmmuNation] = Color.red;
        _blipColors[BlipCategory.LSCustoms] = new Color(0.2f, 0.8f, 0.2f);
        _blipColors[BlipCategory.CarWash] = Color.cyan;
        _blipColors[BlipCategory.Impound] = Color.gray;
        _blipColors[BlipCategory.Airport] = Color.blue;
        _blipColors[BlipCategory.Docks] = new Color(0.2f, 0.4f, 0.8f);
        _blipColors[BlipCategory.TrainStation] = new Color(0.6f, 0.6f, 0.6f);
        _blipColors[BlipCategory.Subway] = new Color(0.8f, 0.2f, 0.8f);
        _blipColors[BlipCategory.Taxi] = Color.yellow;
        _blipColors[BlipCategory.Bus] = new Color(0.8f, 0.4f, 0f);
        _blipColors[BlipCategory.Race] = new Color(1f, 0.5f, 0f);
        _blipColors[BlipCategory.Deathmatch] = Color.red;
        _blipColors[BlipCategory.Capture] = Color.green;
        _blipColors[BlipCategory.LastTeamStanding] = Color.blue;
        _blipColors[BlipCategory.Versus] = new Color(1f, 0f, 1f);
        _blipColors[BlipCategory.MissionCreator] = Color.white;
        _blipColors[BlipCategory.Unknown] = Color.gray;

        // Load sprites from Resources
        foreach (BlipCategory category in System.Enum.GetValues(typeof(BlipCategory)))
        {
            Sprite sprite = Resources.Load<Sprite>($"Minimap/Blips/{category}");
            if (sprite != null) _blipSprites[category] = sprite;
        }
    }

    private void InitializeStreetData()
    {
        // Major LA streets - in production load from JSON/ScriptableObject
        _streets.AddRange(new[]
        {
            new StreetData("Vinewood Blvd", new Vector2(-1500, 2000), new Vector2(-500, 3000)),
            new StreetData("Sunset Blvd", new Vector2(-2000, 1500), new Vector2(0, 2500)),
            new StreetData("Hollywood Blvd", new Vector2(-1800, 2200), new Vector2(-800, 3200)),
            new StreetData("Wilshire Blvd", new Vector2(-1000, 500), new Vector2(1500, 1000)),
            new StreetData("Santa Monica Blvd", new Vector2(-500, 1000), new Vector2(2000, 1800)),
            new StreetData("Melrose Ave", new Vector2(-1200, 1800), new Vector2(-200, 2800)),
            new StreetData("Rodeo Dr", new Vector2(-800, 1500), new Vector2(-300, 2200)),
            new StreetData("Mulholland Dr", new Vector2(-2500, 2500), new Vector2(-1000, 4000)),
            new StreetData("La Brea Ave", new Vector2(-1000, 0), new Vector2(-1000, 3000)),
            new StreetData("Highland Ave", new Vector2(-1500, 1000), new Vector2(-1500, 3500)),
            new StreetData("Western Ave", new Vector2(0, -500), new Vector2(0, 2500)),
            new StreetData("Vermont Ave", new Vector2(500, -500), new Vector2(500, 2500)),
            new StreetData("Crenshaw Blvd", new Vector2(1500, -1000), new Vector2(1500, 1500)),
            new StreetData("Manchester Blvd", new Vector2(-500, -1500), new Vector2(2000, -1000)),
            new StreetData("Century Blvd", new Vector2(-1000, -2000), new Vector2(2500, -1500)),
            new StreetData("Imperial Hwy", new Vector2(-1500, -3000), new Vector2(3000, -2500)),
            new StreetData("Pacific Coast Hwy", new Vector2(-3000, -1000), new Vector2(3000, 1000)),
            new StreetData("I-5 Freeway", new Vector2(2500, -4000), new Vector2(3000, 4000)),
            new StreetData("I-10 Freeway", new Vector2(-4000, 500), new Vector2(4000, 1500)),
            new StreetData("US-101 Freeway", new Vector2(-4000, 2000), new Vector2(-2000, 4000)),
        });
    }

    private void InitializeZoneData()
    {
        _zones.AddRange(new[]
        {
            new ZoneData("Vinewood", new Rect(-2500, 1500, 2000, 2500), ZoneType.Rich),
            new ZoneData("Downtown", new Rect(-1000, -500, 2000, 2000), ZoneType.Commercial),
            new ZoneData("South Central", new Rect(500, -3000, 2500, 2500), ZoneType.Poor),
            new ZoneData("East LA", new Rect(3000, -2000, 2000, 2000), ZoneType.Poor),
            new ZoneData("Little Seoul", new Rect(1000, 0, 1500, 1500), ZoneType.Commercial),
            new ZoneData("Chinatown", new Rect(-500, 500, 1000, 1000), ZoneType.Commercial),
            new ZoneData("Little Tokyo", new Rect(500, 500, 1000, 1000), ZoneType.Commercial),
            new ZoneData("Koreatown", new Rect(1500, 500, 1000, 1500), ZoneType.Commercial),
            new ZoneData("Santa Monica", new Vector2(-2000, 1000), 1500, ZoneType.Tourist),
            new ZoneData("Venice Beach", new Vector2(-1500, 0), 1000, ZoneType.Tourist),
            new ZoneData("Marina Del Rey", new Vector2(-1000, -500), 1200, ZoneType.Rich),
            new ZoneData("Beverly Hills", new Vector2(-1500, 2000), 1500, ZoneType.Rich),
            new ZoneData("Bel Air", new Vector2(-2000, 3000), 1500, ZoneType.Rich),
            new ZoneData("Hollywood", new Vector2(-1800, 2000), 1500, ZoneType.Commercial),
            new ZoneData("Los Santos Intl Airport", new Vector2(3000, -2500), 3000, ZoneType.Industrial),
            new ZoneData("Port of Los Santos", new Vector2(3500, -1000), 2000, ZoneType.Industrial),
            new ZoneData("Cypress Flats", new Vector2(2000, -1000), 1500, ZoneType.Industrial),
            new ZoneData("Rancho", new Vector2(2500, -2500), 1500, ZoneType.Poor),
            new ZoneData("Davis", new Vector2(2000, -3000), 1500, ZoneType.Poor),
            new ZoneData("Strawberry", new Vector2(1500, -2500), 1000, ZoneType.Poor),
            new ZoneData("Chamberlain Hills", new Vector2(1000, -2500), 1000, ZoneType.Poor),
        });
    }

    private void UpdatePlayerPosition()
    {
        if (MapBackground == null || _playerTransform == null) return;

        Vector2 mapPos = WorldToMapPosition(_playerTransform.position);
        MapBackground.uvRect = new Rect(
            mapPos.x - 0.5f * (MapMask.rect.width / MapBackground.rectTransform.rect.width),
            mapPos.y - 0.5f * (MapMask.rect.height / MapBackground.rectTransform.rect.height),
            MapMask.rect.width / MapBackground.rectTransform.rect.width,
            MapMask.rect.height / MapBackground.rectTransform.rect.height
        );

        // Player arrow stays centered
        if (PlayerArrow != null)
        {
            PlayerArrow.anchoredPosition = Vector2.zero;
        }
    }

    private void UpdateRotation()
    {
        if (!RotateWithPlayer || _playerTransform == null || CompassRing == null) return;

        float playerYaw = _playerTransform.eulerAngles.y;
        CompassRing.localRotation = Quaternion.Euler(0, 0, -playerYaw);

        // Rotate map background opposite to player for "rotate with player" effect
        if (MapBackground != null)
        {
            MapBackground.rectTransform.localRotation = Quaternion.Euler(0, 0, -playerYaw);
        }

        // Rotate blips container
        if (BlipContainer != null)
        {
            BlipContainer.localRotation = Quaternion.Euler(0, 0, -playerYaw);
        }

        // Rotate GPS route
        if (WaypointContainer != null)
        {
            WaypointContainer.localRotation = Quaternion.Euler(0, 0, -playerYaw);
        }
    }

    private void UpdateZoom()
    {
        if (AutoZoom && _player != null)
        {
            float speed = _player.CurrentSpeed;
            _targetZoom = Mathf.Lerp(MaxZoom, MinZoom, Mathf.InverseLerp(0, 100, speed));
        }

        _currentZoom = Mathf.Lerp(_currentZoom, _targetZoom, ZoomSpeed * Time.deltaTime);
        UpdateMapScale();
    }

    private void UpdateMapScale()
    {
        if (MapBackground == null || MapMask == null) return;

        float scale = WorldMapSize / _currentZoom;
        MapBackground.uvRect = new Rect(MapBackground.uvRect.x, MapBackground.uvRect.y, scale, scale);

        // Scale blips
        if (BlipContainer != null)
        {
            BlipContainer.localScale = Vector3.one * (DefaultZoom / _currentZoom);
        }
    }

    private void UpdateBlips()
    {
        if (_playerTransform == null) return;

        foreach (var kvp in _blips)
        {
            var blip = kvp.Value;
            if (blip.GameObject == null) continue;

            Vector2 mapPos = WorldToMapPosition(blip.WorldPosition);
            Vector2 playerMapPos = WorldToMapPosition(_playerTransform.position);

            // Check distance for visibility
            float dist = Vector2.Distance(mapPos, playerMapPos);
            float maxDist = _currentZoom * 1.5f;

            blip.GameObject.SetActive(dist <= maxDist);

            if (blip.GameObject.activeSelf)
            {
                Vector2 localPos = (mapPos - playerMapPos) * (MapMask.rect.width / _currentZoom);
                blip.GameObject.GetComponent<RectTransform>().anchoredPosition = localPos;

                // Update blip appearance based on state
                UpdateBlipVisuals(blip);
            }
        }
    }

    private void UpdateBlipVisuals(BlipData blip)
    {
        var img = blip.GameObject.GetComponent<Image>();
        if (img == null) return;

        // Flashing for active missions
        if (blip.Category == BlipCategory.Mission && blip.IsActive)
        {
            float flash = Mathf.PingPong(Time.time * 3f, 1f);
            img.color = Color.Lerp(_blipColors[blip.Category], Color.white, flash);
        }
        else
        {
            img.color = _blipColors[blip.Category];
        }

        // Scale for important blips
        float scale = blip.IsHighPriority ? 1.5f : 1f;
        blip.GameObject.transform.localScale = Vector3.one * scale;
    }

    private void UpdateGPS()
    {
        if (!_hasActiveRoute || _playerTransform == null) return;

        _gpsUpdateTimer -= Time.deltaTime;
        if (_gpsUpdateTimer <= 0)
        {
            _gpsUpdateTimer = GPSUpdateInterval;
            CalculateRoute();
        }

        UpdateGPSLine();
    }

    private void CalculateRoute()
    {
        if (_currentPath == null) _currentPath = new NavMeshPath();

        if (NavMesh.CalculatePath(_playerTransform.position, _currentDestination, NavMesh.AllAreas, _currentPath))
        {
            _gpsWaypoints.Clear();
            _gpsWaypoints.AddRange(_currentPath.corners);
        }
    }

    private void UpdateGPSLine()
    {
        if (GPSRouteLine == null || _gpsWaypoints.Count < 2) return;

        GPSRouteLine.positionCount = _gpsWaypoints.Count;
        for (int i = 0; i < _gpsWaypoints.Count; i++)
        {
            Vector2 mapPos = WorldToMapPosition(_gpsWaypoints[i]);
            Vector2 playerMapPos = WorldToMapPosition(_playerTransform.position);
            Vector2 localPos = (mapPos - playerMapPos) * (MapMask.rect.width / _currentZoom);
            GPSRouteLine.SetPosition(i, new Vector3(localPos.x, localPos.y, -1)); // Behind blips
        }
    }

    private void UpdateStreetZoneNames()
    {
        if (!ShowStreetNames && !ShowZoneNames) return;
        if (_playerTransform == null) return;

        Vector2 playerPos = new Vector2(_playerTransform.position.x, _playerTransform.position.z);

        // Find nearest street
        if (ShowStreetNames && StreetNameText != null)
        {
            StreetData nearestStreet = null;
            float minDist = float.MaxValue;

            foreach (var street in _streets)
            {
                float dist = DistanceToLineSegment(playerPos, street.Start, street.End);
                if (dist < minDist && dist < 200f) // Within 200 units
                {
                    minDist = dist;
                    nearestStreet = street;
                }
            }

            if (nearestStreet != null)
            {
                StreetNameText.text = nearestStreet.Name;
            }
            else
            {
                StreetNameText.text = "";
            }
        }

        // Find current zone
        if (ShowZoneNames && ZoneNameText != null)
        {
            ZoneData currentZone = null;
            foreach (var zone in _zones)
            {
                if (zone.Bounds.Contains(playerPos))
                {
                    currentZone = zone;
                    break;
                }
            }

            if (currentZone != null)
            {
                ZoneNameText.text = currentZone.Name;
            }
            else
            {
                ZoneNameText.text = "";
            }
        }
    }

    private float DistanceToLineSegment(Vector2 point, Vector2 lineStart, Vector2 lineEnd)
    {
        Vector2 line = lineEnd - lineStart;
        float len = line.magnitude;
        if (len == 0) return Vector2.Distance(point, lineStart);

        float t = Mathf.Clamp01(Vector2.Dot(point - lineStart, line) / (len * len));
        Vector2 projection = lineStart + t * line;
        return Vector2.Distance(point, projection);
    }

    // Public API

    public void SetZoom(float zoom)
    {
        _targetZoom = Mathf.Clamp(zoom, MinZoom, MaxZoom);
        AutoZoom = false;
    }

    public void ResetZoom()
    {
        _targetZoom = DefaultZoom;
        AutoZoom = true;
    }

    public void AddBlip(string id, Vector3 worldPosition, BlipCategory category, string label = "", bool isActive = false, bool highPriority = false)
    {
        if (_blips.ContainsKey(id)) RemoveBlip(id);

        GameObject blipObj = Instantiate(BlipPrefab, BlipContainer);
        var img = blipObj.GetComponent<Image>();
        if (img != null && _blipSprites.ContainsKey(category))
        {
            img.sprite = _blipSprites[category];
        }
        else if (img != null)
        {
            img.color = _blipColors[category];
        }

        var blipData = new BlipData
        {
            ID = id,
            WorldPosition = worldPosition,
            Category = category,
            Label = label,
            IsActive = isActive,
            IsHighPriority = highPriority,
            GameObject = blipObj
        };

        _blips[id] = blipData;
    }

    public void RemoveBlip(string id)
    {
        if (_blips.TryGetValue(id, out var blip))
        {
            if (blip.GameObject != null) Destroy(blip.GameObject);
            _blips.Remove(id);
        }
    }

    public void UpdateBlipPosition(string id, Vector3 worldPosition)
    {
        if (_blips.TryGetValue(id, out var blip))
        {
            blip.WorldPosition = worldPosition;
        }
    }

    public void SetBlipActive(string id, bool active)
    {
        if (_blips.TryGetValue(id, out var blip))
        {
            blip.IsActive = active;
        }
    }

    public void SetGPSDestination(Vector3 destination)
    {
        _currentDestination = destination;
        _hasActiveRoute = true;
        _gpsWaypoints.Clear();

        // Create waypoint marker
        if (WaypointMarkerPrefab != null && WaypointContainer != null)
        {
            foreach (Transform child in WaypointContainer) Destroy(child.gameObject);
            GameObject marker = Instantiate(WaypointMarkerPrefab, WaypointContainer);
            // Position updated in UpdateBlips
        }

        CalculateRoute();
    }

    public void ClearGPS()
    {
        _hasActiveRoute = false;
        _gpsWaypoints.Clear();
        if (GPSRouteLine != null) GPSRouteLine.positionCount = 0;
        foreach (Transform child in WaypointContainer) Destroy(child.gameObject);
    }

    public Vector2 WorldToMapPosition(Vector3 worldPos)
    {
        float x = (worldPos.x - WorldMapCenter.x) / WorldMapSize + 0.5f;
        float y = (worldPos.z - WorldMapCenter.y) / WorldMapSize + 0.5f;
        return new Vector2(Mathf.Clamp01(x), Mathf.Clamp01(y));
    }

    public Vector3 MapToWorldPosition(Vector2 mapPos)
    {
        float x = (mapPos.x - 0.5f) * WorldMapSize + WorldMapCenter.x;
        float z = (mapPos.y - 0.5f) * WorldMapSize + WorldMapCenter.y;
        return new Vector3(x, 0, z);
    }

    // Debug
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        Vector3 center = new Vector3(WorldMapCenter.x, 0, WorldMapCenter.y);
        Gizmos.DrawWireCube(center, new Vector3(WorldMapSize, 100, WorldMapSize));

        foreach (var zone in _zones)
        {
            Gizmos.color = zone.Type == ZoneType.Rich ? Color.yellow :
                          zone.Type == ZoneType.Poor ? Color.red :
                          zone.Type == ZoneType.Industrial ? Color.gray : Color.cyan;
            Vector3 c = new Vector3(zone.Bounds.center.x, 10, zone.Bounds.center.y);
            Gizmos.DrawWireCube(c, new Vector3(zone.Bounds.width, 20, zone.Bounds.height));
        }
    }
}

[System.Serializable]
public class BlipData
{
    public string ID;
    public Vector3 WorldPosition;
    public BlipCategory Category;
    public string Label;
    public bool IsActive;
    public bool IsHighPriority;
    public GameObject GameObject;
}

public enum BlipCategory
{
    Player,
    Mission,
    StrangersAndFreaks,
    Police,
    Ambulance,
    Fire,
    Weapon,
    Vehicle,
    Helicopter,
    Boat,
    Safehouse,
    Shop,
    Garage,
    StripClub,
    Bar,
    Restaurant,
    Gym,
    Tattoo,
    Barber,
    Clothing,
    AmmuNation,
    LSCustoms,
    CarWash,
    Impound,
    Airport,
    Docks,
    TrainStation,
    Subway,
    Taxi,
    Bus,
    Race,
    Deathmatch,
    Capture,
    LastTeamStanding,
    Versus,
    MissionCreator,
    Unknown
}

[System.Serializable]
public class StreetData
{
    public string Name;
    public Vector2 Start;
    public Vector2 End;

    public StreetData(string name, Vector2 start, Vector2 end)
    {
        Name = name;
        Start = start;
        End = end;
    }
}

[System.Serializable]
public class ZoneData
{
    public string Name;
    public Rect Bounds;
    public ZoneType Type;

    public ZoneData(string name, Rect bounds, ZoneType type)
    {
        Name = name;
        Bounds = bounds;
        Type = type;
    }

    public ZoneData(string name, Vector2 center, float radius, ZoneType type)
    {
        Name = name;
        Bounds = new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2);
        Type = type;
    }
}

public enum ZoneType
{
    Rich,
    Commercial,
    Poor,
    Industrial,
    Tourist,
    Residential,
    Wilderness,
    Military
}
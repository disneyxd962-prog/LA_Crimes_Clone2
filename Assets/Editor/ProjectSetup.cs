using UnityEngine;
using UnityEditor;
using System.IO;

/// <summary>
/// Script de configuración automática del proyecto Unity para LA Crimes Clone.
/// Ejecutar desde el menú: Tools > LA Crimes > Setup Project
/// </summary>
public class ProjectSetup
{
    [MenuItem("Tools/LA Crimes/Setup Project")]
    public static void SetupProject()
    {
        Debug.Log("[LA Crimes] Starting project setup...");

        // 1. Create layer setup
        SetupLayers();

        // 2. Create tags
        SetupTags();

        // 3. Create sorting layers
        SetupSortingLayers();

        // 4. Physics settings
        SetupPhysics();

        // 5. Input System (create actions asset)
        SetupInputSystem();

        // 6. Quality settings
        SetupQualitySettings();

        // 7. Player settings
        SetupPlayerSettings();

        // 8. Create default scenes
        CreateDefaultScenes();

        // 9. Create ScriptableObjects
        CreateScriptableObjects();

        // 10. Asset folders
        CreateAssetFolders();

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[LA Crimes] Project setup complete!");
        EditorUtility.DisplayDialog("LA Crimes Setup", "Project setup completed successfully!\n\nNext steps:\n1. Open MainMenu scene\n2. Assign prefabs in GameManager\n3. Build NavMesh in Gameplay scene\n4. Configure vehicle prefabs\n5. Test!", "OK");
    }

    private static void SetupLayers()
    {
        // Unity layers (0-31)
        // 0-7: Built-in
        // 8: Player
        // 9: Vehicle
        // 10: Pedestrian
        // 11: Police
        // 12: Weapon
        // 13: Pickup
        // 14: Mission
        // 15: Environment
        // 16: Water
        // 17: Ragdoll
        // 18: Camera
        // 19: UI
        // 20: Trigger
        // 21: Navigation
        // 22: Audio
        // 23: Effect
        // 24-31: Reserved

        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");

        string[] layerNames = {
            "Default", "TransparentFX", "Ignore Raycast", "Water", "UI", "Reserved1", "Reserved2", "Reserved3",
            "Player", "Vehicle", "Pedestrian", "Police", "Weapon", "Pickup", "Mission", "Environment",
            "Water", "Ragdoll", "Camera", "UI", "Trigger", "Navigation", "Audio", "Effect",
            "Reserved4", "Reserved5", "Reserved6", "Reserved7", "Reserved8", "Reserved9", "Reserved10", "Reserved11"
        };

        for (int i = 0; i < layerNames.Length; i++)
        {
            if (i < layers.arraySize)
            {
                layers.GetArrayElementAtIndex(i).stringValue = layerNames[i];
            }
        }

        tagManager.ApplyModifiedProperties();
        Debug.Log("[LA Crimes] Layers configured");
    }

    private static void SetupTags()
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty tags = tagManager.FindProperty("tags");

        string[] tagNames = {
            "Player", "Vehicle", "Pedestrian", "Police", "Weapon", "Pickup",
            "Mission", "Checkpoint", "Safehouse", "Garage", "Shop", "Race",
            "TrafficNode", "TrafficLight", "Cover", "Destructible", "Explosive",
            "Water", "Climbable", "Interactable", "CameraTarget", "SpawnPoint"
        };

        // Clear existing tags (keep Unity default ones)
        while (tags.arraySize > 0) tags.DeleteArrayElementAtIndex(0);

        foreach (string tag in tagNames)
        {
            tags.InsertArrayElementAtIndex(tags.arraySize);
            tags.GetArrayElementAtIndex(tags.arraySize - 1).stringValue = tag;
        }

        tagManager.ApplyModifiedProperties();
        Debug.Log("[LA Crimes] Tags configured");
    }

    private static void SetupSortingLayers()
    {
        // Sorting layers for 2D/UI rendering order
        // Handled via TagManager internally
        Debug.Log("[LA Crimes] Sorting layers noted (configure manually in Project Settings > Tags & Layers)");
    }

    private static void SetupPhysics()
    {
        Physics.defaultSolverIterations = 10;
        Physics.defaultSolverVelocityIterations = 10;
        Physics.sleepThreshold = 0.005f;
        Physics.defaultMaxDepenetrationVelocity = 1f;
        Physics.defaultMaxAngularSpeed = 7f;
        Physics.bounceThreshold = 2f;
        Physics.sleepThreshold = 0.005f;
        Physics.contactGenerationRate = 30;
        Physics.solverType = SolverType.TemporalGaussSeidel;

        // Layer collision matrix - configure via script
        // Player (8) collides with: Default, Vehicle, Pedestrian, Police, Environment, Weapon, Pickup, Mission, Water, Ragdoll
        // Vehicle (9) collides with: Default, Player, Pedestrian, Police, Environment, Weapon, Water
        // Pedestrian (10) collides with: Default, Player, Vehicle, Police, Environment, Water
        // Police (11) collides with: Default, Player, Vehicle, Pedestrian, Environment, Weapon, Water

        Debug.Log("[LA Crimes] Physics settings configured (layer collision matrix needs manual setup)");
    }

    private static void SetupInputSystem()
    {
        // Create Input Actions asset
        string inputActionsPath = "Assets/Settings/LA_Crimes_InputActions.inputactions";

        if (!File.Exists(inputActionsPath))
        {
            var inputActions = new UnityEngine.InputSystem.InputActionAsset();
            // The actual asset creation is complex - better to create manually or use template
            Debug.Log($"[LA Crimes] Create Input Actions asset at: {inputActionsPath}");
        }
        else
        {
            Debug.Log("[LA Crimes] Input Actions asset already exists");
        }
    }

    private static void SetupQualitySettings()
    {
        QualitySettings.SetQualityLevel(2, true); // High
        QualitySettings.vSyncCount = 1;
        QualitySettings.antiAliasing = 4;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.shadowProjection = ShadowProjection.CloseFit;
        QualitySettings.shadowCascades = 4;
        QualitySettings.shadowDistance = 150f;
        QualitySettings.shadowNearPlaneOffset = 3f;
        QualitySettings.realtimeReflectionProbes = true;
        QualitySettings.billboardsFaceCameraPosition = true;

        Debug.Log("[LA Crimes] Quality settings configured");
    }

    private static void SetupPlayerSettings()
    {
        PlayerSettings.companyName = "LA Crimes Studio";
        PlayerSettings.productName = "LA Crimes Clone";
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.targetDevice = TargetDevice.Handheld;
        PlayerSettings.useCustomKeystore = false;

        // Graphics APIs
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });

        // Multithreaded rendering
        PlayerSettings.MTRendering = true;

        // Strip engine code
        PlayerSettings.stripEngineCode = true;
        PlayerSettings.managedStrippingLevel = ManagedStrippingLevel.High;

        // Scripting backend
        PlayerSettings.SetScriptingBackend(BuildTarget.StandaloneWindows64, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(BuildTarget.Android, ScriptingImplementation.IL2CPP);

        // Api Compatibility
        PlayerSettings.apiCompatibilityLevel = ApiCompatibilityLevel.NET_Standard_2_1;

        Debug.Log("[LA Crimes] Player settings configured");
    }

    private static void CreateDefaultScenes()
    {
        string scenesPath = "Assets/Scenes";

        // MainMenu Scene
        CreateMainMenuScene(Path.Combine(scenesPath, "MainMenu.unity"));

        // Gameplay Scene
        CreateGameplayScene(Path.Combine(scenesPath, "Gameplay.unity"));

        // Loading Scene
        CreateLoadingScene(Path.Combine(scenesPath, "Loading.unity"));

        // Add to build settings
        var scenes = new[]
        {
            "Assets/Scenes/MainMenu.unity",
            "Assets/Scenes/Loading.unity",
            "Assets/Scenes/Gameplay.unity"
        };

        EditorBuildSettings.scenes = System.Array.ConvertAll(scenes, path => new EditorBuildSettingsScene(path, true));

        Debug.Log("[LA Crimes] Default scenes created");
    }

    private static void CreateMainMenuScene(string path)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Main Camera
        var camera = new GameObject("Main Camera");
        camera.tag = "MainCamera";
        var cam = camera.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = new Color(0.1f, 0.1f, 0.15f);

        // Audio Listener
        camera.AddComponent<AudioListener>();

        // Event System
        var eventSystem = new GameObject("Event System");
        eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
        eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        // GameManager
        var gm = new GameObject("GameManager");
        gm.AddComponent<GameManager>();
        gm.AddComponent<SaveSystem>();
        gm.AddComponent<AudioManager>();

        // MainMenu Controller
        var menu = new GameObject("MainMenuController");
        menu.AddComponent<MainMenuController>();

        // Canvas
        var canvas = new GameObject("Canvas");
        canvas.layer = LayerMask.NameToLayer("UI");
        var canvasComp = canvas.AddComponent<Canvas>();
        canvasComp.renderMode = RenderMode.ScreenSpaceOverlay;
        canvasComp.sortingOrder = 0;
        canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
        canvas.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        EditorSceneManager.SaveScene(scene, path);
        Debug.Log($"[LA Crimes] Created MainMenu scene at {path}");
    }

    private static void CreateGameplayScene(string path)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Main Camera
        var camera = new GameObject("Main Camera");
        camera.tag = "MainCamera";
        var cam = camera.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;

        // Audio Listener
        camera.AddComponent<AudioListener>();

        // Lighting
        var sun = new GameObject("Sun");
        var sunLight = sun.AddComponent<Light>();
        sunLight.type = LightType.Directional;
        sunLight.intensity = 1f;
        sunLight.color = Color.white;
        sunLight.shadows = LightShadows.Soft;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // Skybox
        RenderSettings.skybox = new Material(Shader.Find("Skybox/Procedural"));
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1f;

        // Event System
        var eventSystem = new GameObject("Event System");
        eventSystem.AddComponent<UnityEngine.EventSystems.EventSystem>();
        eventSystem.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        // GameManager (persistent)
        var gm = new GameObject("GameManager");
        gm.AddComponent<GameManager>();
        gm.AddComponent<InputManager>();
        gm.AddComponent<SaveSystem>();
        gm.AddComponent<AudioManager>();
        gm.AddComponent<MissionManager>();
        gm.AddComponent<TimeOfDaySystem>();
        gm.AddComponent<WeatherSystem>();
        gm.AddComponent<TrafficSystem>();
        gm.AddComponent<PoliceSystem>();

        // Minimap
        var minimap = new GameObject("MinimapController");
        minimap.AddComponent<MinimapController>();

        // HUD
        var hud = new GameObject("HUDController");
        hud.AddComponent<HUDController>();

        // Player Spawn Point
        var spawn = new GameObject("PlayerSpawn");
        spawn.transform.position = new Vector3(0, 1, 0);
        spawn.tag = "SpawnPoint";

        // Terrain placeholder
        var terrain = new GameObject("Terrain");
        var terrainComp = terrain.AddComponent<Terrain>();
        var terrainData = new TerrainData();
        terrainData.size = new Vector3(8000, 600, 8000);
        terrainData.heightmapResolution = 1025;
        terrainComp.terrainData = terrainData;
        AssetDatabase.CreateAsset(terrainData, "Assets/Models/TerrainData.asset");

        // NavMesh
        var navMesh = new GameObject("NavMesh");
        navMesh.AddComponent<NavMeshSurface>();

        EditorSceneManager.SaveScene(scene, path);
        Debug.Log($"[LA Crimes] Created Gameplay scene at {path}");
    }

    private static void CreateLoadingScene(string path)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var canvas = new GameObject("Canvas");
        canvas.layer = LayerMask.NameToLayer("UI");
        var canvasComp = canvas.AddComponent<Canvas>();
        canvasComp.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.AddComponent<UnityEngine.UI.CanvasScaler>();
        canvas.AddComponent<UnityEngine.UI.GraphicRaycaster>();

        var loadingText = new GameObject("LoadingText");
        loadingText.transform.SetParent(canvas.transform);
        var text = loadingText.AddComponent<TextMeshProUGUI>();
        text.text = "CARGANDO...";
        text.fontSize = 48;
        text.alignment = TextAlignmentOptions.Center;
        text.rectTransform.anchoredPosition = Vector2.zero;

        var loadingBar = new GameObject("LoadingBar");
        loadingBar.transform.SetParent(canvas.transform);
        var slider = loadingBar.AddComponent<Slider>();
        slider.value = 0;

        var tipText = new GameObject("TipText");
        tipText.transform.SetParent(canvas.transform);
        var tip = tipText.AddComponent<TextMeshProUGUI>();
        tip.text = "Consejo: Usa el minimapa para navegar por Los Santos.";
        tip.fontSize = 18;
        tip.alignment = TextAlignmentOptions.Center;
        tip.rectTransform.anchoredPosition = new Vector2(0, -100);

        EditorSceneManager.SaveScene(scene, path);
        Debug.Log($"[LA Crimes] Created Loading scene at {path}");
    }

    private static void CreateScriptableObjects()
    {
        string settingsPath = "Assets/Settings";
        if (!Directory.Exists(settingsPath)) Directory.CreateDirectory(settingsPath);

        // Game Settings
        var gameSettings = ScriptableObject.CreateInstance<GameSettingsAsset>();
        AssetDatabase.CreateAsset(gameSettings, Path.Combine(settingsPath, "GameSettings.asset"));

        // Weapon Data
        CreateWeaponData();

        // Vehicle Data
        CreateVehicleData();

        // Mission Data placeholder
        Debug.Log("[LA Crimes] ScriptableObjects created");
    }

    private static void CreateWeaponData()
    {
        string weaponsPath = "Assets/Resources/Weapons";
        Directory.CreateDirectory(weaponsPath);

        // Pistol
        var pistol = ScriptableObject.CreateInstance<WeaponDataAsset>();
        pistol.WeaponName = "Pistol";
        pistol.Type = WeaponType.Pistol;
        pistol.Damage = 25f;
        pistol.FireRate = 0.15f;
        pistol.Range = 50f;
        pistol.MaxAmmo = 36;
        AssetDatabase.CreateAsset(pistol, Path.Combine(weaponsPath, "Pistol.asset"));

        // Add more weapons...
    }

    private static void CreateVehicleData()
    {
        string vehiclesPath = "Assets/Resources/Vehicles";
        Directory.CreateDirectory(vehiclesPath);

        // Sedan
        var sedan = ScriptableObject.CreateInstance<VehicleDataAsset>();
        sedan.VehicleName = "Sedan";
        sedan.Type = VehicleType.Car;
        sedan.Class = VehicleClass.Standard;
        sedan.MaxSpeed = 50f;
        sedan.Mass = 1500f;
        AssetDatabase.CreateAsset(sedan, Path.Combine(vehiclesPath, "Sedan.asset"));
    }

    private static void CreateAssetFolders()
    {
        string[] folders = {
            "Assets/Resources/Weapons",
            "Assets/Resources/Vehicles",
            "Assets/Resources/Missions",
            "Assets/Resources/Audio/Music",
            "Assets/Resources/Audio/SFX",
            "Assets/Resources/Audio/Voice",
            "Assets/Resources/Audio/Radio",
            "Assets/Resources/UI/Icons",
            "Assets/Resources/UI/Blips",
            "Assets/Resources/Materials",
            "Assets/Resources/Prefabs/Player",
            "Assets/Resources/Prefabs/Vehicles",
            "Assets/Resources/Prefabs/Pedestrians",
            "Assets/Resources/Prefabs/Props",
            "Assets/Resources/Prefabs/Effects",
            "Assets/Prefabs/Player",
            "Assets/Prefabs/Vehicles",
            "Assets/Prefabs/UI",
            "Assets/Prefabs/Mission",
            "Assets/Prefabs/Environment",
            "Assets/Materials",
            "Assets/Textures",
            "Assets/Models",
            "Assets/Audio",
            "Assets/Scenes",
            "Assets/Scripts/Core",
            "Assets/Scripts/Player",
            "Assets/Scripts/Vehicle",
            "Assets/Scripts/UI",
            "Assets/Scripts/Mission",
            "Assets/Scripts/AI",
            "Assets/Scripts/Map",
            "Assets/Scripts/Systems",
            "Assets/Settings",
            "Assets/Editor"
        };

        foreach (string folder in folders)
        {
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
            }
        }

        AssetDatabase.Refresh();
        Debug.Log("[LA Crimes] Asset folders created");
    }
}

// ScriptableObject Assets
public class GameSettingsAsset : ScriptableObject
{
    public string GameVersion = "1.0.0";
    public int MaxSaveSlots = 5;
    public float AutoSaveInterval = 300f;
    public bool EnableTelemetry = true;
}

public class WeaponDataAsset : ScriptableObject
{
    public string WeaponName;
    public WeaponType Type;
    public float Damage;
    public float FireRate;
    public float Range;
    public int MaxAmmo;
    public GameObject ModelPrefab;
    public AudioClip FireSound;
    public AudioClip ReloadSound;
}

public class VehicleDataAsset : ScriptableObject
{
    public string VehicleName;
    public VehicleType Type;
    public VehicleClass Class;
    public float MaxSpeed;
    public float Mass;
    public float MaxMotorTorque;
    public float MaxBrakeTorque;
    public float MaxSteerAngle;
    public GameObject ModelPrefab;
}
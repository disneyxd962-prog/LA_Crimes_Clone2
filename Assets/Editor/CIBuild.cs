using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using System.IO;
using System.Linq;

/// <summary>
/// Script de build automatizado para CI/CD (GitHub Actions).
/// Referenciado en .github/workflows/unity-ci.yml
/// </summary>
public class CIBuild : IPreprocessBuildWithReport, IPostprocessBuildWithReport
{
    // ==========================================
    // CONFIGURACIÓN COMÚN
    // ==========================================
    private static readonly string ProjectName = "LA_Crimes_Clone";
    private static readonly string BuildPath = "build";

    private static BuildPlayerOptions GetBaseOptions(BuildTarget target)
    {
        var scenes = EditorBuildSettings.scenes
            .Where(s => s.enabled)
            .Select(s => s.path)
            .ToArray();

        return new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = GetOutputPath(target),
            target = target,
            options = BuildOptions.None
        };
    }

    private static string GetOutputPath(BuildTarget target)
    {
        string platformFolder = target switch
        {
            BuildTarget.StandaloneWindows64 => "Windows",
            BuildTarget.StandaloneLinux64 => "Linux",
            BuildTarget.StandaloneOSX => "macOS",
            BuildTarget.Android => "Android",
            BuildTarget.WebGL => "WebGL",
            BuildTarget.iOS => "iOS",
            _ => "Unknown"
        };

        return Path.Combine(BuildPath, platformFolder, GetExecutableName(target));
    }

    private static string GetExecutableName(BuildTarget target)
    {
        return target switch
        {
            BuildTarget.StandaloneWindows64 => $"{ProjectName}.exe",
            BuildTarget.StandaloneLinux64 => ProjectName,
            BuildTarget.StandaloneOSX => $"{ProjectName}.app",
            BuildTarget.Android => $"{ProjectName}.aab", // or .apk
            BuildTarget.WebGL => "",
            BuildTarget.iOS => "",
            _ => ProjectName
        };
    }

    private static void ApplyCommonSettings()
    {
        PlayerSettings.companyName = "LA Crimes Studio";
        PlayerSettings.productName = ProjectName;
        PlayerSettings.applicationIdentifier = "com.lacrimes.clone";

        // Versioning
        string version = GetVersionFromGit();
        PlayerSettings.bundleVersion = version;
        PlayerSettings.macOS.buildNumber = version;

        // Android
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.Android)
        {
            PlayerSettings.Android.bundleVersionCode = GetVersionCode();
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel34;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.SetScriptingBackend(BuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.managedStrippingLevel = ManagedStrippingLevel.High;
        }

        // iOS
        if (EditorUserBuildSettings.activeBuildTarget == BuildTarget.iOS)
        {
            PlayerSettings.iOS.buildNumber = version;
            PlayerSettings.iOS.targetOSVersionString = "13.0";
            PlayerSettings.iOS.targetDevice = iOSTargetDevice.iPhoneAndiPad;
            PlayerSettings.SetScriptingBackend(BuildTarget.iOS, ScriptingImplementation.IL2CPP);
        }

        // Common
        PlayerSettings.SetScriptingBackend(BuildTarget.StandaloneWindows64, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(BuildTarget.StandaloneLinux64, ScriptingImplementation.IL2CPP);
        PlayerSettings.SetScriptingBackend(BuildTarget.StandaloneOSX, ScriptingImplementation.IL2CPP);

        PlayerSettings.stripEngineCode = true;
        PlayerSettings.managedStrippingLevel = ManagedStrippingLevel.High;
        PlayerSettings.apiCompatibilityLevel = ApiCompatibilityLevel.NET_Standard_2_1;

        // Graphics
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Direct3D11 });
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneLinux64, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan });
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX, new[] { UnityEngine.Rendering.GraphicsDeviceType.Metal });
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { UnityEngine.Rendering.GraphicsDeviceType.Vulkan, UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });

        // Quality
        QualitySettings.SetQualityLevel(2, true); // High
        QualitySettings.vSyncCount = 1;

        // Icons & Splash
        // PlayerSettings.SplashScreen.show = false; // Pro only
    }

    private static string GetVersionFromGit()
    {
        try
        {
            var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "describe --tags --always --dirty",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            process.Start();
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();

            if (!string.IsNullOrEmpty(output))
                return output.TrimStart('v');
        }
        catch { }
        return "1.0.0";
    }

    private static int GetVersionCode()
    {
        // Generate version code from git commit count
        try
        {
            var process = new System.Diagnostics.Process
            {
                StartInfo = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = "git",
                    Arguments = "rev-list --count HEAD",
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                }
            };
            process.Start();
            string output = process.StandardOutput.ReadToEnd().Trim();
            process.WaitForExit();

            if (int.TryParse(output, out int count))
                return count;
        }
        catch { }
        return 1;
    }

    // ==========================================
    // BUILD METHODS (llamados desde CI)
    // ==========================================

    public static void BuildWindows()
    {
        Debug.Log("[CIBuild] Building Windows...");
        ApplyCommonSettings();

        var options = GetBaseOptions(BuildTarget.StandaloneWindows64);
        options.locationPathName = Path.Combine(BuildPath, "Windows", $"{ProjectName}.exe");

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "Windows");
    }

    public static void BuildLinux()
    {
        Debug.Log("[CIBuild] Building Linux...");
        ApplyCommonSettings();

        var options = GetBaseOptions(BuildTarget.StandaloneLinux64);
        options.locationPathName = Path.Combine(BuildPath, "Linux", ProjectName);

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "Linux");
    }

    public static void BuildMacOS()
    {
        Debug.Log("[CIBuild] Building macOS...");
        ApplyCommonSettings();

        var options = GetBaseOptions(BuildTarget.StandaloneOSX);
        options.locationPathName = Path.Combine(BuildPath, "macOS", $"{ProjectName}.app");

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "macOS");
    }

    public static void BuildAndroid()
    {
        Debug.Log("[CIBuild] Building Android (APK)...");
        ApplyCommonSettings();

        // Configure keystore from environment
        ConfigureAndroidKeystore();

        var options = GetBaseOptions(BuildTarget.Android);
        options.locationPathName = Path.Combine(BuildPath, "Android", $"{ProjectName}.apk");

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "Android (APK)");
    }

    public static void BuildAndroidAAB()
    {
        Debug.Log("[CIBuild] Building Android (AAB)...");
        ApplyCommonSettings();

        ConfigureAndroidKeystore();

        EditorUserBuildSettings.buildAppBundle = true;

        var options = GetBaseOptions(BuildTarget.Android);
        options.locationPathName = Path.Combine(BuildPath, "Android", $"{ProjectName}.aab");

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "Android (AAB)");

        EditorUserBuildSettings.buildAppBundle = false;
    }

    private static void ConfigureAndroidKeystore()
    {
        string keystoreBase64 = System.Environment.GetEnvironmentVariable("KEYSTORE_BASE64");
        string keystorePass = System.Environment.GetEnvironmentVariable("KEYSTORE_PASSWORD");
        string keyAlias = System.Environment.GetEnvironmentVariable("KEY_ALIAS");
        string keyPass = System.Environment.GetEnvironmentVariable("KEY_PASSWORD");

        if (!string.IsNullOrEmpty(keystoreBase64) && !string.IsNullOrEmpty(keystorePass))
        {
            byte[] keystoreBytes = System.Convert.FromBase64String(keystoreBase64);
            string keystorePath = Path.Combine(Application.temporaryCachePath, "release.keystore");
            File.WriteAllBytes(keystorePath, keystoreBytes);

            PlayerSettings.Android.keystoreName = keystorePath;
            PlayerSettings.Android.keystorePass = keystorePass;
            PlayerSettings.Android.keyaliasName = keyAlias ?? "release";
            PlayerSettings.Android.keyaliasPass = keyPass ?? keystorePass;

            Debug.Log("[CIBuild] Android keystore configured from environment");
        }
        else
        {
            Debug.LogWarning("[CIBuild] No Android keystore configured - building unsigned");
        }
    }

    public static void BuildWebGL()
    {
        Debug.Log("[CIBuild] Building WebGL...");
        ApplyCommonSettings();

        var options = GetBaseOptions(BuildTarget.WebGL);
        options.locationPathName = Path.Combine(BuildPath, "WebGL");

        // WebGL specific settings
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.WebGL.dataCaching = true;
        PlayerSettings.WebGL.emscriptenArgs = "-s WASM=1 -s ALLOW_MEMORY_GROWTH=1 -s INITIAL_MEMORY=256MB";

        var report = BuildPipeline.BuildPlayer(options);
        HandleBuildReport(report, "WebGL");

        // Generate index.html with version
        GenerateWebGLIndex();
    }

    private static void GenerateWebGLIndex()
    {
        string indexPath = Path.Combine(BuildPath, "WebGL", "index.html");
        if (File.Exists(indexPath))
        {
            string content = File.ReadAllText(indexPath);
            content = content.Replace("{{VERSION}}", GetVersionFromGit());
            content = content.Replace("{{BUILD_DATE}}", System.DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"));
            File.WriteAllText(indexPath, content);
        }
    }

    // ==========================================
    // LINT & VALIDATION
    // ==========================================

    public static void RunLint()
    {
        Debug.Log("[CIBuild] Running lint checks...");

        bool hasErrors = false;

        // Check for missing scripts
        hasErrors |= CheckMissingScripts();

        // Check for compiler errors
        hasErrors |= CheckCompilerErrors();

        // Check scene references
        hasErrors |= CheckSceneReferences();

        // Check prefab overrides
        hasErrors |= CheckPrefabOverrides();

        if (hasErrors)
        {
            Debug.LogError("[CIBuild] Lint failed!");
            EditorApplication.Exit(1);
        }
        else
        {
            Debug.Log("[CIBuild] Lint passed!");
        }
    }

    private static bool CheckMissingScripts()
    {
        bool hasErrors = false;
        var allObjects = Resources.FindObjectsOfTypeAll<GameObject>();

        foreach (var obj in allObjects)
        {
            var components = obj.GetComponents<Component>();
            foreach (var comp in components)
            {
                if (comp == null)
                {
                    Debug.LogError($"[Lint] Missing script on: {GetObjectPath(obj)}");
                    hasErrors = true;
                }
            }
        }

        return hasErrors;
    }

    private static bool CheckCompilerErrors()
    {
        // Unity will fail build if there are compiler errors
        // This is just a placeholder for additional checks
        return false;
    }

    private static bool CheckSceneReferences()
    {
        bool hasErrors = false;

        foreach (var scene in EditorBuildSettings.scenes)
        {
            if (!scene.enabled) continue;

            string scenePath = scene.path;
            if (!File.Exists(scenePath))
            {
                Debug.LogError($"[Lint] Scene in build settings not found: {scenePath}");
                hasErrors = true;
            }
        }

        return hasErrors;
    }

    private static bool CheckPrefabOverrides()
    {
        // Check for prefabs with unwanted overrides
        // Placeholder for custom logic
        return false;
    }

    private static string GetObjectPath(GameObject obj)
    {
        string path = obj.name;
        Transform current = obj.transform.parent;
        while (current != null)
        {
            path = current.name + "/" + path;
            current = current.parent;
        }
        return path;
    }

    // ==========================================
    // BUILD REPORT HANDLING
    // ==========================================

    private static void HandleBuildReport(BuildReport report, string platformName)
    {
        if (report.summary.result == BuildResult.Succeeded)
        {
            Debug.Log($"[CIBuild] {platformName} build succeeded!");
            Debug.Log($"[CIBuild] Output: {report.summary.outputPath}");
            Debug.Log($"[CIBuild] Size: {report.summary.totalSize / (1024 * 1024):F2} MB");
            Debug.Log($"[CIBuild] Time: {report.summary.totalTime}");

            // Write build info
            WriteBuildInfo(report, platformName);
        }
        else
        {
            Debug.LogError($"[CIBuild] {platformName} build failed!");
            foreach (var step in report.steps)
            {
                foreach (var msg in step.messages)
                {
                    if (msg.type == LogType.Error)
                        Debug.LogError($"[CIBuild] {msg.content}");
                }
            }
            EditorApplication.Exit(1);
        }
    }

    private static void WriteBuildInfo(BuildReport report, string platformName)
    {
        string infoPath = Path.Combine(Path.GetDirectoryName(report.summary.outputPath), "build_info.json");
        var info = new
        {
            platform = platformName,
            version = GetVersionFromGit(),
            buildDate = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ"),
            unityVersion = Application.unityVersion,
            sizeBytes = report.summary.totalSize,
            buildTimeSeconds = report.summary.totalTime.TotalSeconds,
            scenes = report.summary.scenesIncluded,
            warnings = report.summary.warnings,
            errors = report.summary.errors
        };

        string json = JsonUtility.ToJson(info, true);
        File.WriteAllText(infoPath, json);
        Debug.Log($"[CIBuild] Build info written to: {infoPath}");
    }

    // ==========================================
    // INTERFACE IMPLEMENTATIONS
    // ==========================================

    public int callbackOrder => 0;

    public void OnPreprocessBuild(BuildReport report)
    {
        Debug.Log($"[CIBuild] Pre-build: {report.summary.platform}");
        ApplyCommonSettings();
    }

    public void OnPostprocessBuild(BuildReport report)
    {
        Debug.Log($"[CIBuild] Post-build: {report.summary.platform} - {report.summary.result}");

        if (report.summary.result == BuildResult.Succeeded)
        {
            // Post-process builds
            PostProcessBuild(report);
        }
    }

    private static void PostProcessBuild(BuildReport report)
    {
        var target = report.summary.platform;

        switch (target)
        {
            case BuildTarget.StandaloneWindows64:
                PostProcessWindows(report);
                break;
            case BuildTarget.Android:
                PostProcessAndroid(report);
                break;
            case BuildTarget.WebGL:
                PostProcessWebGL(report);
                break;
        }
    }

    private static void PostProcessWindows(BuildReport report)
    {
        // Could create installer, zip, etc.
        string buildDir = Path.GetDirectoryName(report.summary.outputPath);
        Debug.Log($"[CIBuild] Windows build ready at: {buildDir}");
    }

    private static void PostProcessAndroid(BuildReport report)
    {
        if (EditorUserBuildSettings.buildAppBundle)
        {
            Debug.Log($"[CIBuild] AAB ready for Play Store: {report.summary.outputPath}");
        }
        else
        {
            Debug.Log($"[CIBuild] APK ready for sideload: {report.summary.outputPath}");
        }
    }

    private static void PostProcessWebGL(BuildReport report)
    {
        string buildDir = report.summary.outputPath;

        // Ensure .htaccess for compression
        string htaccess = Path.Combine(buildDir, ".htaccess");
        if (!File.Exists(htaccess))
        {
            File.WriteAllText(htaccess, @"
<IfModule mod_mime.c>
    AddEncoding gzip .gz
    AddEncoding br .br
</IfModule>

<IfModule mod_headers.c>
    Header set Cache-Control ""public, max-age=31536000""
</IfModule>
");
        }

        Debug.Log($"[CIBuild] WebGL build ready at: {buildDir}");
    }
}

// ==========================================
// MENU ITEMS PARA BUILD LOCAL
// ==========================================
public class CIBuildMenu
{
    [MenuItem("Tools/LA Crimes/Build/Windows")]
    public static void BuildWindowsMenu() => CIBuild.BuildWindows();

    [MenuItem("Tools/LA Crimes/Build/Linux")]
    public static void BuildLinuxMenu() => CIBuild.BuildLinux();

    [MenuItem("Tools/LA Crimes/Build/macOS")]
    public static void BuildMacOSMenu() => CIBuild.BuildMacOS();

    [MenuItem("Tools/LA Crimes/Build/Android (APK)")]
    public static void BuildAndroidMenu() => CIBuild.BuildAndroid();

    [MenuItem("Tools/LA Crimes/Build/Android (AAB)")]
    public static void BuildAndroidAABMenu() => CIBuild.BuildAndroidAAB();

    [MenuItem("Tools/LA Crimes/Build/WebGL")]
    public static void BuildWebGLMenu() => CIBuild.BuildWebGL();

    [MenuItem("Tools/LA Crimes/Build/All Platforms")]
    public static void BuildAllMenu()
    {
        CIBuild.BuildWindows();
        CIBuild.BuildLinux();
        CIBuild.BuildMacOS();
        CIBuild.BuildAndroidAAB();
        CIBuild.BuildWebGL();
    }

    [MenuItem("Tools/LA Crimes/Run Lint")]
    public static void RunLintMenu() => CIBuild.RunLint();
}
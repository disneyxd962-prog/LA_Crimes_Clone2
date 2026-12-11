using UnityEngine;
using System.Collections;

/// <summary>
/// Sistema de tiempo del día estilo GTA: ciclo día/noche, posición del sol, iluminación, sombras, eventos programados.
/// </summary>
public class TimeOfDaySystem : MonoBehaviour
{
    public static TimeOfDaySystem Instance { get; private set; }

    [Header("Time Settings")]
    public float DayDurationMinutes = 24f; // Real minutes for full 24h cycle
    public float StartHour = 12f;
    public bool AutoCycle = true;

    [Header("Sun & Lighting")]
    public Light SunLight;
    public Light MoonLight;
    public Transform SunTransform;
    public Transform MoonTransform;
    public Gradient SkyColorGradient;
    public Gradient EquatorColorGradient;
    public Gradient GroundColorGradient;
    public AnimationCurve SunIntensityCurve;
    public AnimationCurve MoonIntensityCurve;
    public AnimationCurve ShadowStrengthCurve;

    [Header("Fog")]
    public bool UseFog = true;
    public Gradient FogColorGradient;
    public AnimationCurve FogDensityCurve;
    public float FogStartDistance = 0f;
    public float FogEndDistance = 1000f;

    [Header("Reflection")]
    public ReflectionProbe SkyReflectionProbe;
    public float ReflectionUpdateInterval = 60f;

    [Header("Time Events")]
    public TimeEvent[] ScheduledEvents;

    // State
    public float CurrentTime { get; private set; } // 0-24
    public int CurrentHour => Mathf.FloorToInt(CurrentTime);
    public int CurrentMinute => Mathf.FloorToInt((CurrentTime - CurrentHour) * 60);
    public bool IsDay => CurrentTime >= 6f && CurrentTime < 20f;
    public bool IsNight => !IsDay;
    public float TimeOfDay01 => CurrentTime / 24f;

    private float _secondsPerGameHour;
    private float _reflectionTimer;
    private Material _skyboxMaterial;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        _secondsPerGameHour = (DayDurationMinutes * 60f) / 24f;
        CurrentTime = StartHour;

        _skyboxMaterial = RenderSettings.skybox;
    }

    private void Start()
    {
        UpdateLighting();
        StartCoroutine(CheckEvents());
    }

    public void StartCycle()
    {
        AutoCycle = true;
    }

    public void StopCycle()
    {
        AutoCycle = false;
    }

    public void SetTime(float hour)
    {
        CurrentTime = Mathf.Repeat(hour, 24f);
        UpdateLighting();
    }

    public void AddTime(float hours)
    {
        CurrentTime = Mathf.Repeat(CurrentTime + hours, 24f);
        UpdateLighting();
    }

    private void Update()
    {
        if (!AutoCycle) return;

        CurrentTime += (Time.deltaTime / _secondsPerGameHour);
        if (CurrentTime >= 24f) CurrentTime -= 24f;

        UpdateLighting();
        UpdateReflectionProbe();
    }

    private void UpdateLighting()
    {
        float t = TimeOfDay01;

        // Sun position
        float sunAngle = t * 360f - 90f; // 0 = midnight, 90 = sunrise, 180 = noon, 270 = sunset
        if (SunTransform != null)
        {
            SunTransform.rotation = Quaternion.Euler(sunAngle, 170f, 0f);
        }

        // Moon position (opposite)
        if (MoonTransform != null)
        {
            MoonTransform.rotation = Quaternion.Euler(sunAngle + 180f, -170f, 0f);
        }

        // Light intensities
        if (SunLight != null)
        {
            SunLight.intensity = SunIntensityCurve.Evaluate(t);
            SunLight.color = SkyColorGradient.Evaluate(t);
        }

        if (MoonLight != null)
        {
            MoonLight.intensity = MoonIntensityCurve.Evaluate(t);
        }

        // Skybox
        if (_skyboxMaterial != null)
        {
            _skyboxMaterial.SetColor("_SkyTint", SkyColorGradient.Evaluate(t));
            _skyboxMaterial.SetColor("_GroundColor", GroundColorGradient.Evaluate(t));
            _skyboxMaterial.SetFloat("_Exposure", SunIntensityCurve.Evaluate(t) * 1.5f);
        }

        // RenderSettings
        RenderSettings.ambientLight = SkyColorGradient.Evaluate(t) * 0.3f;
        RenderSettings.ambientEquatorColor = EquatorColorGradient.Evaluate(t);

        // Fog
        if (UseFog)
        {
            RenderSettings.fog = true;
            RenderSettings.fogColor = FogColorGradient.Evaluate(t);
            RenderSettings.fogDensity = FogDensityCurve.Evaluate(t);
            RenderSettings.fogStartDistance = FogStartDistance;
            RenderSettings.fogEndDistance = FogEndDistance;
        }

        // Shadows
        if (SunLight != null)
        {
            SunLight.shadowStrength = ShadowStrengthCurve.Evaluate(t);
        }
    }

    private void UpdateReflectionProbe()
    {
        _reflectionTimer += Time.deltaTime;
        if (_reflectionTimer >= ReflectionUpdateInterval && SkyReflectionProbe != null)
        {
            SkyReflectionProbe.RenderProbe();
            _reflectionTimer = 0f;
        }
    }

    private IEnumerator CheckEvents()
    {
        while (true)
        {
            yield return new WaitForSeconds(10f); // Check every 10 seconds

            foreach (var evt in ScheduledEvents)
            {
                if (!evt.Triggered && Mathf.Abs(CurrentTime - evt.Hour) < 0.05f) // Within ~3 minutes
                {
                    evt.Triggered = true;
                    TriggerEvent(evt);
                }

                // Reset triggered flag next day
                if (evt.Triggered && CurrentTime < evt.Hour)
                {
                    evt.Triggered = false;
                }
            }
        }
    }

    private void TriggerEvent(TimeEvent evt)
    {
        switch (evt.Type)
        {
            case TimeEventType.TrafficDensityChange:
                TrafficSystem.Instance?.SetTrafficDensity(evt.FloatValue);
                break;
            case TimeEventType.PedestrianDensityChange:
                PedestrianSpawner.Instance?.SetDensity(evt.FloatValue);
                break;
            case TimeEventType.GangActivity:
                GangSystem.Instance?.SetActivityLevel(evt.IntValue);
                break;
            case TimeEventType.StoreOpenClose:
                StoreSystem.Instance?.SetOpenState(evt.BoolValue);
                break;
            case TimeEventType.WeatherChange:
                WeatherSystem.Instance?.ForceWeather(evt.WeatherType, evt.FloatValue);
                break;
            case TimeEventType.ScriptedEvent:
                // Custom event
                break;
        }

        Debug.Log($"[TimeOfDay] Event triggered: {evt.Name} at {CurrentHour}:{CurrentMinute:00}");
    }

    public string GetTimeString(bool use24Hour = true)
    {
        if (use24Hour)
        {
            return $"{CurrentHour:00}:{CurrentMinute:00}";
        }
        else
        {
            int hour12 = CurrentHour % 12;
            if (hour12 == 0) hour12 = 12;
            string ampm = CurrentHour < 12 ? "AM" : "PM";
            return $"{hour12}:{CurrentMinute:00} {ampm}";
        }
    }

    public float GetTimeUntil(float targetHour)
    {
        float diff = targetHour - CurrentTime;
        if (diff < 0) diff += 24f;
        return diff;
    }

    private void OnValidate()
    {
        if (SunLight != null)
        {
            SunIntensityCurve = new AnimationCurve(
                new Keyframe(0, 0),      // Midnight
                new Keyframe(0.25f, 0),  // 6am
                new Keyframe(0.5f, 1),   // Noon
                new Keyframe(0.75f, 0),  // 6pm
                new Keyframe(1, 0)       // Midnight
            );
        }
    }
}

[System.Serializable]
public class TimeEvent
{
    public string Name;
    public TimeEventType Type;
    public float Hour; // 0-24
    public bool Triggered;
    public float FloatValue;
    public int IntValue;
    public bool BoolValue;
    public WeatherType WeatherType;
}

public enum TimeEventType
{
    TrafficDensityChange,
    PedestrianDensityChange,
    GangActivity,
    StoreOpenClose,
    WeatherChange,
    ScriptedEvent
}

// Extension for TrafficSystem
public static class TrafficSystemExtensions
{
    public static void SetTrafficDensity(this TrafficSystem system, float density)
    {
        // system.MaxVehicles = Mathf.RoundToInt(30 * density);
    }
}

// Placeholder systems
public class PedestrianSpawner : MonoBehaviour
{
    public static PedestrianSpawner Instance { get; private set; }
    public void SetDensity(float density) { }
    private void Awake() => Instance = this;
}

public class GangSystem : MonoBehaviour
{
    public static GangSystem Instance { get; private set; }
    public void SetActivityLevel(int level) { }
    private void Awake() => Instance = this;
}

public class StoreSystem : MonoBehaviour
{
    public static StoreSystem Instance { get; private set; }
    public void SetOpenState(bool open) { }
    private void Awake() => Instance = this;
}
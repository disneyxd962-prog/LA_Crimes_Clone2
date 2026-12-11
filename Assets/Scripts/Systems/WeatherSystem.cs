using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Sistema de clima estilo GTA: tipos de clima, transiciones, efectos visuales, impacto en gameplay.
/// </summary>
public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance { get; private set; }

    [Header("Weather Types")]
    public WeatherData[] WeatherTypes;

    [Header("Transition")]
    public float TransitionDuration = 30f; // seconds
    public AnimationCurve TransitionCurve;

    [Header("Visual Effects")]
    public ParticleSystem RainParticles;
    public ParticleSystem SnowParticles;
    public ParticleSystem FogParticles;
    public ParticleSystem DustParticles;
    public AudioSource AmbientAudioSource;
    public AudioClip[] RainSounds;
    public AudioClip[] ThunderSounds;
    public AudioClip[] WindSounds;

    [Header("Lighting Effects")]
    public Light SunLight;
    public Material SkyboxMaterial;
    public float WetnessDryTime = 300f; // 5 minutes to dry

    [Header("Gameplay Effects")]
    public float RainTractionReduction = 0.7f;
    public float SnowTractionReduction = 0.4f;
    public float FogVisibilityReduction = 0.5f;

    // State
    public WeatherType CurrentWeather { get; private set; } = WeatherType.Clear;
    public WeatherType TargetWeather { get; private set; } = WeatherType.Clear;
    public float TransitionProgress { get; private set; } = 1f;
    public float CurrentWetness { get; private set; } = 0f;

    private WeatherData _currentData;
    private WeatherData _targetData;
    private Coroutine _transitionRoutine;
    private float _thunderTimer;
    private float _nextWeatherChangeTime;
    private List<WeatherForecast> _forecast = new List<WeatherForecast>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        InitializeWeatherData();
        GenerateForecast();
    }

    private void Start()
    {
        SetWeather(WeatherType.Clear, true);
    }

    private void InitializeWeatherData()
    {
        if (WeatherTypes.Length == 0)
        {
            // Create default weather data
            WeatherTypes = new WeatherData[(int)WeatherType.Count];
            for (int i = 0; i < WeatherTypes.Length; i++)
            {
                WeatherTypes[i] = CreateDefaultWeather((WeatherType)i);
            }
        }

        // Build lookup
        foreach (var data in WeatherTypes)
        {
            // Store in dictionary if needed
        }
    }

    private WeatherData CreateDefaultWeather(WeatherType type)
    {
        var data = new WeatherData { Type = type };

        switch (type)
        {
            case WeatherType.Clear:
                data.SkyTint = new Color(0.4f, 0.6f, 0.9f);
                data.FogColor = new Color(0.6f, 0.7f, 0.85f);
                data.FogDensity = 0.001f;
                data.SunIntensity = 1f;
                data.AmbientIntensity = 1f;
                data.WetnessRate = 0f;
                data.TractionMultiplier = 1f;
                data.VisibilityMultiplier = 1f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Normal;
                data.VehicleBehavior = VehicleWeatherBehavior.Normal;
                break;

            case WeatherType.Cloudy:
                data.SkyTint = new Color(0.5f, 0.5f, 0.55f);
                data.FogColor = new Color(0.6f, 0.6f, 0.65f);
                data.FogDensity = 0.002f;
                data.SunIntensity = 0.6f;
                data.AmbientIntensity = 0.8f;
                data.WetnessRate = 0f;
                data.TractionMultiplier = 1f;
                data.VisibilityMultiplier = 0.9f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Normal;
                data.VehicleBehavior = VehicleWeatherBehavior.Normal;
                break;

            case WeatherType.Rain:
                data.SkyTint = new Color(0.3f, 0.3f, 0.35f);
                data.FogColor = new Color(0.4f, 0.4f, 0.45f);
                data.FogDensity = 0.005f;
                data.SunIntensity = 0.3f;
                data.AmbientIntensity = 0.5f;
                data.WetnessRate = 0.01f;
                data.TractionMultiplier = 0.7f;
                data.VisibilityMultiplier = 0.7f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.SeekShelter;
                data.VehicleBehavior = VehicleWeatherBehavior.ReducedTraction;
                data.ParticleSystem = "Rain";
                data.AmbientSound = "Rain";
                break;

            case WeatherType.Thunderstorm:
                data.SkyTint = new Color(0.2f, 0.2f, 0.25f);
                data.FogColor = new Color(0.3f, 0.3f, 0.35f);
                data.FogDensity = 0.008f;
                data.SunIntensity = 0.2f;
                data.AmbientIntensity = 0.4f;
                data.WetnessRate = 0.015f;
                data.TractionMultiplier = 0.6f;
                data.VisibilityMultiplier = 0.6f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Panic;
                data.VehicleBehavior = VehicleWeatherBehavior.ReducedTraction;
                data.ParticleSystem = "Rain";
                data.AmbientSound = "Thunderstorm";
                data.HasLightning = true;
                data.LightningInterval = 5f;
                break;

            case WeatherType.Fog:
                data.SkyTint = new Color(0.5f, 0.5f, 0.5f);
                data.FogColor = new Color(0.7f, 0.7f, 0.7f);
                data.FogDensity = 0.02f;
                data.SunIntensity = 0.4f;
                data.AmbientIntensity = 0.6f;
                data.WetnessRate = 0.002f;
                data.TractionMultiplier = 0.9f;
                data.VisibilityMultiplier = 0.4f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Cautious;
                data.VehicleBehavior = VehicleWeatherBehavior.Cautious;
                data.ParticleSystem = "Fog";
                break;

            case WeatherType.Smog:
                data.SkyTint = new Color(0.4f, 0.35f, 0.3f);
                data.FogColor = new Color(0.5f, 0.45f, 0.4f);
                data.FogDensity = 0.015f;
                data.SunIntensity = 0.5f;
                data.AmbientIntensity = 0.7f;
                data.WetnessRate = 0f;
                data.TractionMultiplier = 0.95f;
                data.VisibilityMultiplier = 0.5f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Normal;
                data.VehicleBehavior = VehicleWeatherBehavior.Normal;
                data.ParticleSystem = "Dust";
                break;

            case WeatherType.Snow:
                data.SkyTint = new Color(0.6f, 0.6f, 0.7f);
                data.FogColor = new Color(0.8f, 0.8f, 0.9f);
                data.FogDensity = 0.01f;
                data.SunIntensity = 0.5f;
                data.AmbientIntensity = 0.7f;
                data.WetnessRate = 0.005f;
                data.TractionMultiplier = 0.4f;
                data.VisibilityMultiplier = 0.7f;
                data.PedestrianBehavior = PedestrianWeatherBehavior.Cautious;
                data.VehicleBehavior = VehicleWeatherBehavior.ReducedTraction;
                data.ParticleSystem = "Snow";
                break;
        }

        return data;
    }

    private void Update()
    {
        UpdateTransition();
        UpdateWeatherEffects();
        UpdateWetness();
        CheckRandomWeatherChange();
    }

    private void UpdateTransition()
    {
        if (TransitionProgress < 1f)
        {
            TransitionProgress += Time.deltaTime / TransitionDuration;
            TransitionProgress = Mathf.Clamp01(TransitionProgress);

            float t = TransitionCurve.Evaluate(TransitionProgress);
            BlendWeather(_currentData, _targetData, t);

            if (TransitionProgress >= 1f)
            {
                CurrentWeather = TargetWeather;
                _currentData = _targetData;
                OnWeatherChanged();
            }
        }
    }

    private void BlendWeather(WeatherData from, WeatherData to, float t)
    {
        if (SunLight != null)
        {
            SunLight.intensity = Mathf.Lerp(from.SunIntensity, to.SunIntensity, t);
        }

        if (SkyboxMaterial != null)
        {
            Color skyTint = Color.Lerp(from.SkyTint, to.SkyTint, t);
            SkyboxMaterial.SetColor("_SkyTint", skyTint);
        }

        RenderSettings.fogColor = Color.Lerp(from.FogColor, to.FogColor, t);
        RenderSettings.fogDensity = Mathf.Lerp(from.FogDensity, to.FogDensity, t);

        CurrentWetness = Mathf.Lerp(from.WetnessRate * 100f, to.WetnessRate * 100f, t);
    }

    private void UpdateWeatherEffects()
    {
        if (_currentData == null) return;

        // Particles
        UpdateParticleSystem(_currentData.ParticleSystem, _currentData.Intensity);

        // Audio
        UpdateAmbientSound(_currentData.AmbientSound);

        // Lightning
        if (_currentData.HasLightning)
        {
            _thunderTimer -= Time.deltaTime;
            if (_thunderTimer <= 0)
            {
                TriggerLightning();
                _thunderTimer = _currentData.LightningInterval + Random.Range(-2f, 2f);
            }
        }
    }

    private void UpdateParticleSystem(string systemName, float intensity)
    {
        // Enable/disable particle systems based on weather
        if (RainParticles != null)
        {
            var emission = RainParticles.emission;
            emission.enabled = systemName == "Rain";
            if (emission.enabled)
            {
                emission.rateOverTime = intensity * 1000f;
            }
        }

        if (SnowParticles != null)
        {
            var emission = SnowParticles.emission;
            emission.enabled = systemName == "Snow";
            if (emission.enabled)
            {
                emission.rateOverTime = intensity * 500f;
            }
        }

        if (FogParticles != null)
        {
            var emission = FogParticles.emission;
            emission.enabled = systemName == "Fog";
        }

        if (DustParticles != null)
        {
            var emission = DustParticles.emission;
            emission.enabled = systemName == "Dust";
        }
    }

    private void UpdateAmbientSound(string soundName)
    {
        if (AmbientAudioSource == null) return;

        AudioClip targetClip = null;
        switch (soundName)
        {
            case "Rain": targetClip = RainSounds.Length > 0 ? RainSounds[0] : null; break;
            case "Thunderstorm": targetClip = ThunderSounds.Length > 0 ? ThunderSounds[0] : null; break;
            case "Wind": targetClip = WindSounds.Length > 0 ? WindSounds[0] : null; break;
        }

        if (targetClip != null && AmbientAudioSource.clip != targetClip)
        {
            AmbientAudioSource.clip = targetClip;
            AmbientAudioSource.loop = true;
            AmbientAudioSource.Play();
        }
        else if (targetClip == null && AmbientAudioSource.isPlaying)
        {
            AmbientAudioSource.Stop();
        }
    }

    private void TriggerLightning()
    {
        // Flash screen
        StartCoroutine(LightningFlash());

        // Thunder sound
        if (ThunderSounds.Length > 0 && AmbientAudioSource != null)
        {
            AmbientAudioSource.PlayOneShot(ThunderSounds[Random.Range(0, ThunderSounds.Length)]);
        }
    }

    private IEnumerator LightningFlash()
    {
        if (SunLight == null) yield break;

        float originalIntensity = SunLight.intensity;
        SunLight.intensity = originalIntensity + 2f;
        yield return new WaitForSeconds(0.05f);
        SunLight.intensity = originalIntensity;
        yield return new WaitForSeconds(0.1f);
        SunLight.intensity = originalIntensity + 1f;
        yield return new WaitForSeconds(0.05f);
        SunLight.intensity = originalIntensity;
    }

    private void UpdateWetness()
    {
        if (_currentData == null) return;

        float targetWetness = _currentData.WetnessRate > 0 ? 1f : 0f;
        CurrentWetness = Mathf.MoveTowards(CurrentWetness, targetWetness, Time.deltaTime / WetnessDryTime);

        // Update shader wetness
        Shader.SetGlobalFloat("_GlobalWetness", CurrentWetness);
    }

    private void CheckRandomWeatherChange()
    {
        if (Time.time > _nextWeatherChangeTime && CurrentWeather == WeatherType.Clear)
        {
            // 10% chance per hour to change weather
            if (Random.value < 0.1f * Time.deltaTime / 3600f)
            {
                ChangeToRandomWeather();
            }
        }
    }

    public void SetWeather(WeatherType weather, bool instant = false)
    {
        if (weather == CurrentWeather && TransitionProgress >= 1f) return;

        TargetWeather = weather;
        _targetData = GetWeatherData(weather);

        if (instant)
        {
            TransitionProgress = 1f;
            CurrentWeather = weather;
            _currentData = _targetData;
            BlendWeather(_currentData, _currentData, 1f);
            OnWeatherChanged();
        }
        else
        {
            TransitionProgress = 0f;
        }

        _nextWeatherChangeTime = Time.time + Random.Range(1800f, 7200f); // 30min - 2hours
    }

    public void ForceWeather(WeatherType weather, float duration)
    {
        SetWeather(weather);
        StartCoroutine(ForceWeatherRoutine(duration));
    }

    private IEnumerator ForceWeatherRoutine(float duration)
    {
        yield return new WaitForSeconds(duration);
        // Return to natural cycle
        ChangeToRandomWeather();
    }

    public void ChangeToRandomWeather()
    {
        // Weighted random based on location/season
        float rand = Random.value;
        WeatherType newWeather;

        if (rand < 0.5f) newWeather = WeatherType.Clear;
        else if (rand < 0.7f) newWeather = WeatherType.Cloudy;
        else if (rand < 0.85f) newWeather = WeatherType.Rain;
        else if (rand < 0.92f) newWeather = WeatherType.Fog;
        else if (rand < 0.97f) newWeather = WeatherType.Smog;
        else newWeather = WeatherType.Thunderstorm;

        SetWeather(newWeather);
    }

    private WeatherData GetWeatherData(WeatherType type)
    {
        foreach (var data in WeatherTypes)
        {
            if (data.Type == type) return data;
        }
        return CreateDefaultWeather(type);
    }

    private void OnWeatherChanged()
    {
        // Notify systems
        TrafficSystem.Instance?.OnWeatherChanged(CurrentWeather);
        PedestrianSpawner.Instance?.OnWeatherChanged(CurrentWeather);

        // Update minimap visibility
        MinimapController.Instance?.SetWeatherVisibility(_currentData.VisibilityMultiplier);
    }

    public float GetTractionMultiplier() => _currentData?.TractionMultiplier ?? 1f;
    public float GetVisibilityMultiplier() => _currentData?.VisibilityMultiplier ?? 1f;
    public PedestrianWeatherBehavior GetPedestrianBehavior() => _currentData?.PedestrianBehavior ?? PedestrianWeatherBehavior.Normal;
    public VehicleWeatherBehavior GetVehicleBehavior() => _currentData?.VehicleBehavior ?? VehicleWeatherBehavior.Normal;

    private void GenerateForecast()
    {
        _forecast.Clear();
        WeatherType current = CurrentWeather;

        for (int i = 0; i < 7; i++) // 7 day forecast
        {
            // Simple forecast logic
            if (Random.value < 0.3f)
            {
                current = (WeatherType)Random.Range(0, (int)WeatherType.Count);
            }

            _forecast.Add(new WeatherForecast
            {
                Day = i,
                Weather = current,
                MinTemp = Random.Range(10, 25),
                MaxTemp = Random.Range(25, 35),
                PrecipitationChance = current == WeatherType.Rain || current == WeatherType.Thunderstorm ? Random.Range(60, 100) : Random.Range(0, 30)
            });
        }
    }

    public List<WeatherForecast> GetForecast() => _forecast;
}

[System.Serializable]
public class WeatherData
{
    public WeatherType Type;
    public Color SkyTint;
    public Color FogColor;
    public float FogDensity;
    public float SunIntensity;
    public float AmbientIntensity;
    public float WetnessRate;
    public float TractionMultiplier;
    public float VisibilityMultiplier;
    public PedestrianWeatherBehavior PedestrianBehavior;
    public VehicleWeatherBehavior VehicleBehavior;
    public string ParticleSystem;
    public string AmbientSound;
    public bool HasLightning;
    public float LightningInterval;
    public float Intensity = 1f;
}

[System.Serializable]
public class WeatherForecast
{
    public int Day;
    public WeatherType Weather;
    public int MinTemp;
    public int MaxTemp;
    public int PrecipitationChance;
}

public enum WeatherType
{
    Clear,
    Cloudy,
    Rain,
    Thunderstorm,
    Fog,
    Smog,
    Snow,
    Count
}

public enum PedestrianWeatherBehavior
{
    Normal,
    SeekShelter,
    Panic,
    Cautious
}

public enum VehicleWeatherBehavior
{
    Normal,
    ReducedTraction,
    Cautious
}

// Extension for MinimapController
public static class MinimapExtensions
{
    public static void SetWeatherVisibility(this MinimapController minimap, float visibility)
    {
        // minimap.MaxZoom *= visibility;
    }
}

// Extension for TrafficSystem
public static class TrafficSystemWeatherExtensions
{
    public static void OnWeatherChanged(this TrafficSystem system, WeatherType weather)
    {
        // Adjust traffic behavior
    }
}
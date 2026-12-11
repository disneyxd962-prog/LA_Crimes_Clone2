using UnityEngine;
using UnityEngine.Audio;
using System.Collections.Generic;

/// <summary>
/// Gestor de audio completo: música, SFX, voces, radio, mezcla dinámica, zonas de audio.
/// </summary>
public class AudioManager : MonoBehaviour
{
    public static AudioManager Instance { get; private set; }

    [Header("Mixer")]
    public AudioMixer MasterMixer;
    public AudioMixerGroup MusicGroup;
    public AudioMixerGroup SFXGroup;
    public AudioMixerGroup VoiceGroup;
    public AudioMixerGroup RadioGroup;
    public AudioMixerGroup AmbientGroup;

    [Header("Music")]
    public AudioClip[] MainMenuMusic;
    public AudioClip[] GameplayMusic;
    public AudioClip[] MissionMusic;
    public AudioClip[] ChaseMusic;
    public AudioClip[] WantedMusic;
    public float MusicCrossfadeTime = 2f;

    [Header("Radio Stations")]
    public RadioStation[] RadioStations;
    public int CurrentStationIndex = 0;

    [Header("Vehicle Audio")]
    public AudioClip[] EngineSounds;
    public AudioClip[] CrashSounds;
    public AudioClip[] HornSounds;
    public AudioClip SirenSound;

    [Header("Weapon Audio")]
    public WeaponAudioData[] WeaponSounds;

    [Header("Footsteps")]
    public FootstepData[] FootstepSounds;

    [Header("Impact Sounds")]
    public ImpactSoundData[] ImpactSounds;

    [Header("Voice Lines")]
    public VoiceLineData[] VoiceLines;

    // State
    private AudioSource _musicSourceA;
    private AudioSource _musicSourceB;
    private AudioSource _radioSource;
    private AudioSource _ambientSource;
    private bool _usingSourceA = true;
    private Coroutine _musicCrossfadeRoutine;
    private Dictionary<string, AudioClip> _sfxCache = new Dictionary<string, AudioClip>();
    private Dictionary<string, AudioClip[]> _sfxVariations = new Dictionary<string, AudioClip[]>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        SetupAudioSources();
        BuildSFXCache();
    }

    private void SetupAudioSources()
    {
        // Music sources (for crossfading)
        _musicSourceA = gameObject.AddComponent<AudioSource>();
        _musicSourceA.outputAudioMixerGroup = MusicGroup;
        _musicSourceA.loop = true;
        _musicSourceA.playOnAwake = false;
        _musicSourceA.spatialBlend = 0f;

        _musicSourceB = gameObject.AddComponent<AudioSource>();
        _musicSourceB.outputAudioMixerGroup = MusicGroup;
        _musicSourceB.loop = true;
        _musicSourceB.playOnAwake = false;
        _musicSourceB.spatialBlend = 0f;
        _musicSourceB.volume = 0f;

        // Radio
        _radioSource = gameObject.AddComponent<AudioSource>();
        _radioSource.outputAudioMixerGroup = RadioGroup;
        _radioSource.loop = true;
        _radioSource.playOnAwake = false;
        _radioSource.spatialBlend = 0f;

        // Ambient
        _ambientSource = gameObject.AddComponent<AudioSource>();
        _ambientSource.outputAudioMixerGroup = AmbientGroup;
        _ambientSource.loop = true;
        _ambientSource.playOnAwake = false;
        _ambientSource.spatialBlend = 0f;
    }

    private void BuildSFXCache()
    {
        // Weapon sounds
        foreach (var weapon in WeaponSounds)
        {
            _sfxCache[$"weapon_{weapon.WeaponName}_fire"] = weapon.FireSound;
            _sfxCache[$"weapon_{weapon.WeaponName}_reload"] = weapon.ReloadSound;
            _sfxCache[$"weapon_{weapon.WeaponName}_empty"] = weapon.EmptySound;
            if (weapon.FireVariations.Length > 0)
                _sfxVariations[$"weapon_{weapon.WeaponName}_fire"] = weapon.FireVariations;
        }

        // Footsteps
        foreach (var footstep in FootstepSounds)
        {
            _sfxVariations[$"footstep_{footstep.SurfaceType}"] = footstep.Clips;
        }

        // Impacts
        foreach (var impact in ImpactSounds)
        {
            _sfxVariations[$"impact_{impact.MaterialType}"] = impact.Clips;
        }

        // Voice lines
        foreach (var voice in VoiceLines)
        {
            _sfxVariations[$"voice_{voice.Category}"] = voice.Clips;
        }
    }

    // Music System
    public void PlayMusic(MusicType type, bool crossfade = true)
    {
        AudioClip[] playlist = GetPlaylist(type);
        if (playlist == null || playlist.Length == 0) return;

        AudioClip clip = playlist[Random.Range(0, playlist.Length)];
        PlayMusicClip(clip, crossfade);
    }

    public void PlayMusicClip(AudioClip clip, bool crossfade = true)
    {
        if (crossfade && _musicSourceA.isPlaying)
        {
            if (_musicCrossfadeRoutine != null) StopCoroutine(_musicCrossfadeRoutine);
            _musicCrossfadeRoutine = StartCoroutine(CrossfadeMusic(clip));
        }
        else
        {
            AudioSource activeSource = _usingSourceA ? _musicSourceA : _musicSourceB;
            activeSource.clip = clip;
            activeSource.Play();
        }
    }

    private IEnumerator CrossfadeMusic(AudioClip newClip)
    {
        AudioSource fromSource = _usingSourceA ? _musicSourceA : _musicSourceB;
        AudioSource toSource = _usingSourceA ? _musicSourceB : _musicSourceA;

        toSource.clip = newClip;
        toSource.volume = 0f;
        toSource.Play();

        float elapsed = 0f;
        while (elapsed < MusicCrossfadeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            float t = elapsed / MusicCrossfadeTime;
            fromSource.volume = Mathf.Lerp(1f, 0f, t);
            toSource.volume = Mathf.Lerp(0f, 1f, t);
            yield return null;
        }

        fromSource.Stop();
        fromSource.volume = 1f;
        _usingSourceA = !_usingSourceA;
    }

    public void StopMusic(float fadeTime = 1f)
    {
        if (_musicCrossfadeRoutine != null) StopCoroutine(_musicCrossfadeRoutine);
        StartCoroutine(FadeOutMusic(fadeTime));
    }

    private IEnumerator FadeOutMusic(float fadeTime)
    {
        AudioSource activeSource = _usingSourceA ? _musicSourceA : _musicSourceB;
        float startVolume = activeSource.volume;
        float elapsed = 0f;

        while (elapsed < fadeTime)
        {
            elapsed += Time.unscaledDeltaTime;
            activeSource.volume = Mathf.Lerp(startVolume, 0f, elapsed / fadeTime);
            yield return null;
        }

        activeSource.Stop();
        activeSource.volume = startVolume;
    }

    private AudioClip[] GetPlaylist(MusicType type)
    {
        return type switch
        {
            MusicType.MainMenu => MainMenuMusic,
            MusicType.Gameplay => GameplayMusic,
            MusicType.Mission => MissionMusic,
            MusicType.Chase => ChaseMusic,
            MusicType.Wanted => WantedMusic,
            _ => GameplayMusic
        };
    }

    // Radio System
    public void PlayRadioStation(int index)
    {
        if (index < 0 || index >= RadioStations.Length) return;

        CurrentStationIndex = index;
        var station = RadioStations[index];

        if (station.Playlist.Length > 0)
        {
            _radioSource.clip = station.Playlist[Random.Range(0, station.Playlist.Length)];
            _radioSource.Play();
        }
    }

    public void NextRadioStation()
    {
        PlayRadioStation((CurrentStationIndex + 1) % RadioStations.Length);
    }

    public void PreviousRadioStation()
    {
        PlayRadioStation((CurrentStationIndex - 1 + RadioStations.Length) % RadioStations.Length);
    }

    public void ToggleRadio(bool on)
    {
        if (on) _radioSource.Play();
        else _radioSource.Stop();
    }

    // SFX System
    public void PlaySFX(string name, Vector3 position, float volume = 1f, float pitch = 1f, float maxDistance = 50f)
    {
        if (!_sfxVariations.TryGetValue(name, out var clips) || clips.Length == 0)
        {
            if (!_sfxCache.TryGetValue(name, out var singleClip)) return;
            clips = new[] { singleClip };
        }

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        PlayClipAtPoint(clip, position, volume, pitch, maxDistance, SFXGroup);
    }

    public void PlaySFX(string name, float volume = 1f, float pitch = 1f)
    {
        // 2D UI sound
        if (!_sfxVariations.TryGetValue(name, out var clips) || clips.Length == 0)
        {
            if (!_sfxCache.TryGetValue(name, out var singleClip)) return;
            clips = new[] { singleClip };
        }

        AudioClip clip = clips[Random.Range(0, clips.Length)];
        var source = gameObject.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = SFXGroup;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.pitch = pitch;
        source.clip = clip;
        source.Play();
        Destroy(source, clip.length + 0.1f);
    }

    public void PlayWeaponFire(string weaponName, Vector3 position)
    {
        PlaySFX($"weapon_{weaponName}_fire", position);
    }

    public void PlayWeaponReload(string weaponName, Vector3 position)
    {
        PlaySFX($"weapon_{weaponName}_reload", position);
    }

    public void PlayFootstep(string surfaceType, Vector3 position, float volume = 1f)
    {
        PlaySFX($"footstep_{surfaceType}", position, volume);
    }

    public void PlayImpact(string materialType, Vector3 position, float volume = 1f)
    {
        PlaySFX($"impact_{materialType}", position, volume);
    }

    public void PlayVoiceLine(string category, Vector3 position, float volume = 1f)
    {
        PlaySFX($"voice_{category}", position, volume);
    }

    private void PlayClipAtPoint(AudioClip clip, Vector3 position, float volume, float pitch, float maxDistance, AudioMixerGroup group)
    {
        GameObject tempObj = new GameObject($"SFX_{clip.name}");
        tempObj.transform.position = position;

        var source = tempObj.AddComponent<AudioSource>();
        source.outputAudioMixerGroup = group;
        source.spatialBlend = 1f;
        source.volume = volume;
        source.pitch = pitch;
        source.clip = clip;
        source.maxDistance = maxDistance;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.Play();

        Destroy(tempObj, clip.length + 0.1f);
    }

    // Vehicle Audio
    public void PlayEngineSound(VehicleController vehicle, float rpm)
    {
        // Handled by VehicleController directly
    }

    public void PlayCrashSound(Vector3 position, float intensity)
    {
        if (CrashSounds.Length > 0)
        {
            var clip = CrashSounds[Random.Range(0, CrashSounds.Length)];
            PlayClipAtPoint(clip, position, intensity, 1f, 100f, SFXGroup);
        }
    }

    public void PlayHornSound(Vector3 position)
    {
        if (HornSounds.Length > 0)
        {
            var clip = HornSounds[Random.Range(0, HornSounds.Length)];
            PlayClipAtPoint(clip, position, 1f, 1f, 50f, SFXGroup);
        }
    }

    // Volume Control
    public void SetMasterVolume(float volume)
    {
        MasterMixer?.SetFloat("MasterVolume", Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f);
    }

    public void SetMusicVolume(float volume)
    {
        MasterMixer?.SetFloat("MusicVolume", Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f);
    }

    public void SetSFXVolume(float volume)
    {
        MasterMixer?.SetFloat("SFXVolume", Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f);
    }

    public void SetVoiceVolume(float volume)
    {
        MasterMixer?.SetFloat("VoiceVolume", Mathf.Log10(Mathf.Max(volume, 0.0001f)) * 20f);
    }

    // Dynamic Mixing
    public void SetLowpassFilter(float frequency)
    {
        MasterMixer?.SetFloat("LowpassFreq", frequency);
    }

    public void SetReverbZone(AudioReverbZone zone)
    {
        // Transition reverb
    }
}

[System.Serializable]
public class RadioStation
{
    public string Name;
    public string Genre;
    public Sprite Logo;
    public AudioClip[] Playlist;
    public AudioClip[] DJLines;
    public AudioClip[] Ads;
    public float AdFrequency = 0.1f; // 10% chance after each song
}

[System.Serializable]
public class WeaponAudioData
{
    public string WeaponName;
    public AudioClip FireSound;
    public AudioClip[] FireVariations;
    public AudioClip ReloadSound;
    public AudioClip EmptySound;
    public AudioClip DrawSound;
    public AudioClip HolsterSound;
}

[System.Serializable]
public class FootstepData
{
    public string SurfaceType; // Concrete, Grass, Dirt, Metal, Wood, Water, Sand
    public AudioClip[] Clips;
    public float Volume = 0.5f;
    public float PitchVariation = 0.1f;
}

[System.Serializable]
public class ImpactSoundData
{
    public string MaterialType; // Flesh, Metal, Wood, Concrete, Glass, Vehicle, Water
    public AudioClip[] Clips;
    public float Volume = 1f;
}

[System.Serializable]
public class VoiceLineData
{
    public string Category; // Pain, Death, Taunt, Greeting, Callout, etc.
    public AudioClip[] Clips;
    public float Cooldown = 2f;
}

public enum MusicType
{
    MainMenu,
    Gameplay,
    Mission,
    Chase,
    Wanted,
    Cutscene,
    Death
}
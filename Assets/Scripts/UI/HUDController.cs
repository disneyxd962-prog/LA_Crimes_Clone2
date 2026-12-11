using UnityEngine;
using UnityEngine.UI;
using TMPro;
using System.Collections;

/// <summary>
/// HUD completo estilo GTA: vida, armadura, arma, dinero, nivel de búsqueda, minimapa, notificaciones, subtítulos.
/// </summary>
public class HUDController : MonoBehaviour
{
    public static HUDController Instance { get; private set; }

    [Header("Health & Armor")]
    public Image HealthBarFill;
    public Image HealthBarBackground;
    public Image ArmorBarFill;
    public Image ArmorBarBackground;
    public TextMeshProUGUI HealthText;
    public GameObject HealthArmorContainer;
    public AnimationCurve HealthFlashCurve;
    public Color HealthCriticalColor = Color.red;
    public Color HealthNormalColor = Color.green;
    public Color ArmorColor = Color.blue;

    [Header("Weapon")]
    public Image WeaponIcon;
    public TextMeshProUGUI AmmoText;
    public TextMeshProUGUI WeaponNameText;
    public GameObject WeaponContainer;
    public Sprite[] WeaponIcons;
    public WeaponWheelUI WeaponWheel;

    [Header("Money")]
    public TextMeshProUGUI MoneyText;
    public GameObject MoneyContainer;
    public Animation MoneyChangeAnim;

    [Header("Wanted Level")]
    public WantedLevelUI WantedLevelUI;

    [Header("Minimap")]
    public MinimapController Minimap;

    [Header("Notifications")]
    public NotificationUI NotificationPrefab;
    public Transform NotificationContainer;
    public float NotificationDuration = 4f;

    [Header("Subtitles")]
    public TextMeshProUGUI SubtitleText;
    public GameObject SubtitleContainer;
    public float SubtitleDuration = 5f;

    [Header("Mission")]
    public GameObject MissionPromptContainer;
    public TextMeshProUGUI MissionPromptTitle;
    public TextMeshProUGUI MissionPromptDesc;
    public GameObject MissionCompletePanel;
    public TextMeshProUGUI MissionCompleteTitle;
    public TextMeshProUGUI MissionCompleteDetails;

    [Header("Vehicle")]
    public GameObject VehicleHUDContainer;
    public Image SpeedometerFill;
    public TextMeshProUGUI SpeedText;
    public TextMeshProUGUI GearText;
    public Image FuelFill;
    public Image EngineHealthFill;
    public TextMeshProUGUI VehicleNameText;

    [Header("Radar/Minimap")]
    public RawImage RadarBackground;
    public RectTransform RadarMask;
    public RectTransform RadarPlayerArrow;
    public RectTransform RadarBlipContainer;

    [Header("Settings")]
    public bool ShowHUD = true;
    public float HUDFadeSpeed = 2f;

    // State
    private CanvasGroup _hudCanvasGroup;
    private Coroutine _subtitleRoutine;
    private bool _isInVehicle;
    private VehicleController _currentVehicle;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        _hudCanvasGroup = GetComponent<CanvasGroup>();
        if (_hudCanvasGroup == null) _hudCanvasGroup = gameObject.AddComponent<CanvasGroup>();

        // Subscribe to events
        if (GameManager.Instance != null)
        {
            GameManager.Instance.OnStatsChanged += OnStatsChanged;
        }
    }

    private void Start()
    {
        UpdateHUDVisibility(GameManager.Instance?.Settings.ShowHUD ?? true);
        HideMissionPrompt();
        HideMissionComplete();
    }

    private void Update()
    {
        if (!ShowHUD) return;

        UpdateVehicleHUD();
        UpdateRadar();
    }

    private void OnStatsChanged(PlayerStats stats)
    {
        UpdateHealthArmor(stats.Health, stats.MaxHealth, stats.Armor, stats.MaxArmor);
        UpdateMoney(stats.Money);
        UpdateWantedLevel(stats.WantedLevel);
    }

    public void UpdateHUDVisibility(bool visible)
    {
        ShowHUD = visible;
        StopAllCoroutines();
        StartCoroutine(FadeHUD(visible ? 1f : 0f));
    }

    private IEnumerator FadeHUD(float targetAlpha)
    {
        float startAlpha = _hudCanvasGroup.alpha;
        float duration = 0.3f;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            _hudCanvasGroup.alpha = Mathf.Lerp(startAlpha, targetAlpha, elapsed / duration);
            yield return null;
        }
        _hudCanvasGroup.alpha = targetAlpha;
    }

    private void UpdateHealthArmor(float health, float maxHealth, float armor, float maxArmor)
    {
        if (HealthBarFill != null)
        {
            float healthPct = health / maxHealth;
            HealthBarFill.fillAmount = healthPct;
            HealthBarFill.color = Color.Lerp(HealthCriticalColor, HealthNormalColor, healthPct);

            // Flash when critical
            if (healthPct <= 0.25f)
            {
                float flash = HealthFlashCurve.Evaluate(Mathf.PingPong(Time.time * 3f, 1f));
                HealthBarFill.color = Color.Lerp(HealthBarFill.color, Color.white, flash * 0.5f);
            }
        }

        if (HealthText != null)
        {
            HealthText.text = $"{Mathf.CeilToInt(health)} / {Mathf.CeilToInt(maxHealth)}";
        }

        if (ArmorBarFill != null && maxArmor > 0)
        {
            ArmorBarFill.fillAmount = armor / maxArmor;
            ArmorBarFill.color = ArmorColor;
            ArmorBarBackground.gameObject.SetActive(true);
        }
        else if (ArmorBarBackground != null)
        {
            ArmorBarBackground.gameObject.SetActive(false);
        }
    }

    private void UpdateMoney(int money)
    {
        if (MoneyText != null)
        {
            MoneyText.text = $"${money:N0}";
        }
    }

    public void ShowMoneyChange(int amount)
    {
        if (MoneyChangeAnim != null)
        {
            MoneyChangeAnim.Play();
        }
        // Could spawn floating text
    }

    private void UpdateWantedLevel(int level)
    {
        WantedLevelUI?.SetWantedLevel(level);
    }

    public void UpdateWeapon(WeaponData weapon)
    {
        if (weapon == null)
        {
            WeaponContainer?.SetActive(false);
            return;
        }

        WeaponContainer?.SetActive(true);

        if (WeaponIcon != null && WeaponIcons.Length > (int)weapon.Type)
        {
            WeaponIcon.sprite = WeaponIcons[(int)weapon.Type];
        }

        if (AmmoText != null)
        {
            if (weapon.Type == WeaponType.Melee)
            {
                AmmoText.text = "—";
            }
            else
            {
                AmmoText.text = $"{weapon.Ammo} / {weapon.MaxAmmo}";
            }
        }

        if (WeaponNameText != null)
        {
            WeaponNameText.text = weapon.Name;
        }
    }

    public void ShowWeaponWheel()
    {
        WeaponWheel?.Show();
    }

    public void HideWeaponWheel()
    {
        WeaponWheel?.Hide();
    }

    private void UpdateVehicleHUD()
    {
        var player = GameManager.Instance?.PlayerController;
        if (player == null) return;

        bool inVehicle = player.IsInVehicle;

        if (inVehicle != _isInVehicle)
        {
            _isInVehicle = inVehicle;
            VehicleHUDContainer?.SetActive(inVehicle);
            HealthArmorContainer?.SetActive(!inVehicle); // Hide health when in vehicle (or show both)
            WeaponContainer?.SetActive(!inVehicle);

            if (inVehicle)
            {
                _currentVehicle = player.CurrentVehicle;
            }
        }

        if (!inVehicle || _currentVehicle == null) return;

        // Speed
        float speedKmh = _currentVehicle.CurrentSpeed;
        if (SpeedText != null) SpeedText.text = $"{Mathf.RoundToInt(speedKmh)}";
        if (SpeedometerFill != null) SpeedometerFill.fillAmount = Mathf.InverseLerp(0, _currentVehicle.MaxSpeed * 3.6f, speedKmh);

        // Gear
        if (GearText != null)
        {
            if (_currentVehicle.CurrentGear > 0) GearText.text = _currentVehicle.CurrentGear.ToString();
            else GearText.text = "R";
        }

        // Fuel (simulated)
        if (FuelFill != null) FuelFill.fillAmount = 1f; // TODO: Implement fuel system

        // Engine health
        if (EngineHealthFill != null) EngineHealthFill.fillAmount = _currentVehicle.CurrentHealth / _currentVehicle.MaxHealth;

        // Vehicle name
        if (VehicleNameText != null) VehicleNameText.text = _currentVehicle.name;
    }

    private void UpdateRadar()
    {
        // Radar is handled by MinimapController
        // This is for a secondary small radar if needed
    }

    // Notifications
    public void ShowNotification(string title, string message, Sprite icon = null, float duration = -1f)
    {
        if (NotificationPrefab == null || NotificationContainer == null) return;

        var notif = Instantiate(NotificationPrefab, NotificationContainer);
        notif.Initialize(title, message, icon, duration > 0 ? duration : NotificationDuration);
    }

    public void ShowNotification(string message, float duration = -1f)
    {
        ShowNotification("", message, null, duration);
    }

    // Subtitles
    public void ShowSubtitle(string text, float duration = -1f)
    {
        if (SubtitleText == null || SubtitleContainer == null) return;

        if (_subtitleRoutine != null) StopCoroutine(_subtitleRoutine);
        _subtitleRoutine = StartCoroutine(ShowSubtitleRoutine(text, duration > 0 ? duration : SubtitleDuration));
    }

    private IEnumerator ShowSubtitleRoutine(string text, float duration)
    {
        SubtitleText.text = text;
        SubtitleContainer.SetActive(true);

        yield return new WaitForSecondsRealtime(duration);

        SubtitleContainer.SetActive(false);
        _subtitleRoutine = null;
    }

    // Mission Prompt
    public void ShowMissionPrompt(string title, string description)
    {
        if (MissionPromptContainer == null) return;

        MissionPromptTitle.text = title;
        MissionPromptDesc.text = description;
        MissionPromptContainer.SetActive(true);
    }

    public void HideMissionPrompt()
    {
        MissionPromptContainer?.SetActive(false);
    }

    // Mission Complete/Failed
    public void ShowMissionComplete(string missionTitle, bool success)
    {
        if (MissionCompletePanel == null) return;

        MissionCompleteTitle.text = success ? "MISIÓN COMPLETADA" : "MISIÓN FALLIDA";
        MissionCompleteTitle.color = success ? Color.green : Color.red;
        MissionCompleteDetails.text = missionTitle;

        MissionCompletePanel.SetActive(true);
        StartCoroutine(HideMissionCompleteAfter(5f));
    }

    public void ShowMissionFailed(string reason)
    {
        ShowMissionComplete(reason, false);
    }

    private IEnumerator HideMissionCompleteAfter(float delay)
    {
        yield return new WaitForSecondsRealtime(delay);
        HideMissionComplete();
    }

    public void HideMissionComplete()
    {
        MissionCompletePanel?.SetActive(false);
    }

    // Wanted Level UI
    public void OnWantedLevelChanged(int level)
    {
        WantedLevelUI?.SetWantedLevel(level);
    }
}

// Weapon Wheel UI
public class WeaponWheelUI : MonoBehaviour
{
    [Header("UI")]
    public GameObject WheelContainer;
    public Transform SlotsContainer;
    public GameObject SlotPrefab;
    public int SlotsCount = 8;
    public float OpenTime = 0.2f;

    [Header("Selection")]
    public Color SelectedColor = Color.white;
    public Color UnselectedColor = Color.gray;

    private WeaponSlotUI[] _slots;
    private bool _isOpen;
    private int _selectedIndex;

    private void Awake()
    {
        CreateSlots();
        WheelContainer?.SetActive(false);
    }

    private void CreateSlots()
    {
        if (SlotPrefab == null || SlotsContainer == null) return;

        _slots = new WeaponSlotUI[SlotsCount];
        for (int i = 0; i < SlotsCount; i++)
        {
            GameObject slotObj = Instantiate(SlotPrefab, SlotsContainer);
            var slot = slotObj.GetComponent<WeaponSlotUI>();
            if (slot == null) slot = slotObj.AddComponent<WeaponSlotUI>();
            slot.Index = i;
            _slots[i] = slot;
        }
    }

    public void Show()
    {
        if (_isOpen) return;
        _isOpen = true;
        WheelContainer?.SetActive(true);
        UpdateSlots();
        Time.timeScale = 0.1f; // Slow motion
    }

    public void Hide()
    {
        if (!_isOpen) return;
        _isOpen = false;
        WheelContainer?.SetActive(false);
        Time.timeScale = 1f;
    }

    public void SelectSlot(int index)
    {
        _selectedIndex = index;
        UpdateSlots();

        // Equip weapon
        var inv = GameManager.Instance?.Inventory;
        if (inv != null && index < inv.Weapons.Count)
        {
            inv.CurrentWeaponIndex = index;
            HUDController.Instance?.UpdateWeapon(inv.CurrentWeapon);
        }
    }

    private void UpdateSlots()
    {
        var inv = GameManager.Instance?.Inventory;
        if (inv == null) return;

        for (int i = 0; i < _slots.Length; i++)
        {
            if (i < inv.Weapons.Count)
            {
                _slots[i].SetWeapon(inv.Weapons[i], i == _selectedIndex || i == inv.CurrentWeaponIndex);
            }
            else
            {
                _slots[i].SetEmpty();
            }
        }
    }

    private void Update()
    {
        if (!_isOpen) return;

        // Gamepad/Keyboard navigation
        var input = InputManager.Instance;
        if (input == null) return;

        float wheelInput = input.WeaponWheelAxis;
        if (Mathf.Abs(wheelInput) > 0.5f)
        {
            _selectedIndex = Mathf.RoundToInt(Mathf.Repeat(_selectedIndex + wheelInput > 0 ? 1 : -1, _slots.Length));
            UpdateSlots();
        }

        if (input.AttackHeld) // Confirm
        {
            SelectSlot(_selectedIndex);
            Hide();
        }
    }
}

public class WeaponSlotUI : MonoBehaviour
{
    public Image Icon;
    public TextMeshProUGUI AmmoText;
    public Image Background;
    public int Index;

    public void SetWeapon(WeaponData weapon, bool selected)
    {
        gameObject.SetActive(true);
        if (Icon != null) Icon.sprite = HUDController.Instance.WeaponIcons[(int)weapon.Type];
        if (AmmoText != null) AmmoText.text = weapon.Type == WeaponType.Melee ? "—" : $"{weapon.Ammo}";
        if (Background != null) Background.color = selected ? HUDController.Instance.WeaponWheel.SelectedColor : HUDController.Instance.WeaponWheel.UnselectedColor;
    }

    public void SetEmpty()
    {
        gameObject.SetActive(false);
    }
}

// Wanted Level UI
public class WantedLevelUI : MonoBehaviour
{
    [Header("Stars")]
    public Image[] Stars;
    public Color ActiveStarColor = Color.white;
    public Color InactiveStarColor = new Color(0.3f, 0.3f, 0.3f, 0.5f);
    public AnimationCurve FlashCurve;
    public float FlashSpeed = 2f;

    [Header("Flash Effect")]
    public GameObject FlashEffect;

    private int _currentLevel;
    private Coroutine _flashRoutine;

    public void SetWantedLevel(int level)
    {
        _currentLevel = Mathf.Clamp(level, 0, 5);

        for (int i = 0; i < Stars.Length; i++)
        {
            if (i < _currentLevel)
            {
                Stars[i].color = ActiveStarColor;
                Stars[i].gameObject.SetActive(true);
            }
            else
            {
                Stars[i].color = InactiveStarColor;
                Stars[i].gameObject.SetActive(i < 3); // Always show first 3 dimmed
            }
        }

        // Flash new stars
        if (_currentLevel > 0)
        {
            if (_flashRoutine != null) StopCoroutine(_flashRoutine);
            _flashRoutine = StartCoroutine(FlashStars());
        }
    }

    private IEnumerator FlashStars()
    {
        float elapsed = 0f;
        float duration = 1f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float flash = FlashCurve.Evaluate(Mathf.PingPong(elapsed * FlashSpeed, 1f));

            for (int i = 0; i < _currentLevel; i++)
            {
                Stars[i].color = Color.Lerp(InactiveStarColor, ActiveStarColor, flash);
            }

            yield return null;
        }

        // Ensure final state
        for (int i = 0; i < _currentLevel; i++)
        {
            Stars[i].color = ActiveStarColor;
        }
    }
}

// Notification UI
public class NotificationUI : MonoBehaviour
{
    public TextMeshProUGUI TitleText;
    public TextMeshProUGUI MessageText;
    public Image IconImage;
    public CanvasGroup CanvasGroup;
    public float FadeInTime = 0.3f;
    public float FadeOutTime = 0.5f;

    public void Initialize(string title, string message, Sprite icon, float duration)
    {
        TitleText.text = title;
        MessageText.text = message;
        IconImage.sprite = icon;
        IconImage.gameObject.SetActive(icon != null);

        CanvasGroup.alpha = 0f;
        StartCoroutine(ShowRoutine(duration));
    }

    private IEnumerator ShowRoutine(float duration)
    {
        // Fade in
        float elapsed = 0f;
        while (elapsed < FadeInTime)
        {
            elapsed += Time.unscaledDeltaTime;
            CanvasGroup.alpha = Mathf.Lerp(0, 1, elapsed / FadeInTime);
            yield return null;
        }
        CanvasGroup.alpha = 1f;

        // Wait
        yield return new WaitForSecondsRealtime(duration);

        // Fade out
        elapsed = 0f;
        while (elapsed < FadeOutTime)
        {
            elapsed += Time.unscaledDeltaTime;
            CanvasGroup.alpha = Mathf.Lerp(1, 0, elapsed / FadeOutTime);
            yield return null;
        }

        Destroy(gameObject);
    }
}
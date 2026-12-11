using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;
using System.Collections;

/// <summary>
/// Controlador del menú principal estilo GTA: navegación, animaciones, configuración, guardado.
/// </summary>
public class MainMenuController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject MainPanel;
    public GameObject NewGamePanel;
    public GameObject LoadGamePanel;
    public GameObject SettingsPanel;
    public GameObject CreditsPanel;
    public GameObject ConfirmDialog;

    [Header("Main Menu Buttons")]
    public Button ContinueButton;
    public Button NewGameButton;
    public Button LoadGameButton;
    public Button SettingsButton;
    public Button CreditsButton;
    public Button QuitButton;

    [Header("New Game")]
    public TMP_InputField CharacterNameInput;
    public Button[] CharacterSlots;
    public Image[] CharacterPreviews;
    public TextMeshProUGUI[] CharacterNames;
    public TextMeshProUGUI[] CharacterPlaytimes;
    public Button StartNewGameButton;
    public Button BackFromNewGameButton;

    [Header("Load Game")]
    public GameObject SaveSlotPrefab;
    public Transform SaveSlotContainer;
    public Button BackFromLoadButton;

    [Header("Settings")]
    public Slider MasterVolumeSlider;
    public Slider MusicVolumeSlider;
    public Slider SFXVolumeSlider;
    public Slider VoiceVolumeSlider;
    public Toggle VibrationToggle;
    public Slider SensitivitySlider;
    public Toggle InvertYToggle;
    public Toggle AutoAimToggle;
    public Slider AutoAimStrengthSlider;
    public Dropdown QualityDropdown;
    public Dropdown ControlSchemeDropdown;
    public Button ApplySettingsButton;
    public Button BackFromSettingsButton;

    [Header("Credits")]
    public TextMeshProUGUI CreditsText;
    public float CreditsScrollSpeed = 50f;
    public Button BackFromCreditsButton;

    [Header("Confirm Dialog")]
    public TextMeshProUGUI ConfirmTitle;
    public TextMeshProUGUI ConfirmMessage;
    public Button ConfirmYesButton;
    public Button ConfirmNoButton;

    [Header("Background")]
    public Camera BackgroundCamera;
    public Transform[] BackgroundPositions;
    public float BackgroundTransitionTime = 2f;

    [Header("Animation")]
    public Animator MenuAnimator;
    public AnimationClip FadeInClip;
    public AnimationClip FadeOutClip;

    // State
    private MenuState _currentState = MenuState.Main;
    private System.Action _confirmCallback;
    private int _selectedCharacterSlot = 0;
    private Coroutine _creditsScrollRoutine;

    private void Awake()
    {
        SetupButtons();
        LoadSettings();
    }

    private void Start()
    {
        // Play main menu music
        AudioManager.Instance?.PlayMusic(MusicType.MainMenu);

        // Start background camera animation
        StartCoroutine(AnimateBackground());

        // Show main panel
        ShowPanel(MainPanel);
        UpdateContinueButton();
    }

    private void SetupButtons()
    {
        // Main menu
        ContinueButton?.onClick.AddListener(OnContinue);
        NewGameButton?.onClick.AddListener(OnNewGame);
        LoadGameButton?.onClick.AddListener(OnLoadGame);
        SettingsButton?.onClick.AddListener(OnSettings);
        CreditsButton?.onClick.AddListener(OnCredits);
        QuitButton?.onClick.AddListener(OnQuit);

        // New game
        StartNewGameButton?.onClick.AddListener(OnStartNewGame);
        BackFromNewGameButton?.onClick.AddListener(() => ShowPanel(MainPanel));
        for (int i = 0; i < CharacterSlots.Length; i++)
        {
            int index = i;
            CharacterSlots[i]?.onClick.AddListener(() => SelectCharacterSlot(index));
        }

        // Load game
        BackFromLoadButton?.onClick.AddListener(() => ShowPanel(MainPanel));

        // Settings
        MasterVolumeSlider?.onValueChanged.AddListener(v => AudioManager.Instance?.SetMasterVolume(v));
        MusicVolumeSlider?.onValueChanged.AddListener(v => AudioManager.Instance?.SetMusicVolume(v));
        SFXVolumeSlider?.onValueChanged.AddListener(v => AudioManager.Instance?.SetSFXVolume(v));
        VoiceVolumeSlider?.onValueChanged.AddListener(v => AudioManager.Instance?.SetVoiceVolume(v));
        ApplySettingsButton?.onClick.AddListener(ApplySettings);
        BackFromSettingsButton?.onClick.AddListener(() => ShowPanel(MainPanel));

        // Credits
        BackFromCreditsButton?.onClick.AddListener(() => ShowPanel(MainPanel));

        // Confirm
        ConfirmYesButton?.onClick.AddListener(() => { _confirmCallback?.Invoke(); HideConfirmDialog(); });
        ConfirmNoButton?.onClick.AddListener(HideConfirmDialog);
    }

    private void ShowPanel(GameObject panel)
    {
        // Hide all
        MainPanel?.SetActive(false);
        NewGamePanel?.SetActive(false);
        LoadGamePanel?.SetActive(false);
        SettingsPanel?.SetActive(false);
        CreditsPanel?.SetActive(false);

        // Show target
        panel?.SetActive(true);

        // Update state
        if (panel == MainPanel) _currentState = MenuState.Main;
        else if (panel == NewGamePanel) _currentState = MenuState.NewGame;
        else if (panel == LoadGamePanel) _currentState = MenuState.LoadGame;
        else if (panel == SettingsPanel) _currentState = MenuState.Settings;
        else if (panel == CreditsPanel) _currentState = MenuState.Credits;
    }

    private void UpdateContinueButton()
    {
        var slots = SaveSystem.Instance?.GetSaveSlotsInfo();
        bool hasSave = slots?.Exists(s => s.Exists && !s.IsAutoSave) ?? false;
        if (ContinueButton != null)
        {
            ContinueButton.interactable = hasSave;
            ContinueButton.GetComponentInChildren<TextMeshProUGUI>().text = hasSave ? "CONTINUAR" : "CONTINUAR (Sin partida)";
        }
    }

    // Main Menu Actions
    private void OnContinue()
    {
        var slots = SaveSystem.Instance?.GetSaveSlotsInfo();
        var latestSave = slots?.Find(s => s.Exists && !s.IsAutoSave);
        if (latestSave.HasValue)
        {
            ShowConfirmDialog("Continuar Partida", "¿Cargar la partida más reciente?", () =>
            {
                GameManager.Instance.LoadGame(latestSave.Value.Slot);
                GameManager.Instance.LoadScene("Gameplay");
            });
        }
    }

    private void OnNewGame()
    {
        ShowPanel(NewGamePanel);
        RefreshCharacterSlots();
    }

    private void OnLoadGame()
    {
        ShowPanel(LoadGamePanel);
        RefreshSaveSlots();
    }

    private void OnSettings()
    {
        ShowPanel(SettingsPanel);
        LoadSettingsToUI();
    }

    private void OnCredits()
    {
        ShowPanel(CreditsPanel);
        StartCreditsScroll();
    }

    private void OnQuit()
    {
        ShowConfirmDialog("Salir", "¿Estás seguro de que quieres salir?", () =>
        {
            GameManager.Instance.QuitGame();
        });
    }

    // New Game
    private void SelectCharacterSlot(int index)
    {
        _selectedCharacterSlot = index;
        for (int i = 0; i < CharacterSlots.Length; i++)
        {
            var colors = CharacterSlots[i].colors;
            colors.normalColor = i == index ? Color.yellow : Color.white;
            CharacterSlots[i].colors = colors;
        }
    }

    private void RefreshCharacterSlots()
    {
        // Load existing characters
        // For now, just show empty slots
    }

    private void OnStartNewGame()
    {
        string name = CharacterNameInput?.text ?? "Player";
        if (string.IsNullOrWhiteSpace(name)) name = "Player";

        ShowConfirmDialog("Nueva Partida", $"¿Comenzar nueva partida como '{name}'?", () =>
        {
            GameManager.Instance.StartNewGame();
        });
    }

    // Load Game
    private void RefreshSaveSlots()
    {
        if (SaveSlotContainer == null || SaveSlotPrefab == null) return;

        foreach (Transform child in SaveSlotContainer) Destroy(child.gameObject);

        var slots = SaveSystem.Instance?.GetSaveSlotsInfo();
        if (slots == null) return;

        foreach (var slot in slots)
        {
            GameObject slotObj = Instantiate(SaveSlotPrefab, SaveSlotContainer);
            var ui = slotObj.GetComponent<SaveSlotUI>();
            if (ui != null)
            {
                ui.Initialize(slot, (s) =>
                {
                    ShowConfirmDialog("Cargar Partida", $"¿Cargar partida del {s.SaveDate:dd/MM/yyyy HH:mm}?", () =>
                    {
                        GameManager.Instance.LoadGame(s.Slot);
                        GameManager.Instance.LoadScene("Gameplay");
                    });
                });
            }
        }
    }

    // Settings
    private void LoadSettings()
    {
        if (GameManager.Instance != null)
        {
            var settings = GameManager.Instance.Settings;
            MasterVolumeSlider?.SetValueWithoutNotify(settings.MasterVolume);
            MusicVolumeSlider?.SetValueWithoutNotify(settings.MusicVolume);
            SFXVolumeSlider?.SetValueWithoutNotify(settings.SFXVolume);
            VoiceVolumeSlider?.SetValueWithoutNotify(settings.VoiceVolume);
            VibrationToggle?.SetIsOnWithoutNotify(settings.Vibration);
            SensitivitySlider?.SetValueWithoutNotify(settings.CameraSensitivity);
            InvertYToggle?.SetIsOnWithoutNotify(settings.InvertYAxis);
            AutoAimToggle?.SetIsOnWithoutNotify(settings.AutoAim);
            AutoAimStrengthSlider?.SetValueWithoutNotify(settings.AutoAimStrength);
            QualityDropdown?.SetValueWithoutNotify((int)settings.Quality);
            ControlSchemeDropdown?.SetValueWithoutNotify((int)settings.Controls);
        }
    }

    private void LoadSettingsToUI()
    {
        LoadSettings();
    }

    private void ApplySettings()
    {
        if (GameManager.Instance != null)
        {
            var settings = GameManager.Instance.Settings;
            settings.MasterVolume = MasterVolumeSlider?.value ?? 1f;
            settings.MusicVolume = MusicVolumeSlider?.value ?? 0.7f;
            settings.SFXVolume = SFXVolumeSlider?.value ?? 1f;
            settings.VoiceVolume = VoiceVolumeSlider?.value ?? 1f;
            settings.Vibration = VibrationToggle?.isOn ?? true;
            settings.CameraSensitivity = SensitivitySlider?.value ?? 1f;
            settings.InvertYAxis = InvertYToggle?.isOn ?? false;
            settings.AutoAim = AutoAimToggle?.isOn ?? true;
            settings.AutoAimStrength = AutoAimStrengthSlider?.value ?? 0.5f;
            settings.Quality = (GraphicsQuality)(QualityDropdown?.value ?? 2);
            settings.Controls = (ControlScheme)(ControlSchemeDropdown?.value ?? 0);

            QualitySettings.SetQualityLevel((int)settings.Quality);
            AudioManager.Instance?.SetMasterVolume(settings.MasterVolume);
            AudioManager.Instance?.SetMusicVolume(settings.MusicVolume);
            AudioManager.Instance?.SetSFXVolume(settings.SFXVolume);
            AudioManager.Instance?.SetVoiceVolume(settings.VoiceVolume);

            GameManager.Instance.SaveGame();
        }
    }

    // Credits
    private void StartCreditsScroll()
    {
        if (_creditsScrollRoutine != null) StopCoroutine(_creditsScrollRoutine);
        _creditsScrollRoutine = StartCoroutine(ScrollCredits());
    }

    private IEnumerator ScrollCredits()
    {
        if (CreditsText == null) yield break;

        RectTransform rect = CreditsText.rectTransform;
        float startY = -rect.rect.height;
        float endY = CreditsText.transform.parent.GetComponent<RectTransform>().rect.height;

        rect.anchoredPosition = new Vector2(0, startY);

        float duration = (endY - startY) / CreditsScrollSpeed;
        float elapsed = 0f;

        while (elapsed < duration && _currentState == MenuState.Credits)
        {
            elapsed += Time.unscaledDeltaTime;
            float y = Mathf.Lerp(startY, endY, elapsed / duration);
            rect.anchoredPosition = new Vector2(0, y);
            yield return null;
        }

        // Loop back
        if (_currentState == MenuState.Credits)
        {
            StartCreditsScroll();
        }
    }

    // Confirm Dialog
    private void ShowConfirmDialog(string title, string message, System.Action onConfirm)
    {
        ConfirmTitle.text = title;
        ConfirmMessage.text = message;
        _confirmCallback = onConfirm;
        ConfirmDialog.SetActive(true);
    }

    private void HideConfirmDialog()
    {
        ConfirmDialog.SetActive(false);
        _confirmCallback = null;
    }

    // Background Animation
    private IEnumerator AnimateBackground()
    {
        if (BackgroundCamera == null || BackgroundPositions.Length == 0) yield break;

        int currentIndex = 0;
        while (true)
        {
            int nextIndex = (currentIndex + 1) % BackgroundPositions.Length;
            Transform from = BackgroundPositions[currentIndex];
            Transform to = BackgroundPositions[nextIndex];

            float elapsed = 0f;
            while (elapsed < BackgroundTransitionTime)
            {
                elapsed += Time.unscaledDeltaTime;
                float t = elapsed / BackgroundTransitionTime;
                BackgroundCamera.transform.position = Vector3.Lerp(from.position, to.position, t);
                BackgroundCamera.transform.rotation = Quaternion.Slerp(from.rotation, to.rotation, t);
                yield return null;
            }

            currentIndex = nextIndex;
            yield return new WaitForSeconds(5f); // Pause at each position
        }
    }

    private void Update()
    {
        // Handle back button
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            HandleBack();
        }
    }

    private void HandleBack()
    {
        switch (_currentState)
        {
            case MenuState.NewGame:
            case MenuState.LoadGame:
            case MenuState.Settings:
            case MenuState.Credits:
                ShowPanel(MainPanel);
                break;
            case MenuState.Main:
                OnQuit();
                break;
        }
    }
}

public enum MenuState
{
    Main,
    NewGame,
    LoadGame,
    Settings,
    Credits
}

// Save Slot UI Component
public class SaveSlotUI : MonoBehaviour
{
    public TextMeshProUGUI DateText;
    public TextMeshProUGUI PlaytimeText;
    public TextMeshProUGUI MoneyText;
    public TextMeshProUGUI LocationText;
    public Button LoadButton;
    public Button DeleteButton;

    private SaveSlotInfo _slotInfo;
    private System.Action<SaveSlotInfo> _onLoad;

    public void Initialize(SaveSlotInfo info, System.Action<SaveSlotInfo> onLoad)
    {
        _slotInfo = info;
        _onLoad = onLoad;

        if (info.Exists)
        {
            DateText.text = info.SaveDate.ToString("dd/MM/yyyy HH:mm");
            PlaytimeText.text = FormatTime(info.PlayTime);
            MoneyText.text = $"${info.Money:N0}";
            LocationText.text = info.SceneName;

            LoadButton?.onClick.AddListener(() => _onLoad?.Invoke(info));
            DeleteButton?.onClick.AddListener(() => DeleteSave());
        }
        else
        {
            DateText.text = "Vacío";
            PlaytimeText.text = "";
            MoneyText.text = "";
            LocationText.text = "";
            LoadButton?.gameObject.SetActive(false);
            DeleteButton?.gameObject.SetActive(false);
        }
    }

    private void DeleteSave()
    {
        SaveSystem.Instance?.DeleteSave(_slotInfo.Slot);
        // Refresh parent
    }

    private string FormatTime(float seconds)
    {
        int hours = Mathf.FloorToInt(seconds / 3600f);
        int minutes = Mathf.FloorToInt((seconds % 3600f) / 60f);
        return $"{hours}h {minutes}m";
    }
}
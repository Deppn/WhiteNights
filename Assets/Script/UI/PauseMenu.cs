using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Menu Pause (Esc atau P) yang dibuat lewat kode, aktif di semua scene
/// kecuali Mainmenu:
/// - Party: level, HP, ATK/DEF, EXP tiap karakter dan level musuh malam ini.
/// - Settings: volume, Always Run, Battle Speed, Free Camera (disimpan di settings.json).
/// - Controls: daftar tombol.
/// - Main Menu (simpan dulu bila di field) dan Quit.
/// Tidak bisa dibuka saat cutscene, dialog, minigame, atau giliran musuh,
/// karena tombol Esc di sana sudah dipakai (skip, tutup dialog, batal).
/// </summary>
public sealed class PauseMenu : MonoBehaviour
{
    private const string MainMenuScene = "Mainmenu";

    public static bool IsOpen { get; private set; }

    private static PauseMenu instance;

    private enum Tab { Party, Settings, Controls }

    private GameObject root;
    private TMP_Text body;
    private TMP_Text title;
    // Satu baris pengaturan: label, slider (On/Off = slider dua posisi), nilai.
    private sealed class SettingRow
    {
        public GameObject root;
        public Slider slider;
        public TMP_Text value;
        public Func<float> get;
        public Func<float, string> format;
    }

    private readonly List<SettingRow> settingRows = new List<SettingRow>();
    private TMP_Text mainMenuLabel;
    private float confirmUntil;
    private Tab tab = Tab.Party;
    private float previousTimeScale = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var host = new GameObject("PauseMenu");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<PauseMenu>();
    }

    private void Awake()
    {
        Build();
        root.SetActive(false);
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsOpen) Close();
    }

    private void Update()
    {
        if (!TogglePressed())
        {
            return;
        }

        if (IsOpen)
        {
            Close();
        }
        else if (CanOpen())
        {
            Open();
        }
    }

    // -------------------
    // Buka / tutup
    // -------------------
    private static bool CanOpen()
    {
        if (SceneManager.GetActiveScene().name == MainMenuScene) return false;
        if (QuestJournal.BlocksPause || BattleTutorial.IsShowing) return false;
        if (StoryCutsceneDirector.IsAnyCutscenePlaying) return false;
        if (NPCDialogueInteractable.ActiveConversation != null || TownNPC.ActiveConversation != null) return false;
        if (ProgressiveNPCDialogue.ActiveConversation != null) return false;
        if (PartyDepartureInteraction.Active != null) return false;
        if (ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen) return false;

        // Inventory terbuka: Esc menutupnya dulu.
        if (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen)
        {
            InventoryUIController.Instance.SetInventoryOpen(false);
            return false;
        }

        BattleManager battle = BattleManager.instance;
        if (battle != null)
        {
            return battle.IsWaitingForPlayerInput;
        }

        // Minigame dan cutscene mematikan PlayerWalk.
        PlayerWalk walk = FindAnyObjectByType<PlayerWalk>();
        return walk == null || walk.enabled;
    }

    private void Open()
    {
        EnsureEventSystem();
        IsOpen = true;
        previousTimeScale = Time.timeScale > 0.06f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        AudioListener.pause = true;
        confirmUntil = 0f;
        root.SetActive(true);
        ShowTab(Tab.Party);
    }

    private void Close()
    {
        IsOpen = false;
        root.SetActive(false);
        AudioListener.pause = false;
        Time.timeScale = BattleSpeed.InBattle ? BattleSpeed.Active : previousTimeScale;
    }

    private static bool TogglePressed()
    {
        // Esc sedang dipakai menutup menu pilihan interaksi.
        if (InteractionChoice.BlocksEscape) return false;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.pKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.P)) return true;
#endif
        return false;
    }

    // -------------------
    // Isi tab
    // -------------------
    private void ShowTab(Tab next)
    {
        tab = next;
        bool settings = tab == Tab.Settings;
        foreach (SettingRow row in settingRows) row.root.SetActive(settings);
        title.text = tab.ToString();
        Refresh();
    }

    private void Refresh()
    {
        switch (tab)
        {
            case Tab.Party:
                body.text = PartyText();
                break;
            case Tab.Settings:
                body.text = "<color=#C9B68A>Drag a slider. Settings are saved automatically.</color>";
                foreach (SettingRow row in settingRows)
                {
                    row.slider.SetValueWithoutNotify(row.get());
                    row.value.text = row.format(row.get());
                }
                break;
            case Tab.Controls:
                body.text = ControlsText();
                break;
        }
    }

    private static string PartyText()
    {
        var text = new StringBuilder();
        int night = QuestManager.CurrentDay;
        text.AppendLine($"<color=#F2D48A>Night {Roman(night)}</color>  ·  enemies around <color=#E0A08A>Lv {PartyProgress.RecommendedLevel(null)}</color>");
        text.AppendLine();

        foreach (PartyMemberId id in Enum.GetValues(typeof(PartyMemberId)))
        {
            int level = PartyProgress.Level(id);
            MemberStats stats = PartyProgress.Stats(id);
            int hp = PartyProgress.CurrentHp(id);
            int exp = PartyProgress.Exp(id);
            string next = level >= PartyProgress.MaxLevel
                ? "MAX"
                : $"{exp}/{PartyProgress.ExpForLevel(id, level + 1)}";
            string hpColor = hp <= 0 ? "#E06A5A" : hp < stats.maxHp * 0.35f ? "#E0B05A" : "#9FD99A";

            text.AppendLine($"<color=#F2D48A>{PartyProgress.NameOf(id)}</color>  Lv {level}");
            text.AppendLine($"   HP <color={hpColor}>{hp}/{stats.maxHp}</color>   ATK {stats.atk}   DEF {stats.def}   EXP {next}");
        }

        text.AppendLine();
        text.Append("<size=80%><color=#C9B68A>HP carries over between battles. Rest in Ivo's bed at home to recover fully.</color></size>");
        return text.ToString();
    }

    private static string ControlsText() =>
        "<color=#F2D48A>Field</color>\n" +
        "WASD / Arrow Keys  ·  Move\n" +
        "Shift  ·  Run (Walk when Always Run is on)\n" +
        "F  ·  Interact / Talk\n" +
        "Left Click / R  ·  Attack an enemy symbol (dungeons only)\n" +
        "Mouse  ·  Look around (hold Alt to show the cursor)\n" +
        "Right Mouse + Drag  ·  Look around when Mouse Look is off\n" +
        "Q / E (hold)  ·  Rotate Camera\n" +
        "Mouse Wheel  ·  Zoom   ·   Middle Click  ·  Reset Camera\n" +
        "Tab  ·  Inventory (Bag)\n" +
        "J  ·  Journal (quests)\n" +
        "Esc / P  ·  Pause\n\n" +
        "<color=#F2D48A>Battle</color>\n" +
        "Mouse  ·  Commands, click an enemy or ally to target\n" +
        "Tab  ·  Battle Speed x1 / x2\n" +
        "Flee  ·  Escape from ordinary enemies\n\n" +
        "<size=80%><color=#C9B68A>Hit an enemy symbol before it touches you for a First Strike (the party moves first, +2 Glow). " +
        "Caught from behind means Ambushed. Red elite symbols are faster than you. Enemies grow furious from round 5.</color></size>";

    private static string Roman(int night)
    {
        string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII" };
        return numerals[Mathf.Clamp(night, 1, numerals.Length) - 1];
    }

    // -------------------
    // Tombol
    // -------------------
    // Tersangkut di celah atau keluar map: pindah ke tempat berdiri valid terdekat.
    private void OnUnstuck()
    {
        if (!PlayerUnstuck.Available)
        {
            if (GameHUD.Instance != null) GameHUD.Instance.ShowNotification("Unstuck is only available while exploring.");
            return;
        }

        Close();
        PlayerUnstuck.Unstuck();
    }

    private void OnMainMenu()
    {
        if (Time.unscaledTime > confirmUntil)
        {
            confirmUntil = Time.unscaledTime + 3f;
            mainMenuLabel.text = "Confirm: Main Menu?";
            return;
        }

        Close();
        BattleManager battle = BattleManager.instance;
        if (battle != null)
        {
            // Di battle tidak menyimpan; save terakhir di field tetap dipakai.
            battle.ReturnToMainMenu();
            return;
        }

        if (GameProgressManager.Instance != null) GameProgressManager.Instance.SaveNow();
        SceneManager.LoadScene(MainMenuScene);
    }

    private void LateUpdate()
    {
        if (IsOpen && mainMenuLabel != null && Time.unscaledTime > confirmUntil && mainMenuLabel.text != "Main Menu")
        {
            mainMenuLabel.text = "Main Menu";
        }
    }

    // -------------------
    // Pembuatan UI
    // -------------------
    private void Build()
    {
        var canvasObject = new GameObject("PauseCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        root = canvasObject;

        Image backdrop = Panel("Backdrop", canvasObject.transform, Vector2.zero, Vector2.zero, null);
        Stretch(backdrop.rectTransform);
        backdrop.color = new Color(0.02f, 0.02f, 0.05f, 0.72f);

        Image window = Panel("PauseWindow", canvasObject.transform, Vector2.zero, new Vector2(1180f, 720f), MedievalUITheme.Resolve("ui_panel"));
        if (window.sprite == null) window.color = new Color(0.1f, 0.1f, 0.16f, 0.96f);

        title = Text("Title", window.transform, "Paused", 48f, TextAlignmentOptions.Left);
        Place(title.rectTransform, new Vector2(420f, -40f), new Vector2(700f, 70f));

        body = Text("Body", window.transform, string.Empty, 27f, TextAlignmentOptions.TopLeft);
        Place(body.rectTransform, new Vector2(420f, -120f), new Vector2(720f, 560f));
        // Teks panjang (Controls) mengecil supaya tetap di dalam jendela.
        body.enableAutoSizing = true;
        body.fontSizeMin = 16f;
        body.fontSizeMax = 27f;

        // Kolom kiri: tab dan aksi.
        string[] labels = { "Resume", "Party", "Settings", "Controls", "Unstuck", "Main Menu", "Quit" };
        Action[] actions =
        {
            Close,
            () => ShowTab(Tab.Party),
            () => ShowTab(Tab.Settings),
            () => ShowTab(Tab.Controls),
            OnUnstuck,
            OnMainMenu,
            Application.Quit
        };

        // Tumpukan tombol di tengah tinggi jendela (jarak atas = jarak bawah).
        float stackTop = -(720f - ((labels.Length - 1) * 92f + 72f)) * 0.5f;
        for (int i = 0; i < labels.Length; i++)
        {
            MakeButton(window.transform, labels[i], new Vector2(40f, stackTop - i * 92f), new Vector2(330f, 72f), actions[i], out TMP_Text label);
            if (labels[i] == "Main Menu")
            {
                mainMenuLabel = label;
            }
        }

        // Slider pengaturan (tampil di tab Settings).
        Func<float, string> percent = v => Mathf.RoundToInt(v * 100f) + "%";
        Func<float, string> onOff = v => v > 0.5f ? "On" : "Off";
        int frameMax = FrameRateLimiter.Options.Length - 1;
        Func<float, int> frameAt = v => FrameRateLimiter.Options[Mathf.Clamp(Mathf.RoundToInt(v), 0, frameMax)];
        AddSetting(window.transform, "Master Volume", 0f, 1f, 0.05f, () => GameSettings.MasterVolume, v => GameSettings.MasterVolume = v, percent);
        AddSetting(window.transform, "Music Volume", 0f, 1f, 0.05f, () => GameSettings.MusicVolume, v => GameSettings.MusicVolume = v, percent);
        AddSetting(window.transform, "SFX Volume", 0f, 1f, 0.05f, () => GameSettings.SfxVolume, v => GameSettings.SfxVolume = v, percent);
        AddSetting(window.transform, "Always Run", 0f, 1f, 1f, () => GameSettings.AlwaysRun ? 1f : 0f, v => GameSettings.AlwaysRun = v > 0.5f, onOff);
        AddSetting(window.transform, "NPC Roaming", 0f, 1f, 1f, () => GameSettings.NpcRoaming ? 1f : 0f, v => GameSettings.NpcRoaming = v > 0.5f, onOff);
        AddSetting(window.transform, "Battle Speed", 1f, 2f, 1f, () => GameSettings.BattleSpeed, v => GameSettings.BattleSpeed = v, v => v > 1.5f ? "x2" : "x1");
        AddSetting(window.transform, "Free Camera", 0f, 1f, 1f, () => GameSettings.FreeCamera ? 1f : 0f, v => GameSettings.FreeCamera = v > 0.5f, onOff);
        AddSetting(window.transform, "Mouse Look", 0f, 1f, 1f, () => GameSettings.MouseLook ? 1f : 0f, v => GameSettings.MouseLook = v > 0.5f, onOff);
        AddSetting(window.transform, "Camera Sensitivity", 0.5f, 2f, 0.05f, () => GameSettings.CameraSensitivity, v => GameSettings.CameraSensitivity = v, v => v.ToString("0.00") + "x");
        AddSetting(window.transform, "Frame Limit", 0f, frameMax, 1f,
            () => Mathf.Max(0, Array.IndexOf(FrameRateLimiter.Options, GameSettings.FrameRateLimit)),
            v => GameSettings.FrameRateLimit = frameAt(v), v => FrameRateLimiter.Label(frameAt(v)));

        MedievalUITheme.Apply(canvasObject);
        backdrop.color = new Color(0.02f, 0.02f, 0.05f, 0.72f);
    }

    private void AddSetting(Transform parent, string name, float min, float max, float step,
        Func<float> get, Action<float> set, Func<float, string> format)
    {
        var rootObject = new GameObject("Setting_" + name, typeof(RectTransform));
        rootObject.transform.SetParent(parent, false);
        Place((RectTransform)rootObject.transform, new Vector2(420f, -170f - settingRows.Count * 51f), new Vector2(720f, 46f));

        TMP_Text label = Text("Label", rootObject.transform, name, 25f, TextAlignmentOptions.MidlineLeft);
        Place(label.rectTransform, Vector2.zero, new Vector2(280f, 50f));

        Slider slider = MakeSlider(rootObject.transform, new Vector2(290f, -11f), new Vector2(300f, 28f));
        slider.minValue = min;
        slider.maxValue = max;
        slider.wholeNumbers = step >= 1f;

        TMP_Text value = Text("Value", rootObject.transform, string.Empty, 24f, TextAlignmentOptions.MidlineRight);
        value.color = MedievalUITheme.Gold;
        Place(value.rectTransform, new Vector2(600f, 0f), new Vector2(120f, 50f));

        slider.onValueChanged.AddListener(v =>
        {
            if (!slider.wholeNumbers) v = Mathf.Round(v / step) * step;
            set(Mathf.Clamp(v, min, max));
            value.text = format(get());
        });
        settingRows.Add(new SettingRow { root = rootObject, slider = slider, value = value, get = get, format = format });
    }

    // Slider bertema kit: alas bar, isi emas, pegangan segi delapan.
    private static Slider MakeSlider(Transform parent, Vector2 topLeft, Vector2 size)
    {
        var go = new GameObject("Slider", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, topLeft, size);

        Image back = Panel("Background", go.transform, Vector2.zero, Vector2.zero, MedievalUITheme.Resolve("ui_bar_back"));
        Stretch(back.rectTransform);

        var fillArea = new GameObject("Fill Area", typeof(RectTransform));
        fillArea.transform.SetParent(go.transform, false);
        var fillAreaRect = (RectTransform)fillArea.transform;
        Stretch(fillAreaRect);
        fillAreaRect.offsetMin = new Vector2(5f, 6f);
        fillAreaRect.offsetMax = new Vector2(-5f, -6f);
        Image fill = Panel("Fill", fillArea.transform, Vector2.zero, Vector2.zero, MedievalUITheme.Resolve("ui_bar_fill"));
        fill.color = MedievalUITheme.Gold;

        var handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
        handleArea.transform.SetParent(go.transform, false);
        var handleAreaRect = (RectTransform)handleArea.transform;
        Stretch(handleAreaRect);
        handleAreaRect.offsetMin = new Vector2(14f, 0f);
        handleAreaRect.offsetMax = new Vector2(-14f, 0f);
        Image handle = Panel("Handle", handleArea.transform, Vector2.zero, new Vector2(28f, 12f), MedievalUITheme.Resolve("ui_chip_fill"));
        handle.color = MedievalUITheme.Parchment;
        handle.rectTransform.anchorMin = new Vector2(0f, 0f);
        handle.rectTransform.anchorMax = new Vector2(0f, 1f);

        var slider = go.AddComponent<Slider>();
        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    private static Image Panel(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        var rect = image.rectTransform;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;
        if (sprite != null) MedievalUITheme.SetImage(image, sprite);
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, string value, float size, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.alignment = alignment;
        text.color = MedievalUITheme.Parchment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static Button MakeButton(Transform parent, string label, Vector2 topLeft, Vector2 size, Action onClick, out TMP_Text text)
    {
        Image image = Panel("Button_" + label, parent, Vector2.zero, size, null);
        image.color = new Color(0.16f, 0.2f, 0.4f, 1f);
        Place(image.rectTransform, topLeft, size);
        var button = image.gameObject.AddComponent<Button>();
        button.onClick.AddListener(() => onClick());

        text = Text("Label", image.transform, label, 30f, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        MedievalUITheme.StyleButton(button);
        return button;
    }

    private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }
}

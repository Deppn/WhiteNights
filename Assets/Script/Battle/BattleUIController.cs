using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Satu Canvas untuk seluruh pertarungan, dengan tata letak sesuai
// Gambar 3.30 / subbab 3.1.6 nomor 7 pada proposal:
//   kiri-bawah  : status HP kedua bayangan teman, indikator giliran,
//                 dan jeda penggunaan (cooldown) skill karakter utama
//   kanan-atas  : status musuh
//   kanan-bawah : tombol perintah Attack, Skill, dan Defend
//   kiri-atas   : indikator arah QTE
//   atas-tengah : bar urutan giliran ronde ini
//
// Alurnya dua langkah seperti Octopath: pilih perintah dulu, baru pilih
// sasaran. Mode Speed menampilkan urutan party + musuh menurut SPD.
//
// Field di bagian "Tampilan" semuanya opsional (diisi Tools > Battle > Buat
// Battle Canvas): jejak HP, banner giliran/sergapan, kursor sasaran, dan
// deskripsi skill. Canvas lama tanpa field itu tetap berjalan.
public class BattleUIController : MonoBehaviour
{
    private enum UiMode
    {
        Busy,
        Command,
        SkillList,
        TargetSelect
    }

    [System.Serializable]
    public class SkillButtonSlot
    {
        public Button button;
        public TMP_Text label;

        [Tooltip("Opsional. Menampilkan sisa cooldown / status terkunci.")]
        public TMP_Text statusLabel;
    }

    [System.Serializable]
    public class PartyHudSlot
    {
        public TMP_Text nameText;

        [Tooltip(
            "Image dengan Image Type = Filled, Fill Method = Horizontal. " +
            "Lebih sederhana daripada Slider -- cukup 1 Image, fillAmount " +
            "diatur otomatis dari script."
        )]
        public Image hpFillImage;

        [Tooltip(
            "Opsional. Bar di belakang HP Fill yang turun pelan setelah " +
            "terkena damage, jadi besar damage terlihat sesaat."
        )]
        public Image hpTrailImage;

        public TMP_Text hpText;

        [Tooltip("Opsional. Seluruh slot; disembunyikan kalau anggota ini tidak ada.")]
        public GameObject slotRoot;

        [System.NonSerialized] public float trailHoldUntil;
        [System.NonSerialized] public float lastFill = -1f;

        [Tooltip(
            "Objek pembungkus bar HP. Disembunyikan otomatis untuk " +
            "karakter utama, yang memang tidak punya status HP."
        )]
        public GameObject hpRoot;

        [Tooltip(
            "Opsional. Untuk karakter utama: menampilkan jeda penggunaan " +
            "(cooldown) tiap skill dukungannya."
        )]
        public TMP_Text cooldownText;

        [Tooltip("Opsional. Klik untuk menargetkan ally ini (Heal, buff, dst).")]
        public Button selectButton;

        [Tooltip("Opsional. Ditampilkan kalau ini giliran karakter ini.")]
        public GameObject turnIndicator;
    }

    [System.Serializable]
    public class EnemyHudSlot
    {
        public TMP_Text nameText;

        [Tooltip(
            "Image dengan Image Type = Filled, Fill Method = Horizontal."
        )]
        public Image hpFillImage;

        [Tooltip("Opsional. Jejak damage di belakang HP Fill.")]
        public Image hpTrailImage;

        public TMP_Text hpText;

        [Tooltip("Opsional. Seluruh slot; disembunyikan kalau musuh ini tidak ada/kalah.")]
        public GameObject slotRoot;

        [System.NonSerialized] public float trailHoldUntil;
        [System.NonSerialized] public float lastFill = -1f;

        [Tooltip("Klik untuk menargetkan musuh ini.")]
        public Button selectButton;

        [Tooltip("Opsional. Ditampilkan kalau musuh ini sedang dipilih.")]
        public GameObject selectedIndicator;
    }

    [Header("Panel Perintah (kanan-bawah)")]
    public GameObject commandPanel;
    public Button attackButton;
    public Button skillButton;
    public Button defendButton;

    [Header("Panel Daftar Skill")]
    public GameObject skillPanel;

    [Tooltip(
        "Urutan tombol mengikuti urutan SkillData di List Skills milik " +
        "karakter yang sedang giliran. Tombol yang tidak dipakai " +
        "(karakter punya skill lebih sedikit dari 5) otomatis disembunyikan."
    )]
    public List<SkillButtonSlot> skillButtons = new List<SkillButtonSlot>();

    public Button skillBackButton;

    [Header("Pemilihan Sasaran")]
    public GameObject targetPanel;
    public TMP_Text targetPromptText;
    public Button targetBackButton;

    [Header("HUD Party (kiri-bawah)")]
    [Tooltip("Urutan slot harus sama dengan urutan Player Prefabs di BattleSetup.")]
    public List<PartyHudSlot> partyHud = new List<PartyHudSlot>();

    [Header("HUD Musuh (kanan-atas)")]
    [Tooltip("Urutan slot harus sama dengan urutan Enemy Spawns di BattleSetup.")]
    public List<EnemyHudSlot> enemyHud = new List<EnemyHudSlot>();

    [Header("Info Giliran (atas-tengah)")]
    public TMP_Text turnLabelText;
    public TMP_Text roundLabelText;

    [Tooltip(
        "Bar urutan giliran. Diisi urut: karakter utama lebih dulu, lalu " +
        "kedua karakter aktif. Slot berlebih otomatis disembunyikan."
    )]
    public List<TMP_Text> turnOrderSlots = new List<TMP_Text>();

    [Tooltip(
        "Opsional (mode Speed): baris urutan ronde berikutnya seperti 'Next " +
        "Turn' di Octopath. Slot kurang otomatis diduplikasi dari slot terakhir."
    )]
    public List<TMP_Text> nextTurnOrderSlots = new List<TMP_Text>();

    [Header("Panel Hasil")]
    public GameObject victoryPanel;
    public GameObject gameOverPanel;
    public Button retryButton;
    public Button mainMenuButton;

    [Header("Tampilan (opsional)")]
    [Tooltip("Banner besar 'Serangan Pertama!' / 'Disergap!' di awal ronde 1.")]
    public CanvasGroup advantageBanner;
    public TMP_Text advantageBannerText;

    [Tooltip("Pembungkus Turn Label Text; dianimasikan muncul tiap giliran berganti.")]
    public RectTransform turnBanner;

    [Tooltip("Kursor yang melayang di atas sasaran saat memilih musuh/teman.")]
    public RectTransform targetCursor;

    [Tooltip("Deskripsi skill yang sedang disorot di panel skill.")]
    public TMP_Text skillDescriptionText;

    [Header("Warna")]
    public Color turnOrderActiveColor = new Color(1f, 0.85f, 0.3f, 1f);
    public Color turnOrderIdleColor = new Color(0.8f, 0.8f, 0.85f, 1f);
    public Color turnOrderEnemyColor = new Color(1f, 0.5f, 0.45f, 1f);
    public Color turnOrderDoneColor = new Color(0.5f, 0.5f, 0.55f, 0.7f);

    [Tooltip("Warna kotak chip urutan giliran (kalau slot berupa kotak Image).")]
    public Color turnChipPartyColor = new Color(0.2f, 0.34f, 0.24f, 0.94f);
    public Color turnChipEnemyColor = new Color(0.42f, 0.12f, 0.14f, 0.95f);
    public Color turnChipActiveColor = new Color(0.9f, 0.75f, 0.43f, 1f);
    public Color turnChipDoneColor = new Color(0.26f, 0.24f, 0.22f, 0.7f);

    [Tooltip("Warna HP party: penuh -> kritis (di bawah 30%).")]
    public Color partyHpColor = new Color(0.37f, 0.83f, 0.54f, 1f);
    public Color partyHpLowColor = new Color(0.9f, 0.36f, 0.3f, 1f);

    private UiMode mode = UiMode.Busy;
    private EnemyBattle selectedEnemy;
    private PlayerBattle selectedAlly;
    private PlayerBattle currentActor;
    private SkillData pendingSkill;
    private bool pendingIsBasicAttack;
    private bool subscribedToBattleManager;

    private SkillTargetType targetingType;

    // Rekindle: memilih anggota yang pingsan, bukan yang berdiri.
    private bool targetingFallen;

    // Panel skill berhalaman: skill tidak lagi dibatasi lima (Tabel 3.6).
    private int skillPage;
    private Button skillPrevButton;
    private Button skillNextButton;
    private TMP_Text skillHeader;
    private int hoveredEnemyIndex = -1;
    private int hoveredAllyIndex = -1;

    // Panel perintah/skill mengikuti karakter yang sedang giliran (gaya Octopath);
    // posisi asal kanan-bawah tetap dipakai meter Glow.
    private Vector2 commandHome;
    private bool snapPanels;
    public Vector2 CommandHome => commandHome;
    public bool IsChoosingCommand => mode == UiMode.Command && IsPlayerInputAllowed();
    private float turnBannerAge = 1f;
    private float advantageBannerAge = -1f;
    private Canvas rootCanvas;

    // Glow Meter, tombol Brighten/Install/End Turn, dan panel Lanternworks.
    private BattleLanternUI lanternUI;
    private BattleResultsUI resultsUI;
    private EnemyIntentUI intentUI;
    private DefensiveQteUI qteUI;
    private FallingShelvesUI shelvesUI;
    private BossSpecialUI bossSpecialUI;

    private void Awake()
    {
        if (attackButton != null)
        {
            attackButton.onClick.AddListener(OnAttackClicked);
        }

        if (skillButton != null)
        {
            skillButton.onClick.AddListener(OnOpenSkillListClicked);
        }

        if (defendButton != null)
        {
            defendButton.onClick.AddListener(OnDefendClicked);
        }

        if (skillBackButton != null)
        {
            skillBackButton.onClick.AddListener(ShowCommandPanel);
        }

        if (targetBackButton != null)
        {
            targetBackButton.onClick.AddListener(OnCancelTargeting);
        }

        if (retryButton != null)
        {
            retryButton.onClick.AddListener(
                () => BattleManager.instance?.RetryBattle()
            );
        }

        if (mainMenuButton != null)
        {
            mainMenuButton.onClick.AddListener(
                () => BattleManager.instance?.ReturnToMainMenu()
            );
        }

        for (int i = 0; i < enemyHud.Count; i++)
        {
            int capturedIndex = i;
            Button button = enemyHud[i].selectButton;

            if (button != null)
            {
                button.onClick.AddListener(
                    () => OnEnemySlotClicked(capturedIndex)
                );
                AddHover(button.gameObject, () => hoveredEnemyIndex = capturedIndex, () =>
                {
                    if (hoveredEnemyIndex == capturedIndex) hoveredEnemyIndex = -1;
                });
            }
        }

        for (int i = 0; i < partyHud.Count; i++)
        {
            int capturedIndex = i;
            Button button = partyHud[i].selectButton;

            if (button != null)
            {
                button.onClick.AddListener(
                    () => OnAllySlotClicked(capturedIndex)
                );
                AddHover(button.gameObject, () => hoveredAllyIndex = capturedIndex, () =>
                {
                    if (hoveredAllyIndex == capturedIndex) hoveredAllyIndex = -1;
                });
            }
        }

        rootCanvas = GetComponentInParent<Canvas>();
        if (commandPanel != null) commandHome = ((RectTransform)commandPanel.transform).anchoredPosition;
        if (targetPanel != null)
        {
            Transform hint = targetPanel.transform.Find("HintText");
            TMP_Text hintText = hint != null ? hint.GetComponent<TMP_Text>() : null;
            if (hintText != null) hintText.text = "Click the target  ·  \u2190/\u2192 + Enter  ·  Right-click: back";
        }
        if (targetCursor != null) targetCursor.gameObject.SetActive(false);
        if (advantageBanner != null) advantageBanner.alpha = 0f;

        SetPanelActive(victoryPanel, false);
        SetPanelActive(gameOverPanel, false);
        SetPanelActive(skillPanel, false);
        SetPanelActive(targetPanel, false);
        SetPanelActive(commandPanel, false);

        lanternUI = GetComponent<BattleLanternUI>();
        if (lanternUI == null) lanternUI = gameObject.AddComponent<BattleLanternUI>();
        lanternUI.Init(this);

        resultsUI = GetComponent<BattleResultsUI>();
        if (resultsUI == null) resultsUI = gameObject.AddComponent<BattleResultsUI>();
        resultsUI.Init(this);

        // Dibuat setelah BattleLanternUI menyalin panel skill, supaya panel
        // Lanternworks tidak ikut mendapat tombol halaman.
        BuildSkillPaging();

        // Petunjuk langsung di samping tombol (setelah tombol Lanternworks dibuat).
        BattleCoach coach = GetComponent<BattleCoach>();
        if (coach == null) coach = gameObject.AddComponent<BattleCoach>();
        coach.Init(this);

        // Intent di atas musuh dan QTE bertahan.
        intentUI = GetComponent<EnemyIntentUI>();
        if (intentUI == null) intentUI = gameObject.AddComponent<EnemyIntentUI>();
        intentUI.Init(this);

        qteUI = GetComponent<DefensiveQteUI>();
        if (qteUI == null) qteUI = gameObject.AddComponent<DefensiveQteUI>();
        qteUI.Init(this);

        // Minigame Falling Shelves (fase 2 Dream Dragon).
        shelvesUI = GetComponent<FallingShelvesUI>();
        if (shelvesUI == null) shelvesUI = gameObject.AddComponent<FallingShelvesUI>();
        shelvesUI.Init(this);

        // Serangan khusus bos (Deadline Swarm, Pop Quiz).
        bossSpecialUI = GetComponent<BossSpecialUI>();
        if (bossSpecialUI == null) bossSpecialUI = gameObject.AddComponent<BossSpecialUI>();
        bossSpecialUI.Init(this);
    }

    private void Start()
    {
        TrySubscribeToBattleManager();
    }

    private void OnDestroy()
    {
        if (!subscribedToBattleManager || BattleManager.instance == null)
        {
            return;
        }

        BattleManager.instance.onActorTurnStarted.RemoveListener(
            HandleActorTurnStarted
        );

        BattleManager.instance.onEnemyPhaseStarted.RemoveListener(
            HandleEnemyPhaseStarted
        );

        BattleManager.instance.onRoundStarted.RemoveListener(
            HandleRoundStarted
        );

        BattleManager.instance.onEnemyTurnStarted.RemoveListener(
            HandleEnemyTurnStarted
        );

        BattleManager.instance.onActorActionReady.RemoveListener(
            HandleActorActionReady
        );

        BattleManager.instance.onEnemiesDefeated.RemoveListener(
            HandleVictory
        );

        BattleManager.instance.onPartyDefeated.RemoveListener(
            HandleDefeat
        );
    }

    // Dipanggil dari Start() dan (kalau belum berhasil) dicoba lagi tiap
    // frame dari Update(). Ini menghindari bug: kalau subscribe cuma
    // dilakukan di OnEnable/Awake, urutan Awake antar GameObject yang
    // berbeda (BattleManager vs Canvas ini) tidak dijamin -- kalau
    // BattleManager.instance belum terisi saat itu, subscribe gagal diam-
    // diam dan seluruh panel skill/giliran tidak akan pernah update.
    private void TrySubscribeToBattleManager()
    {
        if (subscribedToBattleManager || BattleManager.instance == null)
        {
            return;
        }

        BattleManager.instance.onActorTurnStarted.AddListener(
            HandleActorTurnStarted
        );

        BattleManager.instance.onEnemyPhaseStarted.AddListener(
            HandleEnemyPhaseStarted
        );

        BattleManager.instance.onRoundStarted.AddListener(
            HandleRoundStarted
        );

        BattleManager.instance.onEnemyTurnStarted.AddListener(
            HandleEnemyTurnStarted
        );

        BattleManager.instance.onActorActionReady.AddListener(
            HandleActorActionReady
        );

        BattleManager.instance.onEnemiesDefeated.AddListener(
            HandleVictory
        );

        BattleManager.instance.onPartyDefeated.AddListener(
            HandleDefeat
        );

        subscribedToBattleManager = true;
    }

    private void Update()
    {
        if (!subscribedToBattleManager)
        {
            TrySubscribeToBattleManager();
        }

        // HP bar dibaca tiap frame (murah, tanpa alokasi) supaya damage
        // langsung terlihat update. Tombol skill hanya di-refresh saat
        // giliran berganti lewat event, bukan di sini.
        RefreshPartyHud();
        RefreshEnemyHud();

        AnimateBanners();
        UpdateTargetCursor();
        UpdateWorldTargeting();
        FollowActor();
    }

    // -------------------
    // Panel di samping karakter dan memilih sasaran langsung di arena
    // -------------------
    private void FollowActor()
    {
        bool lanternOpen = lanternUI != null && lanternUI.Panel != null && lanternUI.Panel.activeInHierarchy;
        if (currentActor == null || (mode != UiMode.Command && mode != UiMode.SkillList && !lanternOpen)) return;
        Camera view = BattleView.Camera;
        if (view == null || !BesidePoint(view, currentActor, out Vector2 anchor)) return;
        float blend = snapPanels ? 1f : 1f - Mathf.Exp(-Time.unscaledDeltaTime * 14f);
        foreach (GameObject panel in new[] { commandPanel, skillPanel, lanternUI != null ? lanternUI.Panel : null })
        {
            if (panel != null && panel.activeInHierarchy) PlaceBeside(panel.transform as RectTransform, anchor, blend);
        }

        snapPanels = false;
    }

    private float ScreenScale() => rootCanvas != null ? rootCanvas.scaleFactor : 1f;

    // Di kanan barisan party (party di kiri layar), sejajar tengah badan karakter
    // yang giliran: menu tidak menutupi anggota party lain.
    private bool BesidePoint(Camera view, Component actor, out Vector2 point)
    {
        point = default;
        if (!ScreenRectOf(view, actor, out Rect body)) return false;
        float right = body.xMax;
        if (BattleManager.instance != null)
        {
            foreach (PlayerBattle member in BattleManager.instance.party)
                if (member != null && ScreenRectOf(view, member, out Rect other)) right = Mathf.Max(right, other.xMax);
        }

        point = new Vector2(right + 30f * ScreenScale(), body.center.y);
        return true;
    }

    /// <summary>Pratinjau editor (Update tidak berjalan): panel di samping karakter.</summary>
    public void PreviewBeside(GameObject panel, Component actor, Canvas canvas)
    {
        rootCanvas = canvas;
        Canvas.ForceUpdateCanvases();
        Camera view = canvas != null ? canvas.worldCamera : null;
        if (panel == null || view == null || !BesidePoint(view, actor, out Vector2 point)) return;
        PlaceBeside(panel.transform as RectTransform, point, 1f);
    }

    // Sisi kiri-tengah panel di titik layar; dijaga di dalam layar, di bawah
    // urutan giliran dan di atas kartu HP party.
    private void PlaceBeside(RectTransform panel, Vector2 screenPoint, float blend)
    {
        RectTransform parent = panel != null ? panel.parent as RectTransform : null;
        if (parent == null) return;
        Camera uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screenPoint, uiCamera, out Vector2 local)) return;

        Rect area = parent.rect;
        Vector2 size = panel.rect.size;
        float left = Mathf.Clamp(local.x, area.xMin + 24f, area.xMax - 24f - size.x);
        float bottom = Mathf.Clamp(local.y - size.y * 0.5f, area.yMin + 150f, Mathf.Max(area.yMin + 150f, area.yMax - 250f - size.y));
        Vector2 pivotPoint = new Vector2(left + size.x * panel.pivot.x, bottom + size.y * panel.pivot.y);
        Vector2 anchorPoint = new Vector2(Mathf.Lerp(area.xMin, area.xMax, panel.anchorMin.x), Mathf.Lerp(area.yMin, area.yMax, panel.anchorMin.y));
        panel.anchoredPosition = Vector2.Lerp(panel.anchoredPosition, pivotPoint - anchorPoint, blend);
    }

    private static bool ScreenRectOf(Camera view, Component unit, out Rect rect)
    {
        rect = default;
        bool any = false;
        Bounds bounds = default;
        foreach (SpriteRenderer sprite in unit.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sprite.sprite == null || !sprite.enabled) continue;
            if (!any) bounds = sprite.bounds; else bounds.Encapsulate(sprite.bounds);
            any = true;
        }

        if (!any) return false;
        Vector2 min = new Vector2(float.MaxValue, float.MaxValue), max = new Vector2(float.MinValue, float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(i % 2 == 0 ? bounds.min.x : bounds.max.x, i / 2 % 2 == 0 ? bounds.min.y : bounds.max.y, i / 4 == 0 ? bounds.min.z : bounds.max.z);
            Vector3 point = view.WorldToScreenPoint(corner);
            if (point.z <= 0f) return false;
            min = Vector2.Min(min, point);
            max = Vector2.Max(max, point);
        }

        rect = Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        return true;
    }

    // Klik musuh/sekutu langsung di arena (bukan hanya namanya di HUD);
    // kiri/kanan + Enter juga bisa, klik kanan/Backspace kembali.
    private void UpdateWorldTargeting()
    {
        if (mode != UiMode.TargetSelect || BattleManager.instance == null || !IsPlayerInputAllowed()) return;
        Camera view = BattleView.Camera;
        if (view == null) return;

        var candidates = new List<Component>();
        if (targetingType == SkillTargetType.SingleAlly) candidates.AddRange(TargetableAllies());
        else candidates.AddRange(AliveEnemies());
        if (candidates.Count == 0) return;

        if (PointerCancel())
        {
            OnCancelTargeting();
            return;
        }

        bool overUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        Component picked = null;
        if (!overUi)
        {
            Vector2 pointer = PointerPosition();
            float best = float.MaxValue;
            foreach (Component candidate in candidates)
            {
                if (!ScreenRectOf(view, candidate, out Rect rect) || !rect.Contains(pointer)) continue;
                float area = rect.width * rect.height;
                if (area < best) { best = area; picked = candidate; }
            }
        }

        if (picked != null) SetHovered(picked);

        int step = CycleStep();
        if (step != 0)
        {
            int current = Mathf.Max(0, candidates.IndexOf(HighlightedTarget()));
            SetHovered(candidates[(current + step + candidates.Count) % candidates.Count]);
        }

        Component chosen = PointerClicked() && picked != null ? picked : ConfirmPressed() ? HighlightedTarget() : null;
        if (chosen is EnemyBattle enemy) OnEnemySlotClicked(BattleManager.instance.enemies.IndexOf(enemy));
        else if (chosen is PlayerBattle ally) OnAllySlotClicked(IndexInOrder(ally));
    }

    private void SetHovered(Component target)
    {
        if (target is EnemyBattle enemy) hoveredEnemyIndex = BattleManager.instance.enemies.IndexOf(enemy);
        else if (target is PlayerBattle ally) hoveredAllyIndex = IndexInOrder(ally);
    }

    private static int IndexInOrder(PlayerBattle member)
    {
        IReadOnlyList<PlayerBattle> ordered = BattleManager.instance.PartyInOrder;
        for (int i = 0; i < ordered.Count; i++) if (ordered[i] == member) return i;
        return -1;
    }

    private static Vector2 PointerPosition()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) return Mouse.current.position.ReadValue();
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.mousePosition;
#else
        return new Vector2(-1f, -1f);
#endif
    }

    private static bool PointerClicked()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0)) return true;
#endif
        return false;
    }

    private static bool PointerCancel()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame) return true;
        if (Keyboard.current != null && Keyboard.current.backspaceKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Backspace)) return true;
#endif
        return false;
    }

    private static bool ConfirmPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)) return true;
#endif
        return false;
    }

    private static int CycleStep()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keys = Keyboard.current;
        if (keys != null)
        {
            if (keys.rightArrowKey.wasPressedThisFrame || keys.dKey.wasPressedThisFrame || keys.downArrowKey.wasPressedThisFrame) return 1;
            if (keys.leftArrowKey.wasPressedThisFrame || keys.aKey.wasPressedThisFrame || keys.upArrowKey.wasPressedThisFrame) return -1;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.DownArrow)) return 1;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.UpArrow)) return -1;
#endif
        return 0;
    }

    // -------------------
    // Animasi tampilan
    // -------------------
    private void PulseTurnBanner()
    {
        turnBannerAge = 0f;
    }

    private void AnimateBanners()
    {
        if (turnBanner != null && turnBannerAge < 1f)
        {
            turnBannerAge = Mathf.Min(1f, turnBannerAge + Time.deltaTime / 0.22f);
            float ease = 1f - (1f - turnBannerAge) * (1f - turnBannerAge);
            turnBanner.localScale = new Vector3(Mathf.Lerp(0.86f, 1f, ease), 1f, 1f);

            CanvasGroup group = turnBanner.GetComponent<CanvasGroup>();
            if (group != null) group.alpha = ease;
        }

        if (advantageBanner != null && advantageBannerAge >= 0f)
        {
            // Muncul membesar 0,2 dtk, tahan, lalu memudar di 0,45 dtk terakhir.
            const float hold = 1.9f;
            advantageBannerAge += Time.deltaTime;
            float t = advantageBannerAge;
            advantageBanner.alpha = t < 0.2f ? t / 0.2f : t > hold ? Mathf.Clamp01(1f - (t - hold) / 0.45f) : 1f;
            advantageBanner.transform.localScale = Vector3.one * (t < 0.2f ? Mathf.Lerp(1.25f, 1f, t / 0.2f) : 1f);

            if (t > hold + 0.45f)
            {
                advantageBanner.alpha = 0f;
                advantageBannerAge = -1f;
            }
        }
    }

    // Kursor melayang di atas sasaran yang disorot (atau sasaran pertama)
    // selama memilih sasaran, seperti kursor di atas musuh pada Octopath.
    private void UpdateTargetCursor()
    {
        if (targetCursor == null)
        {
            return;
        }

        Component target = mode == UiMode.TargetSelect ? HighlightedTarget() : null;
        Camera view = target != null ? BattleView.Camera : null;

        if (view == null)
        {
            targetCursor.gameObject.SetActive(false);
            return;
        }

        Vector3 screen = view.WorldToScreenPoint(BattleHitReaction.For(target).TopPoint());
        if (screen.z <= 0f)
        {
            targetCursor.gameObject.SetActive(false);
            return;
        }

        targetCursor.gameObject.SetActive(true);
        screen.y += 26f + Mathf.Sin(Time.unscaledTime * 6f) * 6f;

        RectTransform parent = targetCursor.parent as RectTransform;
        Camera uiCamera = rootCanvas != null && rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? rootCanvas.worldCamera : null;
        if (parent != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local))
        {
            targetCursor.localPosition = local;
        }
    }

    private Component HighlightedTarget()
    {
        if (BattleManager.instance == null)
        {
            return null;
        }

        if (targetingType == SkillTargetType.SingleAlly)
        {
            IReadOnlyList<PlayerBattle> ordered = BattleManager.instance.PartyInOrder;
            if (hoveredAllyIndex >= 0 && hoveredAllyIndex < ordered.Count && IsTargetableAlly(ordered[hoveredAllyIndex]))
                return ordered[hoveredAllyIndex];

            List<PlayerBattle> allies = TargetableAllies();
            return allies.Count > 0 ? allies[0] : null;
        }

        List<EnemyBattle> enemies = BattleManager.instance.enemies;
        if (hoveredEnemyIndex >= 0 && hoveredEnemyIndex < enemies.Count && enemies[hoveredEnemyIndex] != null && !enemies[hoveredEnemyIndex].IsDead)
            return enemies[hoveredEnemyIndex];

        List<EnemyBattle> alive = AliveEnemies();
        return alive.Count > 0 ? alive[0] : null;
    }

    private bool IsTargetableAlly(PlayerBattle member) =>
        member != null && member.HasOwnHp && member.IsDead == targetingFallen;

    private static void AddHover(GameObject target, System.Action enter, System.Action exit)
    {
        EventTrigger trigger = target.GetComponent<EventTrigger>();
        if (trigger == null) trigger = target.AddComponent<EventTrigger>();

        var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener(_ => enter());
        trigger.triggers.Add(enterEntry);

        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ => exit());
        trigger.triggers.Add(exitEntry);
    }

    // -------------------
    // Event dari BattleManager
    // -------------------
    private void HandleRoundStarted(int round)
    {
        if (roundLabelText != null)
        {
            BattleAdvantage advantage = BattleManager.instance != null
                ? BattleManager.instance.Advantage
                : BattleAdvantage.Normal;

            roundLabelText.text =
                round == 1 && advantage == BattleAdvantage.PlayerFirst ? "Round 1 - First Strike!" :
                round == 1 && advantage == BattleAdvantage.EnemyFirst ? "Round 1 - Ambushed!" :
                $"Round {round}";
        }

        if (round == 1 && advantageBanner != null && BattleManager.instance != null &&
            BattleManager.instance.Advantage != BattleAdvantage.Normal)
        {
            bool first = BattleManager.instance.Advantage == BattleAdvantage.PlayerFirst;
            if (advantageBannerText != null)
            {
                advantageBannerText.text = first ? "First Strike!" : "Ambushed!";
                advantageBannerText.color = first ? new Color(1f, 0.88f, 0.55f) : new Color(1f, 0.55f, 0.5f);
            }

            advantageBannerAge = 0f;
        }

        RefreshTurnOrderBar();
    }

    private void HandleEnemyTurnStarted(EnemyBattle enemy)
    {
        if (turnLabelText != null && enemy != null)
        {
            turnLabelText.text = $"Turn: {enemy.characterName}";
            PulseTurnBanner();
        }

        RefreshTurnOrderBar();
    }

    private void HandleActorTurnStarted(PlayerBattle actor)
    {
        currentActor = actor;
        selectedEnemy = null;
        selectedAlly = null;
        pendingSkill = null;
        pendingIsBasicAttack = false;

        if (turnLabelText != null)
        {
            turnLabelText.text = actor != null
                ? $"Turn: {actor.characterName}"
                : string.Empty;
            PulseTurnBanner();
        }

        RefreshTurnOrderBar();
        RefreshSkillButtons(actor);
        ShowCommandPanel();
    }

    // Karakter yang sama boleh beraksi lagi (Glow masih cukup): panel
    // perintah muncul lagi dengan harga dan tombol yang diperbarui.
    private void HandleActorActionReady(PlayerBattle actor)
    {
        currentActor = actor;
        selectedEnemy = null;
        selectedAlly = null;
        pendingSkill = null;
        pendingIsBasicAttack = false;

        RefreshTurnOrderBar();
        RefreshSkillButtons(actor);
        ShowCommandPanel();
    }

    private void HandleEnemyPhaseStarted()
    {
        currentActor = null;
        SetMode(UiMode.Busy);

        if (turnLabelText != null)
        {
            turnLabelText.text = "Enemy Turn";
        }

        RefreshTurnOrderBar();
    }

    private void HandleVictory()
    {
        SetMode(UiMode.Busy);
        SetPanelActive(victoryPanel, true);

        // EXP Glow Share dan level up; BattleManager menunggu Continue.
        if (resultsUI != null && BattleManager.instance != null)
        {
            resultsUI.Show(BattleManager.instance.LastExpResult, BattleManager.instance.LastCharmFound);
        }

        if (turnLabelText != null)
        {
            turnLabelText.text = "Victory!";
        }
    }

    private void HandleDefeat()
    {
        SetMode(UiMode.Busy);
        SetPanelActive(gameOverPanel, true);
        EnsureRetreatButton();

        if (turnLabelText != null)
        {
            turnLabelText.text = "Defeat";
        }
    }

    // Tombol ketiga di panel kalah, dibuat dari salinan Main Menu supaya gayanya sama.
    private Button retreatButton;

    private void EnsureRetreatButton()
    {
        if (retreatButton != null || mainMenuButton == null || retryButton == null) return;

        retreatButton = Instantiate(mainMenuButton, mainMenuButton.transform.parent);
        retreatButton.name = "RetreatButton";
        retreatButton.onClick = new Button.ButtonClickedEvent();
        retreatButton.onClick.AddListener(() => BattleManager.instance?.Retreat());
        TMP_Text label = retreatButton.GetComponentInChildren<TMP_Text>(true);
        if (label != null) label.text = BattleManager.RetreatsToEntrance ? "Retreat to Entrance" : "Retreat to Village";

        // Di antara Retry dan Main Menu. Baris tombol dilebarkan untuk tiga tombol.
        retreatButton.transform.SetSiblingIndex(mainMenuButton.transform.GetSiblingIndex());
        var row = retreatButton.transform.parent as RectTransform;
        var layout = row != null ? row.GetComponent<HorizontalLayoutGroup>() : null;
        if (layout != null)
        {
            const float width = 210f;
            foreach (Button button in new[] { retryButton, retreatButton, mainMenuButton })
            {
                var rect = (RectTransform)button.transform;
                rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
                var element = button.GetComponent<LayoutElement>();
                if (element != null) { element.preferredWidth = width; element.minWidth = width; }
            }

            row.sizeDelta = new Vector2(width * 3f + layout.spacing * 2f, row.sizeDelta.y);
            if (gameOverPanel != null && gameOverPanel.transform is RectTransform panel && panel.sizeDelta.x < row.sizeDelta.x + 60f)
                panel.sizeDelta = new Vector2(row.sizeDelta.x + 60f, panel.sizeDelta.y);
        }
        else if (row != null)
        {
            var retry = (RectTransform)retryButton.transform;
            var menu = (RectTransform)mainMenuButton.transform;
            var rect = (RectTransform)retreatButton.transform;
            Vector2 step = menu.anchoredPosition - retry.anchoredPosition;
            rect.anchoredPosition = menu.anchoredPosition;
            menu.anchoredPosition += step;
        }
    }

    // -------------------
    // Mode panel
    // -------------------
    private void SetMode(UiMode newMode)
    {
        // Panel yang baru muncul langsung di samping karakter (tanpa meluncur dari pojok).
        if (newMode != mode) snapPanels = true;
        mode = newMode;

        SetPanelActive(commandPanel, newMode == UiMode.Command);
        SetPanelActive(skillPanel, newMode == UiMode.SkillList);
        SetPanelActive(targetPanel, newMode == UiMode.TargetSelect);
        if (lanternUI != null) lanternUI.HidePanel();

        // Panel sasaran menempati tempat banner giliran.
        if (turnBanner != null) turnBanner.gameObject.SetActive(newMode != UiMode.TargetSelect);
    }

    // Nama panjang ("Lajackal of the Sorrowful Moon") dipendekkan ke kata
    // pertama supaya muat di chip urutan giliran.
    public static string ShortName(string name)
    {
        if (string.IsNullOrEmpty(name) || name.Length <= 16) return name;
        int space = name.IndexOf(' ');
        return space > 0 ? name.Substring(0, space) : name;
    }

    // Dipakai BattleLanternUI saat panel Brighten/Install dibuka/ditutup.
    public void HideCommandPanels() => SetMode(UiMode.Busy);

    public void ReturnToCommandPanel()
    {
        if (IsPlayerInputAllowed())
        {
            ShowCommandPanel();
        }
    }

    private void ShowCommandPanel()
    {
        SetMode(UiMode.Command);
        // Kamera mendekat ke karakter yang memilih perintah.
        if (currentActor != null) BattleCamera.Command(currentActor);

        // Karakter utama tidak menyerang langsung, jadi Attack tidak
        // masuk akal untuknya. Defend dipertahankan supaya gilirannya
        // tetap bisa dilewati kalau semua skill dukungannya cooldown.
        bool canAttack =
            currentActor != null &&
            currentActor.HasOwnHp;

        if (attackButton != null)
        {
            attackButton.gameObject.SetActive(canAttack);
        }
    }

    // -------------------
    // Tombol skill
    // -------------------
    private void BuildSkillPaging()
    {
        if (skillPanel == null || skillBackButton == null)
        {
            return;
        }

        foreach (TMP_Text text in skillPanel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.name == "Header")
            {
                skillHeader = text;
            }
        }

        skillPrevButton = MakePageButton("SkillPrevButton", new Vector2(0f, 1f), new Vector2(16f, -10f), -1);
        skillNextButton = MakePageButton("SkillNextButton", new Vector2(1f, 1f), new Vector2(-16f, -10f), 1);
    }

    // Salinan tombol Kembali: ikon panahnya di tengah, dibalik untuk halaman berikutnya.
    private Button MakePageButton(string name, Vector2 corner, Vector2 offset, int step)
    {
        GameObject copy = Instantiate(skillBackButton.gameObject, skillPanel.transform);
        copy.name = name;

        TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.text = string.Empty;
        }

        if (copy.transform.Find("Icon") is RectTransform icon)
        {
            icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
            icon.anchoredPosition = Vector2.zero;
            icon.localScale = new Vector3(step < 0 ? 1f : -1f, 1f, 1f);
        }

        var rect = (RectTransform)copy.transform;
        rect.anchorMin = rect.anchorMax = corner;
        rect.pivot = corner;
        rect.anchoredPosition = offset;
        rect.sizeDelta = new Vector2(52f, 34f);

        Button button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            skillPage += step;
            RefreshSkillButtons(currentActor);
        });

        return button;
    }

    // Skill di panel: yang sudah terbuka, tanpa Attack biasa (sudah ada
    // tombolnya sendiri), sesuai urutan Tabel 3.3-3.5.
    private static List<SkillData> SkillListFor(PlayerBattle actor)
    {
        return actor != null
            ? actor.GetUnlockedSkills().FindAll(skill => !skill.isBasicAttack)
            : new List<SkillData>();
    }

    private void RefreshSkillButtons(PlayerBattle actor)
    {
        // Pakai skill yang SUDAH TERBUKA saja (syarat level, Lantern Part,
        // dan quest), bukan List Skills mentah -- skill yang masih terkunci
        // tidak muncul jadi tombol sama sekali.
        List<SkillData> allSkills = SkillListFor(actor);
        int perPage = Mathf.Max(1, skillButtons.Count);
        int pages = Mathf.Max(1, Mathf.CeilToInt(allSkills.Count / (float)perPage));
        skillPage = Mathf.Clamp(skillPage, 0, pages - 1);

        if (skillHeader != null)
        {
            skillHeader.text = pages > 1 ? $"Skill {skillPage + 1}/{pages}" : "Skill";
        }

        if (skillPrevButton != null) skillPrevButton.gameObject.SetActive(pages > 1);
        if (skillNextButton != null) skillNextButton.gameObject.SetActive(pages > 1);
        if (skillPrevButton != null) skillPrevButton.interactable = skillPage > 0;
        if (skillNextButton != null) skillNextButton.interactable = skillPage < pages - 1;

        List<SkillData> unlockedSkills = allSkills.GetRange(
            skillPage * perPage,
            Mathf.Min(perPage, allSkills.Count - skillPage * perPage)
        );

        for (int i = 0; i < skillButtons.Count; i++)
        {
            SkillButtonSlot slot = skillButtons[i];

            if (slot.button == null)
            {
                continue;
            }

            SkillData skill =
                i < unlockedSkills.Count
                    ? unlockedSkills[i]
                    : null;

            slot.button.gameObject.SetActive(skill != null);

            if (skill == null)
            {
                continue;
            }

            if (slot.label != null)
            {
                slot.label.text = skill.skillName;
            }

            bool available = IsSkillAffordable(actor, skill);

            slot.button.interactable = available;

            if (slot.statusLabel != null)
            {
                slot.statusLabel.text = BuildSkillStatusText(actor, skill);
            }

            SkillData capturedSkill = skill;

            slot.button.onClick.RemoveAllListeners();
            slot.button.onClick.AddListener(
                () => OnSkillClicked(capturedSkill)
            );

            if (skillDescriptionText != null)
            {
                EventTrigger trigger = slot.button.GetComponent<EventTrigger>();
                if (trigger == null) trigger = slot.button.gameObject.AddComponent<EventTrigger>();
                trigger.triggers.Clear();

                foreach (EventTriggerType type in new[] { EventTriggerType.PointerEnter, EventTriggerType.Select })
                {
                    var entry = new EventTrigger.Entry { eventID = type };
                    entry.callback.AddListener(_ => ShowSkillDescription(capturedSkill));
                    trigger.triggers.Add(entry);
                }
            }
        }

        ShowSkillDescription(unlockedSkills.Count > 0 ? unlockedSkills[0] : null);
    }

    // Skill bisa dipakai kalau sudah terbuka, belum habis batas pakainya,
    // Warmth-nya cukup (Coreflame Resonance), dan Glow-nya cukup.
    private static bool IsSkillAffordable(PlayerBattle actor, SkillData skill)
    {
        BattleLantern lantern = BattleManager.instance != null ? BattleManager.instance.Lantern : null;

        if (actor == null || skill == null || lantern == null)
        {
            return actor != null && actor.IsSkillAvailable(skill);
        }

        return lantern.IsSkillUsable(actor, skill) && lantern.CanAfford(lantern.CostOf(skill));
    }

    private static string CostText(SkillData skill)
    {
        if (skill.requiresFullWarmth)
        {
            return "Warmth";
        }

        BattleLantern lantern = BattleManager.instance != null ? BattleManager.instance.Lantern : null;
        int halves = lantern != null ? lantern.CostOf(skill) : skill.GlowCostHalves;
        return Lanternworks.FormatGlow(halves) + " Glow";
    }

    private void ShowSkillDescription(SkillData skill)
    {
        if (skillDescriptionText == null)
        {
            return;
        }

        if (skill == null)
        {
            skillDescriptionText.text = string.Empty;
            return;
        }

        string cooldown = skill.cooldownTurns > 0
            ? $" · Cooldown {skill.cooldownTurns}"
            : skill.oncePerBattle ? " · Once per battle" : string.Empty;
        int remaining = currentActor != null ? currentActor.GetCooldownRemaining(skill) : 0;
        string wait = remaining > 0
            ? $"\n<color=#C98A6A>Ready in {remaining} round{(remaining == 1 ? string.Empty : "s")}.</color>"
            : string.Empty;
        string extra = $"  <color=#B5AC98>({CostText(skill)}{cooldown})</color>{wait}";

        skillDescriptionText.text = $"<color=#F2D48A>{skill.skillName}</color>\n{skill.description}{extra}";
    }

    private static string BuildSkillStatusText(
        PlayerBattle actor, SkillData skill
    )
    {
        if (actor == null || skill == null)
        {
            return string.Empty;
        }

        int cooldown = actor.GetCooldownRemaining(skill);
        if (cooldown > 0)
        {
            return $"CD {cooldown}";
        }

        if (!actor.IsSkillAvailable(skill) && (skill.oncePerBattle || skill.oncePerTurn))
        {
            return "Used";
        }

        return CostText(skill);
    }

    // -------------------
    // Klik tombol perintah
    // -------------------
    private void OnAttackClicked()
    {
        if (mode != UiMode.Command || !IsPlayerInputAllowed())
        {
            return;
        }

        pendingSkill = null;
        pendingIsBasicAttack = true;
        targetingFallen = false;

        BeginTargeting(SkillTargetType.SingleEnemy, "Click an enemy");
    }

    private void OnOpenSkillListClicked()
    {
        if (mode != UiMode.Command || !IsPlayerInputAllowed())
        {
            return;
        }

        skillPage = 0;
        RefreshSkillButtons(currentActor);
        SetMode(UiMode.SkillList);
    }

    private void OnDefendClicked()
    {
        if (mode != UiMode.Command || !IsPlayerInputAllowed())
        {
            return;
        }

        SetMode(UiMode.Busy);
        BattleManager.instance?.Defend();
    }

    private void OnSkillClicked(SkillData skill)
    {
        if (mode != UiMode.SkillList || !IsPlayerInputAllowed())
        {
            return;
        }

        if (currentActor == null || !IsSkillAffordable(currentActor, skill))
        {
            return;
        }

        pendingSkill = skill;
        pendingIsBasicAttack = false;

        // Skill area / heal otomatis tidak perlu pemilihan sasaran.
        if (!NeedsTargetSelection(skill.targetType))
        {
            ExecutePendingAction();
            return;
        }

        targetingFallen = skill.effectType == SkillEffectType.Revive;

        BeginTargeting(
            skill.targetType,
            targetingFallen ? "Click a fallen ally"
                : skill.targetType == SkillTargetType.SingleAlly ? "Click an ally"
                : "Click an enemy"
        );
    }

    private static bool NeedsTargetSelection(SkillTargetType targetType)
    {
        return
            targetType == SkillTargetType.SingleEnemy ||
            targetType == SkillTargetType.SingleAlly;
    }

    private void BeginTargeting(SkillTargetType targetType, string prompt)
    {
        selectedEnemy = null;
        selectedAlly = null;
        targetingType = targetType;
        hoveredEnemyIndex = -1;
        hoveredAllyIndex = -1;

        if (targetPromptText != null)
        {
            targetPromptText.text = prompt;
        }

        SetMode(UiMode.TargetSelect);
        // Kamera mundur supaya semua sasaran terlihat dan bisa diklik.
        BattleCamera.Home();

        // Kalau cuma tersisa satu sasaran yang mungkin, langsung jalan
        // saja -- tidak perlu menyuruh pemain mengklik satu-satunya
        // pilihan yang ada.
        if (targetType == SkillTargetType.SingleEnemy)
        {
            List<EnemyBattle> alive = AliveEnemies();

            if (alive.Count == 1)
            {
                selectedEnemy = alive[0];
                ExecutePendingAction();
            }

            return;
        }

        List<PlayerBattle> allies = TargetableAllies();

        if (allies.Count == 1)
        {
            selectedAlly = allies[0];
            ExecutePendingAction();
        }
    }

    private void OnCancelTargeting()
    {
        selectedEnemy = null;
        selectedAlly = null;

        if (pendingIsBasicAttack)
        {
            pendingIsBasicAttack = false;
            ShowCommandPanel();
            return;
        }

        pendingSkill = null;
        RefreshSkillButtons(currentActor);
        SetMode(UiMode.SkillList);
        if (currentActor != null) BattleCamera.Command(currentActor);
    }

    private void OnEnemySlotClicked(int index)
    {
        if (
            BattleManager.instance == null ||
            index >= BattleManager.instance.enemies.Count
        )
        {
            return;
        }

        EnemyBattle clicked = BattleManager.instance.enemies[index];

        if (clicked == null || clicked.IsDead)
        {
            return;
        }

        selectedEnemy = clicked;

        if (mode == UiMode.TargetSelect)
        {
            ExecutePendingAction();
        }
    }

    private void OnAllySlotClicked(int index)
    {
        // Pakai PartyInOrder, bukan party mentah -- slot HUD disusun
        // MC, teman perempuan, teman laki-laki, jadi indeksnya harus
        // dibaca dari daftar yang sama supaya klik tidak salah sasaran.
        if (
            BattleManager.instance == null ||
            index >= BattleManager.instance.PartyInOrder.Count
        )
        {
            return;
        }

        PlayerBattle clicked = BattleManager.instance.PartyInOrder[index];

        // Sasaran harus punya HP; Rekindle justru memilih yang pingsan.
        if (!IsTargetableAlly(clicked))
        {
            return;
        }

        selectedAlly = clicked;

        if (mode == UiMode.TargetSelect)
        {
            ExecutePendingAction();
        }
    }

    private void ExecutePendingAction()
    {
        if (BattleManager.instance == null)
        {
            return;
        }

        BattleManager.instance.SelectEnemyTarget(selectedEnemy);
        BattleManager.instance.SelectAllyTarget(selectedAlly);

        SetMode(UiMode.Busy);

        if (pendingIsBasicAttack)
        {
            pendingIsBasicAttack = false;
            BattleManager.instance.PlayerAttack();
            return;
        }

        SkillData skill = pendingSkill;
        pendingSkill = null;

        BattleManager.instance.UseSpecificSkill(skill);
    }

    private bool IsPlayerInputAllowed()
    {
        return
            BattleManager.instance != null &&
            BattleManager.instance.IsWaitingForPlayerInput;
    }

    private static List<EnemyBattle> AliveEnemies()
    {
        List<EnemyBattle> alive = new List<EnemyBattle>();

        if (BattleManager.instance == null)
        {
            return alive;
        }

        List<EnemyBattle> all = BattleManager.instance.enemies;

        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && !all[i].IsDead)
            {
                alive.Add(all[i]);
            }
        }

        return alive;
    }

    private List<PlayerBattle> TargetableAllies()
    {
        List<PlayerBattle> allies = new List<PlayerBattle>();

        if (BattleManager.instance == null)
        {
            return allies;
        }

        List<PlayerBattle> all = BattleManager.instance.party;

        for (int i = 0; i < all.Count; i++)
        {
            if (IsTargetableAlly(all[i]))
            {
                allies.Add(all[i]);
            }
        }

        return allies;
    }

    // -------------------
    // Bar urutan giliran
    // -------------------
    private void RefreshTurnOrderBar()
    {
        if (turnOrderSlots.Count == 0 || BattleManager.instance == null)
        {
            return;
        }

        if (BattleManager.instance.turnOrderMode == TurnOrderMode.Speed)
        {
            FillTimelineSlots(turnOrderSlots, BattleManager.instance.Timeline, true);
            FillTimelineSlots(nextTurnOrderSlots, BattleManager.instance.NextTimeline, false);
            return;
        }

        IReadOnlyList<PlayerBattle> order =
            BattleManager.instance.TurnOrder;

        for (int i = 0; i < turnOrderSlots.Count; i++)
        {
            TMP_Text slot = turnOrderSlots[i];

            if (slot == null)
            {
                continue;
            }

            if (i >= order.Count || order[i] == null)
            {
                slot.gameObject.SetActive(false);
                continue;
            }

            slot.gameObject.SetActive(true);
            slot.text = order[i].characterName;
            Portrait(SlotBox(slot).transform, slot, order[i], null, false);

            bool isCurrent =
                order[i] == BattleManager.instance.CurrentActor;

            slot.color = isCurrent
                ? turnOrderActiveColor
                : turnOrderIdleColor;
        }
    }

    // Mode Speed: party dan musuh dalam satu baris menurut SPD. Yang sedang
    // jalan disorot, yang sudah jalan diredupkan, musuh berwarna merah.
    private void FillTimelineSlots(List<TMP_Text> slots, IReadOnlyList<BattleTurn> order, bool isCurrentRound)
    {
        if (slots.Count == 0 || slots[slots.Count - 1] == null)
        {
            return;
        }

        // Slot berupa kotak (Image) berisi Label di dalam layout group: yang
        // diduplikasi dan disembunyikan adalah kotaknya.
        while (slots.Count < order.Count)
        {
            TMP_Text template = slots[slots.Count - 1];
            GameObject box = SlotBox(template);
            GameObject copy = Instantiate(box, box.transform.parent);
            copy.name = box.name + " " + slots.Count;
            slots.Add(box == template.gameObject
                ? copy.GetComponent<TMP_Text>()
                : copy.GetComponentInChildren<TMP_Text>(true));
        }

        BattleTurn current = isCurrentRound ? BattleManager.instance.CurrentTurn : null;
        int currentIndex = -1;
        for (int i = 0; i < order.Count; i++)
        {
            if (order[i] == current) currentIndex = i;
        }

        for (int i = 0; i < slots.Count; i++)
        {
            TMP_Text slot = slots[i];

            if (slot == null)
            {
                continue;
            }

            if (i >= order.Count || order[i] == null || !order[i].CanAct)
            {
                SlotBox(slot).SetActive(false);
                continue;
            }

            GameObject box = SlotBox(slot);
            box.SetActive(true);
            slot.gameObject.SetActive(true);
            slot.text = ShortName(order[i].Name);
            Portrait(box.transform, slot, order[i].member, order[i].enemy, false);

            bool isCurrent = order[i] == current;
            bool isDone = isCurrentRound && currentIndex >= 0 && i < currentIndex;

            slot.color =
                isCurrent ? turnOrderActiveColor :
                isDone ? turnOrderDoneColor :
                order[i].IsEnemy ? turnOrderEnemyColor :
                turnOrderIdleColor;

            // Slot berupa kotak: warnai kotaknya, besarkan yang sedang jalan,
            // dan tampilkan penanda (child "Marker") di atasnya.
            if (box != slot.gameObject)
            {
                Image chip = box.GetComponent<Image>();
                if (chip != null)
                {
                    chip.color =
                        isCurrent ? turnChipActiveColor :
                        isDone ? turnChipDoneColor :
                        order[i].IsEnemy ? turnChipEnemyColor :
                        turnChipPartyColor;
                }

                box.transform.localScale = Vector3.one * (isCurrent ? 1.12f : 1f);

                Transform marker = box.transform.Find("Marker");
                if (marker != null) marker.gameObject.SetActive(isCurrent);
            }
        }
    }

    // Shared identity presentation for the HP cards and turn timeline.
    private static void Portrait(Transform parent, TMP_Text label, PlayerBattle member, EnemyBattle enemy, bool hpCard)
    {
        Sprite sprite = null;
        if (member != null)
        {
            int index = member.role == PartyRole.MC ? 0 : member.role == PartyRole.FemaleFriend ? 1 : 2;
            var theme = FieldHudTheme.Current;
            if (theme != null && index < theme.portraits.Length) sprite = theme.portraits[index];
        }
        var actor = member != null ? member.transform : enemy != null ? enemy.transform : null;
        if (sprite == null && actor != null) sprite = actor.GetComponentInChildren<SpriteRenderer>()?.sprite;
        var child = parent.Find("IdentityPortrait");
        Image portrait;
        if (child == null)
        {
            var go = new GameObject("IdentityPortrait", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            portrait = go.GetComponent<Image>();
            portrait.raycastTarget = false;
            portrait.preserveAspect = true;
        }
        else portrait = child.GetComponent<Image>();
        portrait.sprite = sprite;
        portrait.enabled = sprite != null;
        RectTransform rect = portrait.rectTransform;
        // Kartu HP: potret lebih besar supaya Ivo/Wren/Corin langsung dikenali.
        float size = hpCard ? 46f : 30f;
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        // Potret dicerminkan (menghadap kanan, ke arah nama); pivot di tengah supaya
        // cerminannya tetap di tempat yang sama.
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(8f + size / 2f, (hpCard ? -2f : -4f) - size / 2f);
        rect.sizeDelta = new Vector2(size, size);
        rect.localScale = new Vector3(-1f, 1f, 1f);
        var textRect = label.rectTransform;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.offsetMin = new Vector2(hpCard ? 60f : 42f, hpCard ? -44f : -36f);
        textRect.offsetMax = new Vector2(hpCard ? -126f : -6f, hpCard ? -6f : -4f);
        label.enableAutoSizing = true;
        label.fontSizeMin = hpCard ? 16f : 12f;
        label.fontSizeMax = hpCard ? 22f : 18f;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.margin = Vector4.zero;
        label.transform.SetAsLastSibling();
        portrait.transform.SetAsLastSibling();
    }

    private static GameObject SlotBox(TMP_Text label)
    {
        Transform parent = label.transform.parent;
        bool parentIsBox = parent != null && parent.parent != null &&
            parent.parent.GetComponent<UnityEngine.UI.LayoutGroup>() != null;
        return parentIsBox ? parent.gameObject : label.gameObject;
    }

    // -------------------
    // HUD refresh
    // -------------------
    private void RefreshPartyHud()
    {
        if (BattleManager.instance == null)
        {
            return;
        }

        for (int i = 0; i < partyHud.Count; i++)
        {
            PartyHudSlot slot = partyHud[i];

            IReadOnlyList<PlayerBattle> ordered =
                BattleManager.instance.PartyInOrder;

            PlayerBattle member =
                i < ordered.Count
                    ? ordered[i]
                    : null;

            if (member == null)
            {
                SetPartySlotVisible(slot, false);
                continue;
            }

            SetPartySlotVisible(slot, true);
            if (slot.nameText != null) Portrait(slot.nameText.transform.parent, slot.nameText, member, null, true);

            if (slot.nameText != null)
            {
                slot.nameText.text = member.Level > 0
                    ? $"{member.characterName} <size=70%><color=#C9B68A>Lv {member.Level}</color></size>"
                    : member.characterName;
            }

            // Karakter utama tidak punya status HP -- bar HP-nya diganti
            // daftar cooldown skill dukungannya.
            bool showHp = member.HasOwnHp;

            if (slot.hpRoot != null)
            {
                slot.hpRoot.SetActive(showHp);
            }

            if (showHp)
            {
                if (slot.hpFillImage != null && member.maxHP > 0)
                {
                    float fill = Mathf.Clamp01((float)member.CurrentHP / member.maxHP);
                    slot.hpFillImage.fillAmount = fill;
                    slot.hpFillImage.color = Color.Lerp(partyHpLowColor, partyHpColor, Mathf.InverseLerp(0.15f, 0.45f, fill));
                    UpdateTrail(slot.hpTrailImage, fill, ref slot.lastFill, ref slot.trailHoldUntil);
                }

                if (slot.hpText != null)
                {
                    slot.hpText.text = $"{member.CurrentHP}/{member.maxHP}";
                }
            }

            if (slot.cooldownText != null)
            {
                slot.cooldownText.gameObject.SetActive(!showHp);

                if (!showHp)
                {
                    slot.cooldownText.text = BuildCooldownSummary(member);
                }
            }

            if (slot.turnIndicator != null)
            {
                bool isCurrentTurn =
                    !member.IsDead &&
                    member == BattleManager.instance.CurrentActor;

                slot.turnIndicator.SetActive(isCurrentTurn);
            }
        }
    }

    // Ringkasan jeda penggunaan skill karakter utama, mis.
    // "Heal 2  Guard Order 1". Skill yang siap pakai tidak ditulis
    // supaya barisnya tetap pendek.
    private static string BuildCooldownSummary(PlayerBattle member)
    {
        List<SkillData> unlocked = member.GetUnlockedSkills();
        List<string> parts = new List<string>();

        for (int i = 0; i < unlocked.Count; i++)
        {
            int cooldown = member.GetCooldownRemaining(unlocked[i]);

            if (cooldown > 0)
            {
                parts.Add($"{unlocked[i].skillName} {cooldown}");
            }
        }

        return parts.Count > 0
            ? string.Join("   ", parts)
            : "All skills ready";
    }

    private void RefreshEnemyHud()
    {
        if (BattleManager.instance == null)
        {
            return;
        }

        for (int i = 0; i < enemyHud.Count; i++)
        {
            EnemyHudSlot slot = enemyHud[i];

            EnemyBattle member =
                i < BattleManager.instance.enemies.Count
                    ? BattleManager.instance.enemies[i]
                    : null;

            if (member == null || member.IsDead)
            {
                SetEnemySlotVisible(slot, false);
                continue;
            }

            SetEnemySlotVisible(slot, true);

            if (slot.nameText != null)
            {
                slot.nameText.text = member.Level > 0
                    ? $"{member.characterName} <size=70%><color=#E0A08A>Lv {member.Level}</color></size>"
                    : member.characterName;
            }

            if (slot.hpFillImage != null && member.maxHP > 0)
            {
                float fill = Mathf.Clamp01((float)member.CurrentHP / member.maxHP);
                slot.hpFillImage.fillAmount = fill;
                UpdateTrail(slot.hpTrailImage, fill, ref slot.lastFill, ref slot.trailHoldUntil);
            }

            if (slot.hpText != null)
            {
                slot.hpText.text = $"{member.CurrentHP}/{member.maxHP}";
            }

            if (slot.selectedIndicator != null)
            {
                // Saat memilih sasaran, slot yang disorot kursor ikut menyala.
                bool highlighted = member == selectedEnemy ||
                    (mode == UiMode.TargetSelect && targetingType != SkillTargetType.SingleAlly &&
                     (Component)member == HighlightedTarget());
                slot.selectedIndicator.SetActive(highlighted);
            }
        }
    }

    // Jejak damage: menahan nilai lama 0,35 dtk lalu turun mengejar bar HP.
    // Heal langsung menyamakan jejak dengan HP.
    private static void UpdateTrail(Image trail, float fill, ref float lastFill, ref float holdUntil)
    {
        if (trail == null)
        {
            return;
        }

        if (lastFill < 0f || fill > trail.fillAmount)
        {
            trail.fillAmount = fill;
        }
        else if (fill < lastFill - 0.0001f)
        {
            holdUntil = Time.time + 0.35f;
        }
        else if (Time.time >= holdUntil)
        {
            trail.fillAmount = Mathf.MoveTowards(trail.fillAmount, fill, Time.deltaTime * 0.9f);
        }

        lastFill = fill;
    }

    private static void SetPanelActive(GameObject panel, bool active)
    {
        if (panel != null)
        {
            panel.SetActive(active);
        }
    }

    private static void SetPartySlotVisible(PartyHudSlot slot, bool visible)
    {
        if (slot.slotRoot != null) slot.slotRoot.SetActive(visible);
        if (slot.nameText != null) slot.nameText.gameObject.SetActive(visible);
        if (slot.hpRoot != null && !visible) slot.hpRoot.SetActive(false);
        if (slot.hpFillImage != null) slot.hpFillImage.gameObject.SetActive(visible);
        if (slot.hpText != null) slot.hpText.gameObject.SetActive(visible);
        if (slot.selectButton != null) slot.selectButton.gameObject.SetActive(visible);
        if (!visible && slot.cooldownText != null) slot.cooldownText.gameObject.SetActive(false);
        if (!visible && slot.turnIndicator != null) slot.turnIndicator.SetActive(false);
    }

    private static void SetEnemySlotVisible(EnemyHudSlot slot, bool visible)
    {
        if (slot.slotRoot != null) slot.slotRoot.SetActive(visible);
        if (slot.nameText != null) slot.nameText.gameObject.SetActive(visible);
        if (slot.hpFillImage != null) slot.hpFillImage.gameObject.SetActive(visible);
        if (slot.hpText != null) slot.hpText.gameObject.SetActive(visible);
        if (slot.selectButton != null) slot.selectButton.gameObject.SetActive(visible);
        if (!visible && slot.selectedIndicator != null) slot.selectedIndicator.SetActive(false);
    }
}

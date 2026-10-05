using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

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
// sasaran. Tidak ada urutan berbasis Speed di mana pun.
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

        public TMP_Text hpText;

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

        public TMP_Text hpText;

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

    [Header("Panel Hasil")]
    public GameObject victoryPanel;
    public GameObject gameOverPanel;
    public Button retryButton;
    public Button mainMenuButton;

    [Header("Warna")]
    public Color turnOrderActiveColor = new Color(1f, 0.85f, 0.3f, 1f);
    public Color turnOrderIdleColor = new Color(0.8f, 0.8f, 0.85f, 1f);

    private UiMode mode = UiMode.Busy;
    private EnemyBattle selectedEnemy;
    private PlayerBattle selectedAlly;
    private PlayerBattle currentActor;
    private SkillData pendingSkill;
    private bool pendingIsBasicAttack;
    private bool subscribedToBattleManager;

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
            }
        }

        SetPanelActive(victoryPanel, false);
        SetPanelActive(gameOverPanel, false);
        SetPanelActive(skillPanel, false);
        SetPanelActive(targetPanel, false);
        SetPanelActive(commandPanel, false);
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
    }

    // -------------------
    // Event dari BattleManager
    // -------------------
    private void HandleRoundStarted(int round)
    {
        if (roundLabelText != null)
        {
            roundLabelText.text = $"Ronde {round}";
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
                ? $"Giliran: {actor.characterName}"
                : string.Empty;
        }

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
            turnLabelText.text = "Giliran Musuh";
        }

        RefreshTurnOrderBar();
    }

    private void HandleVictory()
    {
        SetMode(UiMode.Busy);
        SetPanelActive(victoryPanel, true);

        if (turnLabelText != null)
        {
            turnLabelText.text = "Menang!";
        }
    }

    private void HandleDefeat()
    {
        SetMode(UiMode.Busy);
        SetPanelActive(gameOverPanel, true);

        if (turnLabelText != null)
        {
            turnLabelText.text = "Kalah";
        }
    }

    // -------------------
    // Mode panel
    // -------------------
    private void SetMode(UiMode newMode)
    {
        mode = newMode;

        SetPanelActive(commandPanel, newMode == UiMode.Command);
        SetPanelActive(skillPanel, newMode == UiMode.SkillList);
        SetPanelActive(targetPanel, newMode == UiMode.TargetSelect);
    }

    private void ShowCommandPanel()
    {
        SetMode(UiMode.Command);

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
    private void RefreshSkillButtons(PlayerBattle actor)
    {
        // Pakai skill yang SUDAH TERBUKA saja (SkillData.IsUnlocked),
        // bukan List Skills mentah -- supaya skill yang masih terkunci
        // (mis. menunggu Coreflame - World) tidak muncul jadi tombol
        // sama sekali, bukan cuma disembunyikan.
        List<SkillData> unlockedSkills =
            actor != null
                ? actor.GetUnlockedSkills()
                : new List<SkillData>();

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

            bool available =
                actor != null && actor.IsSkillAvailable(skill);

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
        }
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

        if (!actor.IsSkillAvailable(skill) && skill.oncePerBattle)
        {
            return "Terpakai";
        }

        return skill.UsesQte ? "QTE" : string.Empty;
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

        BeginTargeting(SkillTargetType.SingleEnemy, "Pilih musuh");
    }

    private void OnOpenSkillListClicked()
    {
        if (mode != UiMode.Command || !IsPlayerInputAllowed())
        {
            return;
        }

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

        if (currentActor == null || !currentActor.IsSkillAvailable(skill))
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

        BeginTargeting(
            skill.targetType,
            skill.targetType == SkillTargetType.SingleAlly
                ? "Pilih anggota party"
                : "Pilih musuh"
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

        if (targetPromptText != null)
        {
            targetPromptText.text = prompt;
        }

        SetMode(UiMode.TargetSelect);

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

        // Karakter utama tidak punya HP, jadi tidak bisa jadi sasaran
        // skill dukungan.
        if (clicked == null || !clicked.HasOwnHp || clicked.IsDead)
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

    private static List<PlayerBattle> TargetableAllies()
    {
        List<PlayerBattle> allies = new List<PlayerBattle>();

        if (BattleManager.instance == null)
        {
            return allies;
        }

        List<PlayerBattle> all = BattleManager.instance.party;

        for (int i = 0; i < all.Count; i++)
        {
            if (all[i] != null && all[i].HasOwnHp && !all[i].IsDead)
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

            bool isCurrent =
                order[i] == BattleManager.instance.CurrentActor;

            slot.color = isCurrent
                ? turnOrderActiveColor
                : turnOrderIdleColor;
        }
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

            if (slot.nameText != null)
            {
                slot.nameText.text = member.characterName;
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
                    slot.hpFillImage.fillAmount =
                        Mathf.Clamp01((float)member.CurrentHP / member.maxHP);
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
            : "Semua skill siap";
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
                slot.nameText.text = member.characterName;
            }

            if (slot.hpFillImage != null && member.maxHP > 0)
            {
                slot.hpFillImage.fillAmount =
                    Mathf.Clamp01((float)member.CurrentHP / member.maxHP);
            }

            if (slot.hpText != null)
            {
                slot.hpText.text = $"{member.CurrentHP}/{member.maxHP}";
            }

            if (slot.selectedIndicator != null)
            {
                slot.selectedIndicator.SetActive(member == selectedEnemy);
            }
        }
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
        if (slot.nameText != null) slot.nameText.gameObject.SetActive(visible);
        if (slot.hpFillImage != null) slot.hpFillImage.gameObject.SetActive(visible);
        if (slot.hpText != null) slot.hpText.gameObject.SetActive(visible);
        if (slot.selectButton != null) slot.selectButton.gameObject.SetActive(visible);
        if (!visible && slot.selectedIndicator != null) slot.selectedIndicator.SetActive(false);
    }
}

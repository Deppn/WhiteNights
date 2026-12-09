using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Tambahan UI untuk Glow dan Lanternworks di Battle Canvas yang sudah ada.
// Semuanya dibuat saat runtime dengan menyalin gaya tombol/panel buatan
// Tools > Battle > Buat Battle Canvas, jadi scene Battle tidak perlu dibangun
// ulang:
//   - Glow Meter di atas panel perintah (pip Glow berbentuk nyala, Warmth, Glow ronde berikutnya,
//     isi frame, urutan token Spark > Flame > Blaze, tombol "?" ke panduan Glow)
//   - tombol Brighten, Install (khusus Ivo), dan End Turn di panel perintah
//   - panel Lanternworks (salinan panel skill) untuk memilih frame/charm
[DisallowMultipleComponent]
public sealed class BattleLanternUI : MonoBehaviour
{
    private enum PanelKind
    {
        None,
        Brighten,
        Install
    }

    private BattleUIController controller;
    private RectTransform glowMeter;
    private readonly List<Image> pipFills = new List<Image>();
    private readonly List<GameObject> pips = new List<GameObject>();
    private TMP_Text glowText;
    private bool flamePips;
    private TMP_Text incomeText;
    private TMP_Text frameText;
    private TMP_Text tokenText;
    private LanternBoardUI board;

    private Button brightenButton;
    private Button installButton;
    private Button endTurnButton;

    private GameObject lanternPanel;
    private TMP_Text lanternHeader;
    private TMP_Text lanternDescription;
    private Button lanternBackButton;
    private readonly List<BattleUIController.SkillButtonSlot> lanternSlots = new List<BattleUIController.SkillButtonSlot>();
    private PanelKind openPanel = PanelKind.None;

    // Halaman panel Brighten/Install (satchel bisa berisi 3 charm town + charm Vault).
    private int lanternPage;
    private Button lanternPrev;
    private Button lanternNext;

    private static readonly Color PipOn = new Color(1f, 0.82f, 0.4f, 1f);
    private static readonly Color PipOff = new Color(0.16f, 0.15f, 0.2f, 0.95f);

    public bool IsPanelOpen => lanternPanel != null && lanternPanel.activeSelf;

    // Hanya untuk render pratinjau di editor (BattleManager tidak berjalan).
    [System.NonSerialized] public PlayerBattle previewActor;

    private PlayerBattle Actor(BattleManager manager) =>
        manager != null && manager.CurrentActor != null ? manager.CurrentActor : previewActor;

    private bool Waiting(BattleManager manager) =>
        previewActor != null || (manager != null && manager.IsWaitingForPlayerInput);

    public void Init(BattleUIController owner)
    {
        controller = owner;
        BuildCommandButtons();
        BuildLanternPanel();
        BuildGlowMeter();

        if (glowMeter != null)
        {
            board = GetComponent<LanternBoardUI>();
            if (board == null) board = gameObject.AddComponent<LanternBoardUI>();
            board.Init(glowMeter.parent, glowText != null ? glowText.font : null);
        }

        MedievalUITheme.Apply(controller.gameObject);
        Refresh();
    }

    // -------------------
    // Pembuatan UI
    // -------------------
    private void BuildCommandButtons()
    {
        Button template = controller.defendButton != null ? controller.defendButton : controller.skillButton;
        if (template == null)
        {
            return;
        }

        brightenButton = CloneButton(template, "BrightenButton", "Brighten", "icon_brighten", controller.skillButton);
        installButton = CloneButton(template, "InstallButton", "Install", "icon_install", controller.skillButton);
        endTurnButton = CloneButton(template, "EndTurnButton", "End Turn", "icon_endturn", controller.defendButton);

        if (brightenButton != null) brightenButton.onClick.AddListener(() => OpenLanternPanel(PanelKind.Brighten));
        if (installButton != null) installButton.onClick.AddListener(() => OpenLanternPanel(PanelKind.Install));
        if (endTurnButton != null) endTurnButton.onClick.AddListener(OnEndTurnClicked);

        // Speed x1/x2 dan Flee di kiri atas layar.
        if (GetComponent<BattleQuickBar>() == null)
        {
            gameObject.AddComponent<BattleQuickBar>().Init(template);
        }
    }

    private static Button CloneButton(Button template, string name, string label, string iconKey, Button iconSource)
    {
        GameObject copy = Instantiate(template.gameObject, template.transform.parent);
        copy.name = name;
        copy.transform.SetAsLastSibling();

        Button button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();

        TMP_Text text = copy.GetComponentInChildren<TMP_Text>(true);
        if (text != null)
        {
            text.text = label;
        }

        // Ikon dari tema (lentera, charm, jam pasir); tanpa tema, pinjam ikon
        // tombol lain yang paling dekat maknanya.
        Image icon = copy.transform.Find("Icon")?.GetComponent<Image>();
        Image sourceIcon = iconSource != null ? iconSource.transform.Find("Icon")?.GetComponent<Image>() : null;
        Sprite themed = MedievalUITheme.Resolve(iconKey);
        if (icon != null && (themed != null || sourceIcon != null))
        {
            icon.sprite = themed != null ? themed : sourceIcon.sprite;
            icon.preserveAspect = true;
        }

        return button;
    }

    private void BuildLanternPanel()
    {
        if (controller.skillPanel == null)
        {
            return;
        }

        GameObject source = controller.skillPanel;
        lanternPanel = Instantiate(source, source.transform.parent);
        lanternPanel.name = "LanternPanel";
        lanternPanel.SetActive(false);

        // Header "Skill" -> judul panel ini.
        foreach (TMP_Text text in lanternPanel.GetComponentsInChildren<TMP_Text>(true))
        {
            if (text.name == "Header")
            {
                lanternHeader = text;
            }
        }

        // Petakan tombol slot dengan jalur yang sama seperti di panel skill.
        foreach (BattleUIController.SkillButtonSlot slot in controller.skillButtons)
        {
            if (slot.button == null)
            {
                continue;
            }

            Transform button = FindByPath(lanternPanel.transform, PathFrom(source.transform, slot.button.transform));
            if (button == null)
            {
                continue;
            }

            var copySlot = new BattleUIController.SkillButtonSlot
            {
                button = button.GetComponent<Button>(),
                label = slot.label != null ? FindByPath(lanternPanel.transform, PathFrom(source.transform, slot.label.transform))?.GetComponent<TMP_Text>() : null,
                statusLabel = slot.statusLabel != null ? FindByPath(lanternPanel.transform, PathFrom(source.transform, slot.statusLabel.transform))?.GetComponent<TMP_Text>() : null
            };

            copySlot.button.onClick = new Button.ButtonClickedEvent();
            EventTrigger trigger = copySlot.button.GetComponent<EventTrigger>();
            if (trigger != null) trigger.triggers.Clear();
            lanternSlots.Add(copySlot);
        }

        if (controller.skillDescriptionText != null)
        {
            lanternDescription = FindByPath(lanternPanel.transform, PathFrom(source.transform, controller.skillDescriptionText.transform))?.GetComponent<TMP_Text>();

            // Deskripsi charm/frame bisa 4-5 baris; kecilkan otomatis supaya muat.
            if (lanternDescription != null)
            {
                lanternDescription.enableAutoSizing = true;
                lanternDescription.fontSizeMax = lanternDescription.fontSize;
                lanternDescription.fontSizeMin = 12f;
            }
        }

        if (controller.skillBackButton != null)
        {
            lanternBackButton = FindByPath(lanternPanel.transform, PathFrom(source.transform, controller.skillBackButton.transform))?.GetComponent<Button>();
            if (lanternBackButton != null)
            {
                lanternBackButton.onClick = new Button.ButtonClickedEvent();
                lanternBackButton.onClick.AddListener(CloseLanternPanel);
            }
        }

        lanternPrev = PageButton("SkillPrevButton", new Vector2(0f, 1f), new Vector2(16f, -10f), -1);
        lanternNext = PageButton("SkillNextButton", new Vector2(1f, 1f), new Vector2(-16f, -10f), 1);
    }

    // Tombol halaman: pakai salinan dari panel skill bila ikut tersalin, atau buat dari tombol Back.
    private Button PageButton(string name, Vector2 corner, Vector2 offset, int step)
    {
        Transform existing = lanternPanel.transform.Find(name);
        GameObject copy = existing != null ? existing.gameObject
            : lanternBackButton != null ? Instantiate(lanternBackButton.gameObject, lanternPanel.transform) : null;
        if (copy == null) return null;
        copy.name = name;

        if (existing == null)
        {
            TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
            if (label != null) label.text = string.Empty;
            if (copy.transform.Find("Icon") is RectTransform icon)
            {
                icon.anchorMin = icon.anchorMax = icon.pivot = new Vector2(0.5f, 0.5f);
                icon.anchoredPosition = Vector2.zero;
                icon.localScale = new Vector3(step < 0 ? 1f : -1f, 1f, 1f);
            }

            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = corner;
            rect.anchoredPosition = offset;
            rect.sizeDelta = new Vector2(52f, 34f);
        }

        Button button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.onClick.AddListener(() =>
        {
            lanternPage += step;
            BattleManager manager = BattleManager.instance;
            if (manager != null) FillLanternSlots(manager.Lantern);
        });
        return button;
    }

    private void BuildGlowMeter()
    {
        RectTransform command = controller.commandPanel != null ? controller.commandPanel.transform as RectTransform : null;
        if (command == null)
        {
            return;
        }

        Image panelImage = command.GetComponent<Image>();
        GameObject root = new GameObject("GlowMeter", typeof(RectTransform), typeof(Image));
        glowMeter = root.GetComponent<RectTransform>();
        glowMeter.SetParent(command.parent, false);
        glowMeter.anchorMin = glowMeter.anchorMax = new Vector2(1f, 0f);
        glowMeter.pivot = new Vector2(1f, 0f);
        // Lebar cukup untuk kapasitas maksimum (Lv 20 + Oil Flask + Blaze) dan teks Glow + Warmth.
        glowMeter.sizeDelta = new Vector2(Mathf.Max(MeterWidth, command.rect.width), 158f);

        Image background = root.GetComponent<Image>();
        if (panelImage != null)
        {
            background.sprite = panelImage.sprite;
            background.type = panelImage.type;
            background.color = panelImage.color;
        }
        else
        {
            background.color = new Color(0.08f, 0.08f, 0.12f, 0.9f);
        }

        TMP_FontAsset font = controller.attackButton != null
            ? controller.attackButton.GetComponentInChildren<TMP_Text>(true)?.font
            : null;

        TMP_Text title = MakeText("GlowTitle", glowMeter, font, "GLOW", 18, FontStyles.Bold, PipOn);
        Place(title.rectTransform, 18f, -12f, 70f, 26f);
        BuildHelpButton(font);

        glowText = MakeText("GlowValue", glowMeter, font, string.Empty, 18, FontStyles.Normal, new Color(0.96f, 0.93f, 0.84f));
        glowText.alignment = TextAlignmentOptions.Right;
        Place(glowText.rectTransform, 96f, -12f, glowMeter.sizeDelta.x - 114f, 26f);

        // Pip Glow = nyala lilin emas (token_glow); ½ Glow mengisi separuh nyala dari bawah.
        // Bila tema belum punya sprite api, kembali ke chip persegi yang diisi menyamping.
        pipFlame = FindSprite("token_glow");
        Sprite flameEmpty = FindSprite("token_glow_empty");
        pipBackSprite = pipFlame != null ? flameEmpty : FindSprite("ui_chip_fill", "ui_slot", "ui_bar_fill");
        flamePips = pipFlame != null;
        EnsurePips(8);

        // Glow yang masuk di awal ronde berikutnya: dasar pemasukan + Blaze.
        incomeText = MakeText("NextRound", glowMeter, font, string.Empty, 15, FontStyles.Normal, new Color(0.96f, 0.88f, 0.62f));
        Place(incomeText.rectTransform, 18f, -76f, glowMeter.sizeDelta.x - 36f, 24f);
        incomeText.textWrappingMode = TextWrappingModes.NoWrap;
        incomeText.overflowMode = TextOverflowModes.Ellipsis;

        frameText = MakeText("Frames", glowMeter, font, string.Empty, 15, FontStyles.Normal, new Color(0.71f, 0.67f, 0.6f));
        Place(frameText.rectTransform, 18f, -100f, glowMeter.sizeDelta.x - 36f, 24f);
        frameText.textWrappingMode = TextWrappingModes.NoWrap;
        frameText.overflowMode = TextOverflowModes.Ellipsis;

        tokenText = MakeText("Tokens", glowMeter, font, string.Empty, 15, FontStyles.Normal, new Color(0.71f, 0.67f, 0.6f));
        Place(tokenText.rectTransform, 18f, -124f, glowMeter.sizeDelta.x - 36f, 24f);
        tokenText.textWrappingMode = TextWrappingModes.NoWrap;
        tokenText.overflowMode = TextOverflowModes.Ellipsis;
    }

    private const float MeterWidth = 440f;
    private Sprite pipFlame;
    private Sprite pipBackSprite;
    private int pipLayoutCount = -1;

    // Satu nyala = 2 Glow. Nyala dibuat sesuai kapasitas, jadi kapasitas berapa pun tetap tampil.
    private void EnsurePips(int count)
    {
        Sprite flame = pipFlame;
        Sprite pipSprite = pipBackSprite;
        for (int i = pips.Count; i < count; i++)
        {
            GameObject pip = new GameObject("Pip" + i, typeof(RectTransform), typeof(Image));
            RectTransform rect = pip.GetComponent<RectTransform>();
            rect.SetParent(glowMeter, false);
            Place(rect, 0f, 0f, 30f, 30f);
            // Pivot di dasar supaya goyangan nyala memanjang ke atas.
            if (flame != null) rect.pivot = new Vector2(0.5f, 0f);

            Image back = pip.GetComponent<Image>();
            back.sprite = pipSprite;
            back.type = pipSprite != null && pipSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            back.color = flame != null ? Color.white : PipOff;

            GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.SetParent(rect, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = flame != null ? Vector2.zero : new Vector2(2f, 2f);
            fillRect.offsetMax = flame != null ? Vector2.zero : new Vector2(-2f, -2f);

            Image fill = fillObject.GetComponent<Image>();
            fill.sprite = flame != null ? flame : pipSprite != null ? pipSprite : WhiteSprite();
            fill.color = flame != null ? Color.white : PipOn;
            fill.type = Image.Type.Filled;
            fill.fillMethod = flame != null ? Image.FillMethod.Vertical : Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;

            pips.Add(pip);
            pipFills.Add(fill);
        }
    }

    // Nyala dibagi rata sepanjang lebar panel; makin banyak nyala, makin rapat dan sedikit mengecil.
    private void LayoutPips(int count)
    {
        if (count == pipLayoutCount) return;
        pipLayoutCount = count;

        float usable = glowMeter.sizeDelta.x - 32f;
        float step = count > 0 ? Mathf.Min(33f, usable / count) : 33f;
        float size = Mathf.Clamp(step - 3f, 18f, 30f);
        for (int i = 0; i < pips.Count; i++)
        {
            RectTransform rect = (RectTransform)pips[i].transform;
            if (flamePips)
            {
                rect.sizeDelta = new Vector2(size, size);
                rect.anchoredPosition = new Vector2(16f + i * step + step / 2f, -70f);
            }
            else
            {
                rect.sizeDelta = new Vector2(size - 2f, 22f);
                rect.pivot = new Vector2(0f, 1f);
                rect.anchoredPosition = new Vector2(16f + i * step, -42f);
            }
        }
    }

    // Kotak "?" kecil di samping judul GLOW: panduan dibuka di halaman Glow.
    // Sengaja bukan Button: MedievalUITheme.Apply mengganti sprite semua Button
    // dengan bingkai tombol berukir, yang menutupi tanda tanya sekecil ini.
    private void BuildHelpButton(TMP_FontAsset font)
    {
        GameObject help = new GameObject("GlowHelp", typeof(RectTransform), typeof(Image), typeof(EventTrigger));
        RectTransform rect = help.GetComponent<RectTransform>();
        rect.SetParent(glowMeter, false);
        Place(rect, 82f, -11f, 26f, 26f);

        Image image = help.GetComponent<Image>();
        Sprite sprite = FindSprite("ui_slot");
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = sprite != null ? Color.white : new Color(0.12f, 0.1f, 0.08f, 0.95f);

        TMP_Text mark = MakeText("Mark", rect, font, "?", 17, FontStyles.Bold, PipOn);
        mark.alignment = TextAlignmentOptions.Center;
        mark.rectTransform.anchorMin = Vector2.zero;
        mark.rectTransform.anchorMax = Vector2.one;
        mark.rectTransform.offsetMin = mark.rectTransform.offsetMax = Vector2.zero;

        var click = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
        click.callback.AddListener(_ =>
        {
            BattleTutorial tutorial = FindAnyObjectByType<BattleTutorial>();
            if (tutorial != null) tutorial.ShowFrom("glow2");
        });
        help.GetComponent<EventTrigger>().triggers.Add(click);
    }

    // -------------------
    // Update
    // -------------------
    private void LateUpdate()
    {
        PositionGlowMeter();
        Refresh();
    }

    public void PositionGlowMeter()
    {
        if (glowMeter == null)
        {
            return;
        }

        BattleManager manager = BattleManager.instance;
        bool show = previewActor != null || (manager != null && !manager.IsBattleEnded);
        glowMeter.gameObject.SetActive(show);

        // Panel perintah/skill kini muncul di samping karakter, jadi meter Glow
        // tetap di kanan-bawah (tempat asal panel perintah).
        glowMeter.anchoredPosition = controller.CommandHome;

        if (board != null)
        {
            board.Place(glowMeter);
        }
    }

    public void Refresh()
    {
        BattleManager manager = BattleManager.instance;
        BattleLantern lantern = manager != null ? manager.Lantern : null;

        if (lantern == null || glowMeter == null)
        {
            return;
        }

        int capacityWhole = Mathf.CeilToInt(lantern.CapacityHalves / 2f);
        if (capacityWhole > pips.Count)
        {
            EnsurePips(capacityWhole);
            pipLayoutCount = -1;
        }
        LayoutPips(capacityWhole);
        for (int i = 0; i < pips.Count; i++)
        {
            pips[i].SetActive(i < capacityWhole);
            int halves = Mathf.Clamp(lantern.GlowHalves - i * 2, 0, 2);
            pipFills[i].fillAmount = halves / 2f;
            if (flamePips) pips[i].transform.localScale = halves > 0 ? LanternBoardUI.Flicker(i * 1.7f) : Vector3.one;
        }

        string warmth = HasWarmthSkill(manager)
            ? $"   <color=#E39A5B>Warmth {lantern.Warmth}/{BattleLantern.WarmthFull}</color>"
            : string.Empty;
        glowText.text = $"{Lanternworks.FormatGlow(lantern.GlowHalves)} / {Lanternworks.FormatGlow(lantern.CapacityHalves)}{warmth}";
        if (incomeText != null) incomeText.text = IncomeSummary(lantern);
        frameText.text = FrameSummary(lantern);
        if (tokenText != null) tokenText.text = TokenSummary(lantern);

        // Papan lentera tampil selama panel Brighten/Install terbuka.
        if (board != null)
        {
            board.Refresh(lantern, IsPanelOpen && glowMeter.gameObject.activeSelf);
            board.Place(glowMeter);
        }

        RefreshCommandButtons(manager, lantern);
    }

    // Urutan token: Spark dinyalakan (Ignite) jadi Flame, 3 Flame satu charm jadi Blaze.
    private static string TokenSummary(BattleLantern lantern)
    {
        return $"<color=#F6E7A8>Spark {lantern.SparkCount}</color>  >  " +
               $"<color=#F2A65A>Flame {lantern.FlameCount}</color>  >  " +
               $"<color=#E8746C>Blaze {lantern.BlazeCount}</color>";
    }

    // "Next round: +2 Glow (Blaze +½)": rencana untuk giliran berikutnya.
    private static string IncomeSummary(BattleLantern lantern)
    {
        int blazes = lantern.BlazeCount;
        var parts = new List<string>();
        if (blazes > 0) parts.Add($"Blaze +{Lanternworks.FormatGlow(blazes * BattleLantern.BlazeIncomeHalves)}");
        if (!lantern.BearerStanding) parts.Add("Ivo down");
        string detail = parts.Count > 0 ? $"  <color=#B5AC98>({string.Join(", ", parts)})</color>" : string.Empty;
        return $"Next round: +{Lanternworks.FormatGlow(lantern.NextRoundIncomeHalves)} Glow{detail}";
    }

    private static bool HasWarmthSkill(BattleManager manager)
    {
        foreach (PlayerBattle member in manager.party)
        {
            if (member == null) continue;
            foreach (SkillData skill in member.GetUnlockedSkills())
            {
                if (skill.requiresFullWarmth) return true;
            }
        }

        return false;
    }

    private static string FrameSummary(BattleLantern lantern)
    {
        var parts = new List<string>();
        foreach (LanternFrame frame in System.Enum.GetValues(typeof(LanternFrame)))
        {
            if (!Lanternworks.IsFrameUnlocked(frame))
            {
                continue;
            }

            int count = lantern.InstalledIn(frame).Count;
            parts.Add($"{frame} {count}/{Lanternworks.SlotCount(frame)}");
        }

        return parts.Count > 0 ? string.Join("   ", parts) : string.Empty;
    }

    private void RefreshCommandButtons(BattleManager manager, BattleLantern lantern)
    {
        PlayerBattle actor = Actor(manager);
        bool waiting = Waiting(manager) && actor != null;
        bool isBearer = actor != null && actor.role == PartyRole.MC;

        // Brighten dan Install selalu bisa dibuka pada giliran Ivo. Panelnya
        // yang menjelaskan kenapa belum bisa dipakai (satchel kosong, belum
        // ada charm Pulse, Glow kurang); isi panelnya tetap redup.
        if (brightenButton != null)
        {
            brightenButton.gameObject.SetActive(isBearer);
            brightenButton.interactable = waiting;
        }

        if (installButton != null)
        {
            installButton.gameObject.SetActive(isBearer);
            installButton.interactable = waiting;
        }

        if (endTurnButton != null)
        {
            endTurnButton.gameObject.SetActive(true);
            endTurnButton.interactable = waiting;
        }

        if (controller.attackButton != null && actor != null)
        {
            controller.attackButton.interactable = waiting && lantern.CanAfford(lantern.CostOf(manager.BasicAttackFor(actor)));
        }

        if (controller.defendButton != null)
        {
            controller.defendButton.interactable = waiting && lantern.CanAfford(lantern.DefendCost);
        }
    }

    // -------------------
    // Panel Brighten / Install
    // -------------------
    public void PreviewOpen(bool brighten) => OpenLanternPanel(brighten ? PanelKind.Brighten : PanelKind.Install);

    private void OpenLanternPanel(PanelKind kind)
    {
        BattleManager manager = BattleManager.instance;
        bool allowed = manager != null && (manager.CanUseLanternworks || previewActor != null);
        if (!allowed || lanternPanel == null)
        {
            return;
        }

        controller.HideCommandPanels();
        openPanel = kind;
        lanternPage = 0;
        lanternPanel.SetActive(true);

        if (lanternHeader != null)
        {
            lanternHeader.text = kind == PanelKind.Brighten ? "Brighten" : "Install";
        }

        FillLanternSlots(manager.Lantern);
    }

    private void FillLanternSlots(BattleLantern lantern)
    {
        var entries = new List<(string label, string status, string description, bool enabled, System.Action action, Sprite icon)>();

        if (openPanel == PanelKind.Brighten)
        {
            foreach (LanternFrame frame in System.Enum.GetValues(typeof(LanternFrame)))
            {
                if (!Lanternworks.IsFrameUnlocked(frame))
                {
                    continue;
                }

                // Seperti dive Finspan: cahaya turun slot demi slot.
                List<LanternCharm> charms = lantern.InstalledIn(frame);
                var pulses = charms.FindAll(c => c.power == CharmPower.Pulse).ConvertAll(c => c.name);
                var bonuses = new List<string>();
                for (int s = 0; s < Lanternworks.SlotCount(frame); s++)
                {
                    bonuses.Add(LanternFrameInfo.Describe(LanternFrameInfo.SlotBonusAt(frame, s)));
                }

                bool affordable = lantern.CanAfford(lantern.BrightenCost);
                bool lit = lantern.BrightenedThisRound(frame);
                string body =
                    $"Top to bottom: Pulse charms fire, then each filled slot's bonus ({string.Join(", ", bonuses)})." +
                    (pulses.Count > 0 ? $"\n<color=#F2D48A>Pulse: {string.Join(", ", pulses)}</color>" : string.Empty) +
                    (lantern.FlareReady(frame) ? $"\n<color=#F2A65A>Flare (first light this battle): {LanternFrameInfo.FlareText(frame)}</color>" : string.Empty);

                string note = charms.Count == 0 ? "No charms installed in this frame yet."
                    : lit ? "Already lit this round."
                    : !affordable ? "Not enough Glow."
                    : string.Empty;
                if (note.Length > 0) body += $"\n<color=#B5AC98>{note}</color>";

                LanternFrame captured = frame;
                entries.Add((
                    frame + " Frame",
                    lit ? "Lit" : Lanternworks.FormatGlow(lantern.BrightenCost) + " Glow",
                    body,
                    lantern.CanBrighten(frame) && affordable,
                    () => BattleManager.instance?.Brighten(captured),
                    (Sprite)null
                ));
            }
        }
        else
        {
            foreach (LanternCharm charm in lantern.Satchel)
            {
                bool installed = new List<LanternCharm>(lantern.Installed).Contains(charm);
                bool frameOpen = Lanternworks.IsFrameUnlocked(charm.frame);
                bool canInstall = lantern.CanInstall(charm);
                int cost = lantern.InstallCost(charm);
                bool affordable = lantern.CanAfford(cost);
                LanternCharm replaced = canInstall ? lantern.ReplaceTarget(charm) : null;
                string status = installed ? "Installed" : !frameOpen ? "Locked" : !canInstall ? "Full"
                    : Lanternworks.FormatGlow(cost) + " Glow";
                string note = installed ? string.Empty
                    : !frameOpen ? $"The {charm.frame} Frame is not open yet."
                    : !canInstall ? $"The {charm.frame} Frame is full of charms that cost as much or more."
                    : replaced != null ? $"Frame full: replaces {replaced.name} (back to the satchel), and its tokens stay."
                    : !affordable ? "Not enough Glow."
                    : string.Empty;
                if (canInstall && !affordable && replaced != null) note += " Not enough Glow.";
                LanternCharm captured = charm;

                entries.Add((
                    charm.name,
                    status,
                    $"<color=#F2D48A>{charm.frame} Frame · {charm.power} ({PowerHint(charm.power)})</color>\n{charm.description}" +
                    (note.Length == 0 ? string.Empty : $"\n<color=#B5AC98>{note}</color>"),
                    canInstall && affordable,
                    () => BattleManager.instance?.InstallCharm(captured),
                    charm.Icon
                ));
            }

            if (entries.Count == 0)
            {
                entries.Add(("Empty Satchel", string.Empty, "No charms packed tonight. Win battles in the Vault or finish side quests in town to earn them.", false, null, (Sprite)null));
            }
        }

        // Paging: entri dibagi per jumlah slot panel.
        int perPage = Mathf.Max(1, lanternSlots.Count);
        int pages = Mathf.Max(1, Mathf.CeilToInt(entries.Count / (float)perPage));
        lanternPage = Mathf.Clamp(lanternPage, 0, pages - 1);
        if (lanternHeader != null)
        {
            string name = openPanel == PanelKind.Brighten ? "Brighten" : "Install";
            lanternHeader.text = pages > 1 ? $"{name} {lanternPage + 1}/{pages}" : name;
        }

        if (lanternPrev != null) { lanternPrev.gameObject.SetActive(pages > 1); lanternPrev.interactable = lanternPage > 0; }
        if (lanternNext != null) { lanternNext.gameObject.SetActive(pages > 1); lanternNext.interactable = lanternPage < pages - 1; }
        entries = entries.GetRange(lanternPage * perPage, Mathf.Min(perPage, entries.Count - lanternPage * perPage));

        for (int i = 0; i < lanternSlots.Count; i++)
        {
            BattleUIController.SkillButtonSlot slot = lanternSlots[i];
            bool used = i < entries.Count;
            slot.button.gameObject.SetActive(used);

            if (!used)
            {
                continue;
            }

            var entry = entries[i];
            SetSlotIcon(slot, entry.icon);
            if (slot.label != null) slot.label.text = entry.label;
            if (slot.statusLabel != null) slot.statusLabel.text = entry.status;
            slot.button.interactable = entry.enabled;
            slot.button.onClick = new Button.ButtonClickedEvent();

            System.Action action = entry.action;
            if (action != null)
            {
                slot.button.onClick.AddListener(() =>
                {
                    CloseLanternPanel(false);
                    action();
                });
            }

            string description = entry.description;
            EventTrigger trigger = slot.button.GetComponent<EventTrigger>();
            if (trigger == null) trigger = slot.button.gameObject.AddComponent<EventTrigger>();
            trigger.triggers.Clear();
            var enter = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => ShowDescription(entry.label, description));
            trigger.triggers.Add(enter);
        }

        if (entries.Count > 0)
        {
            ShowDescription(entries[0].label, entries[0].description);
        }
    }

    // Ikon charm di kiri tombol panel Install; label digeser agar tidak tertimpa.
    private static void SetSlotIcon(BattleUIController.SkillButtonSlot slot, Sprite icon)
    {
        Transform existing = slot.button.transform.Find("CharmIcon");
        Image image = existing != null ? existing.GetComponent<Image>() : null;
        if (image == null && icon != null)
        {
            var go = new GameObject("CharmIcon", typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(slot.button.transform, false);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = new Vector2(8f, 0f);
            float size = Mathf.Max(24f, ((RectTransform)slot.button.transform).rect.height - 10f);
            rect.sizeDelta = new Vector2(size, size);
            image = go.GetComponent<Image>();
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        if (image != null)
        {
            image.sprite = icon;
            image.gameObject.SetActive(icon != null);
        }

        if (slot.label != null)
        {
            float pad = icon != null && image != null ? image.rectTransform.sizeDelta.x + 12f : 0f;
            Vector4 margin = slot.label.margin;
            slot.label.margin = new Vector4(pad, margin.y, margin.z, margin.w);
        }
    }

    internal static string PowerHint(CharmPower power)
    {
        switch (power)
        {
            case CharmPower.Kindle: return "battle start";
            case CharmPower.Pulse: return "when Brightened";
            case CharmPower.Echo: return "reaction";
            case CharmPower.Steady: return "always on";
            case CharmPower.Vigil: return "after each victory";
            default: return string.Empty;
        }
    }

    private void ShowDescription(string title, string body)
    {
        if (lanternDescription != null)
        {
            lanternDescription.text = $"<color=#F2D48A>{title}</color>\n{body}";
        }
    }

    private void CloseLanternPanel() => CloseLanternPanel(true);

    private void CloseLanternPanel(bool backToCommands)
    {
        openPanel = PanelKind.None;
        if (lanternPanel != null) lanternPanel.SetActive(false);
        if (backToCommands) controller.ReturnToCommandPanel();
    }

    public GameObject Panel => lanternPanel;

    public void HidePanel()
    {
        openPanel = PanelKind.None;
        if (lanternPanel != null) lanternPanel.SetActive(false);
    }

    private void OnEndTurnClicked()
    {
        BattleManager manager = BattleManager.instance;
        if (manager == null || !manager.IsWaitingForPlayerInput)
        {
            return;
        }

        controller.HideCommandPanels();
        manager.EndTurn();
    }

    // -------------------
    // Utilitas
    // -------------------
    private Sprite FindSprite(params string[] names)
    {
        Canvas canvas = controller.GetComponentInParent<Canvas>();
        return FindSprite(canvas != null ? canvas.transform : controller.transform, names);
    }

    // Sprite pertama dengan nama itu yang sudah dipakai Image di bawah root
    // (sprite UI battle tidak ada di Resources, jadi dipinjam dari canvas).
    internal static Sprite FindSprite(Transform root, params string[] names)
    {
        foreach (string name in names)
        {
            Sprite medieval = MedievalUITheme.Resolve(name);
            if (medieval != null) return medieval;
            foreach (Image image in root.GetComponentsInChildren<Image>(true))
            {
                if (image.sprite != null && image.sprite.name == name)
                {
                    return image.sprite;
                }
            }
        }

        return null;
    }

    private static Sprite whiteSprite;

    // Image Filled butuh sprite supaya fillAmount bekerja.
    internal static Sprite WhiteSprite()
    {
        if (whiteSprite == null)
        {
            Texture2D texture = Texture2D.whiteTexture;
            whiteSprite = Sprite.Create(texture, new Rect(0f, 0f, texture.width, texture.height), new Vector2(0.5f, 0.5f));
        }

        return whiteSprite;
    }

    internal static TMP_Text MakeText(string name, Transform parent, TMP_FontAsset font, string text, float size, FontStyles style, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        if (font != null) tmp.font = font;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = TextAlignmentOptions.Left;
        tmp.raycastTarget = false;
        return tmp;
    }

    internal static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static string PathFrom(Transform root, Transform target)
    {
        var parts = new List<string>();
        for (Transform t = target; t != null && t != root; t = t.parent)
        {
            parts.Insert(0, t.GetSiblingIndex().ToString());
        }

        return string.Join("/", parts);
    }

    private static Transform FindByPath(Transform root, string path)
    {
        Transform current = root;
        if (string.IsNullOrEmpty(path))
        {
            return current;
        }

        foreach (string part in path.Split('/'))
        {
            int index = int.Parse(part);
            if (index >= current.childCount) return null;
            current = current.GetChild(index);
        }

        return current;
    }
}

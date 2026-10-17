using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Tambahan UI untuk Glow dan Lanternworks di Battle Canvas yang sudah ada.
// Semuanya dibuat saat runtime dengan menyalin gaya tombol/panel buatan
// Tools > Battle > Buat Battle Canvas, jadi scene Battle tidak perlu dibangun
// ulang:
//   - Glow Meter di atas panel perintah (pip Glow, Warmth, isi frame)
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
            board = gameObject.AddComponent<LanternBoardUI>();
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
        glowMeter.sizeDelta = new Vector2(Mathf.Max(300f, command.rect.width), 128f);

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

        glowText = MakeText("GlowValue", glowMeter, font, string.Empty, 18, FontStyles.Normal, new Color(0.96f, 0.93f, 0.84f));
        glowText.alignment = TextAlignmentOptions.Right;
        Place(glowText.rectTransform, 96f, -12f, glowMeter.sizeDelta.x - 114f, 26f);

        Sprite pipSprite = FindSprite("ui_chip_fill", "ui_slot", "ui_bar_fill");
        for (int i = 0; i < 8; i++)
        {
            GameObject pip = new GameObject("Pip" + i, typeof(RectTransform), typeof(Image));
            RectTransform rect = pip.GetComponent<RectTransform>();
            rect.SetParent(glowMeter, false);
            Place(rect, 18f + i * 33f, -42f, 28f, 22f);

            Image back = pip.GetComponent<Image>();
            back.sprite = pipSprite;
            back.type = pipSprite != null ? Image.Type.Sliced : Image.Type.Simple;
            back.color = PipOff;

            GameObject fillObject = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            RectTransform fillRect = fillObject.GetComponent<RectTransform>();
            fillRect.SetParent(rect, false);
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = Vector2.one;
            fillRect.offsetMin = new Vector2(2f, 2f);
            fillRect.offsetMax = new Vector2(-2f, -2f);

            Image fill = fillObject.GetComponent<Image>();
            fill.sprite = pipSprite != null ? pipSprite : WhiteSprite();
            fill.color = PipOn;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = 0;
            fill.fillAmount = 0f;

            pips.Add(pip);
            pipFills.Add(fill);
        }

        frameText = MakeText("Frames", glowMeter, font, string.Empty, 15, FontStyles.Normal, new Color(0.71f, 0.67f, 0.6f));
        Place(frameText.rectTransform, 18f, -72f, glowMeter.sizeDelta.x - 36f, 24f);
        frameText.textWrappingMode = TextWrappingModes.NoWrap;
        frameText.overflowMode = TextOverflowModes.Ellipsis;

        tokenText = MakeText("Tokens", glowMeter, font, string.Empty, 15, FontStyles.Normal, new Color(0.71f, 0.67f, 0.6f));
        Place(tokenText.rectTransform, 18f, -96f, glowMeter.sizeDelta.x - 36f, 24f);
        tokenText.textWrappingMode = TextWrappingModes.NoWrap;
        tokenText.overflowMode = TextOverflowModes.Ellipsis;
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

        RectTransform anchor = null;
        foreach (GameObject panel in new[] { lanternPanel, controller.skillPanel, controller.commandPanel })
        {
            if (panel != null && panel.activeInHierarchy)
            {
                anchor = panel.transform as RectTransform;
                break;
            }
        }

        BattleManager manager = BattleManager.instance;
        bool show = previewActor != null || (manager != null && !manager.IsBattleEnded);
        glowMeter.gameObject.SetActive(show);

        if (anchor == null)
        {
            RectTransform command = controller.commandPanel.transform as RectTransform;
            glowMeter.anchoredPosition = new Vector2(command.anchoredPosition.x, command.anchoredPosition.y);
            return;
        }

        float bottom = anchor.anchoredPosition.y - anchor.rect.height * anchor.pivot.y;

        // Di atas panel perintah; di samping kiri panel yang tinggi (skill,
        // Brighten/Install) supaya tidak menimpa HUD musuh di kanan-atas.
        if (anchor.gameObject == controller.commandPanel)
        {
            glowMeter.anchoredPosition = new Vector2(anchor.anchoredPosition.x, bottom + anchor.rect.height + 10f);
        }
        else
        {
            glowMeter.anchoredPosition = new Vector2(
                anchor.anchoredPosition.x - anchor.rect.width - 12f,
                bottom + anchor.rect.height - glowMeter.rect.height
            );
        }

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
        for (int i = 0; i < pips.Count; i++)
        {
            pips[i].SetActive(i < capacityWhole);
            int halves = Mathf.Clamp(lantern.GlowHalves - i * 2, 0, 2);
            pipFills[i].fillAmount = halves / 2f;
        }

        string warmth = HasWarmthSkill(manager)
            ? $"   <color=#E39A5B>Warmth {lantern.Warmth}/{BattleLantern.WarmthFull}</color>"
            : string.Empty;
        glowText.text = $"{Lanternworks.FormatGlow(lantern.GlowHalves)} / {Lanternworks.FormatGlow(lantern.CapacityHalves)}{warmth}";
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

    private static string TokenSummary(BattleLantern lantern)
    {
        int blazes = lantern.BlazeCount;
        string income = blazes > 0
            ? $"  <color=#F2A65A>(+{Lanternworks.FormatGlow(blazes * BattleLantern.BlazeIncomeHalves)}/round)</color>"
            : string.Empty;

        return $"<color=#F6E7A8>Spark {lantern.SparkCount}</color>  ·  " +
               $"<color=#F2A65A>Flame {lantern.FlameCount}</color>  ·  " +
               $"<color=#E8746C>Blaze {blazes}</color>{income}";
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
        lanternPanel.SetActive(true);

        if (lanternHeader != null)
        {
            lanternHeader.text = kind == PanelKind.Brighten ? "Brighten" : "Install";
        }

        FillLanternSlots(manager.Lantern);
    }

    private void FillLanternSlots(BattleLantern lantern)
    {
        var entries = new List<(string label, string status, string description, bool enabled, System.Action action)>();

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
                    () => BattleManager.instance?.Brighten(captured)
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
                    : replaced != null ? $"Frame full: replaces {replaced.name} (back to the satchel); its tokens stay."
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
                    () => BattleManager.instance?.InstallCharm(captured)
                ));
            }

            if (entries.Count == 0)
            {
                entries.Add(("Empty Satchel", string.Empty, "No charms packed tonight. Win battles in the Vault or finish side quests in town to earn them.", false, null));
            }
        }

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

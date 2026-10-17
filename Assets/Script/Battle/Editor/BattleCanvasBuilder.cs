using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// Editor tool: bikin SATU Canvas battle sekali klik -- HUD party, HUD
// musuh, bar urutan giliran (ronde ini + berikutnya), banner giliran dan
// sergapan, panel perintah, daftar skill + deskripsi, pemilihan sasaran
// dengan kursor di atas musuh, panel QTE, dan panel hasil -- semuanya sudah
// terhubung ke BattleUIController.
//
// Tata letaknya mengikuti Gambar 3.30 / subbab 3.1.6 nomor 7 proposal:
//   kiri-bawah  : status HP kedua bayangan teman + indikator giliran +
//                 jeda penggunaan skill karakter utama
//   kanan-atas  : status musuh
//   kanan-bawah : tombol perintah Attack, Skill, Defend
//   kiri-atas   : indikator arah QTE
//   atas-tengah : nomor ronde dan bar urutan giliran
//
// Gaya visual: panel biru gelap berbingkai emas tipis (sprite di
// Assets/Battle/UI/Sprites, dibuat ulang dari script Python bila perlu).
// Canvas lama tidak dihapus: diganti nama "BattleCanvas (lama)" dan
// dimatikan, jadi masih bisa dibandingkan atau dipulihkan.
public static class BattleCanvasBuilder
{
    private const string CanvasName = "BattleCanvas";
    private const string OldCanvasName = "BattleCanvas (lama)";
    private const int PartySlotCount = 3;
    private const int EnemySlotCount = 5;
    private const int SkillSlotCount = 5;
    private const int TimelineChipCount = 6;

    // Tinggi ekor pita banner (12 texel x 3) dikurangi bagian atasnya (3 texel x 3):
    // teks diangkat sebesar ini supaya berada di tengah badan pita.
    private const float RibbonTailInset = 27f;

    private const string ArrowPrefabPath = "Assets/Battle/Arrow.prefab";
    private const string SpriteFolder = "Assets/Battle/UI/Sprites/";

    private static readonly Color Gold = new Color32(222, 186, 108, 255);
    private static readonly Color GoldBright = new Color32(242, 212, 138, 255);
    private static readonly Color WarmText = new Color32(245, 236, 215, 255);
    private static readonly Color MutedText = new Color32(181, 172, 152, 255);
    private static readonly Color EnemyHp = new Color32(214, 72, 74, 255);
    private static readonly Color PartyHp = new Color32(95, 211, 138, 255);
    private static readonly Color TrailColor = new Color32(244, 226, 176, 255);
    private static readonly Color QteTimer = new Color32(242, 200, 110, 255);

    // -------------------
    // Menu / entry point
    // -------------------
    [MenuItem("Tools/Battle/Buat Battle Canvas")]
    public static void BuildBattleCanvas()
    {
        GameObject existing = FindRoot(SceneManager.GetActiveScene(), CanvasName);

        if (existing != null &&
            !EditorUtility.DisplayDialog(
                "Battle Canvas sudah ada",
                $"Objek '{CanvasName}' sudah ada di scene ini.\n\n" +
                "Canvas baru akan dibuat. Canvas asli diganti nama menjadi " +
                $"'{OldCanvasName}' dan dimatikan (tidak dihapus). Canvas " +
                "buatan tool ini sebelumnya diganti (bisa di-undo dengan Ctrl+Z).",
                "Buat",
                "Batal"))
        {
            return;
        }

        Selection.activeGameObject = Build(SceneManager.GetActiveScene());
    }

    /// <summary>
    /// Untuk EditorTaskBridge: membangun canvas di scene Battle yang sedang
    /// terbuka. Scene hanya disimpan kalau sebelumnya tidak ada perubahan lain.
    /// </summary>
    public static string BuildInOpenBattleScene()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != BattleFormationBuilder.BattleScene)
            return "Scene aktif bukan Battle (" + scene.path + "); canvas tidak dibuat.";

        bool wasDirty = scene.isDirty;
        Build(scene);
        if (wasDirty)
            return "Canvas dibuat. Scene Battle sudah punya perubahan lain sebelumnya, jadi belum disimpan (Ctrl+S).";

        EditorSceneManager.SaveScene(scene);
        return "Canvas dibuat dan scene Battle disimpan.";
    }

    /// <summary>
    /// Membuat canvas di scene, menyimpan canvas asli sebagai "(lama)", dan
    /// menghubungkan QTE Manager ke BattleManager scene itu.
    /// </summary>
    public static GameObject Build(Scene scene)
    {
        GameObject existing = FindRoot(scene, CanvasName);
        GameObject old = FindRoot(scene, OldCanvasName);

        if (existing != null)
        {
            if (old == null)
            {
                Undo.RecordObject(existing, "Simpan Battle Canvas lama");
                existing.name = OldCanvasName;
                existing.SetActive(false);
            }
            else
            {
                Undo.DestroyObjectImmediate(existing);
            }
        }

        BattleManager manager = null;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            manager = root.GetComponentInChildren<BattleManager>(true);
            if (manager != null) break;
        }

        GameObject canvasObject = Create(scene, manager);
        Undo.RegisterCreatedObjectUndo(canvasObject, "Buat Battle Canvas");
        EnsureEventSystem(scene);
        EditorSceneManager.MarkSceneDirty(scene);

        Debug.Log(
            "[BattleCanvasBuilder] BattleCanvas selesai dibuat: " +
            $"{PartySlotCount} slot party, {EnemySlotCount} slot musuh, " +
            $"{SkillSlotCount} tombol skill, panel QTE, dan panel hasil -- " +
            "semuanya sudah terhubung ke BattleUIController."
        );

        return canvasObject;
    }

    /// <summary>Membangun hierarki canvas di scene (tanpa Undo). manager boleh null.</summary>
    public static GameObject Create(Scene scene, BattleManager manager)
    {
        GameObject canvasObject = new GameObject(
            CanvasName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );
        SceneManager.MoveGameObjectToScene(canvasObject, scene);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

        BattleUIController controller = canvasObject.AddComponent<BattleUIController>();
        controller.turnOrderActiveColor = new Color32(36, 26, 10, 255);
        controller.turnOrderIdleColor = WarmText;
        controller.turnOrderEnemyColor = new Color32(255, 214, 205, 255);
        controller.turnOrderDoneColor = new Color(0.6f, 0.6f, 0.64f, 0.8f);

        BuildTurnInfo(canvasRect, controller);
        BuildEnemyHud(canvasRect, controller);
        BuildPartyHud(canvasRect, controller);
        BuildCommandPanel(canvasRect, controller);
        BuildSkillPanel(canvasRect, controller);
        BuildTargetPanel(canvasRect, controller);
        BuildQtePanel(canvasRect, canvasObject, manager);
        BuildBanners(canvasRect, controller);
        BuildResultPanels(canvasRect, controller);

        MedievalUITheme.Apply(canvasObject);
        return canvasObject;
    }

    private static GameObject FindRoot(Scene scene, string name)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name == name) return root;
        }

        return null;
    }

    // -------------------
    // Atas-tengah: ronde, urutan giliran (sekarang + berikutnya), banner giliran
    // -------------------
    private static void BuildTurnInfo(RectTransform canvasRect, BattleUIController controller)
    {
        TMP_Text roundLabel = CreateText("RoundLabelText", canvasRect, "Round 1", 22, TextAlignmentOptions.Center, Gold);
        roundLabel.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
        roundLabel.characterSpacing = 6f;
        AnchorTopCenter(roundLabel.rectTransform, 0f, -12f, 700f, 30f);

        Image divider = CreateImage("RoundDivider", canvasRect, UiSprite("ui_divider"), Color.white);
        AnchorTopCenter(divider.rectTransform, 0f, -40f, 560f, 16f);

        controller.turnOrderSlots.AddRange(
            BuildTimelineRow(canvasRect, "TurnOrderRow", "Turn", -60f, 132f, 42f, 19f, 1f));
        controller.nextTurnOrderSlots.AddRange(
            BuildTimelineRow(canvasRect, "NextTurnOrderRow", "Next", -112f, 104f, 30f, 15f, 0.8f));

        RectTransform banner = CreateImage("TurnBanner", canvasRect, UiSprite("ui_banner"), Color.white).rectTransform;
        // Pita: badan biru di atas, ekor di bawah, jadi teks dinaikkan ke tengah badannya.
        AnchorTopCenter(banner, 0f, -146f, 680f, 88f);
        banner.gameObject.AddComponent<CanvasGroup>().blocksRaycasts = false;

        TMP_Text turnLabel = CreateText("TurnLabelText", banner, "Turn", 30, TextAlignmentOptions.Center, WarmText);
        turnLabel.fontStyle = FontStyles.Bold;
        turnLabel.characterSpacing = 2f;
        Stretch(turnLabel.rectTransform);
        turnLabel.rectTransform.offsetMin = new Vector2(0f, RibbonTailInset);

        controller.roundLabelText = roundLabel;
        controller.turnLabelText = turnLabel;
        controller.turnBanner = banner;
    }

    private static List<TMP_Text> BuildTimelineRow(
        RectTransform parent, string name, string tag, float y,
        float chipWidth, float chipHeight, float fontSize, float alpha)
    {
        RectTransform row = CreateEmpty(name, parent);
        AnchorTopCenter(row, 0f, y, 1180f, chipHeight + 8f);
        AddHorizontalLayout(row.gameObject, 8f);
        row.gameObject.AddComponent<CanvasGroup>().alpha = alpha;

        TMP_Text tagText = CreateText("Tag", row, tag, fontSize - 3f, TextAlignmentOptions.Right, MutedText);
        tagText.fontStyle = FontStyles.SmallCaps;
        tagText.characterSpacing = 3f;
        tagText.rectTransform.sizeDelta = new Vector2(96f, chipHeight);

        var labels = new List<TMP_Text>();
        for (int i = 0; i < TimelineChipCount; i++)
        {
            Image chip = CreateImage($"Chip{i}", row, UiSprite("ui_chip_fill", 12), new Color(0.16f, 0.2f, 0.34f, 0.95f));
            chip.rectTransform.sizeDelta = new Vector2(chipWidth, chipHeight);

            Image rim = CreateImage("Rim", chip.rectTransform, UiSprite("ui_chip_rim", 12), new Color(Gold.r, Gold.g, Gold.b, 0.85f));
            Stretch(rim.rectTransform);

            TMP_Text label = CreateText("Label", chip.rectTransform, "-", fontSize, TextAlignmentOptions.Center, WarmText);
            label.fontStyle = FontStyles.Bold;
            label.enableAutoSizing = true;
            label.fontSizeMin = 10f;
            label.fontSizeMax = fontSize;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.overflowMode = TextOverflowModes.Ellipsis;
            AnchorStretchWithPadding(label.rectTransform, 8f, 8f);

            Image marker = CreateImage("Marker", chip.rectTransform, UiSprite("ui_cursor_down"), Color.white);
            SetAnchored(marker.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f), 0f, -4f, 26f, 26f);
            marker.gameObject.SetActive(false);

            labels.Add(label);
        }

        return labels;
    }

    // -------------------
    // Kanan-atas: status musuh
    // -------------------
    private static void BuildEnemyHud(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform column = CreateEmpty("EnemyHudColumn", canvasRect);
        AnchorTopRight(column, -28f, -24f, 400f, 440f);
        AddVerticalLayout(column.gameObject, 8f);

        for (int i = 0; i < EnemySlotCount; i++)
        {
            controller.enemyHud.Add(BuildEnemySlot(column, $"EnemySlot{i}"));
        }
    }

    private static BattleUIController.EnemyHudSlot BuildEnemySlot(Transform parent, string name)
    {
        RectTransform slot = CreateImage(name, parent, UiSprite("ui_slot", 12), Color.white).rectTransform;
        slot.sizeDelta = new Vector2(400f, 76f);

        GameObject selected = BuildHighlight(slot, "SelectedIndicator", true);

        TMP_Text nameText = CreateText("NameText", slot, "Enemy", 22, TextAlignmentOptions.Left, WarmText);
        nameText.fontStyle = FontStyles.Bold;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.overflowMode = TextOverflowModes.Ellipsis;
        nameText.enableAutoSizing = true;
        nameText.fontSizeMin = 15f;
        nameText.fontSizeMax = 22f;
        AnchorTopLeft(nameText.rectTransform, 18f, -9f, 262f, 28f);

        TMP_Text hpText = CreateText("HpText", slot, "0/0", 17, TextAlignmentOptions.Right, MutedText);
        AnchorTopRight(hpText.rectTransform, -16f, -11f, 110f, 26f);

        Image trail;
        Image hpFill = CreateHpBar(slot, EnemyHp, -46f, 366f, 14f, out trail);

        Button selectButton = CreateOverlayButton(slot, "SelectButton");

        return new BattleUIController.EnemyHudSlot
        {
            nameText = nameText,
            hpFillImage = hpFill,
            hpTrailImage = trail,
            hpText = hpText,
            slotRoot = slot.gameObject,
            selectButton = selectButton,
            selectedIndicator = selected
        };
    }

    // -------------------
    // Kiri-bawah: status party, satu baris rendah di tepi bawah supaya tidak
    // menutupi karakter party yang berdiri di kiri layar.
    // -------------------
    private static void BuildPartyHud(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform column = CreateEmpty("PartyHudRow", canvasRect);
        AnchorBottomLeft(column, 28f, 24f, 1040f, 96f);
        AddHorizontalLayout(column.gameObject, 12f);
        column.GetComponent<HorizontalLayoutGroup>().childAlignment = TextAnchor.LowerLeft;

        for (int i = 0; i < PartySlotCount; i++)
        {
            controller.partyHud.Add(BuildPartySlot(column, $"PartySlot{i}"));
        }
    }

    private static BattleUIController.PartyHudSlot BuildPartySlot(Transform parent, string name)
    {
        RectTransform slot = CreateImage(name, parent, UiSprite("ui_slot", 12), Color.white).rectTransform;
        slot.sizeDelta = new Vector2(336f, 96f);

        GameObject turnIndicator = BuildHighlight(slot, "TurnIndicator", false);

        TMP_Text nameText = CreateText("NameText", slot, "Character", 24, TextAlignmentOptions.Left, WarmText);
        nameText.fontStyle = FontStyles.Bold;
        nameText.textWrappingMode = TextWrappingModes.NoWrap;
        nameText.overflowMode = TextOverflowModes.Ellipsis;
        AnchorTopLeft(nameText.rectTransform, 36f, -12f, 170f, 32f);

        // Semua tampilan HP dibungkus satu objek supaya bisa dimatikan
        // sekaligus untuk karakter utama, yang tidak punya status HP.
        RectTransform hpRoot = CreateEmpty("HpRoot", slot);
        Stretch(hpRoot);

        TMP_Text hpLabel = CreateText("HpLabel", hpRoot, "HP", 15, TextAlignmentOptions.Left, Gold);
        hpLabel.fontStyle = FontStyles.Bold;
        AnchorTopLeft(hpLabel.rectTransform, 36f, -54f, 40f, 24f);

        TMP_Text hpText = CreateText("HpText", hpRoot, "0/0", 20, TextAlignmentOptions.Right, WarmText);
        AnchorTopRight(hpText.rectTransform, -16f, -14f, 120f, 28f);

        Image trail;
        Image hpFill = CreateHpBar(hpRoot, PartyHp, -58f, 256f, 16f, out trail, 28f);

        // Menggantikan bar HP untuk karakter utama.
        TMP_Text cooldownText = CreateText("CooldownText", slot, "All skills ready", 17, TextAlignmentOptions.TopLeft, MutedText);
        AnchorTopLeft(cooldownText.rectTransform, 36f, -50f, 290f, 40f);
        cooldownText.gameObject.SetActive(false);

        Button selectButton = CreateOverlayButton(slot, "SelectButton");

        return new BattleUIController.PartyHudSlot
        {
            nameText = nameText,
            hpFillImage = hpFill,
            hpTrailImage = trail,
            hpText = hpText,
            hpRoot = hpRoot.gameObject,
            slotRoot = slot.gameObject,
            cooldownText = cooldownText,
            selectButton = selectButton,
            turnIndicator = turnIndicator
        };
    }

    // Bingkai emas menyala + kursor di sisi kiri; dipakai untuk giliran
    // (party) dan sasaran terpilih (musuh).
    private static GameObject BuildHighlight(RectTransform slot, string name, bool cursorOutside)
    {
        RectTransform root = CreateEmpty(name, slot);
        Stretch(root);

        Image glow = CreateImage("Glow", root, UiSprite("ui_glow"), new Color(GoldBright.r, GoldBright.g, GoldBright.b, 0.22f));
        Stretch(glow.rectTransform);
        glow.rectTransform.offsetMin = new Vector2(-18f, -14f);
        glow.rectTransform.offsetMax = new Vector2(18f, 14f);

        Image rim = CreateImage("Rim", root, UiSprite("ui_chip_rim", 12), GoldBright);
        Stretch(rim.rectTransform);

        Image cursor = CreateImage("Cursor", root, UiSprite("ui_cursor"), Color.white);
        SetAnchored(cursor.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
            cursorOutside ? -14f : 18f, 0f, 30f, 30f);

        root.gameObject.SetActive(false);
        return root.gameObject;
    }

    // -------------------
    // Kanan-bawah: Attack / Skill / Defend
    // -------------------
    private static void BuildCommandPanel(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform panel = CreateImage("CommandPanel", canvasRect, UiSprite("ui_panel", 16), Color.white).rectTransform;
        AnchorBottomRight(panel, -28f, 28f, 300f, 240f);

        VerticalLayoutGroup layout = panel.gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(18, 18, 18, 18);
        layout.spacing = 10f;
        layout.childAlignment = TextAnchor.LowerCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        ContentSizeFitter fitter = panel.gameObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        controller.attackButton = CreateCommandButton(panel, "AttackButton", "Attack", "icon_attack");
        controller.skillButton = CreateCommandButton(panel, "SkillButton", "Skill", "icon_skill");
        controller.defendButton = CreateCommandButton(panel, "DefendButton", "Defend", "icon_defend");
        controller.commandPanel = panel.gameObject;
    }

    private static Button CreateCommandButton(Transform parent, string name, string label, string icon)
    {
        Button button = CreateButton(parent, name, label, 264f, 60f, 26f);
        button.gameObject.AddComponent<LayoutElement>().preferredHeight = 60f;

        TMP_Text text = button.GetComponentInChildren<TMP_Text>();
        text.alignment = TextAlignmentOptions.Left;
        text.fontStyle = FontStyles.Bold;
        AnchorStretchWithPadding(text.rectTransform, 66f, 12f);

        Image iconImage = CreateImage("Icon", button.transform, UiSprite(icon), GoldBright);
        SetAnchored(iconImage.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), 18f, 0f, 34f, 34f);
        return button;
    }

    // -------------------
    // Daftar skill + deskripsi (muncul menggantikan panel perintah)
    // -------------------
    private static void BuildSkillPanel(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform panel = CreateImage("SkillPanel", canvasRect, UiSprite("ui_panel", 16), Color.white).rectTransform;
        AnchorBottomRight(panel, -28f, 28f, 452f, 540f);

        TMP_Text header = CreateText("Header", panel, "Skill", 22, TextAlignmentOptions.Center, Gold);
        header.fontStyle = FontStyles.SmallCaps | FontStyles.Bold;
        header.characterSpacing = 6f;
        AnchorTopCenter(header.rectTransform, 0f, -14f, 400f, 30f);

        Image divider = CreateImage("Divider", panel, UiSprite("ui_divider"), Color.white);
        AnchorTopCenter(divider.rectTransform, 0f, -42f, 400f, 14f);

        RectTransform list = CreateEmpty("SkillList", panel);
        AnchorTopCenter(list, 0f, -62f, 412f, 300f);
        AddVerticalLayout(list.gameObject, 6f);

        for (int i = 0; i < SkillSlotCount; i++)
        {
            Button button = CreateButton(list, $"SkillButton{i}", "Skill", 412f, 54f, 22f);

            // Label nama digeser ke kiri supaya status (CD 2 / QTE)
            // punya tempat sendiri di kanan tombol.
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.Left;
            AnchorStretchWithPadding(label.rectTransform, 22f, 100f);

            TMP_Text status = CreateText("StatusLabel", button.transform, string.Empty, 17, TextAlignmentOptions.Right, Gold);
            AnchorMiddleRight(status.rectTransform, -16f, 0f, 88f, 40f);

            controller.skillButtons.Add(new BattleUIController.SkillButtonSlot
            {
                button = button,
                label = label,
                statusLabel = status
            });
        }

        Image descriptionBox = CreateImage("DescriptionBox", panel, UiSprite("ui_slot", 12), Color.white);
        AnchorBottomCenter(descriptionBox.rectTransform, 0f, 74f, 412f, 94f);

        TMP_Text description = CreateText("DescriptionText", descriptionBox.rectTransform, string.Empty, 18, TextAlignmentOptions.TopLeft, WarmText);
        description.lineSpacing = -4f;
        Stretch(description.rectTransform);
        description.rectTransform.offsetMin = new Vector2(16f, 10f);
        description.rectTransform.offsetMax = new Vector2(-16f, -10f);

        Button back = CreateButton(panel, "SkillBackButton", "Back", 412f, 46f, 20f);
        AnchorBottomCenter(back.GetComponent<RectTransform>(), 0f, 18f, 412f, 46f);
        Image backIcon = CreateImage("Icon", back.transform, UiSprite("icon_back"), GoldBright);
        SetAnchored(backIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), 16f, 0f, 24f, 24f);

        controller.skillPanel = panel.gameObject;
        controller.skillBackButton = back;
        controller.skillDescriptionText = description;
    }

    // -------------------
    // Pemilihan sasaran: prompt di bawah-tengah + kursor di atas sasaran
    // -------------------
    private static void BuildTargetPanel(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform panel = CreateImage("TargetPanel", canvasRect, UiSprite("ui_banner"), Color.white).rectTransform;
        // Saat memilih sasaran panel ini menggantikan banner giliran di atas.
        // Semua isi berada di badan pita (di atas ekornya, RibbonTailInset dari bawah).
        AnchorTopCenter(panel, 0f, -140f, 760f, 156f);

        TMP_Text prompt = CreateText("TargetPromptText", panel, "Select a target", 28, TextAlignmentOptions.Center, WarmText);
        prompt.fontStyle = FontStyles.Bold;
        AnchorTopCenter(prompt.rectTransform, 0f, -12f, 600f, 36f);

        TMP_Text hint = CreateText("HintText", panel, "Click a target or its name in the HUD", 17, TextAlignmentOptions.Center, MutedText);
        AnchorTopCenter(hint.rectTransform, 0f, -48f, 600f, 24f);

        Button back = CreateButton(panel, "TargetBackButton", "Cancel", 190f, 44f, 19f);
        AnchorBottomCenter(back.GetComponent<RectTransform>(), 0f, RibbonTailInset + 12f, 190f, 44f);

        Image cursor = CreateImage("TargetCursor", canvasRect, UiSprite("ui_cursor_down"), Color.white);
        cursor.rectTransform.sizeDelta = new Vector2(54f, 54f);
        cursor.rectTransform.pivot = new Vector2(0.5f, 0f);
        cursor.gameObject.SetActive(false);

        controller.targetPanel = panel.gameObject;
        controller.targetPromptText = prompt;
        controller.targetBackButton = back;
        controller.targetCursor = cursor.rectTransform;
    }

    // -------------------
    // Banner sergapan / serangan pertama (tengah layar, ronde 1)
    // -------------------
    private static void BuildBanners(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform banner = CreateImage("AdvantageBanner", canvasRect, UiSprite("ui_banner"), Color.white).rectTransform;
        AnchorCenter(banner, 0f, 150f, 1200f, 140f);
        CanvasGroup group = banner.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        TMP_Text text = CreateText("Text", banner, "First Strike!", 66, TextAlignmentOptions.Center, GoldBright);
        text.fontStyle = FontStyles.Bold;
        text.characterSpacing = 10f;
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(0f, RibbonTailInset);

        controller.advantageBanner = group;
        controller.advantageBannerText = text;
    }

    // -------------------
    // Panel hasil: Menang dan Game Over (Retry / Main Menu)
    // -------------------
    private static void BuildResultPanels(RectTransform canvasRect, BattleUIController controller)
    {
        RectTransform victory = CreateImage("VictoryPanel", canvasRect, UiSprite("ui_banner"), Color.white).rectTransform;
        AnchorCenter(victory, 0f, 60f, 1100f, 210f);

        TMP_Text victoryTitle = CreateText("TitleText", victory, "Victory!", 76, TextAlignmentOptions.Center, GoldBright);
        victoryTitle.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
        victoryTitle.characterSpacing = 12f;
        AnchorTopCenter(victoryTitle.rectTransform, 0f, -16f, 900f, 92f);

        Image victoryDivider = CreateImage("Divider", victory, UiSprite("ui_divider"), Color.white);
        AnchorTopCenter(victoryDivider.rectTransform, 0f, -112f, 520f, 15f);

        TMP_Text victorySub = CreateText("SubText", victory, "All enemies defeated", 22, TextAlignmentOptions.Center, WarmText);
        AnchorTopCenter(victorySub.rectTransform, 0f, -130f, 700f, 30f);

        RectTransform gameOver = CreateImage("GameOverPanel", canvasRect, UiSprite("ui_panel", 16), Color.white).rectTransform;
        AnchorCenter(gameOver, 0f, 0f, 680f, 320f);

        TMP_Text gameOverTitle = CreateText("TitleText", gameOver, "Game Over", 62, TextAlignmentOptions.Center, new Color32(232, 116, 108, 255));
        gameOverTitle.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
        gameOverTitle.characterSpacing = 8f;
        AnchorTopCenter(gameOverTitle.rectTransform, 0f, -40f, 600f, 80f);

        TMP_Text gameOverSub = CreateText("SubText", gameOver, "The whole party has fallen", 21, TextAlignmentOptions.Center, MutedText);
        AnchorTopCenter(gameOverSub.rectTransform, 0f, -124f, 600f, 30f);

        RectTransform buttonRow = CreateEmpty("ButtonRow", gameOver);
        AnchorBottomCenter(buttonRow, 0f, 40f, 520f, 62f);
        AddHorizontalLayout(buttonRow.gameObject, 20f);

        Button retry = CreateButton(buttonRow, "RetryButton", "Retry", 240f, 62f, 24f);
        Button mainMenu = CreateButton(buttonRow, "MainMenuButton", "Main Menu", 240f, 62f, 24f);

        victory.gameObject.SetActive(false);
        gameOver.gameObject.SetActive(false);

        controller.victoryPanel = victory.gameObject;
        controller.gameOverPanel = gameOver.gameObject;
        controller.retryButton = retry;
        controller.mainMenuButton = mainMenu;
    }

    // -------------------
    // Kiri-atas: indikator arah QTE
    // -------------------
    private static void BuildQtePanel(RectTransform canvasRect, GameObject canvasObject, BattleManager manager)
    {
        RectTransform panel = CreateImage("QtePanel", canvasRect, UiSprite("ui_panel", 16), Color.white).rectTransform;
        AnchorTopLeft(panel, 28f, -24f, 540f, 206f);

        TMP_Text hint = CreateText("HintText", panel, "Tekan sesuai arah!", 22, TextAlignmentOptions.Center, Gold);
        hint.fontStyle = FontStyles.Bold | FontStyles.SmallCaps;
        hint.characterSpacing = 3f;
        AnchorTopCenter(hint.rectTransform, 0f, -16f, 480f, 30f);

        RectTransform arrowRow = CreateEmpty("ArrowRow", panel);
        AnchorTopCenter(arrowRow, 0f, -52f, 480f, 76f);
        AddHorizontalLayout(arrowRow.gameObject, 12f);

        // Bar sisa waktu QTE.
        Image timerBack = CreateImage("TimerBack", panel, UiSprite("ui_bar_back", 7), Color.white);
        AnchorTopCenter(timerBack.rectTransform, 0f, -138f, 480f, 16f);

        Image timerFill = CreateImage("TimerFill", timerBack.rectTransform, UiSprite("ui_bar_fill"), QteTimer);
        Stretch(timerFill.rectTransform);
        timerFill.rectTransform.offsetMin = new Vector2(3f, 3f);
        timerFill.rectTransform.offsetMax = new Vector2(-3f, -3f);
        timerFill.type = Image.Type.Filled;
        timerFill.fillMethod = Image.FillMethod.Horizontal;
        timerFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        timerFill.fillAmount = 1f;

        // resultText di QTEManager masih memakai UnityEngine.UI.Text
        // (bukan TMP), jadi dibuat dengan komponen yang sama supaya
        // field-nya bisa langsung terisi.
        GameObject resultObject = new GameObject("ResultText", typeof(RectTransform), typeof(Text));
        resultObject.transform.SetParent(panel, false);

        Text resultText = resultObject.GetComponent<Text>();
        resultText.text = string.Empty;
        resultText.alignment = TextAnchor.MiddleCenter;
        resultText.color = WarmText;
        resultText.fontSize = 22;
        resultText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        AnchorBottomCenter(resultObject.GetComponent<RectTransform>(), 0f, 12f, 480f, 30f);
        resultObject.SetActive(false);

        QTEManager qteManager = canvasObject.AddComponent<QTEManager>();
        qteManager.qtePanel = panel.gameObject;
        qteManager.arrowParent = arrowRow;
        qteManager.resultText = resultText;
        qteManager.timerFill = timerFill;

        GameObject arrowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath);

        if (arrowPrefab != null)
        {
            qteManager.arrowPrefab = arrowPrefab;
        }
        else
        {
            Debug.LogWarning(
                $"[BattleCanvasBuilder] Prefab panah QTE tidak ditemukan di " +
                $"{ArrowPrefabPath}. Isi field Arrow Prefab di QTEManager " +
                "secara manual."
            );
        }

        panel.gameObject.SetActive(false);

        // Hubungkan ke BattleManager kalau ada di scene ini, supaya skill
        // ber-QTE (Break Guard, Chain Lightning, Meteor, Finishing Blow,
        // Coreflame Resonance) langsung berfungsi.
        if (manager != null)
        {
            Undo.RecordObject(manager, "Hubungkan QTE Manager");
            manager.qteManager = qteManager;
            EditorUtility.SetDirty(manager);
        }
    }

    private static void EnsureEventSystem(Scene scene)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.GetComponentInChildren<EventSystem>(true) != null) return;
        }

        GameObject eventSystemObject = new GameObject("EventSystem", typeof(EventSystem));
        SceneManager.MoveGameObjectToScene(eventSystemObject, scene);
        Undo.RegisterCreatedObjectUndo(eventSystemObject, "Buat EventSystem");

#if ENABLE_INPUT_SYSTEM
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
#else
        eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
    }

    // -------------------
    // Sprite UI
    // -------------------

    // Memuat sprite dari Assets/Battle/UI/Sprites dan memastikan setelan
    // impor-nya (Sprite, tanpa mipmap/kompresi, border 9-slice).
    private static Sprite UiSprite(string name, float border = 0f)
    {
        Sprite medieval = MedievalUITheme.Resolve(name);
        if (medieval != null) return medieval;
        string path = SpriteFolder + name + ".png";
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null)
        {
            Debug.LogWarning("[BattleCanvasBuilder] Sprite UI tidak ada: " + path);
            return AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        }

        var wantBorder = new Vector4(border, border, border, border);
        if (importer.textureType != TextureImporterType.Sprite || importer.mipmapEnabled ||
            importer.spriteBorder != wantBorder || importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.spriteBorder = wantBorder;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // -------------------
    // Primitif UI
    // -------------------

    // Bar HP: sumur gelap berbingkai emas, jejak damage (pucat) di belakang
    // isian HP. Keduanya Filled Horizontal.
    private static Image CreateHpBar(Transform parent, Color fillColor, float y, float width, float height,
        out Image trail, float x = 0f)
    {
        Image back = CreateImage("HpBarBack", parent, UiSprite("ui_bar_back", 7), Color.white);
        if (x != 0f) AnchorTopLeft(back.rectTransform, x + 34f, y, width, height);
        else AnchorTopCenter(back.rectTransform, 0f, y, width, height);

        trail = CreateBarFill("HpBarTrail", back.rectTransform, TrailColor);
        return CreateBarFill("HpBarFill", back.rectTransform, fillColor);
    }

    private static Image CreateBarFill(string name, RectTransform back, Color color)
    {
        Image fill = CreateImage(name, back, UiSprite("ui_bar_fill"), color);
        Stretch(fill.rectTransform);
        fill.rectTransform.offsetMin = new Vector2(3f, 3f);
        fill.rectTransform.offsetMax = new Vector2(-3f, -3f);
        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;
        fill.raycastTarget = false;
        return fill;
    }

    private static Button CreateOverlayButton(Transform parent, string name)
    {
        Image image = CreateImage(name, parent, null, new Color(1f, 1f, 1f, 0f));
        image.raycastTarget = true;
        Stretch(image.rectTransform);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.None;
        return button;
    }

    // Tombol 9-slice dengan Sprite Swap: biasa (gelap), disorot/ditekan
    // (emas), nonaktif (abu-abu).
    private static Button CreateButton(Transform parent, string name, string label, float width, float height, float fontSize)
    {
        Image image = CreateImage(name, parent, UiSprite("ui_button", 14), Color.white);
        image.raycastTarget = true;
        image.rectTransform.sizeDelta = new Vector2(width, height);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.transition = Selectable.Transition.SpriteSwap;
        button.spriteState = new SpriteState
        {
            highlightedSprite = UiSprite("ui_button_hover", 14),
            pressedSprite = UiSprite("ui_button_pressed", 14),
            selectedSprite = null,
            disabledSprite = UiSprite("ui_button_disabled", 14)
        };

        TMP_Text text = CreateText("Label", image.rectTransform, label, fontSize, TextAlignmentOptions.Center, WarmText);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        Stretch(text.rectTransform);

        return button;
    }

    private static RectTransform CreateEmpty(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
    }

    private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);

        Image image = obj.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;

        return image;
    }

    private static TMP_Text CreateText(
        string name, Transform parent, string content,
        float fontSize, TextAlignmentOptions alignment, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;
        text.raycastTarget = false;

        return text;
    }

    private static void AddHorizontalLayout(GameObject target, float spacing)
    {
        HorizontalLayoutGroup layout = target.AddComponent<HorizontalLayoutGroup>();

        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static VerticalLayoutGroup AddVerticalLayout(GameObject target, float spacing)
    {
        VerticalLayoutGroup layout = target.AddComponent<VerticalLayoutGroup>();

        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
        return layout;
    }

    // -------------------
    // Anchor helper
    // -------------------
    private static void SetAnchored(
        RectTransform rect, Vector2 anchor, Vector2 pivot,
        float x, float y, float width, float height)
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void AnchorTopCenter(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), x, y, width, height);

    private static void AnchorBottomCenter(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), x, y, width, height);

    private static void AnchorTopLeft(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(0f, 1f), new Vector2(0f, 1f), x, y, width, height);

    private static void AnchorTopRight(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(1f, 1f), new Vector2(1f, 1f), x, y, width, height);

    private static void AnchorBottomLeft(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(0f, 0f), new Vector2(0f, 0f), x, y, width, height);

    private static void AnchorBottomRight(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(1f, 0f), new Vector2(1f, 0f), x, y, width, height);

    private static void AnchorMiddleRight(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), x, y, width, height);

    private static void AnchorCenter(RectTransform rect, float x, float y, float width, float height) =>
        SetAnchored(rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), x, y, width, height);

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void AnchorStretchWithPadding(RectTransform rect, float left, float right)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(-right, 0f);
    }
}

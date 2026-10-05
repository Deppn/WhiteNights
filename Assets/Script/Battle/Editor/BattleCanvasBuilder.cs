using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// Editor tool: bikin SATU Canvas battle sekali klik -- HUD party, HUD
// musuh, bar urutan giliran, panel perintah, daftar skill, pemilihan
// sasaran, panel QTE, dan panel hasil -- semuanya sudah terhubung ke
// BattleUIController. Tidak ada langkah manual drag-drop RectTransform.
//
// Tata letaknya mengikuti Gambar 3.30 / subbab 3.1.6 nomor 7 proposal:
//   kiri-bawah  : status HP kedua bayangan teman + indikator giliran +
//                 jeda penggunaan skill karakter utama
//   kanan-atas  : status musuh
//   kanan-bawah : tombol perintah Attack, Skill, Defend
//   kiri-atas   : indikator arah QTE
//   atas-tengah : nomor ronde dan bar urutan giliran
public static class BattleCanvasBuilder
{
    private const string CanvasName = "BattleCanvas";
    private const int PartySlotCount = 3;
    private const int EnemySlotCount = 3;
    private const int SkillSlotCount = 5;

    private const string ArrowPrefabPath = "Assets/Battle/Arrow.prefab";

    private static readonly Color PanelColor = new Color(0.05f, 0.04f, 0.07f, 0.78f);
    private static readonly Color SlotColor = new Color(0.12f, 0.1f, 0.16f, 0.85f);
    private static readonly Color HpBackColor = new Color(0.25f, 0.05f, 0.05f, 1f);
    private static readonly Color HpFillColor = new Color(0.35f, 0.85f, 0.4f, 1f);
    private static readonly Color EnemyHpFillColor = new Color(0.85f, 0.3f, 0.3f, 1f);
    private static readonly Color ButtonColor = new Color(0.2f, 0.18f, 0.28f, 1f);
    private static readonly Color IndicatorColor = new Color(1f, 0.85f, 0.3f, 0.9f);
    private static readonly Color WarmTextColor = new Color(0.98f, 0.93f, 0.82f, 1f);
    private static readonly Color MutedTextColor = new Color(0.72f, 0.68f, 0.62f, 1f);

    // Image.Type.Filled (dipakai HP bar) tidak selalu tergambar kalau
    // sprite-nya kosong. Pakai sprite bawaan Unity supaya semua Image di
    // sini render sama seperti dibuat manual lewat GameObject > UI > Image.
    private static Sprite defaultUISprite;

    private static Sprite DefaultUISprite
    {
        get
        {
            if (defaultUISprite == null)
            {
                defaultUISprite = AssetDatabase.GetBuiltinExtraResource<Sprite>(
                    "UI/Skin/UISprite.psd"
                );
            }

            return defaultUISprite;
        }
    }

    [MenuItem("Tools/Battle/Buat Battle Canvas")]
    public static void BuildBattleCanvas()
    {
        GameObject existing = GameObject.Find(CanvasName);

        if (existing != null)
        {
            bool replace = EditorUtility.DisplayDialog(
                "Battle Canvas sudah ada",
                $"Objek '{CanvasName}' sudah ada di scene ini.\n\n" +
                "Ganti dengan Canvas baru? Canvas lama beserta seluruh " +
                "isinya akan dihapus (masih bisa di-undo dengan Ctrl+Z).",
                "Ganti",
                "Batal"
            );

            if (!replace)
            {
                return;
            }

            Undo.DestroyObjectImmediate(existing);
        }

        EnsureEventSystem();

        GameObject canvasObject = new GameObject(
            CanvasName,
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster)
        );

        Undo.RegisterCreatedObjectUndo(canvasObject, "Buat Battle Canvas");

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        CanvasScaler scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform canvasRect = canvasObject.GetComponent<RectTransform>();

        BattleUIController controller =
            canvasObject.AddComponent<BattleUIController>();

        BuildTurnInfo(canvasRect, controller);
        BuildEnemyHud(canvasRect, controller);
        BuildPartyHud(canvasRect, controller);
        BuildCommandPanel(canvasRect, controller);
        BuildSkillPanel(canvasRect, controller);
        BuildTargetPanel(canvasRect, controller);
        BuildResultPanels(canvasRect, controller);
        BuildQtePanel(canvasRect, canvasObject);

        Selection.activeGameObject = canvasObject;
        EditorSceneManager.MarkSceneDirty(canvasObject.scene);

        Debug.Log(
            "[BattleCanvasBuilder] BattleCanvas selesai dibuat: " +
            $"{PartySlotCount} slot party, {EnemySlotCount} slot musuh, " +
            $"{SkillSlotCount} tombol skill, panel QTE, dan panel hasil -- " +
            "semuanya sudah terhubung ke BattleUIController."
        );
    }

    // -------------------
    // Atas-tengah: nomor ronde + bar urutan giliran + label giliran
    // -------------------
    private static void BuildTurnInfo(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        TMP_Text roundLabel = CreateText(
            "RoundLabelText", canvasRect, "Ronde 1",
            28, TextAlignmentOptions.Center, MutedTextColor
        );
        AnchorTopCenter(roundLabel.rectTransform, 0f, -16f, 400f, 36f);

        RectTransform orderRow = CreateEmpty("TurnOrderRow", canvasRect);
        AnchorTopCenter(orderRow, 0f, -56f, 900f, 48f);
        AddHorizontalLayout(orderRow.gameObject, 12f);

        List<TMP_Text> orderSlots = new List<TMP_Text>();

        for (int i = 0; i < PartySlotCount; i++)
        {
            Image chip = CreateImage(
                $"TurnOrderSlot{i}", orderRow, SlotColor
            );
            chip.rectTransform.sizeDelta = new Vector2(220f, 44f);

            TMP_Text label = CreateText(
                "Label", chip.rectTransform, "-",
                22, TextAlignmentOptions.Center, WarmTextColor
            );
            Stretch(label.rectTransform);

            orderSlots.Add(label);
        }

        TMP_Text turnLabel = CreateText(
            "TurnLabelText", canvasRect, "Giliran",
            30, TextAlignmentOptions.Center, WarmTextColor
        );
        AnchorTopCenter(turnLabel.rectTransform, 0f, -112f, 600f, 44f);

        controller.roundLabelText = roundLabel;
        controller.turnLabelText = turnLabel;
        controller.turnOrderSlots.AddRange(orderSlots);
    }

    // -------------------
    // Kanan-atas: status musuh
    // -------------------
    private static void BuildEnemyHud(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform column = CreateEmpty("EnemyHudColumn", canvasRect);
        AnchorTopRight(column, -24f, -24f, 380f, 300f);
        AddVerticalLayout(column.gameObject, 10f);

        for (int i = 0; i < EnemySlotCount; i++)
        {
            controller.enemyHud.Add(
                BuildEnemySlot(column, $"EnemySlot{i}")
            );
        }
    }

    private static BattleUIController.EnemyHudSlot BuildEnemySlot(
        Transform parent, string name
    )
    {
        RectTransform slot = CreateSlotBackground(parent, name, 380f, 84f);

        TMP_Text nameText = CreateText(
            "NameText", slot, "Musuh", 24,
            TextAlignmentOptions.Left, WarmTextColor
        );
        AnchorTopLeft(nameText.rectTransform, 14f, -10f, 250f, 28f);

        TMP_Text hpText = CreateText(
            "HpText", slot, "0/0", 20,
            TextAlignmentOptions.Right, MutedTextColor
        );
        AnchorTopRight(hpText.rectTransform, -14f, -10f, 110f, 28f);

        Image hpFill = CreateHpBar(slot, EnemyHpFillColor, -48f, 352f);

        Button selectButton = CreateOverlayButton(slot, "SelectButton");

        GameObject selectedIndicator = CreateIndicator(
            slot, "SelectedIndicator"
        );

        return new BattleUIController.EnemyHudSlot
        {
            nameText = nameText,
            hpFillImage = hpFill,
            hpText = hpText,
            selectButton = selectButton,
            selectedIndicator = selectedIndicator
        };
    }

    // -------------------
    // Kiri-bawah: status party
    // -------------------
    private static void BuildPartyHud(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform column = CreateEmpty("PartyHudColumn", canvasRect);
        AnchorBottomLeft(column, 24f, 24f, 420f, 320f);
        AddVerticalLayout(column.gameObject, 10f);

        for (int i = 0; i < PartySlotCount; i++)
        {
            controller.partyHud.Add(
                BuildPartySlot(column, $"PartySlot{i}")
            );
        }
    }

    private static BattleUIController.PartyHudSlot BuildPartySlot(
        Transform parent, string name
    )
    {
        RectTransform slot = CreateSlotBackground(parent, name, 420f, 92f);

        TMP_Text nameText = CreateText(
            "NameText", slot, "Karakter", 24,
            TextAlignmentOptions.Left, WarmTextColor
        );
        AnchorTopLeft(nameText.rectTransform, 30f, -10f, 280f, 28f);

        // Semua tampilan HP dibungkus satu objek supaya bisa dimatikan
        // sekaligus untuk karakter utama, yang tidak punya status HP.
        RectTransform hpRoot = CreateEmpty("HpRoot", slot);
        Stretch(hpRoot);

        TMP_Text hpText = CreateText(
            "HpText", hpRoot, "0/0", 20,
            TextAlignmentOptions.Right, MutedTextColor
        );
        AnchorTopRight(hpText.rectTransform, -14f, -10f, 120f, 28f);

        Image hpFill = CreateHpBar(hpRoot, HpFillColor, -52f, 392f);

        // Menggantikan bar HP untuk karakter utama.
        TMP_Text cooldownText = CreateText(
            "CooldownText", slot, "Semua skill siap", 18,
            TextAlignmentOptions.Left, MutedTextColor
        );
        AnchorTopLeft(cooldownText.rectTransform, 30f, -48f, 380f, 34f);
        cooldownText.gameObject.SetActive(false);

        Button selectButton = CreateOverlayButton(slot, "SelectButton");

        GameObject turnIndicator = CreateIndicator(slot, "TurnIndicator");

        return new BattleUIController.PartyHudSlot
        {
            nameText = nameText,
            hpFillImage = hpFill,
            hpText = hpText,
            hpRoot = hpRoot.gameObject,
            cooldownText = cooldownText,
            selectButton = selectButton,
            turnIndicator = turnIndicator
        };
    }

    // -------------------
    // Kanan-bawah: Attack / Skill / Defend
    // -------------------
    private static void BuildCommandPanel(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform panel = CreateEmpty("CommandPanel", canvasRect);
        AnchorBottomRight(panel, -24f, 24f, 260f, 230f);
        AddVerticalLayout(panel.gameObject, 12f);

        Button attack = CreateButton(panel, "AttackButton", "Attack", 260f, 66f);
        Button skill = CreateButton(panel, "SkillButton", "Skill", 260f, 66f);
        Button defend = CreateButton(panel, "DefendButton", "Defend", 260f, 66f);

        controller.commandPanel = panel.gameObject;
        controller.attackButton = attack;
        controller.skillButton = skill;
        controller.defendButton = defend;
    }

    // -------------------
    // Daftar skill (muncul menggantikan panel perintah)
    // -------------------
    private static void BuildSkillPanel(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform panel = CreateEmpty("SkillPanel", canvasRect);
        AnchorBottomRight(panel, -24f, 24f, 380f, 452f);

        Image background = panel.gameObject.AddComponent<Image>();
        background.sprite = DefaultUISprite;
        background.type = Image.Type.Sliced;
        background.color = PanelColor;

        RectTransform list = CreateEmpty("SkillList", panel);
        AnchorTopCenter(list, 0f, -12f, 356f, 360f);
        AddVerticalLayout(list.gameObject, 8f);

        for (int i = 0; i < SkillSlotCount; i++)
        {
            Button button = CreateButton(
                list, $"SkillButton{i}", "Skill", 356f, 62f
            );

            // Label nama digeser ke kiri supaya status (CD 2 / QTE)
            // punya tempat sendiri di kanan tombol.
            TMP_Text label = button.GetComponentInChildren<TMP_Text>();
            label.alignment = TextAlignmentOptions.Left;
            AnchorStretchWithPadding(label.rectTransform, 16f, 96f);

            TMP_Text status = CreateText(
                "StatusLabel", button.transform, string.Empty, 18,
                TextAlignmentOptions.Right, MutedTextColor
            );
            AnchorMiddleRight(status.rectTransform, -14f, 0f, 84f, 40f);

            controller.skillButtons.Add(
                new BattleUIController.SkillButtonSlot
                {
                    button = button,
                    label = label,
                    statusLabel = status
                }
            );
        }

        Button back = CreateButton(panel, "SkillBackButton", "Kembali", 356f, 54f);
        AnchorBottomCenter(back.GetComponent<RectTransform>(), 0f, 12f, 356f, 54f);

        controller.skillPanel = panel.gameObject;
        controller.skillBackButton = back;
    }

    // -------------------
    // Pemilihan sasaran
    // -------------------
    private static void BuildTargetPanel(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform panel = CreateEmpty("TargetPanel", canvasRect);
        AnchorBottomCenter(panel, 0f, 24f, 560f, 116f);

        Image background = panel.gameObject.AddComponent<Image>();
        background.sprite = DefaultUISprite;
        background.type = Image.Type.Sliced;
        background.color = PanelColor;

        TMP_Text prompt = CreateText(
            "TargetPromptText", panel, "Pilih sasaran", 26,
            TextAlignmentOptions.Center, WarmTextColor
        );
        AnchorTopCenter(prompt.rectTransform, 0f, -12f, 520f, 36f);

        Button back = CreateButton(panel, "TargetBackButton", "Batal", 200f, 48f);
        AnchorBottomCenter(back.GetComponent<RectTransform>(), 0f, 12f, 200f, 48f);

        controller.targetPanel = panel.gameObject;
        controller.targetPromptText = prompt;
        controller.targetBackButton = back;
    }

    // -------------------
    // Panel hasil: Menang dan Game Over (Retry / Main Menu)
    // -------------------
    private static void BuildResultPanels(
        RectTransform canvasRect, BattleUIController controller
    )
    {
        RectTransform victory = CreateCenterPanel(
            canvasRect, "VictoryPanel", "Menang!"
        );

        RectTransform gameOver = CreateCenterPanel(
            canvasRect, "GameOverPanel", "Game Over"
        );

        RectTransform buttonRow = CreateEmpty("ButtonRow", gameOver);
        AnchorBottomCenter(buttonRow, 0f, 40f, 480f, 64f);
        AddHorizontalLayout(buttonRow.gameObject, 20f);

        Button retry = CreateButton(buttonRow, "RetryButton", "Retry", 220f, 64f);
        Button mainMenu = CreateButton(
            buttonRow, "MainMenuButton", "Main Menu", 220f, 64f
        );

        victory.gameObject.SetActive(false);
        gameOver.gameObject.SetActive(false);

        controller.victoryPanel = victory.gameObject;
        controller.gameOverPanel = gameOver.gameObject;
        controller.retryButton = retry;
        controller.mainMenuButton = mainMenu;
    }

    private static RectTransform CreateCenterPanel(
        RectTransform canvasRect, string name, string title
    )
    {
        RectTransform panel = CreateEmpty(name, canvasRect);
        AnchorCenter(panel, 0f, 0f, 620f, 280f);

        Image background = panel.gameObject.AddComponent<Image>();
        background.sprite = DefaultUISprite;
        background.type = Image.Type.Sliced;
        background.color = new Color(0.05f, 0.04f, 0.07f, 0.92f);

        TMP_Text titleText = CreateText(
            "TitleText", panel, title, 52,
            TextAlignmentOptions.Center, WarmTextColor
        );
        AnchorTopCenter(titleText.rectTransform, 0f, -50f, 560f, 70f);

        return panel;
    }

    // -------------------
    // Kiri-atas: indikator arah QTE
    // -------------------
    private static void BuildQtePanel(
        RectTransform canvasRect, GameObject canvasObject
    )
    {
        RectTransform panel = CreateEmpty("QtePanel", canvasRect);
        AnchorTopLeft(panel, 24f, -24f, 520f, 200f);

        Image background = panel.gameObject.AddComponent<Image>();
        background.sprite = DefaultUISprite;
        background.type = Image.Type.Sliced;
        background.color = PanelColor;

        TMP_Text hint = CreateText(
            "HintText", panel, "Tekan sesuai arah!", 22,
            TextAlignmentOptions.Center, WarmTextColor
        );
        AnchorTopCenter(hint.rectTransform, 0f, -10f, 480f, 30f);

        RectTransform arrowRow = CreateEmpty("ArrowRow", panel);
        AnchorTopCenter(arrowRow, 0f, -48f, 480f, 76f);
        AddHorizontalLayout(arrowRow.gameObject, 12f);

        // Bar sisa waktu QTE.
        Image timerBack = CreateImage("TimerBack", panel, HpBackColor);
        AnchorTopCenter(timerBack.rectTransform, 0f, -128f, 480f, 12f);

        Image timerFill = CreateImage(
            "TimerFill", timerBack.rectTransform, IndicatorColor
        );
        Stretch(timerFill.rectTransform);
        timerFill.type = Image.Type.Filled;
        timerFill.fillMethod = Image.FillMethod.Horizontal;
        timerFill.fillOrigin = (int)Image.OriginHorizontal.Left;
        timerFill.fillAmount = 1f;

        // resultText di QTEManager masih memakai UnityEngine.UI.Text
        // (bukan TMP), jadi dibuat dengan komponen yang sama supaya
        // field-nya bisa langsung terisi.
        GameObject resultObject = new GameObject(
            "ResultText", typeof(RectTransform), typeof(Text)
        );
        resultObject.transform.SetParent(panel, false);

        Text resultText = resultObject.GetComponent<Text>();
        resultText.text = string.Empty;
        resultText.alignment = TextAnchor.MiddleCenter;
        resultText.color = WarmTextColor;
        resultText.fontSize = 22;
        resultText.font = AssetDatabase.GetBuiltinExtraResource<Font>(
            "Arial.ttf"
        );
        AnchorBottomCenter(
            resultObject.GetComponent<RectTransform>(), 0f, 10f, 480f, 30f
        );
        resultObject.SetActive(false);

        QTEManager qteManager = canvasObject.AddComponent<QTEManager>();
        qteManager.qtePanel = panel.gameObject;
        qteManager.arrowParent = arrowRow;
        qteManager.resultText = resultText;
        qteManager.timerFill = timerFill;

        GameObject arrowPrefab =
            AssetDatabase.LoadAssetAtPath<GameObject>(ArrowPrefabPath);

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
        BattleManager battleManager =
            Object.FindAnyObjectByType<BattleManager>();

        if (battleManager != null)
        {
            Undo.RecordObject(battleManager, "Hubungkan QTE Manager");
            battleManager.qteManager = qteManager;
            EditorUtility.SetDirty(battleManager);
        }
        else
        {
            Debug.LogWarning(
                "[BattleCanvasBuilder] BattleManager belum ada di scene ini, " +
                "jadi field QTE Manager-nya belum terisi. Isi manual setelah " +
                "BattleManager dibuat."
            );
        }
    }

    private static void EnsureEventSystem()
    {
        if (Object.FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject eventSystemObject = new GameObject(
            "EventSystem", typeof(EventSystem)
        );

        Undo.RegisterCreatedObjectUndo(eventSystemObject, "Buat EventSystem");

#if ENABLE_INPUT_SYSTEM
        eventSystemObject.AddComponent<InputSystemUIInputModule>();
#else
        eventSystemObject.AddComponent<StandaloneInputModule>();
#endif
    }

    // -------------------
    // Primitif UI
    // -------------------
    private static RectTransform CreateSlotBackground(
        Transform parent, string name, float width, float height
    )
    {
        Image bg = CreateImage(name, parent, SlotColor);
        RectTransform rect = bg.rectTransform;
        rect.sizeDelta = new Vector2(width, height);
        return rect;
    }

    private static Image CreateHpBar(
        Transform parent, Color fillColor, float y, float width
    )
    {
        Image back = CreateImage("HpBarBack", parent, HpBackColor);
        AnchorTopCenter(back.rectTransform, 0f, y, width, 22f);

        Image fill = CreateImage("HpBarFill", back.rectTransform, fillColor);
        Stretch(fill.rectTransform);

        fill.type = Image.Type.Filled;
        fill.fillMethod = Image.FillMethod.Horizontal;
        fill.fillOrigin = (int)Image.OriginHorizontal.Left;
        fill.fillAmount = 1f;

        return fill;
    }

    private static Button CreateOverlayButton(Transform parent, string name)
    {
        Image image = CreateImage(name, parent, new Color(1f, 1f, 1f, 0f));
        Stretch(image.rectTransform);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        return button;
    }

    private static GameObject CreateIndicator(Transform parent, string name)
    {
        Image image = CreateImage(name, parent, IndicatorColor);
        RectTransform rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(8f, -8f);
        rect.sizeDelta = new Vector2(14f, 14f);
        image.gameObject.SetActive(false);
        return image.gameObject;
    }

    private static Button CreateButton(
        Transform parent, string name, string label,
        float width, float height
    )
    {
        Image image = CreateImage(name, parent, ButtonColor);
        RectTransform rect = image.rectTransform;
        rect.sizeDelta = new Vector2(width, height);

        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text text = CreateText(
            "Label", rect, label, 24,
            TextAlignmentOptions.Center, WarmTextColor
        );
        Stretch(text.rectTransform);

        return button;
    }

    private static RectTransform CreateEmpty(string name, Transform parent)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj.GetComponent<RectTransform>();
    }

    private static Image CreateImage(string name, Transform parent, Color color)
    {
        GameObject obj = new GameObject(name, typeof(RectTransform), typeof(Image));
        obj.transform.SetParent(parent, false);

        Image image = obj.GetComponent<Image>();
        image.sprite = DefaultUISprite;
        image.type = Image.Type.Sliced;
        image.color = color;

        return image;
    }

    private static TMP_Text CreateText(
        string name, Transform parent, string content,
        int fontSize, TextAlignmentOptions alignment, Color color
    )
    {
        GameObject obj = new GameObject(name, typeof(RectTransform));
        obj.transform.SetParent(parent, false);

        TextMeshProUGUI text = obj.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = fontSize;
        text.alignment = alignment;
        text.color = color;

        return text;
    }

    private static void AddHorizontalLayout(GameObject target, float spacing)
    {
        HorizontalLayoutGroup layout =
            target.AddComponent<HorizontalLayoutGroup>();

        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    private static void AddVerticalLayout(GameObject target, float spacing)
    {
        VerticalLayoutGroup layout =
            target.AddComponent<VerticalLayoutGroup>();

        layout.spacing = spacing;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = false;
        layout.childControlHeight = false;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;
    }

    // -------------------
    // Anchor helper
    // -------------------
    private static void SetAnchored(
        RectTransform rect, Vector2 anchor, Vector2 pivot,
        float x, float y, float width, float height
    )
    {
        rect.anchorMin = anchor;
        rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void AnchorTopCenter(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
        x, y, width, height
    );

    private static void AnchorBottomCenter(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
        x, y, width, height
    );

    private static void AnchorTopLeft(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(0f, 1f), new Vector2(0f, 1f),
        x, y, width, height
    );

    private static void AnchorTopRight(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(1f, 1f), new Vector2(1f, 1f),
        x, y, width, height
    );

    private static void AnchorBottomLeft(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(0f, 0f), new Vector2(0f, 0f),
        x, y, width, height
    );

    private static void AnchorBottomRight(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(1f, 0f), new Vector2(1f, 0f),
        x, y, width, height
    );

    private static void AnchorMiddleRight(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
        x, y, width, height
    );

    private static void AnchorCenter(
        RectTransform rect, float x, float y, float width, float height
    ) => SetAnchored(
        rect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
        x, y, width, height
    );

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void AnchorStretchWithPadding(
        RectTransform rect, float left, float right
    )
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(left, 0f);
        rect.offsetMax = new Vector2(-right, 0f);
    }
}

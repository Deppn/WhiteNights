using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dua tombol kecil di kiri atas layar battle:
/// - Speed x1 / x2 (juga tombol Tab), lihat BattleSpeed.
/// - Flee, hanya muncul di battle yang boleh ditinggal kabur (simbol musuh
///   biasa). Menampilkan peluang berhasil; gagal = giliran karakter itu habis.
/// Dibuat BattleLanternUI dari salinan tombol perintah supaya gayanya sama.
/// </summary>
public sealed class BattleQuickBar : MonoBehaviour
{
    private Button speedButton;
    private Button fleeButton;
    private TMP_Text speedLabel;
    private TMP_Text fleeLabel;

    public void Init(Button template)
    {
        if (template == null)
        {
            return;
        }

        Canvas canvas = template.GetComponentInParent<Canvas>();
        Transform root = canvas != null ? canvas.rootCanvas.transform : template.transform.parent;

        var bar = new GameObject("QuickBar", typeof(RectTransform));
        var rect = (RectTransform)bar.transform;
        rect.SetParent(root, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(28f, -26f);
        rect.sizeDelta = new Vector2(250f, 186f);

        var layout = bar.AddComponent<VerticalLayoutGroup>();
        layout.spacing = 10f;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        speedButton = Clone(template, rect, "SpeedButton", "icon_speed", out speedLabel);
        Button guideButton = Clone(template, rect, "GuideButton", "icon_quest", out TMP_Text guideLabel);
        fleeButton = Clone(template, rect, "FleeButton", "icon_flee", out fleeLabel);
        if (guideLabel != null) guideLabel.text = "Guide";

        speedButton.onClick.AddListener(BattleSpeed.Toggle);
        fleeButton.onClick.AddListener(OnFleeClicked);

        // Tutorial battle: muncul sendiri di battle pertama, Guide membukanya lagi.
        BattleTutorial tutorial = GetComponent<BattleTutorial>();
        if (tutorial == null) tutorial = gameObject.AddComponent<BattleTutorial>();
        guideButton.onClick.AddListener(tutorial.ShowAll);

        BattleSpeed.Ensure(gameObject);
        Refresh();
    }

    private static Button Clone(Button template, Transform parent, string name, string iconKey, out TMP_Text label)
    {
        GameObject copy = Instantiate(template.gameObject, parent);
        copy.name = name;
        copy.SetActive(true);

        var element = copy.GetComponent<LayoutElement>();
        if (element == null) element = copy.AddComponent<LayoutElement>();
        element.ignoreLayout = false;
        element.preferredWidth = 250f;
        element.preferredHeight = 52f;
        element.minHeight = 52f;

        Button button = copy.GetComponent<Button>();
        button.onClick = new Button.ButtonClickedEvent();
        button.interactable = true;

        label = copy.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            label.enableAutoSizing = true;
            label.fontSizeMin = 14f;
            label.fontSizeMax = Mathf.Max(label.fontSize, 26f);
        }

        Image icon = copy.transform.Find("Icon")?.GetComponent<Image>();
        Sprite themed = MedievalUITheme.Resolve(iconKey);
        if (icon != null && themed != null)
        {
            icon.sprite = themed;
            icon.preserveAspect = true;
        }

        return button;
    }

    private void Update()
    {
        if (SpeedKeyPressed())
        {
            BattleSpeed.Toggle();
        }

        Refresh();
    }

    private void Refresh()
    {
        if (speedLabel != null)
        {
            speedLabel.text = BattleSpeed.IsFast ? "Speed x2 [Tab]" : "Speed x1 [Tab]";
        }

        BattleManager manager = BattleManager.instance;
        bool fleeable = manager != null && manager.CanFlee;
        if (fleeButton != null)
        {
            fleeButton.gameObject.SetActive(fleeable);
            fleeButton.interactable = fleeable && manager.IsWaitingForPlayerInput && !PauseMenu.IsOpen;
        }

        if (fleeLabel != null && fleeable)
        {
            fleeLabel.text = $"Flee ({Mathf.RoundToInt(manager.FleeChance * 100f)}%)";
        }
    }

    private void OnFleeClicked()
    {
        BattleManager manager = BattleManager.instance;
        if (manager == null || !manager.IsWaitingForPlayerInput)
        {
            return;
        }

        FindAnyObjectByType<BattleUIController>()?.HideCommandPanels();
        manager.TryFlee();
    }

    private static bool SpeedKeyPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.tabKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Tab)) return true;
#endif
        return false;
    }
}

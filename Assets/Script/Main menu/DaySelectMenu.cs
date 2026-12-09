using System;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tombol "Select Day" di main menu dan jendelanya: Day 1–7 (mulai permainan
/// baru di pagi hari itu, lihat DayJump) dan cheat One Hit. Tombol dan jendelanya
/// adalah objek biasa di Canvas scene Mainmenu: dibuat sekali saat scene dibuka di
/// editor (lalu simpan scene), sesudah itu bebas diedit langsung di Hierarchy/Inspector.
/// </summary>
[ExecuteAlways]
public sealed class DaySelectMenu : MonoBehaviour
{
    [Header("Objek di Canvas")]
    [SerializeField] private Button menuButton;
    [SerializeField] private GameObject panel;
    [SerializeField] private Button[] dayButtons = new Button[0];
    [SerializeField] private Button cheatButton;
    [SerializeField] private TMP_Text cheatLabel;
    [SerializeField] private Button backButton;

    private MainMenuController controller;
    private Transform mainButtons;

#if UNITY_EDITOR
    private void OnEnable()
    {
        if (Application.isPlaying || panel != null) return;
        MainMenuController owner = GetComponent<MainMenuController>();
        if (owner == null || owner.ContinueButton == null) return;

        Create(owner);
        UnityEditor.EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    public void Init(MainMenuController owner)
    {
        controller = owner;
        if (panel == null)
        {
            if (owner.ContinueButton == null) return;
            Create(owner);
        }

        mainButtons = menuButton != null ? menuButton.transform.parent : null;
        if (menuButton != null) menuButton.onClick.AddListener(Open);
        for (int i = 0; i < dayButtons.Length; i++)
        {
            int day = i + 1;
            if (dayButtons[i] != null) dayButtons[i].onClick.AddListener(() => StartDay(day));
        }
        if (cheatButton != null) cheatButton.onClick.AddListener(ToggleCheat);
        if (backButton != null) backButton.onClick.AddListener(Close);

        RefreshCheat();
        panel.SetActive(false);
    }

    // Membuat tombol menu dan jendela Select Day di Canvas (sekali).
    private void Create(MainMenuController owner)
    {
        Button template = owner.ContinueButton;
        menuButton = AddMainButton(template, "Select Day", template.transform.GetSiblingIndex() + 1, owner.MenuFrame, owner.BelowMenu, null);
        Build(template.transform.parent.parent);
    }

    /// <summary>
    /// Tombol menu utama baru (gaya disalin dari tombol yang ada) di urutan
    /// tertentu; kotak menu memanjang dan teks di bawahnya turun satu tombol.
    /// </summary>
    internal static Button AddMainButton(Button template, string label, int siblingIndex, RectTransform frame, RectTransform[] below, Action onClick)
    {
        Transform buttons = template.transform.parent;
        // Tinggi satu tombol dihitung dari kotak tombol (layout belum dihitung saat Awake).
        var layout = buttons.GetComponent<VerticalLayoutGroup>();
        var group = (RectTransform)buttons;
        float spacing = layout != null ? layout.spacing : 18f;
        int count = buttons.Cast<Transform>().Count(t => t.gameObject.activeSelf);
        float grow = (group.rect.height - spacing * (count - 1)) / Mathf.Max(1, count) + spacing;

        Button button = Instantiate(template, buttons);
        button.name = label;
        button.onClick = new Button.ButtonClickedEvent();
        if (onClick != null) button.onClick.AddListener(() => onClick());
        button.interactable = true;
        button.transform.SetSiblingIndex(siblingIndex);
        foreach (TMP_Text text in button.GetComponentsInChildren<TMP_Text>(true)) text.text = label;

        group.sizeDelta += new Vector2(0f, grow);
        if (frame != null) frame.sizeDelta += new Vector2(0f, grow);
        foreach (RectTransform rect in below)
            if (rect != null) rect.anchoredPosition -= new Vector2(0f, grow / 2f);
        return button;
    }

    private void Build(Transform canvas)
    {
        panel = new GameObject("DaySelectPanel", typeof(RectTransform), typeof(Image));
        var root = (RectTransform)panel.transform;
        root.SetParent(canvas, false);
        Stretch(root);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        Image window = NewImage("DaySelectWindow", root, MedievalUITheme.Resolve("ui_panel"));
        // Di bawah judul game (judul "White Nights" tetap terlihat).
        Place(window.rectTransform, new Vector2(0f, -80f), new Vector2(820f, 540f));

        Text(window.transform, "DaySelectTitle", "Select Day", 46f, new Vector2(0f, 215f), new Vector2(700f, 70f), MedievalUITheme.Gold);
        Text(window.transform, "Hint", "Starts a new game on the morning of that day.\nParty level, lantern parts and earlier scenes are set for you.",
            21f, new Vector2(0f, 150f), new Vector2(720f, 70f), MedievalUITheme.Parchment);

        dayButtons = new Button[7];
        for (int i = 0; i < 7; i++)
        {
            int day = i + 1;
            // Baris 1: Day 1–4, baris 2: Day 5–7 (tengah).
            bool first = i < 4;
            float x = first ? -270f + i * 180f : -180f + (i - 4) * 180f;
            dayButtons[i] = Button(window.transform, "Day " + day, new Vector2(x, first ? 70f : -10f), new Vector2(160f, 64f), null);
        }

        cheatButton = Button(window.transform, "One-Hit Cheat", new Vector2(0f, -105f), new Vector2(440f, 64f), null);
        cheatLabel = cheatButton.GetComponentInChildren<TMP_Text>();
        Text(window.transform, "CheatHint", "Any hit defeats an enemy in battle.", 20f, new Vector2(0f, -157f), new Vector2(700f, 40f), MedievalUITheme.Parchment);
        backButton = Button(window.transform, "Back", new Vector2(0f, -220f), new Vector2(240f, 64f), null);

        RefreshCheat();
        panel.SetActive(false);
    }

    private void Open()
    {
        RefreshCheat();
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        if (mainButtons != null) mainButtons.gameObject.SetActive(false);
    }

    private void Close()
    {
        panel.SetActive(false);
        if (mainButtons != null) mainButtons.gameObject.SetActive(true);
    }

    private void StartDay(int day)
    {
        Close();
        controller.StartAtDay(day);
    }

    private void ToggleCheat()
    {
        BattleCheats.OneHit = !BattleCheats.OneHit;
        RefreshCheat();
    }

    private void RefreshCheat()
    {
        if (cheatLabel == null) return;
        bool on = BattleCheats.OneHit;
        cheatLabel.text = "One-Hit Cheat: " + (on ? "ON" : "OFF");
        cheatLabel.color = on ? MedievalUITheme.Gold : MedievalUITheme.Parchment;
    }

    internal static Button Button(Transform parent, string label, Vector2 center, Vector2 size, Action onClick)
    {
        Image image = NewImage("Button_" + label, parent, null);
        image.color = new Color(0.2f, 0.16f, 0.12f, 1f);
        Place(image.rectTransform, center, size);
        var button = image.gameObject.AddComponent<Button>();
        if (onClick != null) button.onClick.AddListener(() => onClick());
        TMP_Text text = Text(image.transform, "Label", label, 26f, Vector2.zero, size, MedievalUITheme.Parchment);
        Stretch(text.rectTransform);
        MedievalUITheme.StyleButton(button);
        return button;
    }

    internal static TMP_Text Text(Transform parent, string name, string value, float size, Vector2 center, Vector2 box, Color color)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        Place(text.rectTransform, center, box);
        text.text = value;
        text.fontSize = size;
        text.enableAutoSizing = true;
        text.fontSizeMin = size * 0.7f;
        text.fontSizeMax = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = color;
        text.raycastTarget = false;
        MedievalUITheme.StyleText(text);
        return text;
    }

    internal static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.rectTransform.SetParent(parent, false);
        if (sprite != null) MedievalUITheme.SetImage(image, sprite);
        return image;
    }

    internal static void Place(RectTransform rect, Vector2 center, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = center;
        rect.sizeDelta = size;
    }

    internal static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

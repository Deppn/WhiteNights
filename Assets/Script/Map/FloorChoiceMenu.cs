using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Saat naik lewat portal ke lantai atas di dungeon: pilih naik satu lantai
/// (seperti biasa), langsung ke lantai yang lebih atas, atau keluar ke pintu masuk
/// Vault di The Pass Road. Tidak ada jalan pintas ke desa: pulang tetap lewat titik
/// [F] di Forest. Turun tetap lantai demi lantai: menu ini hanya muncul pada portal
/// ke atas. Dipanggil ScenePortal; dibuat saat runtime.
/// </summary>
public sealed class FloorChoiceMenu : MonoBehaviour
{
    // Urutan dari permukaan ke lantai terdalam.
    private static readonly string[] Order = { "Forest", "Dungeon 1.1", "Dungeon 1.2", "Dungeon 2.1", "Dungeon 3.1", "Dungeon 4.1", "Dungeon 5.1" };

    /// <summary>Pintu masuk Vault di Forest: tujuan keluar dungeon dan mundur setelah kalah.</summary>
    public const string EntranceScene = "Forest";
    public const string EntranceSpawn = "Forest_FromDungeon";

    /// <summary>Forest atau salah satu lantai Vault.</summary>
    public static bool IsExpeditionScene(string scene) => Array.IndexOf(Order, scene) >= 0;

    private static FloorChoiceMenu instance;
    private GameObject window;
    private RectTransform list;
    private PlayerWalk walk;
    private Action onCancel;

    public static bool IsOpen => instance != null && instance.window != null && instance.window.activeSelf;

    /// <summary>Portal dari lantai dungeon ke lantai yang lebih dangkal (atau ke Forest).</summary>
    public static bool IsUpward(string from, string to)
    {
        int a = Array.IndexOf(Order, from), b = Array.IndexOf(Order, to);
        return a >= 1 && b >= 0 && b < a;
    }

    public static void Open(string current, string target, Action goUp, Action cancel)
    {
        if (instance == null)
        {
            var go = new GameObject("FloorChoiceMenu");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<FloorChoiceMenu>();
            instance.Build();
        }

        instance.Show(current, target, goUp, cancel);
    }

    // Spawn saat tiba di sebuah lantai dari lantai di bawahnya, mis. Dungeon1_2_From2_1.
    private static string ArrivalSpawn(string floor)
    {
        if (floor == EntranceScene) return EntranceSpawn;
        int i = Array.IndexOf(Order, floor);
        if (i < 1 || i + 1 >= Order.Length) return null;
        return Id(floor) + "_From" + Order[i + 1].Substring("Dungeon ".Length).Replace('.', '_');
    }

    private static string Id(string floor) => floor.Replace(" ", string.Empty).Replace('.', '_');

    private static string FloorLabel(string floor)
    {
        if (floor == "Forest") return "The Pass Road";
        string place = FieldHUD.LocationName(floor).Replace("The Vault · ", string.Empty);
        return "Floor " + floor.Substring("Dungeon ".Length) + "  ·  " + place;
    }

    private void Show(string current, string target, Action goUp, Action cancel)
    {
        onCancel = cancel;
        foreach (Transform old in list) Destroy(old.gameObject);

        AddOption("Up to " + FloorLabel(target), true, () => { Close(); goUp(); });
        for (int i = Array.IndexOf(Order, target) - 1; i >= 0; i--)
        {
            string floor = Order[i];
            string text = floor == EntranceScene ? "Leave the Vault  ·  The Pass Road" : "Go to " + FloorLabel(floor);
            AddOption(text, true, () => { Close(); ScenePortal.TravelTo(floor, ArrivalSpawn(floor)); });
        }

        AddOption("Stay here", true, Cancel);

        walk = FindAnyObjectByType<PlayerWalk>();
        if (walk != null) walk.enabled = false;
        window.SetActive(true);
    }

    private void Cancel()
    {
        Close();
        onCancel?.Invoke();
    }

    private void Close()
    {
        window.SetActive(false);
        if (walk != null) walk.enabled = true;
        walk = null;
    }

    private void Build()
    {
        var canvasObject = new GameObject("FloorChoiceCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 300;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        window = new GameObject("Window", typeof(RectTransform), typeof(Image), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        var rect = (RectTransform)window.transform;
        rect.SetParent(canvasObject.transform, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = new Vector2(720f, 0f);
        Image back = window.GetComponent<Image>();
        Sprite panel = MedievalUITheme.Resolve("ui_panel");
        if (panel != null) MedievalUITheme.SetImage(back, panel);
        else back.color = new Color(0.1f, 0.08f, 0.06f, 0.95f);
        var layout = window.GetComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(48, 48, 36, 40);
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        window.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        TMP_Text title = Label("Title", window.transform, "Where to?", 40f, MedievalUITheme.Gold);
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 56f;

        var listObject = new GameObject("Options", typeof(RectTransform), typeof(VerticalLayoutGroup));
        list = (RectTransform)listObject.transform;
        list.SetParent(window.transform, false);
        var listLayout = listObject.GetComponent<VerticalLayoutGroup>();
        listLayout.spacing = 12f;
        listLayout.childControlWidth = true;
        listLayout.childControlHeight = true;
        listLayout.childForceExpandWidth = true;
        listLayout.childForceExpandHeight = false;

        window.SetActive(false);
        // Pindah scene (mis. battle karena musuh menyentuh pemain) menutup menu.
        UnityEngine.SceneManagement.SceneManager.activeSceneChanged += (from, to) =>
        {
            if (window != null && window.activeSelf) { window.SetActive(false); walk = null; }
        };
    }

    private void AddOption(string text, bool enabled, Action onClick)
    {
        var go = new GameObject("Option", typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
        go.transform.SetParent(list, false);
        go.GetComponent<LayoutElement>().preferredHeight = 64f;
        go.GetComponent<Image>().color = new Color(0.2f, 0.16f, 0.12f, 1f);
        var button = go.GetComponent<Button>();
        button.onClick.AddListener(() => onClick());
        TMP_Text label = Label("Label", go.transform, text, 26f, MedievalUITheme.Parchment);
        var rect = label.rectTransform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(16f, 0f);
        rect.offsetMax = new Vector2(-16f, 0f);
        MedievalUITheme.StyleButton(button);
        button.interactable = enabled;
        if (!enabled) label.color = new Color(0.65f, 0.6f, 0.52f, 1f);
    }

    private static TMP_Text Label(string name, Transform parent, string value, float size, Color color)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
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
}

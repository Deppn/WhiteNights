using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

// Panel "Lantern Satchel" sebelum berangkat: pemain memilih maksimal 3
// Lantern Charm yang dibawa malam ini. Dibuat saat runtime (tanpa prefab)
// dan dihancurkan lagi setelah ditutup.
public sealed class LanternSatchelPanel : MonoBehaviour
{
    private static readonly Color Backdrop = new Color(0.02f, 0.02f, 0.04f, 0.72f);
    private static readonly Color PanelColor = new Color(0.09f, 0.085f, 0.12f, 0.97f);
    private static readonly Color RowColor = new Color(0.16f, 0.15f, 0.21f, 1f);
    private static readonly Color RowSelected = new Color(0.42f, 0.33f, 0.16f, 1f);
    private static readonly Color Gold = new Color(0.95f, 0.83f, 0.54f, 1f);
    private static readonly Color Warm = new Color(0.96f, 0.93f, 0.84f, 1f);
    private static readonly Color Muted = new Color(0.71f, 0.67f, 0.6f, 1f);

    private readonly List<string> selected = new List<string>();
    private readonly Dictionary<string, Image> rowImages = new Dictionary<string, Image>();
    private Action onDepart;
    private Action onBack;
    private TMP_Text countText;
    private Button departButton;

    private static LanternSatchelPanel current;

    /// <summary>Panel satchel sedang tampil (lihat GameUiState).</summary>
    public static bool IsOpen => current != null;

    private void OnDestroy()
    {
        if (current == this) current = null;
    }

    public static LanternSatchelPanel Open(Action depart, Action back)
    {
        EnsureEventSystem();

        GameObject root = new GameObject("LanternSatchelPanel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;

        CanvasScaler scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        LanternSatchelPanel panel = root.AddComponent<LanternSatchelPanel>();
        panel.onDepart = depart;
        panel.onBack = back;
        current = panel;
        panel.Build();
        return panel;
    }

    private void Build()
    {
        foreach (string id in Lanternworks.Run.satchel)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);
            if (charm != null && !charm.FromBattle) selected.Add(id);
        }

        RectTransform canvasRect = (RectTransform)transform;

        Image dim = MakeImage("Backdrop", canvasRect, Backdrop);
        Stretch(dim.rectTransform);

        Image panel = MakeImage("Panel", canvasRect, PanelColor);
        RectTransform panelRect = panel.rectTransform;
        panelRect.anchorMin = panelRect.anchorMax = new Vector2(0.5f, 0.5f);
        panelRect.sizeDelta = new Vector2(1240f, 930f);
        Outline outline = panel.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
        outline.effectDistance = new Vector2(2f, -2f);

        TMP_Text title = MakeText("Title", panelRect, "Lantern Satchel", 40, FontStyles.Bold, Gold, TextAlignmentOptions.Center);
        Place(title.rectTransform, 0f, -24f, 1100f, 50f, true);

        TMP_Text subtitle = MakeText("Subtitle", panelRect,
            "Pick up to 3 town charms for tonight. Charms won in the Vault are always packed on top. " +
            "Ivo installs them during battle, and every installed charm stays in the lantern until you come home.",
            21, FontStyles.Normal, Muted, TextAlignmentOptions.Center);
        Place(subtitle.rectTransform, 0f, -78f, 1100f, 60f, true);

        RectTransform list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>();
        list.SetParent(panelRect, false);
        list.anchorMin = list.anchorMax = new Vector2(0.5f, 1f);
        list.pivot = new Vector2(0.5f, 1f);
        list.anchoredPosition = new Vector2(0f, -146f);
        list.sizeDelta = new Vector2(1180f, 660f);

        GridLayoutGroup grid = list.gameObject.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(584f, 88f);
        grid.spacing = new Vector2(12f, 6f);
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = 2;

        // Charm desa dipilih (maks 3); charm battle selalu ikut dan ditampilkan terkunci.
        foreach (LanternCharm charm in Lanternworks.OwnedTownCharms())
        {
            BuildRow(list, charm);
        }

        foreach (LanternCharm charm in Lanternworks.FoundBattleCharms())
        {
            BuildBattleRow(list, charm);
        }

        countText = MakeText("Count", panelRect, string.Empty, 22, FontStyles.Normal, Warm, TextAlignmentOptions.Left);
        Place(countText.rectTransform, 40f, -858f, 360f, 40f, false);

        Button back = MakeButton(panelRect, "Back", "Back");
        Place((RectTransform)back.transform, 860f, -852f, 160f, 54f, false);
        back.onClick.AddListener(() =>
        {
            Action callback = onBack;
            Destroy(gameObject);
            callback?.Invoke();
        });

        departButton = MakeButton(panelRect, "Depart", "Depart");
        Place((RectTransform)departButton.transform, 1040f, -852f, 170f, 54f, false);
        departButton.onClick.AddListener(() =>
        {
            Lanternworks.ChooseSatchel(selected);
            Action callback = onDepart;
            Destroy(gameObject);
            callback?.Invoke();
        });

        MedievalUITheme.Apply(gameObject);
        // Baris charm memakai pita (nama dan tag tidak menabrak ujung pelat tombol).
        Sprite plate = MedievalUITheme.Resolve("ui_plate"), lit = MedievalUITheme.Resolve("ui_plate_lit");
        if (plate != null)
        {
            // Semua baris (desa, terkunci, Vault) memakai pita yang sama.
            foreach (Transform child in list)
            {
                Image rowImage = child.GetComponent<Image>();
                if (rowImage == null) continue;
                MedievalUITheme.SetImage(rowImage, plate);
                Button button = child.GetComponent<Button>();
                if (button != null && lit != null) button.spriteState = new SpriteState { highlightedSprite = lit, selectedSprite = lit, pressedSprite = lit };
            }
        }

        RefreshRows();
    }

    private void BuildRow(Transform parent, LanternCharm charm)
    {
        Image row = MakeImage(charm.id, parent, RowColor);
        Button button = row.gameObject.AddComponent<Button>();
        button.targetGraphic = row;

        float x = AddIcon(row, charm);
        TMP_Text name = MakeText("Name", row.rectTransform, charm.name, 22, FontStyles.Bold, Warm, TextAlignmentOptions.Left);
        Place(name.rectTransform, x, -8f, 376f - x, 30f, false);

        TMP_Text tag = MakeText("Tag", row.rectTransform, charm.frame + " · " + charm.power, 17, FontStyles.Normal, Gold, TextAlignmentOptions.Right);
        Place(tag.rectTransform, 380f, -10f, 188f, 26f, false);

        TMP_Text description = MakeText("Description", row.rectTransform, charm.description, 16, FontStyles.Normal, Muted, TextAlignmentOptions.TopLeft);
        FitDescription(description, x);

        // Charm untuk frame yang belum terbuka tidak bisa dipasang malam ini,
        // jadi tidak bisa dibawa (supaya slot satchel tidak terbuang).
        if (!Lanternworks.IsFrameUnlocked(charm.frame))
        {
            description.text = charm.description + "  <color=#C98A6A>(" + charm.frame + " Frame not open yet)</color>";
            button.interactable = false;
            name.color = Muted;
            selected.Remove(charm.id);
            return;
        }

        rowImages[charm.id] = row;
        string id = charm.id;
        button.onClick.AddListener(() => Toggle(id));
    }

    private void BuildBattleRow(Transform parent, LanternCharm charm)
    {
        Image row = MakeImage(charm.id, parent, new Color(0.24f, 0.21f, 0.15f, 0.94f));
        float x = AddIcon(row, charm);
        TMP_Text name = MakeText("Name", row.rectTransform, charm.name, 22, FontStyles.Bold, Warm, TextAlignmentOptions.Left);
        Place(name.rectTransform, x, -8f, 376f - x, 30f, false);

        TMP_Text tag = MakeText("Tag", row.rectTransform, "Vault · always packed", 17, FontStyles.Normal, Gold, TextAlignmentOptions.Right);
        Place(tag.rectTransform, 380f, -10f, 188f, 26f, false);

        TMP_Text description = MakeText("Description", row.rectTransform,
            charm.description + "  <color=#B5AC98>(" + charm.frame + " · " + charm.power + ")</color>",
            16, FontStyles.Normal, Muted, TextAlignmentOptions.TopLeft);
        FitDescription(description, x);
        battleCount++;
    }

    private int battleCount;

    // Ikon charm di kiri baris; mengembalikan posisi x untuk teks di sebelahnya.
    private static float AddIcon(Image row, LanternCharm charm)
    {
        Sprite sprite = charm.Icon;
        if (sprite == null) return 16f;

        Image icon = MakeImage("Icon", row.rectTransform, Color.white);
        icon.sprite = sprite;
        icon.preserveAspect = true;
        icon.raycastTarget = false;
        Place(icon.rectTransform, 12f, -14f, 56f, 56f, false);
        return 80f;
    }

    // Deskripsi tiga baris tidak keluar dari barisnya: mengecil sampai 12,5 px.
    private static void FitDescription(TMP_Text description, float x)
    {
        Place(description.rectTransform, x, -36f, 568f - x, 50f, false);
        description.enableAutoSizing = true;
        description.fontSizeMin = 12.5f;
        description.fontSizeMax = 16f;
        description.lineSpacing = -6f;
        description.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void Toggle(string id)
    {
        if (selected.Contains(id))
        {
            selected.Remove(id);
        }
        else if (selected.Count < Lanternworks.SatchelSize)
        {
            selected.Add(id);
        }

        RefreshRows();
    }

    private void RefreshRows()
    {
        foreach (KeyValuePair<string, Image> pair in rowImages)
        {
            if (pair.Value == null) continue;
            pair.Value.color = MedievalUITheme.Current != null
                ? (selected.Contains(pair.Key) ? new Color(1.2f, 1.15f, 0.8f) : Color.white)
                : (selected.Contains(pair.Key) ? RowSelected : RowColor);
        }

        countText.text = "Town: " + selected.Count + " / " + Lanternworks.SatchelSize +
            (battleCount > 0 ? "   ·   Vault: +" + battleCount : string.Empty);
    }

    // -------------------
    // Utilitas UI
    // -------------------
    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null || FindAnyObjectByType<EventSystem>() != null)
        {
            return;
        }

        GameObject system = new GameObject("EventSystem", typeof(EventSystem));
#if ENABLE_INPUT_SYSTEM
        system.AddComponent<InputSystemUIInputModule>();
#else
        system.AddComponent<StandaloneInputModule>();
#endif
    }

    private static Image MakeImage(string name, Transform parent, Color color)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image image = go.GetComponent<Image>();
        image.color = color;
        return image;
    }

    private static TMP_Text MakeText(string name, Transform parent, string text, float size, FontStyles style, Color color, TextAlignmentOptions alignment)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.text = text;
        tmp.fontSize = size;
        tmp.fontStyle = style;
        tmp.color = color;
        tmp.alignment = alignment;
        tmp.raycastTarget = false;
        return tmp;
    }

    private static Button MakeButton(Transform parent, string name, string label)
    {
        Image image = MakeImage(name, parent, new Color(0.24f, 0.2f, 0.12f, 1f));
        Outline outline = image.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.7f);
        Button button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;

        TMP_Text text = MakeText("Label", image.rectTransform, label, 24, FontStyles.Bold, Gold, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        return button;
    }

    private static void Place(RectTransform rect, float x, float y, float width, float height, bool centered)
    {
        rect.anchorMin = rect.anchorMax = centered ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
        rect.pivot = centered ? new Vector2(0.5f, 1f) : new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

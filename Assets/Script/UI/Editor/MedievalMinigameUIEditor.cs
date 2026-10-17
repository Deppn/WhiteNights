using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Layout and decoration of existing minigame controls. Gameplay coordinates stay intact.</summary>
internal static class MedievalMinigameUIEditor
{
    internal static void Apply(GameObject root)
    {
        foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
        {
            string name = canvas.name;
            GameObject ui = canvas.gameObject;
            // Some scenes renamed their canvas; identify the authored window as well.
            if (Find(ui, "Chant Typing Window") != null) name = "Canvas Chant";
            else if (Find(ui, "Taiko Window") != null) name = "Canvas Taiko";
            else if (Find(ui, "Dream Bullet Hell Panel") != null) name = "Canvas Touhou";
            else if (Find(ui, "Rune Invaders Window") != null) name = "CanvasInvader";
            else if (Find(ui, "PictureRearrangePanel") != null) name = "Canvas Puzzle";
            else if (Find(ui, "DialComboPanel") != null) name = "CanvasDial";
            else if (Find(ui, "QTE Window") != null) name = "Canvas QTE";
            if (!new[] { "Canvas Chant", "Canvas Puzzle", "Canvas Taiko", "Canvas Touhou", "CanvasDial", "CanvasInvader", "Canvas QTE" }.Contains(name)) continue;
            foreach (Image image in ui.GetComponentsInChildren<Image>(true))
            {
                string key = image.name.Trim();
                if (key.EndsWith("Panel") || key == "Panel")
                {
                    if (image.rectTransform.sizeDelta.x > 200) MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("ui_panel"));
                    else { image.sprite = null; image.color = new Color(0.025f, 0.035f, 0.05f, 0.88f); }
                }
                if (key == "Chant Display" || key == "Arena" || key == "Game Area")
                {
                    MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("ui_panel"));
                    image.color = new Color(0.4f, 0.5f, 0.65f, 1f);
                }
                if (key == "Player Icon" || key == "Player Ship")
                {
                    MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("icon_skill"));
                    image.preserveAspect = true;
                }
                if (key == "Hit Marker") MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("ui_chip_rim"));
                if (key == "Spell Emitter")
                {
                    MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("icon_mage"));
                    image.preserveAspect = true;
                    image.raycastTarget = false;
                }
            }
            foreach (Slider slider in ui.GetComponentsInChildren<Slider>(true))
            {
                slider.interactable = false;
                if (slider.handleRect != null) slider.handleRect.gameObject.SetActive(false);
            }
            // Minigame names follow the proposal (English, Title Case: the Vinque title font
            // reads poorly in all caps); instructions stay as authored.
            string title = name switch
            {
                "Canvas Chant" => "Chant Typing",
                "Canvas Taiko" => "Taiko Rhythm",
                "Canvas Touhou" => "Dream Bullet Hell",
                "CanvasInvader" => "Sorting Rush",
                "CanvasDial" => "Dial Combo Lock",
                "Canvas QTE" => "Forge Rhythm",
                _ => null
            };
            foreach (TMP_Text text in ui.GetComponentsInChildren<TMP_Text>(true))
            {
                if (title != null && (text.name == "Title Text" || text.name == "TitleText")) text.text = title;
                if (text.name.Contains("Title")) { text.color = MedievalUITheme.Gold; text.fontStyle = FontStyles.Bold; }
                if (text.name.Contains("Countdown")) { text.fontSize = 64; text.alignment = TextAlignmentOptions.Center; }
                if (text.name == "Focus Text" && text.text == "kosong") text.text = string.Empty;
            }
            if (name == "Canvas Taiko")
            {
                Window(ui, "Taiko Window", 1460, 800);
                Label(ui, "Title Text", "Taiko Rhythm", 0, 320, 800, 55, 36);
                Label(ui, "Score Text", "SCORE  0000000", -480, 250, 400, 50, 28);
                Label(ui, "Accuracy Text", "AKURASI  100%", 480, 250, 400, 50, 28);
                Label(ui, "Combo Text", "", 0, 170, 450, 65, 32);
                Label(ui, "Feedback Text", "Ikuti irama dan tekan tombol saat nada mencapai bingkai.", 0, -215, 1100, 60, 24);
                Label(ui, "Control Text", "F / J : DON     ·     D / K : KA", 0, -290, 1000, 45, 24);
                Label(ui, "Countdown Text", "3", 0, 110, 400, 90, 64);
                RectTransform track = Find(ui, "Track Parent");
                if (track != null)
                {
                    Image image = track.GetComponent<Image>() ?? track.gameObject.AddComponent<Image>();
                    MedievalUITheme.SetImage(image, MedievalUITheme.Resolve("ui_panel"));
                    image.raycastTarget = false;
                }
                RectTransform progress = Find(ui, "Song Progress");
                if (progress != null) Place(progress, 0, -130, 1000, 30);
                RectTransform time = Find(ui, "Song Time Text");
                if (time != null)
                {
                    time.SetParent(Find(ui, "Taiko Window"), false);
                    Label(ui, "Song Time Text", "00:00 / 00:35", 0, -163, 700, 32, 22);
                }
            }
            if (name == "CanvasDial")
            {
                Window(ui, "DialComboPanel", 1100, 640);
                Label(ui, "TitleText", "Dial Combo Lock", 0, 248, 850, 56, 36);
                Label(ui, "FeedbackText", "Putar simbol sesuai petunjuk yang kamu temukan.", 0, -190, 900, 54, 24);
                Button(ui, "CloseButton", "Tutup", 0, -263, 220, 56);
                RectTransform dials = Find(ui, "DialParent");
                if (dials != null)
                {
                    Place(dials, 0, 20, 760, 260);
                    HorizontalLayoutGroup layout = dials.GetComponent<HorizontalLayoutGroup>();
                    if (layout != null)
                    {
                        layout.childAlignment = TextAnchor.MiddleCenter;
                        layout.childControlWidth = layout.childControlHeight = true;
                        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
                        layout.spacing = 24;
                    }
                }
            }
            if (name == "Canvas Puzzle")
            {
                Window(ui, "PictureRearrangePanel", 1400, 920);
                Label(ui, "MovesText", "LANGKAH  0", -470, 370, 300, 50, 28);
                Label(ui, "FeedbackText", "Pilih dua potongan untuk menukar posisinya.", 0, -375, 1100, 50, 24);
                Button(ui, "HintButton", "Petunjuk", 360, 370, 220, 56);
                Button(ui, "CloseButton", "Tutup", 565, 370, 150, 56);
            }
            if (name == "Canvas Chant")
            {
                TMP_Text phrase = Find(ui, "Target Phrase Text")?.GetComponent<TMP_Text>();
                if (phrase != null && phrase.text == "New Text") phrase.text = "Cahaya menuntun langkahku pulang.";
                foreach (TMP_InputField input in ui.GetComponentsInChildren<TMP_InputField>(true))
                {
                    if (input.textComponent != null) input.textComponent.fontSize = 32;
                    if (input.placeholder is TMP_Text placeholder) { placeholder.fontSize = 32; placeholder.text = "Ketik mantra di sini..."; }
                }
                Label(ui, "Countdown Text", "3", 0, -300, 400, 80, 64);
            }
        }
        if (Find(root, "QTE Window") != null)
        {
            RectTransform overlay = Find(root, "QTE Minigame Panel");
            if (overlay != null && overlay.GetComponent<Image>() is Image backdrop)
            {
                backdrop.sprite = null;
                backdrop.color = new Color(0.025f, 0.035f, 0.05f, 0.88f);
            }
            Window(root, "QTE Window", 1000, 620);
            Label(root, "Title Text", "Forge Rhythm", 0, 240, 800, 55, 36);
            TMP_Text forgeTitle = Find(root, "Title Text")?.GetComponent<TMP_Text>();
            if (forgeTitle != null) forgeTitle.text = "Forge Rhythm";
            Label(root, "Stage Text", "STAGE 1 / 3", -240, 170, 400, 50, 28);
            Label(root, "Progress Text", "Bersiap: 4 QTE", 240, 170, 400, 50, 28);
            Label(root, "Countdown Text", "3", 0, 15, 400, 90, 64);
            Label(root, "Timer Text", "0.0s", 0, -164, 400, 40, 24);
            Label(root, "Feedback Text", "Tekan W, A, S, D sesuai urutan simbol.", 0, -240, 900, 60, 24);
            RectTransform timer = Find(root, "Timer Slider");
            if (timer != null) Place(timer, 0, -120, 780, 28);
        }
        foreach (QTEPromptIconUI prompt in root.GetComponentsInChildren<QTEPromptIconUI>(true))
        {
            var serialized = new SerializedObject(prompt);
            Image frame = serialized.FindProperty("stateFrame").objectReferenceValue as Image;
            MedievalUITheme.SetImage(frame, MedievalUITheme.Resolve("ui_chip_rim"));
            Image icon = serialized.FindProperty("iconImage").objectReferenceValue as Image;
            if (icon != null)
            {
                Place(icon.rectTransform, 0, 0, 76, 76);
                icon.preserveAspect = true;
            }
        }
        foreach (DialSlotUI dial in root.GetComponentsInChildren<DialSlotUI>(true))
        {
            VerticalLayoutGroup oldLayout = dial.GetComponent<VerticalLayoutGroup>();
            if (oldLayout != null) oldLayout.enabled = false;
            LayoutElement element = dial.GetComponent<LayoutElement>() ?? dial.gameObject.AddComponent<LayoutElement>();
            element.preferredWidth = element.minWidth = 160;
            element.preferredHeight = element.minHeight = 260;
            RectTransform frame = Find(dial.gameObject, "SymbolFrame");
            RectTransform symbol = Find(dial.gameObject, "SymbolImage");
            if (frame != null) Place(frame, 0, 0, 140, 140);
            if (symbol != null && frame != null)
            {
                symbol.SetParent(frame, false);
                Place(symbol, 0, 0, 112, 112);
                symbol.GetComponent<Image>().preserveAspect = true;
                symbol.GetComponent<Image>().color = Color.white;
            }
            RectTransform up = Find(dial.gameObject, "UpButton");
            RectTransform down = Find(dial.gameObject, "DownButton");
            if (up != null) Place(up, 0, 105, 140, 46);
            if (down != null) Place(down, 0, -105, 140, 46);
        }
        foreach (Transform tile in root.GetComponentsInChildren<Transform>(true))
            if (tile.name == "PuzzlePieceSlot")
                foreach (TMP_Text text in tile.GetComponentsInChildren<TMP_Text>(true))
                    if (text.text == "Button") text.text = string.Empty;
    }

    static RectTransform Find(GameObject root, string name) => root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name.Trim() == name);

    static void Window(GameObject root, string name, float width, float height)
    {
        RectTransform rect = Find(root, name);
        if (rect == null) return;
        Place(rect, 0, 0, width, height);
        MedievalUITheme.SetImage(rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>(), MedievalUITheme.Resolve("ui_panel"));
    }

    static void Label(GameObject root, string name, string value, float x, float y, float width, float height, float size)
    {
        RectTransform rect = Find(root, name);
        if (rect == null) return;
        Place(rect, x, y, width, height);
        TMP_Text text = rect.GetComponent<TMP_Text>();
        if (text == null) return;
        if (text.text == "New Text" || text.text == "Button" || text.text == "") text.text = value;
        text.enableAutoSizing = false;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
    }

    static void Button(GameObject root, string name, string label, float x, float y, float width, float height)
    {
        RectTransform rect = Find(root, name);
        if (rect == null) return;
        Place(rect, x, y, width, height);
        TMP_Text text = rect.GetComponentInChildren<TMP_Text>(true);
        if (text != null) { text.text = label; text.fontSize = 24; }
    }

    static void Place(RectTransform rect, float x, float y, float width, float height)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.one * 0.5f;
        rect.anchoredPosition = new Vector2(x, y);
        rect.sizeDelta = new Vector2(width, height);
    }
}

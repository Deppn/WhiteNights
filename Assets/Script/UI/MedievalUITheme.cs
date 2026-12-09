using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Shared sprite references for authored canvases and runtime-created UI.</summary>
[CreateAssetMenu(menuName = "UI/Medieval Theme")]
public sealed class MedievalUITheme : ScriptableObject
{
    [Serializable]
    public struct Entry
    {
        public string key;
        public Sprite sprite;
    }

    public Entry[] sprites = Array.Empty<Entry>();

    [Tooltip("Font judul, banner, dan header panel (Vinque).")]
    public TMP_FontAsset headingFont;

    [Tooltip("Font teks biasa, angka, dan tombol (Roboto).")]
    public TMP_FontAsset bodyFont;

    [Tooltip("Satu texel sprite pixel ditampilkan sebesar ini (piksel canvas 1920x1080).")]
    [Min(1f)] public float pixelScale = 3f;

    public static readonly Color Ink = new Color32(30, 27, 18, 255);
    public static readonly Color Parchment = new Color32(255, 243, 205, 255);
    public static readonly Color Gold = new Color32(255, 219, 113, 255);
    static MedievalUITheme current;

    public static MedievalUITheme Current => current != null ? current : current = Resources.Load<MedievalUITheme>("MedievalUITheme");

    public Sprite Get(string key)
    {
        foreach (Entry entry in sprites)
            if (entry.key == key) return entry.sprite;
        return null;
    }

    public static Sprite Resolve(string key) => Current != null ? Current.Get(key) : null;

    // Ukuran texel sprite pixel di canvas: 1/pixelScale (sliced dan tiled).
    public static float PixelMultiplier => Current != null && Current.pixelScale > 0f ? 1f / Current.pixelScale : 0.5f;

    // Judul/header/banner memakai font judul; teks lain memakai font biasa.
    public static void StyleText(TMP_Text text)
    {
        if (text == null || Current == null) return;
        // Font judul hanya untuk judul yang cukup besar; teks kecil dan subjudul tetap Roboto.
        string name = text.name.ToLowerInvariant();
        bool titled = (name.Contains("title") || name.Contains("tittle") || name.Contains("header") ||
            name.Contains("banner") || name.Contains("heading")) && !name.Contains("subtitle");
        bool heading = titled && text.fontSize >= 24f || text.fontSize >= 40f;
        TMP_FontAsset font = heading ? Current.headingFont : Current.bodyFont;
        if (font != null && text.font != font)
        {
            text.font = font;
            text.fontSharedMaterial = font.material;
        }
    }

    public static void SetImage(Image image, Sprite sprite, bool keepTint = false)
    {
        if (image == null || sprite == null) return;
        image.sprite = sprite;
        image.overrideSprite = null;
        if (image.type != Image.Type.Filled)
            image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.pixelsPerUnitMultiplier = PixelMultiplier;
        if (!keepTint) image.color = Color.white;
    }

    public static void StyleButton(Button button)
    {
        if (Current == null || button.image == null || button.image.color.a < 0.01f) return;
        SetImage(button.image, Resolve("ui_button"));
        // Preserve listeners, navigation and interactability; only change the presentation.
        // Each state has its own pixel sprite (brighter rim on hover, sunken when pressed).
        button.transition = Selectable.Transition.SpriteSwap;
        Sprite hover = Resolve("ui_button_hover") ?? Resolve("ui_button");
        button.spriteState = new SpriteState
        {
            highlightedSprite = hover,
            selectedSprite = hover,
            pressedSprite = Resolve("ui_button_pressed") ?? hover,
            disabledSprite = Resolve("ui_button_disabled") ?? hover
        };
        foreach (TMP_Text label in button.GetComponentsInChildren<TMP_Text>(true))
        {
            label.color = Parchment;
            StyleText(label);
        }
    }

    /// <summary>Called once by the installer or after a dynamic panel is built, never per frame.</summary>
    public static void Apply(GameObject root)
    {
        if (root == null || Current == null) return;
        foreach (Image image in root.GetComponentsInChildren<Image>(true))
        {
            foreach (Entry entry in Current.sprites)
                if (image.sprite != null && image.sprite == entry.sprite)
                {
                    image.pixelsPerUnitMultiplier = PixelMultiplier;
                    if (image.name == "Icon") { image.color = Color.white; image.preserveAspect = true; }
                    break;
                }
            string name = image.name.Trim().Replace(" ", "").ToLowerInvariant();
            if (name == "rounddivider" || name == "divider")
                image.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 2f);
            string old = image.sprite != null ? image.sprite.name : "";
            Sprite mapped = Resolve(old);
            if (mapped != null)
            {
                bool tint = name.Contains("fill") || name.Contains("trail") || name == "glow";
                SetImage(image, mapped, tint);
                if (name == "icon" || name.Contains("cursor") || name == "marker") image.preserveAspect = true;
                continue;
            }

            // Fade masks, photographs, item art and minigame playfields retain their meaning.
            if (name.Contains("fade") || name.Contains("overlay") || name == "backdrop" ||
                name == "arena" || name == "gamearea" || image.GetComponent<Mask>() != null) continue;
            bool plain = image.sprite == null || image.sprite.texture.name == "UISprite" ||
                image.sprite.texture.name == "Background" || image.sprite.texture.name == "InputFieldBackground";
            if (!plain) continue;
            bool window = name.EndsWith("window") || name == "dialoguepanel" || name == "dialcombopanel" ||
                name == "picturerearrangepanel" || name == "panel" && image.rectTransform.sizeDelta.x > 200f;
            if (window) SetImage(image, Resolve("ui_panel"));
            else if (image.GetComponent<TMP_InputField>() != null || image.GetComponent<InputField>() != null)
                SetImage(image, Resolve("ui_slot"));
        }

        foreach (Slider slider in root.GetComponentsInChildren<Slider>(true))
        {
            Transform back = slider.transform.Find("Background");
            if (back != null) SetImage(back.GetComponent<Image>(), Resolve("ui_bar_back"));
            if (slider.fillRect != null)
            {
                Image fill = slider.fillRect.GetComponent<Image>();
                SetImage(fill, Resolve("timer_fill"));
                if (fill != null) fill.color = Gold;
            }
            // Loading/time meters are not user input. Keep interactive handles intact.
            if (!slider.interactable && slider.handleRect != null) slider.handleRect.gameObject.SetActive(false);
        }
        foreach (QTEArrowUI arrow in root.GetComponentsInChildren<QTEArrowUI>(true))
        {
            arrow.upSprite = Resolve("icon_up");
            arrow.downSprite = Resolve("icon_down");
            arrow.leftSprite = Resolve("icon_left");
            arrow.rightSprite = Resolve("ui_cursor");
            if (arrow.arrowImage != null) arrow.arrowImage.preserveAspect = true;
        }
        foreach (Button button in root.GetComponentsInChildren<Button>(true)) StyleButton(button);
        // Turn order chips use the neutral chip sprite tinted per side: party forest green,
        // enemy red, current turn gold (dark ink text), already acted grey.
        foreach (BattleUIController battle in root.GetComponentsInChildren<BattleUIController>(true))
        {
            battle.turnOrderActiveColor = new Color32(28, 20, 8, 255);
            battle.turnOrderIdleColor = Parchment;
            battle.turnOrderEnemyColor = new Color32(255, 236, 226, 255);
            battle.turnOrderDoneColor = new Color(0.68f, 0.68f, 0.7f, 0.85f);
            // Warna diredam (chip segi delapan putih, dikalikan warna ini): hijau hutan
            // party (bukan navy), merah tua musuh, emas lembut untuk giliran sekarang.
            battle.turnChipPartyColor = new Color32(52, 86, 62, 240);
            battle.turnChipEnemyColor = new Color32(110, 46, 44, 240);
            battle.turnChipActiveColor = new Color32(222, 186, 116, 255);
            battle.turnChipDoneColor = new Color(0.26f, 0.24f, 0.22f, 0.7f);
        }
        foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true))
        {
            Color color = text.color;
            if (Mathf.Abs(color.r - color.g) < 0.12f && Mathf.Abs(color.g - color.b) < 0.12f)
                text.color = new Color(Parchment.r, Parchment.g, Parchment.b, color.a);
            StyleText(text);
        }
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Papan lentera ala ocean mat Finspan: tiap frame satu kolom, slot dari atas
// ke bawah berisi charm beserta tokennya (Spark, Flame, Blaze), bonus slot
// yang tercetak di frame, dan Flare di dasar kolom. Hanya tampilan; aksinya
// tetap lewat panel Brighten/Install. Tampil di atas Glow Meter selama panel
// itu terbuka. Token digambar sebagai api (Spark kecil pucat, Flame oranye, Blaze
// merah besar) yang bergoyang pelan; legenda di bawah papan menjelaskan artinya.
[DisallowMultipleComponent]
public sealed class LanternBoardUI : MonoBehaviour
{
    private const int Columns = 4;
    private const int MaxSlots = 4;
    private const float ColumnWidth = 140f;
    private const float ColumnGap = 10f;
    private const float Pad = 12f;
    private const float HeaderHeight = 26f;
    private const float SlotHeight = 46f;
    private const float SlotGap = 6f;
    private const float FooterHeight = 22f;
    private const float LegendHeight = 24f;

    private sealed class SlotView
    {
        public RectTransform root;
        public Image back;
        public TMP_Text name;
        public TMP_Text bonus;
        public TMP_Text blaze;
        public Image blazeIcon;
        public Image[] pips;
    }

    private sealed class ColumnView
    {
        public TMP_Text header;
        public TMP_Text state;
        public TMP_Text flare;
        public SlotView[] slots;
    }

    private static readonly Color Warm = new Color(0.96f, 0.93f, 0.84f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
    private static readonly Color Muted = new Color(0.62f, 0.59f, 0.54f);
    private static readonly Color Ember = new Color(0.95f, 0.62f, 0.32f);
    private static readonly Color SparkColor = new Color(1f, 0.93f, 0.62f);
    private static readonly Color FlameColor = new Color(0.96f, 0.55f, 0.24f);
    private static readonly Color BlazeColor = new Color(0.93f, 0.42f, 0.36f);
    private static readonly Color PipEmpty = new Color(0.2f, 0.2f, 0.26f, 0.9f);

    private const float TokenSize = 21f;

    // Sprite api dari tema (token_*); bila tema belum punya, kembali ke kotak berwarna.
    private static Sprite sparkSprite, flameSprite, blazeSprite, emptySprite;

    private RectTransform root;
    private RectTransform legend;
    private readonly ColumnView[] columns = new ColumnView[Columns];

    public void Init(Transform canvas, TMP_FontAsset font)
    {
        Sprite panelSprite = BattleLanternUI.FindSprite(canvas, "ui_panel");
        Sprite slotSprite = BattleLanternUI.FindSprite(canvas, "ui_slot");
        sparkSprite = MedievalUITheme.Resolve("token_spark");
        flameSprite = MedievalUITheme.Resolve("token_flame");
        blazeSprite = MedievalUITheme.Resolve("token_blaze");
        emptySprite = MedievalUITheme.Resolve("token_flame_empty");

        root = NewImage("LanternBoard", canvas, panelSprite, panelSprite != null ? Color.white : new Color(0.06f, 0.07f, 0.12f, 0.94f));
        root.anchorMin = root.anchorMax = new Vector2(1f, 0f);
        root.pivot = new Vector2(1f, 0f);
        root.sizeDelta = new Vector2(Pad * 2f + Columns * ColumnWidth + (Columns - 1) * ColumnGap, 100f);

        for (int c = 0; c < Columns; c++)
        {
            float x = Pad + c * (ColumnWidth + ColumnGap);
            var column = new ColumnView { slots = new SlotView[MaxSlots] };

            column.header = BattleLanternUI.MakeText("Header" + c, root, font, string.Empty, 16, FontStyles.Bold, Gold);
            BattleLanternUI.Place(column.header.rectTransform, x + 4f, -Pad, ColumnWidth - 8f, HeaderHeight);

            column.state = BattleLanternUI.MakeText("State" + c, root, font, string.Empty, 12, FontStyles.Normal, Muted);
            column.state.alignment = TextAlignmentOptions.Right;
            BattleLanternUI.Place(column.state.rectTransform, x + 4f, -Pad - 3f, ColumnWidth - 8f, HeaderHeight);

            for (int s = 0; s < MaxSlots; s++)
            {
                column.slots[s] = BuildSlot(x, SlotTop(s), font, slotSprite, c, s);
            }

            column.flare = BattleLanternUI.MakeText("Flare" + c, root, font, string.Empty, 12, FontStyles.Normal, Ember);
            column.flare.textWrappingMode = TextWrappingModes.NoWrap;
            BattleLanternUI.Place(column.flare.rectTransform, x + 4f, SlotTop(MaxSlots), ColumnWidth - 8f, FooterHeight);

            columns[c] = column;
        }

        BuildLegend(font);
        root.gameObject.SetActive(false);
    }

    // (api pucat) Spark  (api oranye) Flame  (api merah) BLAZE = 3 Flames: +1 Glow every round  ·  Gold name = Pulse
    private void BuildLegend(TMP_FontAsset font)
    {
        var go = new GameObject("Legend", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        legend = (RectTransform)go.transform;
        legend.SetParent(root, false);
        legend.anchorMin = new Vector2(0f, 0f);
        legend.anchorMax = new Vector2(1f, 0f);
        legend.pivot = new Vector2(0.5f, 0f);
        legend.offsetMin = new Vector2(Pad + 4f, Pad - 2f);
        legend.offsetMax = new Vector2(-Pad, Pad - 2f + LegendHeight - 6f);
        var layout = go.GetComponent<HorizontalLayoutGroup>();
        layout.spacing = 5f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        LegendToken(sparkSprite, SparkColor);
        LegendText(font, "Spark", Warm, 8f);
        LegendToken(flameSprite, FlameColor);
        LegendText(font, "Flame", Warm, 8f);
        LegendToken(blazeSprite, BlazeColor);
        LegendText(font, "<color=#E8746C><b>BLAZE</b></color> = 3 Flames: +1 Glow every round", Warm, 12f);
        LegendText(font, "<color=#FFD166>Gold name</color> = fires on Brighten", Warm, 0f);
    }

    private void LegendToken(Sprite sprite, Color fallback)
    {
        float size = sprite != null ? 17f : 11f;
        RectTransform key = NewImage("Key", legend, sprite != null ? sprite : BattleLanternUI.WhiteSprite(), sprite != null ? Color.white : fallback);
        var element = key.gameObject.AddComponent<LayoutElement>();
        element.preferredWidth = element.minWidth = size;
        element.preferredHeight = element.minHeight = size;
    }

    private void LegendText(TMP_FontAsset font, string text, Color color, float gapAfter)
    {
        TMP_Text label = BattleLanternUI.MakeText("KeyText", legend, font, text, 12, FontStyles.Normal, color);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        if (gapAfter > 0f)
        {
            var gap = new GameObject("Gap", typeof(RectTransform), typeof(LayoutElement));
            gap.transform.SetParent(legend, false);
            gap.GetComponent<LayoutElement>().preferredWidth = gapAfter;
        }
    }

    private static float SlotTop(int slot) => -Pad - HeaderHeight - slot * (SlotHeight + SlotGap);

    private SlotView BuildSlot(float x, float y, TMP_FontAsset font, Sprite slotSprite, int column, int slot)
    {
        var view = new SlotView();
        view.root = NewImage("Slot" + column + "_" + slot, root, slotSprite, slotSprite != null ? Color.white : new Color(0.1f, 0.11f, 0.17f));
        BattleLanternUI.Place(view.root, x, y, ColumnWidth, SlotHeight);
        view.back = view.root.GetComponent<Image>();

        view.name = BattleLanternUI.MakeText("Name", view.root, font, string.Empty, 13, FontStyles.Bold, Warm);
        BattleLanternUI.Place(view.name.rectTransform, 8f, -4f, ColumnWidth - 16f, 20f);
        view.name.textWrappingMode = TextWrappingModes.NoWrap;
        view.name.overflowMode = TextOverflowModes.Ellipsis;

        view.pips = new Image[3];
        for (int i = 0; i < view.pips.Length; i++)
        {
            RectTransform pip = NewImage("Pip" + i, view.root, BattleLanternUI.WhiteSprite(), PipEmpty);
            PlaceToken(pip, 5f + i * 21f, -21f, TokenSize);
            view.pips[i] = pip.GetComponent<Image>();
        }

        RectTransform blazeIcon = NewImage("BlazeIcon", view.root, blazeSprite, Color.white);
        PlaceToken(blazeIcon, 4f, -19f, 25f);
        view.blazeIcon = blazeIcon.GetComponent<Image>();
        view.blazeIcon.enabled = blazeSprite != null;

        view.blaze = BattleLanternUI.MakeText("Blaze", view.root, font, "BLAZE", 12, FontStyles.Bold, BlazeColor);
        BattleLanternUI.Place(view.blaze.rectTransform, blazeSprite != null ? 29f : 8f, -24f, 60f, 18f);

        view.bonus = BattleLanternUI.MakeText("Bonus", view.root, font, string.Empty, 11, FontStyles.Normal, Muted);
        view.bonus.alignment = TextAlignmentOptions.Right;
        view.bonus.textWrappingMode = TextWrappingModes.NoWrap;
        BattleLanternUI.Place(view.bonus.rectTransform, ColumnWidth - 80f, -25f, 72f, 18f);

        return view;
    }

    // Pivot di dasar tengah supaya goyangan api memanjang ke atas.
    private static void PlaceToken(RectTransform rect, float x, float y, float size)
    {
        BattleLanternUI.Place(rect, x, y, size, size);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(x + size / 2f, y - size);
    }

    // Api menyala bergoyang pelan (lebih tinggi sedikit lebih ramping), fase tiap token beda.
    internal static Vector3 Flicker(float seed)
    {
        float t = Time.unscaledTime * 7f + seed * 2.3f;
        float s = Mathf.Sin(t) * 0.05f + Mathf.Sin(t * 2.7f + 1.3f) * 0.03f;
        return new Vector3(1f - s * 0.4f, 1f + s, 1f);
    }

    private static void SetToken(Image pip, bool lit, bool spark, float seed)
    {
        Sprite sprite = !lit ? emptySprite : spark ? sparkSprite : flameSprite;
        if (sprite != null)
        {
            pip.sprite = sprite;
            pip.color = Color.white;
        }
        else
        {
            pip.color = !lit ? PipEmpty : spark ? SparkColor : FlameColor;
        }

        pip.rectTransform.localScale = lit ? Flicker(seed) : Vector3.one;
    }

    // Tepat di atas Glow Meter, rata kanan (area kosong di bawah banner giliran).
    public void Place(RectTransform glowMeter)
    {
        if (root == null || glowMeter == null)
        {
            return;
        }

        float top = glowMeter.anchoredPosition.y + glowMeter.rect.height * (1f - glowMeter.pivot.y);
        float right = glowMeter.anchoredPosition.x + glowMeter.rect.width * (1f - glowMeter.pivot.x);
        root.anchoredPosition = new Vector2(right, top + 8f);
    }

    public void Refresh(BattleLantern lantern, bool visible)
    {
        if (root == null)
        {
            return;
        }

        if (root.gameObject.activeSelf != visible)
        {
            root.gameObject.SetActive(visible);
        }

        if (!visible || lantern == null)
        {
            return;
        }

        int rows = 0;
        for (int c = 0; c < Columns; c++)
        {
            rows = Mathf.Max(rows, Lanternworks.SlotCount((LanternFrame)c));
        }

        rows = Mathf.Min(rows, MaxSlots);
        root.sizeDelta = new Vector2(root.sizeDelta.x, Pad * 2f + HeaderHeight + rows * (SlotHeight + SlotGap) + FooterHeight + LegendHeight);

        for (int c = 0; c < Columns; c++)
        {
            RefreshColumn(columns[c], (LanternFrame)c, lantern, c);
        }
    }

    private static void RefreshColumn(ColumnView column, LanternFrame frame, BattleLantern lantern, int index)
    {
        bool open = Lanternworks.IsFrameUnlocked(frame);
        int slotCount = Mathf.Min(Lanternworks.SlotCount(frame), MaxSlots);
        List<LanternCharm> charms = lantern.InstalledIn(frame);

        column.header.text = frame.ToString();
        column.header.color = open ? Gold : Muted;
        column.state.text = !open ? "Locked" : lantern.BrightenedThisRound(frame) ? "Lit" : string.Empty;

        for (int s = 0; s < MaxSlots; s++)
        {
            SlotView view = column.slots[s];
            bool shown = s < slotCount;
            view.root.gameObject.SetActive(shown);
            if (!shown) continue;

            LanternCharm charm = open && s < charms.Count ? charms[s] : null;
            SlotBonus bonus = LanternFrameInfo.SlotBonusAt(frame, s);

            view.back.color = !open ? new Color(1f, 1f, 1f, 0.35f) : charm != null ? Color.white : new Color(1f, 1f, 1f, 0.7f);
            view.name.text = !open ? (s == 0 ? PartName(frame) : string.Empty) : charm != null ? charm.name : "empty";
            view.name.color = charm == null ? Muted : charm.power == CharmPower.Pulse ? Gold : Warm;
            view.bonus.text = open && bonus != SlotBonus.None ? LanternFrameInfo.Describe(bonus) : string.Empty;
            view.bonus.color = charm != null ? Ember : Muted;

            Lanternworks.CharmTokens tokens = charm != null ? lantern.TokensOf(charm) : null;
            bool blaze = tokens != null && tokens.blaze;
            view.blaze.gameObject.SetActive(blaze);
            view.blazeIcon.gameObject.SetActive(blaze);
            if (blaze) view.blazeIcon.rectTransform.localScale = Flicker(index * 13 + s * 5);

            for (int i = 0; i < view.pips.Length; i++)
            {
                bool showPip = tokens != null && !blaze;
                view.pips[i].gameObject.SetActive(showPip);
                if (!showPip) continue;

                // Terisi dari kiri: Flame dulu (menuju Blaze), lalu Spark, sisanya api kosong.
                bool flame = i < tokens.flames;
                bool spark = !flame && i < tokens.flames + tokens.sparks;
                SetToken(view.pips[i], flame || spark, spark, index * 13 + s * 5 + i);
            }
        }

        column.flare.text = open ? "Flare: " + FlareShort(frame) : string.Empty;
        column.flare.color = lantern.FlareReady(frame) ? Ember : Muted;
        Vector2 position = column.flare.rectTransform.anchoredPosition;
        column.flare.rectTransform.anchoredPosition = new Vector2(position.x, SlotTop(slotCount) + 2f);
    }

    // Lantern Part pembuka frame (Tabel 3.11).
    private static string PartName(LanternFrame frame)
    {
        switch (frame)
        {
            case LanternFrame.Lens: return "Brass Lens";
            case LanternFrame.Shield: return "Wind Shield";
            case LanternFrame.Reflector: return "Reflector Plate";
            default: return string.Empty;
        }
    }

    private static string FlareShort(LanternFrame frame)
    {
        switch (frame)
        {
            case LanternFrame.Base: return "+2 Glow";
            case LanternFrame.Lens: return "DEF -10%";
            case LanternFrame.Shield: return "Heal 10%";
            default: return "Refund half skill cost";
        }
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);

        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }
}

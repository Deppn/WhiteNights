using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Panel EXP setelah menang (proposal subbab 3.1.2.2.1): EXP tiap karakter
// beserta rincian Glow Share, bar EXP yang terisi, lalu LEVEL UP dan
// kenaikan statistiknya. Dibuat saat runtime di bawah banner Menang dengan
// gaya canvas yang ada. BattleManager baru kembali ke room setelah pemain
// menekan Continue (Enter/Space/klik); tekanan pertama melewati animasi.
[DisallowMultipleComponent]
public sealed class BattleResultsUI : MonoBehaviour
{
    [SerializeField] private float FillDelay = 0.5f;
    [SerializeField] private float FillDuration = 1.2f;
    [SerializeField] private float RowHeight = 100f;
    [SerializeField] private float RowGap = 10f;
    private float PanelHeight => 96f + 3f * (RowHeight + RowGap);
    [SerializeField] private float PanelY = -70f;
    [SerializeField] private float CharmHeight = 64f;

    private sealed class Row
    {
        public RectTransform root;
        public ExpAward award;
        public TMP_Text name;
        public TMP_Text level;
        public TMP_Text gained;
        public TMP_Text detail;
        public TMP_Text next;
        public TMP_Text levelUp;
        public TMP_Text stats;
        public Image fill;
    }

    [SerializeField] private Color Warm = new Color(0.96f, 0.93f, 0.84f);
    [SerializeField] private Color Gold = new Color(1f, 0.82f, 0.4f);
    [SerializeField] private Color GoldBright = new Color(1f, 0.9f, 0.55f);
    [SerializeField] private Color Muted = new Color(0.71f, 0.67f, 0.6f);
    [SerializeField] private Color Down = new Color(0.55f, 0.52f, 0.5f);

    private BattleUIController controller;
    private RectTransform panel;
    private TMP_Text header;
    private RectTransform charmStrip;
    private TMP_Text charmTitle;
    private TMP_Text charmDetail;
    private Button continueButton;
    private readonly List<Row> rows = new List<Row>();
    private BattleExpResult result;
    private float shownAt;
    private bool confirmed;
    private int lastConfirmFrame = -1;

    public static BattleResultsUI Active { get; private set; }

    public bool IsShowing => panel != null && panel.gameObject.activeSelf;

    // BattleManager menahan kembali ke room selama ini true.
    public bool Holding => IsShowing && !confirmed;

    private float Progress => Mathf.Clamp01((Time.unscaledTime - shownAt - FillDelay) / FillDuration);

    public void Init(BattleUIController owner)
    {
        controller = owner;
        Active = this;
        Build();
    }

    private void OnDestroy()
    {
        if (Active == this)
        {
            Active = null;
        }
    }

    // -------------------
    // Pembuatan UI
    // -------------------
    private void Build()
    {
        if (controller.victoryPanel == null)
        {
            return;
        }

        Transform canvas = controller.victoryPanel.transform.parent;
        TMP_FontAsset font = controller.victoryPanel.GetComponentInChildren<TMP_Text>(true)?.font;
        Sprite panelSprite = BattleLanternUI.FindSprite(canvas, "ui_panel");
        Sprite slotSprite = BattleLanternUI.FindSprite(canvas, "ui_slot");
        Sprite barBack = BattleLanternUI.FindSprite(canvas, "ui_bar_back");
        Sprite barFill = BattleLanternUI.FindSprite(canvas, "ui_bar_fill");

        panel = NewImage("ExpResultsPanel", canvas, panelSprite, Color.white);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = new Vector2(0f, PanelY);
        panel.sizeDelta = new Vector2(1180f, PanelHeight);

        header = BattleLanternUI.MakeText("Header", panel, font, string.Empty, 22, FontStyles.Bold, Gold);
        BattleLanternUI.Place(header.rectTransform, 30f, -20f, 820f, 32f);

        for (int i = 0; i < PartyProgress.MemberCount; i++)
        {
            rows.Add(BuildRow(i, font, slotSprite, barBack, barFill));
        }

        // Charm Vault yang baru ditemukan (hadiah battle), di bawah baris EXP.
        charmStrip = NewImage("CharmFound", panel, slotSprite, Color.white);
        BattleLanternUI.Place(charmStrip, 30f, -66f - 3f * (RowHeight + RowGap), 1120f, CharmHeight);
        charmTitle = BattleLanternUI.MakeText("Title", charmStrip, font, string.Empty, 22, FontStyles.Bold, GoldBright);
        BattleLanternUI.Place(charmTitle.rectTransform, 30f, -6f, 1060f, 30f);
        charmDetail = BattleLanternUI.MakeText("Detail", charmStrip, font, string.Empty, 17, FontStyles.Normal, Muted);
        BattleLanternUI.Place(charmDetail.rectTransform, 30f, -36f, 1060f, 24f);
        charmDetail.textWrappingMode = TextWrappingModes.NoWrap;
        charmStrip.gameObject.SetActive(false);

        if (controller.retryButton != null)
        {
            GameObject copy = Instantiate(controller.retryButton.gameObject, panel);
            copy.name = "ContinueButton";
            continueButton = copy.GetComponent<Button>();
            continueButton.onClick = new Button.ButtonClickedEvent();
            continueButton.onClick.AddListener(Confirm);

            TMP_Text label = copy.GetComponentInChildren<TMP_Text>(true);
            if (label != null)
            {
                label.text = "Continue";
            }

            var rect = (RectTransform)copy.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-30f, -12f);
            rect.sizeDelta = new Vector2(220f, 50f);
        }

        panel.gameObject.SetActive(false);
        MedievalUITheme.Apply(panel.gameObject);
    }

    private Row BuildRow(int index, TMP_FontAsset font, Sprite slotSprite, Sprite barBack, Sprite barFill)
    {
        var row = new Row();
        row.root = NewImage("Row" + index, panel, slotSprite, Color.white);
        BattleLanternUI.Place(row.root, 30f, -66f - index * (RowHeight + RowGap), 1120f, RowHeight);

        row.name = BattleLanternUI.MakeText("Name", row.root, font, string.Empty, 30, FontStyles.Bold, Warm);
        BattleLanternUI.Place(row.name.rectTransform, 30f, -12f, 200f, 38f);

        row.level = BattleLanternUI.MakeText("Level", row.root, font, string.Empty, 22, FontStyles.Normal, Gold);
        BattleLanternUI.Place(row.level.rectTransform, 30f, -54f, 200f, 30f);

        row.gained = BattleLanternUI.MakeText("Gained", row.root, font, string.Empty, 28, FontStyles.Bold, GoldBright);
        BattleLanternUI.Place(row.gained.rectTransform, 250f, -10f, 170f, 36f);

        row.detail = BattleLanternUI.MakeText("Detail", row.root, font, string.Empty, 17, FontStyles.Normal, Muted);
        BattleLanternUI.Place(row.detail.rectTransform, 420f, -16f, 390f, 28f);
        row.detail.alignment = TextAlignmentOptions.Right;
        row.detail.textWrappingMode = TextWrappingModes.NoWrap;

        RectTransform back = NewImage("BarBack", row.root, barBack, barBack != null ? Color.white : new Color(0.1f, 0.1f, 0.14f));
        BattleLanternUI.Place(back, 250f, -54f, 560f, 18f);

        RectTransform fill = NewImage("BarFill", back, barFill != null ? barFill : BattleLanternUI.WhiteSprite(), Gold);
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.offsetMin = new Vector2(2f, 2f);
        fill.offsetMax = new Vector2(-2f, -2f);
        row.fill = fill.GetComponent<Image>();
        row.fill.type = Image.Type.Filled;
        row.fill.fillMethod = Image.FillMethod.Horizontal;
        row.fill.fillOrigin = 0;

        row.next = BattleLanternUI.MakeText("Next", row.root, font, string.Empty, 15, FontStyles.Normal, Muted);
        BattleLanternUI.Place(row.next.rectTransform, 250f, -74f, 560f, 22f);

        row.levelUp = BattleLanternUI.MakeText("LevelUp", row.root, font, "LEVEL UP!", 28, FontStyles.Bold, GoldBright);
        BattleLanternUI.Place(row.levelUp.rectTransform, 850f, -10f, 250f, 36f);

        row.stats = BattleLanternUI.MakeText("Stats", row.root, font, string.Empty, 17, FontStyles.Normal, Warm);
        BattleLanternUI.Place(row.stats.rectTransform, 850f, -48f, 250f, 46f);
        row.stats.lineSpacing = -8f;

        return row;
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

    // -------------------
    // Tampil
    // -------------------
    public void Show(BattleExpResult expResult, LanternCharm charmFound = null)
    {
        result = expResult;

        if (panel == null || result == null || result.awards.Count == 0)
        {
            return;
        }

        // Panel memanjang ke bawah saat ada charm; bagian atasnya tetap.
        bool found = charmFound != null;
        float extra = found ? CharmHeight + RowGap : 0f;
        panel.sizeDelta = new Vector2(1180f, PanelHeight + extra);
        panel.anchoredPosition = new Vector2(0f, PanelY - extra / 2f);
        charmStrip.gameObject.SetActive(found);

        if (found)
        {
            charmTitle.text = $"Lantern Charm found: <color=#F6F0DE>{charmFound.name}</color>";
            charmDetail.text = $"{charmFound.frame} Frame · {charmFound.power} · {charmFound.description}   " +
                "<color=#F2D48A>Added to tonight's Lantern Satchel.</color>";
        }

        // Banner Menang naik supaya panel EXP muat di bawahnya; label giliran
        // ("Victory!") disembunyikan karena tertutup banner.
        var banner = (RectTransform)controller.victoryPanel.transform;
        banner.anchoredPosition = new Vector2(banner.anchoredPosition.x, 270f);
        if (controller.turnBanner != null) controller.turnBanner.gameObject.SetActive(false);

        header.text = $"Battle EXP   <color=#B5AC98>Pool {result.pool}  ·  Area Lv {result.recommendedLevel}</color>";

        for (int i = 0; i < rows.Count; i++)
        {
            Row row = rows[i];
            row.award = i < result.awards.Count ? result.awards[i] : null;
            row.root.gameObject.SetActive(row.award != null);

            if (row.award == null)
            {
                continue;
            }

            ExpAward award = row.award;
            row.name.text = award.name;
            row.name.color = award.standing ? Warm : Down;
            row.detail.text = Detail(award);
            row.stats.text = award.LeveledUp
                ? $"HP {award.oldStats.maxHp} → {award.newStats.maxHp}\n" +
                  $"ATK {award.oldStats.atk} → {award.newStats.atk}   DEF {award.oldStats.def} → {award.newStats.def}"
                : string.Empty;
        }

        confirmed = false;
        shownAt = Time.unscaledTime;
        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        Apply(0f);
    }

    // Untuk render pratinjau di editor: langsung keadaan akhir animasi.
    public void ShowFinished(BattleExpResult expResult, LanternCharm charmFound = null)
    {
        Show(expResult, charmFound);
        shownAt = -FillDelay - FillDuration - 1f;
        Apply(1f);
    }

    private static string Detail(ExpAward award)
    {
        var parts = new List<string>();

        // Karakter yang pingsan tidak mendapat bagian rata.
        parts.Add(award.standing ? $"Even {award.evenPart:0.#}" : "Down");

        parts.Add($"Glow {Lanternworks.FormatGlow(award.glowSpentHalves)} → {award.glowPart:0.#}");

        if (award.dampening < 0.999f)
        {
            parts.Add($"<color=#E8746C>Over-level −{Mathf.RoundToInt((1f - award.dampening) * 100f)}%</color>");
        }

        return string.Join("  ·  ", parts);
    }

    private void Update()
    {
        if (!IsShowing || result == null)
        {
            return;
        }

        if (ConfirmPressed())
        {
            Confirm();
        }

        Apply(Progress);
    }

    private void Apply(float t)
    {
        foreach (Row row in rows)
        {
            ExpAward award = row.award;
            if (award == null)
            {
                continue;
            }

            float eased = 1f - (1f - t) * (1f - t);
            float exp = Mathf.Lerp(award.oldExp, award.newExp, eased);
            int level = PartyProgress.LevelForExp(award.member, Mathf.FloorToInt(exp));
            bool atMax = level >= PartyProgress.MaxLevel;

            row.gained.text = "+" + Mathf.RoundToInt(award.gained * eased) + " EXP";
            row.level.text = level > award.oldLevel ? $"Lv {award.oldLevel} → {level}" : "Lv " + level;

            if (atMax)
            {
                row.fill.fillAmount = 1f;
                row.next.text = "Max Level";
            }
            else
            {
                int from = PartyProgress.ExpForLevel(award.member, level);
                int to = PartyProgress.ExpForLevel(award.member, level + 1);
                row.fill.fillAmount = Mathf.Clamp01((exp - from) / (to - from));
                row.next.text = $"Next Lv in {Mathf.Max(0, to - Mathf.FloorToInt(exp))} EXP";
            }

            bool showLevelUp = level > award.oldLevel;
            row.levelUp.gameObject.SetActive(showLevelUp);
            row.stats.gameObject.SetActive(showLevelUp && t >= 1f);
        }

        if (continueButton != null)
        {
            continueButton.interactable = !confirmed;
        }
    }

    private void Confirm()
    {
        // Enter pada tombol yang terpilih memicu onClick dan ConfirmPressed
        // di frame yang sama; hitung sekali saja.
        if (lastConfirmFrame == Time.frameCount)
        {
            return;
        }

        lastConfirmFrame = Time.frameCount;

        if (Progress < 1f)
        {
            shownAt = Time.unscaledTime - FillDelay - FillDuration;
            return;
        }

        // Disembunyikan supaya tidak menutupi cutscene kemenangan (kalau ada).
        confirmed = true;
        panel.gameObject.SetActive(false);
    }

    private static bool ConfirmPressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null &&
            (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame || keyboard.spaceKey.wasPressedThisFrame))
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif
        return false;
    }
}

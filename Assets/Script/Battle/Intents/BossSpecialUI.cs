using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Serangan khusus bos (EnemyBattle.specialRotation) sebagai minigame singkat di tengah battle:
// - Deadline Swarm: bertahan ala Vampire Survivors. Lentera Ivo bergerak dengan WASD dan otomatis
//   menembakkan percikan ke kertas ujian bernilai "F" yang mengejar dari tepi arena. Kertas merah
//   (elite) lebih cepat dan butuh dua tembakan; dua kali datang gelombang serbuan dari semua sisi.
//   Tiap sentuhan = satu kena.
// - Pop Quiz: lembar kuis muncul acak di seluruh layar, bergeser pelan, dengan cincin yang menyempit;
//   klik sebelum cincinnya menutup. Bintang emas "A+" adalah jebakan: jangan diklik.
//   Lembar yang lolos atau bintang yang diklik = satu kena.
// Tiap kena memanggil onHit (BattleManager mengurangi sedikit HP party). Dibuat saat runtime oleh
// BattleUIController, sama seperti Falling Shelves. Semua waktu memakai unscaled time (Battle Speed x2
// tidak mempercepat minigame).
[DisallowMultipleComponent]
public sealed class BossSpecialUI : MonoBehaviour
{
    [Header("Umum")]
    [SerializeField] private float ResultHold = 1.1f;

    [Header("Deadline Swarm")]
    [SerializeField] private float SwarmDuration = 12f;
    [SerializeField] private Vector2 ArenaSize = new Vector2(1000f, 540f);
    [SerializeField] private float PlayerSpeed = 380f;
    [SerializeField] private float FocusSpeed = 170f;
    [SerializeField] private float PlayerRadius = 14f;
    [SerializeField] private float FoeRadius = 18f;
    [SerializeField] private float SpawnIntervalStart = 0.4f;
    [SerializeField] private float SpawnIntervalEnd = 0.12f;
    [SerializeField] private float FoeSpeedStart = 120f;
    [SerializeField] private float FoeSpeedEnd = 230f;
    [Tooltip("Peluang kertas merah (elite): lebih cepat dan butuh dua tembakan.")]
    [SerializeField, Range(0f, 1f)] private float EliteChance = 0.2f;
    [SerializeField] private float EliteSpeedMultiplier = 1.5f;
    [Tooltip("Gelombang serbuan dari semua sisi pada titik waktu ini (0-1 dari durasi).")]
    [SerializeField] private float[] WaveAt = { 0.33f, 0.66f };
    [SerializeField] private int WaveSize = 12;
    [SerializeField] private float FireInterval = 0.34f;
    [SerializeField] private float FireRange = 430f;
    [SerializeField] private float BulletSpeed = 650f;
    [SerializeField] private float BulletRadius = 8f;
    [SerializeField] private float HitInvulnerable = 0.7f;

    [Header("Pop Quiz")]
    [SerializeField] private int QuizTargets = 16;
    [SerializeField] private float QuizSpawnIntervalStart = 0.5f;
    [SerializeField] private float QuizSpawnIntervalEnd = 0.3f;
    [SerializeField] private float QuizTargetLifetimeStart = 1.1f;
    [SerializeField] private float QuizTargetLifetimeEnd = 0.85f;
    [SerializeField] private float QuizTargetRadius = 46f;
    [Tooltip("Kecepatan geser lembar kuis (piksel per detik, acak sampai nilai ini).")]
    [SerializeField] private float QuizDriftSpeed = 80f;
    [Tooltip("Peluang tiap kemunculan berupa bintang emas jebakan (jangan diklik).")]
    [SerializeField, Range(0f, 1f)] private float DecoyChance = 0.25f;
    [SerializeField] private float QuizEdgeMargin = 90f;

    [Header("Sprite (kosong = otomatis dari tema UI)")]
    [Tooltip("Pemain di Deadline Swarm. Kosong = lentera tema (wn_icon_lantern).")]
    [SerializeField] private Sprite PlayerSprite;
    [Tooltip("Tembakan otomatis. Kosong = token_spark.")]
    [SerializeField] private Sprite SparkSprite;
    [Tooltip("Kertas ujian biasa.")]
    [SerializeField] private Sprite FoeSprite;
    [Tooltip("Kertas ujian elite (merah).")]
    [SerializeField] private Sprite EliteFoeSprite;
    [Tooltip("Lembar kuis yang harus diklik. Kosong = icon_quest.")]
    [SerializeField] private Sprite QuizSprite;
    [Tooltip("Bintang jebakan. Kosong = icon_star.")]
    [SerializeField] private Sprite DecoySprite;

    [Header("Warna")]
    [SerializeField] private Color Warm = new Color(0.96f, 0.93f, 0.84f);
    [SerializeField] private Color Gold = new Color(1f, 0.82f, 0.4f);
    [SerializeField] private Color Muted = new Color(0.71f, 0.67f, 0.6f);
    [SerializeField] private Color Good = new Color(0.55f, 0.95f, 0.6f);
    [SerializeField] private Color Bad = new Color(1f, 0.47f, 0.42f);
    [SerializeField] private Color Ink = new Color(0.86f, 0.16f, 0.14f);

    private sealed class Mover
    {
        public Vector2 position;
        public Vector2 velocity;
        public float speed;
        public int hp = 1;
        public bool elite;
        public float hurt;
        public RectTransform view;
        public Image image;
        public bool alive = true;
    }

    private sealed class QuizMark
    {
        public Vector2 position;
        public Vector2 drift;
        public float age;
        public float lifetime;
        public float fade;
        public bool decoy;
        public bool resolved;
        public bool cleared;
        public RectTransform view;
        public RectTransform ring;
        public Image core;
        public Image icon;
        public Image ringImage;
    }

    private BattleUIController controller;
    private TMP_FontAsset font;
    private Sprite roundSprite;
    private Sprite ringSprite;
    private Sprite white;

    private RectTransform root;
    private Image rootImage;
    private TMP_Text titleText;
    private TMP_Text hintText;
    private TMP_Text statusText;
    private TMP_Text centerText;
    private Image hitFlash;
    private CanvasGroup hud;

    // Cut-in sebelum minigame: kilat tinta, pita diagonal, potret Darius, judul besar, coretan
    // nilai beterbangan, lalu tinta meledak dan membuka arena; ditutup hitungan mundur.
    private RectTransform cutIn;
    private Image cutFlash;
    private RectTransform bandBack;
    private RectTransform bandInk;
    private RectTransform bandInkTop;
    private RectTransform portrait;
    private Image portraitImage;
    private TMP_Text cutTitle;
    private TMP_Text cutSubtitle;
    private Image inkWipe;
    private TMP_Text countText;
    private readonly List<(RectTransform rect, TMP_Text text, Vector2 velocity, float spin, float life)> scribbles =
        new List<(RectTransform, TMP_Text, Vector2, float, float)>();
    private static readonly string[] ScribbleMarks = { "F", "F", "?", "!", "X", "F-", "D", "?!" };

    private RectTransform swarmWindow;
    private RectTransform arena;
    private RectTransform player;
    private Image playerImage;
    private RectTransform quizLayer;

    private readonly List<Mover> foes = new List<Mover>();
    private readonly List<Mover> bullets = new List<Mover>();
    private readonly List<QuizMark> marks = new List<QuizMark>();
    private readonly Stack<RectTransform> foePool = new Stack<RectTransform>();
    private readonly Stack<RectTransform> bulletPool = new Stack<RectTransform>();

    private float flash;
    private int hits;

    public static BossSpecialUI Active { get; private set; }

    public bool IsPlaying { get; private set; }

    public static string TitleOf(BossSpecial special) =>
        special == BossSpecial.SurvivorSwarm ? "Deadline Swarm" :
        special == BossSpecial.ClickTargets ? "Pop Quiz" : "Red Pen Hammer";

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
        Transform canvas = controller.transform;
        font = controller.turnLabelText != null ? controller.turnLabelText.font : null;
        Sprite panelSprite = BattleLanternUI.FindSprite(canvas, "ui_panel");
        Sprite slotSprite = BattleLanternUI.FindSprite(canvas, "ui_slot");
        roundSprite = BattleLanternUI.FindSprite(canvas, "ui_round_white") ?? MakeCircle(64, 0f);
        ringSprite = MakeCircle(128, 0.82f);
        white = BattleLanternUI.WhiteSprite();
        Sprite glowSprite = BattleLanternUI.FindSprite(canvas, "ui_glow") ?? roundSprite;

        // Sprite pixel art dari tema UI bila tidak diisi di Inspector.
        if (PlayerSprite == null) PlayerSprite = MedievalUITheme.Resolve("wn_icon_lantern");
        if (SparkSprite == null) SparkSprite = MedievalUITheme.Resolve("token_spark");
        if (QuizSprite == null) QuizSprite = MedievalUITheme.Resolve("icon_quest");
        if (DecoySprite == null) DecoySprite = MedievalUITheme.Resolve("icon_star");

        // Latar gelap seluruh layar, menahan klik ke battle.
        root = NewImage("BossSpecial", canvas, white, new Color(0f, 0f, 0f, 0.72f), true);
        Stretch(root, 0f);
        // Sedikit melebihi layar supaya guncangan cut-in tidak memperlihatkan tepi battle.
        root.offsetMin = new Vector2(-60f, -60f);
        root.offsetMax = new Vector2(60f, 60f);
        rootImage = root.GetComponent<Image>();

        // Pop Quiz memakai seluruh layar.
        quizLayer = NewRect("QuizLayer", root);
        Stretch(quizLayer, 0f);

        // Deadline Swarm memakai jendela dengan arena.
        swarmWindow = NewImage("SwarmWindow", root, panelSprite, Color.white, false);
        swarmWindow.anchorMin = swarmWindow.anchorMax = swarmWindow.pivot = new Vector2(0.5f, 0.5f);
        swarmWindow.anchoredPosition = new Vector2(0f, 30f);
        swarmWindow.sizeDelta = ArenaSize + new Vector2(80f, 120f);
        RectTransform backing = NewImage("Backing", swarmWindow, white, new Color(0.06f, 0.055f, 0.075f, 1f), false);
        Stretch(backing, 10f);

        arena = NewImage("Arena", swarmWindow, white, new Color(0.025f, 0.022f, 0.03f, 1f), false);
        arena.anchorMin = arena.anchorMax = arena.pivot = new Vector2(0.5f, 0.5f);
        arena.anchoredPosition = new Vector2(0f, -14f);
        arena.sizeDelta = ArenaSize;
        arena.gameObject.AddComponent<RectMask2D>();

        // Pemain: cahaya lembut di belakang, lentera Ivo di depan.
        player = NewRect("Player", arena);
        player.anchorMin = player.anchorMax = player.pivot = new Vector2(0.5f, 0.5f);
        player.sizeDelta = Vector2.one * PlayerRadius * 2f;
        RectTransform glow = NewImage("Glow", player, glowSprite, new Color(Gold.r, Gold.g, Gold.b, 0.35f), false);
        glow.sizeDelta = Vector2.one * PlayerRadius * 7f;
        RectTransform lantern = NewImage("Lantern", player, PlayerSprite != null ? PlayerSprite : roundSprite,
            PlayerSprite != null ? Color.white : new Color(1f, 0.95f, 0.8f), false);
        lantern.sizeDelta = PlayerSprite != null ? new Vector2(PlayerRadius * 2.6f, PlayerRadius * 3.4f) : Vector2.one * PlayerRadius * 2f;
        playerImage = lantern.GetComponent<Image>();
        playerImage.preserveAspect = true;

        hitFlash = NewImage("HitFlash", root, white, new Color(Bad.r, Bad.g, Bad.b, 0f), false).GetComponent<Image>();
        Stretch(hitFlash.rectTransform, 0f);

        // Judul, status, dan petunjuk di atas semuanya (di dalam batas layar, tanpa area lebih).
        RectTransform hudRect = NewRect("Hud", root);
        Stretch(hudRect, 60f);
        hud = hudRect.gameObject.AddComponent<CanvasGroup>();
        hud.blocksRaycasts = false;

        titleText = BattleLanternUI.MakeText("Title", hudRect, font, string.Empty, 46, FontStyles.Bold, Gold);
        titleText.alignment = TextAlignmentOptions.Center;
        titleText.characterSpacing = 6f;
        AnchorTop(titleText.rectTransform, -36f, new Vector2(900f, 60f));

        RectTransform statusBox = NewImage("StatusBox", hudRect, slotSprite, Color.white, false);
        AnchorTop(statusBox, -104f, new Vector2(520f, 46f));
        statusText = BattleLanternUI.MakeText("Status", statusBox, font, string.Empty, 20, FontStyles.Normal, Warm);
        statusText.alignment = TextAlignmentOptions.Center;
        Stretch(statusText.rectTransform, 12f);

        RectTransform hintBox = NewImage("HintBox", hudRect, slotSprite, Color.white, false);
        hintBox.anchorMin = hintBox.anchorMax = hintBox.pivot = new Vector2(0.5f, 0f);
        hintBox.anchoredPosition = new Vector2(0f, 28f);
        hintBox.sizeDelta = new Vector2(860f, 46f);
        hintText = BattleLanternUI.MakeText("Hint", hintBox, font, string.Empty, 19, FontStyles.Normal, Muted);
        hintText.alignment = TextAlignmentOptions.Center;
        Stretch(hintText.rectTransform, 12f);

        centerText = BattleLanternUI.MakeText("Center", root, font, string.Empty, 52, FontStyles.Bold, Gold);
        centerText.alignment = TextAlignmentOptions.Center;
        Stretch(centerText.rectTransform, 0f);
        centerText.raycastTarget = false;

        BuildCutIn();

        root.gameObject.SetActive(false);
        MedievalUITheme.Apply(root.gameObject);
    }

    private RectTransform bandRig;
    private RectTransform scribbleLayer;
    private TMP_Text bandText;
    private RectTransform portraitShadow;
    private Image portraitShadowImage;

    private void BuildCutIn()
    {
        cutIn = NewRect("CutIn", root);
        Stretch(cutIn, 0f);

        // Pita miring: wadahnya diputar, isinya bergerak lurus di sumbu wadah.
        bandRig = NewRect("BandRig", cutIn);
        bandRig.anchorMin = bandRig.anchorMax = bandRig.pivot = new Vector2(0.5f, 0.5f);
        bandRig.localRotation = Quaternion.Euler(0f, 0f, -8f);

        bandBack = NewImage("BandBack", bandRig, white, new Color(0.05f, 0.03f, 0.035f, 0.97f), false);
        bandBack.sizeDelta = new Vector2(4400f, 320f);
        bandText = BattleLanternUI.MakeText("BandText", bandBack, font, string.Empty, 120, FontStyles.Bold, new Color(Ink.r, Ink.g, Ink.b, 0.22f));
        bandText.alignment = TextAlignmentOptions.Center;
        bandText.textWrappingMode = TextWrappingModes.NoWrap;
        Stretch(bandText.rectTransform, 0f);
        bandText.raycastTarget = false;

        bandInk = NewImage("BandInk", bandRig, white, Ink, false);
        bandInk.sizeDelta = new Vector2(4400f, 34f);
        bandInkTop = NewImage("BandInkTop", bandRig, white, Gold, false);
        bandInkTop.sizeDelta = new Vector2(4400f, 12f);

        scribbleLayer = NewRect("Scribbles", cutIn);
        Stretch(scribbleLayer, 0f);
        for (int i = 0; i < 36; i++)
        {
            TMP_Text mark = BattleLanternUI.MakeText("Mark" + i, scribbleLayer, font, "F", 80, FontStyles.Bold, Ink);
            mark.alignment = TextAlignmentOptions.Center;
            mark.textWrappingMode = TextWrappingModes.NoWrap;
            mark.raycastTarget = false;
            RectTransform rect = mark.rectTransform;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(220f, 160f);
            mark.gameObject.SetActive(false);
            scribbles.Add((rect, mark, Vector2.zero, 0f, 0f));
        }

        // Potret Darius besar dengan bayangan, meluncur dari kiri.
        portraitShadow = NewImage("PortraitShadow", cutIn, null, new Color(0f, 0f, 0f, 0.65f), false);
        portraitShadow.sizeDelta = new Vector2(640f, 640f);
        portraitShadowImage = portraitShadow.GetComponent<Image>();
        portraitShadowImage.preserveAspect = true;
        portrait = NewImage("Portrait", cutIn, null, Color.white, false);
        portrait.sizeDelta = new Vector2(640f, 640f);
        portraitImage = portrait.GetComponent<Image>();
        portraitImage.preserveAspect = true;

        cutTitle = BattleLanternUI.MakeText("CutTitle", cutIn, font, string.Empty, 118, FontStyles.Bold, Gold);
        cutTitle.alignment = TextAlignmentOptions.Center;
        cutTitle.textWrappingMode = TextWrappingModes.NoWrap;
        cutTitle.characterSpacing = 4f;
        cutTitle.raycastTarget = false;
        cutTitle.rectTransform.anchorMin = cutTitle.rectTransform.anchorMax = cutTitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        cutTitle.rectTransform.sizeDelta = new Vector2(1300f, 160f);
        cutTitle.outlineWidth = 0.22f;
        cutTitle.outlineColor = new Color32(24, 6, 6, 255);

        cutSubtitle = BattleLanternUI.MakeText("CutSubtitle", cutIn, font, string.Empty, 36, FontStyles.Italic, Warm);
        cutSubtitle.alignment = TextAlignmentOptions.Center;
        cutSubtitle.textWrappingMode = TextWrappingModes.NoWrap;
        cutSubtitle.raycastTarget = false;
        cutSubtitle.rectTransform.anchorMin = cutSubtitle.rectTransform.anchorMax = cutSubtitle.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        cutSubtitle.rectTransform.sizeDelta = new Vector2(1200f, 60f);

        cutFlash = NewImage("CutFlash", cutIn, white, new Color(1f, 1f, 1f, 0f), false).GetComponent<Image>();
        Stretch(cutFlash.rectTransform, 0f);

        // Tinta meledak dari tengah menutup layar, lalu memudar memperlihatkan arena.
        inkWipe = NewImage("InkWipe", root, roundSprite, new Color(0.32f, 0.03f, 0.04f, 1f), false).GetComponent<Image>();
        inkWipe.rectTransform.sizeDelta = Vector2.one * 100f;

        countText = BattleLanternUI.MakeText("Countdown", root, font, string.Empty, 170, FontStyles.Bold, Gold);
        countText.alignment = TextAlignmentOptions.Center;
        countText.textWrappingMode = TextWrappingModes.NoWrap;
        countText.raycastTarget = false;
        countText.rectTransform.anchorMin = countText.rectTransform.anchorMax = countText.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        countText.rectTransform.sizeDelta = new Vector2(800f, 260f);
        countText.outlineWidth = 0.2f;
        countText.outlineColor = new Color32(24, 6, 6, 255);

        cutIn.gameObject.SetActive(false);
        inkWipe.gameObject.SetActive(false);
        countText.gameObject.SetActive(false);
    }

    private const float CutInLength = 2.35f;

    // Kilat dan guncangan, pita masuk, potret dan judul menghantam, coretan nilai beterbangan,
    // lalu tinta meledak. Di balik tinta yang menutup layar, arena minigame dinyalakan.
    private IEnumerator CutIn(BossSpecial special, Sprite bossPortrait, float backdropAlpha)
    {
        bool swarm = special == BossSpecial.SurvivorSwarm;
        string title = TitleOf(special).ToUpperInvariant();
        cutTitle.text = title;
        cutSubtitle.text = swarm ? "Darius unleashes the deadlines!" : "Darius hands out a pop quiz!";
        bandText.text = string.Join("   ", title, title, title, title, title);
        portraitImage.sprite = bossPortrait;
        portraitShadowImage.sprite = bossPortrait;
        portrait.gameObject.SetActive(bossPortrait != null);
        portraitShadow.gameObject.SetActive(bossPortrait != null);

        cutIn.gameObject.SetActive(true);
        inkWipe.gameObject.SetActive(false);
        hud.alpha = 0f;
        AudioDirector.Play("hit_heavy", 0.9f);

        float diagonal = new Vector2(root.rect.width, root.rect.height).magnitude;
        float nextScribble = 0.12f;
        bool landed = false;
        bool switched = false;

        for (float t = 0f; t < CutInLength; t += Time.unscaledDeltaTime)
        {
            float dt = Time.unscaledDeltaTime;

            // Latar menggelap, kilat putih ke merah tinta, guncangan yang mereda.
            rootImage.color = new Color(0f, 0f, 0f, Mathf.Lerp(0f, backdropAlpha, Mathf.Clamp01(t / 0.3f)));
            float flashK = t < 0.07f ? t / 0.07f : Mathf.Clamp01(1f - (t - 0.07f) / 0.4f);
            Color flashColor = Color.Lerp(Color.white, Ink, Mathf.Clamp01(t / 0.25f));
            cutFlash.color = new Color(flashColor.r, flashColor.g, flashColor.b, flashK * 0.85f);
            float shake = Mathf.Clamp01(1f - t / 0.55f) * 22f + (landed ? Mathf.Clamp01(1f - (t - 0.55f) / 0.3f) * 12f : 0f);
            root.anchoredPosition = UnityEngine.Random.insideUnitCircle * shake;

            // Pita: masuk memantul, bergeser pelan, lalu keluar ke arah berlawanan.
            float inK = EaseOutBack(Mathf.Clamp01((t - 0.05f) / 0.35f));
            float outK = EaseInCubic(Mathf.Clamp01((t - 1.5f) / 0.35f));
            float drift = t * 60f;
            bandBack.anchoredPosition = new Vector2(Mathf.Lerp(-4500f, 0f, inK) + Mathf.Lerp(0f, 4500f, outK) + drift, 10f);
            bandInk.anchoredPosition = new Vector2(Mathf.Lerp(4500f, 0f, inK) + Mathf.Lerp(0f, -4500f, outK) - drift, -168f);
            float inTop = EaseOutBack(Mathf.Clamp01((t - 0.12f) / 0.35f));
            bandInkTop.anchoredPosition = new Vector2(Mathf.Lerp(-4500f, 0f, inTop) + Mathf.Lerp(0f, 4500f, outK) + drift * 1.5f, 176f);
            bandText.rectTransform.anchoredPosition = new Vector2(-t * 220f, 0f);

            // Potret dari kiri, judul dari kanan dengan hentakan saat mendarat.
            float pIn = EaseOutBack(Mathf.Clamp01((t - 0.18f) / 0.37f));
            float pOut = EaseInCubic(Mathf.Clamp01((t - 1.45f) / 0.35f));
            Vector2 portraitPos = new Vector2(Mathf.Lerp(-1700f, -560f, pIn) + t * 25f - pOut * 1300f, -20f);
            portrait.anchoredPosition = portraitPos;
            portraitShadow.anchoredPosition = portraitPos + new Vector2(18f, -18f);

            float tIn = EaseOutCubic(Mathf.Clamp01((t - 0.28f) / 0.27f));
            float punch = t > 0.55f ? 1f + 0.45f * Mathf.Exp(-(t - 0.55f) * 11f) : 1.25f;
            cutTitle.rectTransform.anchoredPosition = new Vector2(Mathf.Lerp(1800f, 240f, tIn) - t * 18f + pOut * 1500f, 60f);
            cutTitle.rectTransform.localScale = Vector3.one * punch;
            cutTitle.color = Color.Lerp(Color.white, Gold, Mathf.Clamp01((t - 0.55f) / 0.25f));
            if (!landed && t >= 0.55f)
            {
                landed = true;
                AudioDirector.Play("fury", 0.85f);
            }

            float subK = Mathf.Clamp01((t - 0.6f) / 0.25f) * (1f - pOut);
            cutSubtitle.rectTransform.anchoredPosition = new Vector2(250f + (1f - subK) * 80f, -50f);
            cutSubtitle.color = new Color(Warm.r, Warm.g, Warm.b, subK);

            // Coretan pena merah beterbangan sepanjang pita.
            if (t >= nextScribble && t < 1.6f)
            {
                nextScribble = t + 0.035f;
                SpawnScribble();
            }

            StepScribbles(dt);

            // Tinta meledak dari tengah; saat menutup penuh, arena minigame dinyalakan.
            if (t >= 1.62f)
            {
                inkWipe.gameObject.SetActive(true);
                inkWipe.rectTransform.SetAsLastSibling();
                float grow = EaseOutCubic(Mathf.Clamp01((t - 1.62f) / 0.3f));
                float fade = Mathf.Clamp01((t - 1.95f) / 0.4f);
                inkWipe.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(80f, diagonal * 1.15f, grow) * (1f + fade * 0.3f);
                Color ink = inkWipe.color;
                inkWipe.color = new Color(ink.r, ink.g, ink.b, 1f - fade);

                if (!switched && grow >= 1f)
                {
                    switched = true;
                    cutIn.gameObject.SetActive(false);
                    swarmWindow.gameObject.SetActive(swarm);
                    quizLayer.gameObject.SetActive(!swarm);
                    root.anchoredPosition = Vector2.zero;
                }
            }

            if (swarm && switched) RenderSwarm(0f, SwarmDuration);
            yield return null;
        }

        root.anchoredPosition = Vector2.zero;
        rootImage.color = new Color(0f, 0f, 0f, backdropAlpha);
        cutIn.gameObject.SetActive(false);
        inkWipe.gameObject.SetActive(false);
        swarmWindow.gameObject.SetActive(swarm);
        quizLayer.gameObject.SetActive(!swarm);
        foreach (var scribble in scribbles) scribble.rect.gameObject.SetActive(false);
    }

    private void SpawnScribble()
    {
        int index = scribbles.FindIndex(s => !s.rect.gameObject.activeSelf);
        if (index < 0) return;

        var scribble = scribbles[index];
        Rect area = cutIn.rect;
        bool fromLeft = UnityEngine.Random.value < 0.5f;
        float y = UnityEngine.Random.Range(area.yMin * 0.8f, area.yMax * 0.8f);
        Vector2 start = new Vector2(fromLeft ? area.xMin - 120f : area.xMax + 120f, y);
        // Searah kemiringan pita (-8 derajat).
        Vector2 direction = new Vector2(Mathf.Cos(-8f * Mathf.Deg2Rad), Mathf.Sin(-8f * Mathf.Deg2Rad)) * (fromLeft ? 1f : -1f);

        scribble.text.text = ScribbleMarks[UnityEngine.Random.Range(0, ScribbleMarks.Length)];
        scribble.text.fontSize = UnityEngine.Random.Range(48f, 130f);
        bool goldMark = UnityEngine.Random.value < 0.2f;
        scribble.text.color = goldMark ? Gold : new Color(Ink.r, Ink.g, Ink.b, UnityEngine.Random.Range(0.55f, 1f));
        scribble.rect.anchoredPosition = start;
        scribble.rect.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-35f, 35f));
        scribble.rect.gameObject.SetActive(true);
        scribbles[index] = (scribble.rect, scribble.text, direction * UnityEngine.Random.Range(1700f, 2900f), UnityEngine.Random.Range(-260f, 260f), 1.4f);
    }

    private void StepScribbles(float dt)
    {
        for (int i = 0; i < scribbles.Count; i++)
        {
            var s = scribbles[i];
            if (!s.rect.gameObject.activeSelf) continue;
            float life = s.life - dt;
            if (life <= 0f)
            {
                s.rect.gameObject.SetActive(false);
                continue;
            }

            s.rect.anchoredPosition += s.velocity * dt;
            s.rect.localRotation *= Quaternion.Euler(0f, 0f, s.spin * dt);
            scribbles[i] = (s.rect, s.text, s.velocity, s.spin, life);
        }
    }

    // 3, 2, 1, GO! dengan hentakan; arena sudah terlihat tapi belum berjalan.
    private IEnumerator Countdown(bool swarm)
    {
        countText.gameObject.SetActive(true);
        countText.rectTransform.SetAsLastSibling();
        string[] steps = { "3", "2", "1", "GO!" };
        for (int i = 0; i < steps.Length; i++)
        {
            bool go = i == steps.Length - 1;
            countText.text = steps[i];
            AudioDirector.PlayUi(go ? "brighten" : "ui_click");
            float length = go ? 0.5f : 0.42f;
            for (float t = 0f; t < length; t += Time.unscaledDeltaTime)
            {
                float k = t / length;
                countText.rectTransform.localScale = Vector3.one * Mathf.Lerp(go ? 2.2f : 1.8f, 1f, EaseOutCubic(Mathf.Clamp01(k * 2.2f)));
                Color c = go ? Good : Gold;
                countText.color = new Color(c.r, c.g, c.b, k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f);
                hud.alpha = Mathf.Max(hud.alpha, Mathf.Clamp01((i + k) / 2f));
                if (swarm) RenderSwarm(0f, SwarmDuration); else UpdateQuizStatus();
                yield return null;
            }
        }

        hud.alpha = 1f;
        countText.gameObject.SetActive(false);
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    private static float EaseOutCubic(float x) => 1f - Mathf.Pow(1f - x, 3f);

    private static float EaseInCubic(float x) => x * x * x;

    // -------------------
    // Jalannya serangan khusus
    // -------------------

    // onHit: dipanggil tiap kena; false = seluruh party sudah ber-HP 0 (minigame berhenti).
    public IEnumerator Play(BossSpecial special, Sprite bossPortrait, Func<bool> onHit)
    {
        IsPlaying = true;
        hits = 0;
        flash = 0f;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();

        CursorLockMode previousLock = Cursor.lockState;
        bool previousVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        bool swarm = special == BossSpecial.SurvivorSwarm;
        // Arena dinyalakan oleh cut-in di balik tinta yang menutup layar.
        swarmWindow.gameObject.SetActive(false);
        quizLayer.gameObject.SetActive(false);
        rootImage.color = new Color(0f, 0f, 0f, 0f);
        titleText.text = TitleOf(special);
        hintText.text = swarm
            ? "Survive until time runs out. You fire automatically. Red papers take two hits  ·  WASD / Arrows  ·  Shift: slow"
            : "Click each quiz sheet before its ring closes. <color=#F2D48A>Never click the gold stars</color>";

        centerText.text = string.Empty;
        if (swarm) ResetSwarm(); else ResetQuiz();

        yield return CutIn(special, bossPortrait, swarm ? 0.78f : 0.6f);
        yield return Countdown(swarm);

        if (swarm) yield return RunSwarm(onHit); else yield return RunQuiz(onHit);

        centerText.text = hits == 0 ? "Flawless!" : "Hits: " + hits;
        centerText.color = hits == 0 ? Good : Bad;
        for (float wait = ResultHold; wait > 0f; wait -= Time.unscaledDeltaTime)
        {
            FadeFlash(Time.unscaledDeltaTime);
            yield return null;
        }

        ClearSwarm();
        ClearQuiz();
        root.gameObject.SetActive(false);
        Cursor.lockState = previousLock;
        Cursor.visible = previousVisible;
        IsPlaying = false;
    }

    private bool RegisterHit(Func<bool> onHit)
    {
        hits++;
        flash = 1f;
        AudioDirector.Play("hit", 0.7f);
        return onHit == null || onHit();
    }

    private void FadeFlash(float dt)
    {
        flash = Mathf.Max(0f, flash - dt * 3f);
        hitFlash.color = new Color(Bad.r, Bad.g, Bad.b, flash * 0.3f);
    }

    // -------------------
    // Deadline Swarm
    // -------------------
    private Vector2 playerPos;
    private float invulnerable;
    private float spawnTimer;
    private float fireTimer;
    private int defeated;
    private int wavesDone;
    private float waveBanner;

    private void ResetSwarm()
    {
        ClearSwarm();
        playerPos = Vector2.zero;
        invulnerable = 0f;
        spawnTimer = 0.2f;
        fireTimer = FireInterval;
        defeated = 0;
        wavesDone = 0;
        waveBanner = 0f;
    }

    private IEnumerator RunSwarm(Func<bool> onHit)
    {
        Vector2 half = ArenaSize * 0.5f;
        for (float elapsed = 0f; elapsed < SwarmDuration; )
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += dt;
            float progress = Mathf.Clamp01(elapsed / SwarmDuration);

            // Gerak pemain di dalam arena.
            Vector2 move = ReadMove();
            if (move.sqrMagnitude > 1f) move.Normalize();
            playerPos += move * (ReadFocus() ? FocusSpeed : PlayerSpeed) * dt;
            playerPos.x = Mathf.Clamp(playerPos.x, -half.x + PlayerRadius, half.x - PlayerRadius);
            playerPos.y = Mathf.Clamp(playerPos.y, -half.y + PlayerRadius, half.y - PlayerRadius);
            invulnerable = Mathf.Max(0f, invulnerable - dt);

            // Kertas ujian muncul dari tepi arena, makin lama makin cepat dan rapat.
            float speedNow = Mathf.Lerp(FoeSpeedStart, FoeSpeedEnd, progress);
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                spawnTimer = Mathf.Lerp(SpawnIntervalStart, SpawnIntervalEnd, progress);
                SpawnFoe(half, speedNow, UnityEngine.Random.value < EliteChance);
            }

            // Gelombang serbuan: lingkaran kertas dari semua sisi sekaligus.
            if (WaveAt != null && wavesDone < WaveAt.Length && progress >= WaveAt[wavesDone])
            {
                wavesDone++;
                waveBanner = 0.9f;
                AudioDirector.Play("enemy_charge", 0.8f);
                float offset = UnityEngine.Random.value * Mathf.PI * 2f;
                for (int i = 0; i < WaveSize; i++)
                {
                    float angle = offset + i * Mathf.PI * 2f / WaveSize;
                    Vector2 dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    // Titik di luar tepi arena searah sudut itu.
                    float scale = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(dir.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(dir.y)));
                    SpawnFoeAt(dir * (scale + FoeRadius * 2f), speedNow * 0.85f, i % 4 == 0);
                }
            }

            waveBanner = Mathf.Max(0f, waveBanner - dt);
            centerText.text = waveBanner > 0f ? "INCOMING!" : string.Empty;
            centerText.color = Bad;

            // Tembakan otomatis ke nilai F terdekat.
            fireTimer -= dt;
            if (fireTimer <= 0f)
            {
                fireTimer = FireInterval;
                Mover target = NearestFoe(FireRange);
                if (target != null) SpawnBullet((target.position - playerPos).normalized);
            }

            foreach (Mover foe in foes)
            {
                if (!foe.alive) continue;
                foe.position += (playerPos - foe.position).normalized * foe.speed * dt;
                if (invulnerable <= 0f && (foe.position - playerPos).sqrMagnitude < Sq(PlayerRadius + FoeRadius))
                {
                    foe.alive = false;
                    invulnerable = HitInvulnerable;
                    if (!RegisterHit(onHit)) elapsed = SwarmDuration;
                }
            }

            foreach (Mover bullet in bullets)
            {
                if (!bullet.alive) continue;
                bullet.position += bullet.velocity * dt;
                if (Mathf.Abs(bullet.position.x) > half.x + 20f || Mathf.Abs(bullet.position.y) > half.y + 20f)
                {
                    bullet.alive = false;
                    continue;
                }

                foreach (Mover foe in foes)
                {
                    if (!foe.alive || (foe.position - bullet.position).sqrMagnitude > Sq(FoeRadius + BulletRadius)) continue;
                    bullet.alive = false;
                    foe.hp--;
                    foe.hurt = 0.12f;
                    if (foe.hp <= 0)
                    {
                        foe.alive = false;
                        defeated++;
                    }

                    break;
                }
            }

            Recycle(foes, foePool);
            Recycle(bullets, bulletPool);
            RenderSwarm(dt, SwarmDuration - elapsed);
            yield return null;
        }
    }

    private void SpawnFoe(Vector2 half, float speed, bool elite)
    {
        // Titik acak di salah satu dari empat sisi, sedikit di luar arena.
        int side = UnityEngine.Random.Range(0, 4);
        float along = UnityEngine.Random.value * 2f - 1f;
        Vector2 position =
            side == 0 ? new Vector2(along * half.x, half.y + FoeRadius) :
            side == 1 ? new Vector2(along * half.x, -half.y - FoeRadius) :
            side == 2 ? new Vector2(-half.x - FoeRadius, along * half.y) :
                        new Vector2(half.x + FoeRadius, along * half.y);
        SpawnFoeAt(position, speed, elite);
    }

    private void SpawnFoeAt(Vector2 position, float speed, bool elite)
    {
        RectTransform view = foePool.Count > 0 ? foePool.Pop() : MakeFoeView();
        view.gameObject.SetActive(true);
        Image image = view.GetComponent<Image>();
        Sprite sprite = elite && EliteFoeSprite != null ? EliteFoeSprite : FoeSprite;
        image.sprite = sprite != null ? sprite : roundSprite;
        image.preserveAspect = sprite != null;
        view.localScale = Vector3.one * (elite ? 1.2f : 1f);
        foes.Add(new Mover
        {
            position = position,
            speed = speed * UnityEngine.Random.Range(0.85f, 1.15f) * (elite ? EliteSpeedMultiplier : 1f),
            hp = elite ? 2 : 1,
            elite = elite,
            view = view,
            image = image
        });
    }

    private void SpawnBullet(Vector2 direction)
    {
        RectTransform view = bulletPool.Count > 0 ? bulletPool.Pop() : MakeBulletView();
        view.gameObject.SetActive(true);
        // Ujung api percikan menghadap arah terbang.
        view.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
        bullets.Add(new Mover { position = playerPos, velocity = direction * BulletSpeed, view = view });
    }

    private Mover NearestFoe(float range)
    {
        Mover best = null;
        float bestDistance = range * range;
        foreach (Mover foe in foes)
        {
            if (!foe.alive) continue;
            float d = (foe.position - playerPos).sqrMagnitude;
            if (d < bestDistance) { bestDistance = d; best = foe; }
        }

        return best;
    }

    private static void Recycle(List<Mover> movers, Stack<RectTransform> pool)
    {
        for (int i = movers.Count - 1; i >= 0; i--)
        {
            if (movers[i].alive) continue;
            movers[i].view.gameObject.SetActive(false);
            pool.Push(movers[i].view);
            movers.RemoveAt(i);
        }
    }

    private void ClearSwarm()
    {
        foreach (Mover foe in foes) foe.alive = false;
        foreach (Mover bullet in bullets) bullet.alive = false;
        Recycle(foes, foePool);
        Recycle(bullets, bulletPool);
    }

    private void RenderSwarm(float dt, float timeLeft)
    {
        statusText.text = $"Time {Mathf.CeilToInt(Mathf.Max(0f, timeLeft))}  ·  Defeated {defeated}  ·  <color=#E8746C>Hits {hits}</color>";
        player.anchoredPosition = playerPos;
        bool blink = invulnerable > 0f && Mathf.Repeat(invulnerable * 10f, 1f) < 0.5f;
        Color baseColor = PlayerSprite != null ? Color.white : new Color(1f, 0.95f, 0.8f);
        playerImage.color = new Color(baseColor.r, baseColor.g, baseColor.b, blink ? 0.35f : 1f);
        foreach (Mover foe in foes)
        {
            foe.view.anchoredPosition = foe.position;
            foe.hurt = Mathf.Max(0f, foe.hurt - dt);
            // Kertas tanpa sprite tetap merah tinta; elite tanpa sprite khusus diwarnai merah.
            // Elite selalu kemerahan supaya terbaca di tengah kerumunan.
            Color tint = foe.image.sprite == roundSprite ? Ink : foe.elite ? new Color(1f, 0.6f, 0.55f) : Color.white;
            // Kedip pucat sesaat ketika terkena percikan.
            foe.image.color = foe.hurt > 0f ? new Color(1f, 1f, 1f, 0.55f) : tint;
        }

        foreach (Mover bullet in bullets) bullet.view.anchoredPosition = bullet.position;
        FadeFlash(dt);
    }

    // Kertas ujian dengan nilai "F" merah besar di atasnya.
    private RectTransform MakeFoeView()
    {
        RectTransform view = NewImage("ExamPaper", arena, FoeSprite != null ? FoeSprite : roundSprite, Color.white, false);
        view.sizeDelta = Vector2.one * FoeRadius * 2.4f;
        TMP_Text letter = BattleLanternUI.MakeText("Grade", view, font, "F", 26, FontStyles.Bold, Ink);
        letter.alignment = TextAlignmentOptions.Center;
        Stretch(letter.rectTransform, 0f);
        letter.raycastTarget = false;
        letter.outlineWidth = 0.25f;
        letter.outlineColor = new Color32(255, 240, 220, 255);
        player.SetAsLastSibling();
        return view;
    }

    // Percikan api dari lentera (token_spark).
    private RectTransform MakeBulletView()
    {
        bool sprite = SparkSprite != null;
        RectTransform view = NewImage("Spark", arena, sprite ? SparkSprite : roundSprite, sprite ? Color.white : Gold, false);
        view.sizeDelta = sprite ? new Vector2(BulletRadius * 2.2f, BulletRadius * 3f) : Vector2.one * BulletRadius * 2f;
        view.GetComponent<Image>().preserveAspect = sprite;
        return view;
    }

    // -------------------
    // Pop Quiz
    // -------------------
    private int quizSpawned;
    private float quizSpawnTimer;
    private int quizCleared;

    private void ResetQuiz()
    {
        ClearQuiz();
        quizSpawned = 0;
        quizCleared = 0;
        quizSpawnTimer = 0f;
    }

    private IEnumerator RunQuiz(Func<bool> onHit)
    {
        bool stopped = false;
        Rect area = quizLayer.rect;
        float margin = QuizEdgeMargin + QuizTargetRadius;
        while (!stopped && (quizSpawned < QuizTargets || marks.Exists(m => (!m.resolved && !m.decoy) || m.fade > 0f)))
        {
            float dt = Time.unscaledDeltaTime;
            float progress = Mathf.Clamp01((float)quizSpawned / Mathf.Max(1, QuizTargets));

            // Makin lama makin rapat; sebagian kemunculan berupa bintang jebakan.
            quizSpawnTimer -= dt;
            if (quizSpawned < QuizTargets && quizSpawnTimer <= 0f)
            {
                quizSpawnTimer = Mathf.Lerp(QuizSpawnIntervalStart, QuizSpawnIntervalEnd, progress);
                bool decoy = quizSpawned > 1 && UnityEngine.Random.value < DecoyChance;
                SpawnMark(decoy, Mathf.Lerp(QuizTargetLifetimeStart, QuizTargetLifetimeEnd, progress));
            }

            // Klik: lembar tertua yang terkena kursor; bintang jebakan yang diklik = kena.
            if (ClickDown(out Vector2 screen) && ScreenToLayer(screen, out Vector2 local))
            {
                QuizMark best = null;
                foreach (QuizMark mark in marks)
                {
                    if (mark.resolved || (mark.position - local).sqrMagnitude > Sq(QuizTargetRadius * 1.1f)) continue;
                    if (best == null || mark.age > best.age) best = mark;
                }

                if (best != null)
                {
                    best.resolved = true;
                    best.cleared = !best.decoy;
                    best.fade = 0.35f;
                    if (best.decoy)
                    {
                        if (!RegisterHit(onHit)) stopped = true;
                    }
                    else
                    {
                        quizCleared++;
                        AudioDirector.PlayUi("ui_click");
                    }
                }
            }

            foreach (QuizMark mark in marks)
            {
                if (mark.resolved)
                {
                    mark.fade = Mathf.Max(0f, mark.fade - dt);
                    continue;
                }

                // Bergeser pelan dan memantul di tepi layar.
                mark.position += mark.drift * dt;
                if (mark.position.x < area.xMin + margin || mark.position.x > area.xMax - margin) mark.drift.x = -mark.drift.x;
                if (mark.position.y < area.yMin + margin || mark.position.y > area.yMax - margin) mark.drift.y = -mark.drift.y;
                mark.view.anchoredPosition = mark.position;

                mark.age += dt;
                if (mark.age >= mark.lifetime)
                {
                    mark.resolved = true;
                    mark.fade = mark.decoy ? 0.2f : 0.35f;
                    // Bintang jebakan yang dibiarkan hilang begitu saja (benar).
                    if (!mark.decoy && !RegisterHit(onHit)) stopped = true;
                }
            }

            RenderQuiz(dt);
            yield return null;
        }

        // Bintang jebakan yang tersisa tidak ikut tampil di layar hasil.
        foreach (QuizMark mark in marks)
        {
            if (!mark.resolved) mark.view.gameObject.SetActive(false);
        }
    }

    private void SpawnMark(bool decoy, float lifetime)
    {
        Rect area = quizLayer.rect;
        float margin = QuizEdgeMargin + QuizTargetRadius;
        Vector2 position = Vector2.zero;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            position = new Vector2(
                UnityEngine.Random.Range(area.xMin + margin, area.xMax - margin),
                UnityEngine.Random.Range(area.yMin + margin, area.yMax - margin));
            if (!marks.Exists(m => !m.resolved && (m.position - position).sqrMagnitude < Sq(QuizTargetRadius * 2.6f))) break;
        }

        RectTransform view = NewRect(decoy ? "GoldStar" : "QuizSheet", quizLayer);
        view.anchorMin = view.anchorMax = view.pivot = new Vector2(0.5f, 0.5f);
        view.anchoredPosition = position;
        view.sizeDelta = Vector2.one * QuizTargetRadius * 2f;

        // Alas gelap supaya ikon terbaca di atas battle, lalu ikon pixel art di tengah.
        Color baseColor = decoy ? new Color(0.25f, 0.2f, 0.05f, 0.85f) : new Color(0.22f, 0.04f, 0.05f, 0.85f);
        Image core = NewImage("Core", view, roundSprite, baseColor, false).GetComponent<Image>();
        Stretch(core.rectTransform, 0f);

        Sprite iconSprite = decoy ? DecoySprite : QuizSprite;
        Image icon = NewImage("Icon", view, iconSprite != null ? iconSprite : roundSprite,
            iconSprite != null ? (decoy ? Gold : Warm) : (decoy ? Gold : Ink), false).GetComponent<Image>();
        icon.preserveAspect = true;
        icon.rectTransform.sizeDelta = Vector2.one * QuizTargetRadius * 1.25f;
        if (iconSprite == null)
        {
            TMP_Text letter = BattleLanternUI.MakeText("Letter", view, font, decoy ? "A+" : "?", 34, FontStyles.Bold, Warm);
            letter.alignment = TextAlignmentOptions.Center;
            Stretch(letter.rectTransform, 0f);
            letter.raycastTarget = false;
        }

        RectTransform ring = NewImage("Ring", view, ringSprite, decoy ? Gold : Warm, false);
        ring.anchorMin = ring.anchorMax = ring.pivot = new Vector2(0.5f, 0.5f);
        ring.sizeDelta = Vector2.one * QuizTargetRadius * 2f;

        // Posisi dalam koordinat layer (pusat layer = 0,0) untuk cek klik.
        marks.Add(new QuizMark
        {
            position = position,
            drift = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(QuizDriftSpeed * 0.3f, QuizDriftSpeed),
            lifetime = lifetime,
            decoy = decoy,
            view = view,
            ring = ring,
            core = core,
            icon = icon,
            ringImage = ring.GetComponent<Image>()
        });
        if (!decoy) quizSpawned++;
    }

    private void RenderQuiz(float dt)
    {
        UpdateQuizStatus();
        foreach (QuizMark mark in marks)
        {
            if (!mark.resolved)
            {
                float k = Mathf.Clamp01(mark.age / mark.lifetime);
                if (mark.decoy)
                {
                    // Bintang jebakan: cincin emas berdenyut, tidak menyempit.
                    mark.ring.localScale = Vector3.one * (1.15f + 0.08f * Mathf.Sin(mark.age * 14f));
                    mark.ringImage.color = Gold;
                }
                else
                {
                    mark.ring.localScale = Vector3.one * Mathf.Lerp(2.4f, 1f, k);
                    mark.ringImage.color = Color.Lerp(Warm, Bad, k);
                }

                continue;
            }

            float t = mark.fade / 0.35f;
            bool wrong = !mark.cleared && !(mark.decoy && mark.age >= mark.lifetime);
            mark.view.localScale = Vector3.one * (mark.cleared ? 1f + (1f - t) * 0.5f : 1f);
            Color end = mark.cleared ? Good : wrong ? Bad : Muted;
            mark.core.color = new Color(end.r, end.g, end.b, t);
            mark.icon.color = new Color(mark.icon.color.r, mark.icon.color.g, mark.icon.color.b, t);
            mark.ringImage.color = new Color(1f, 1f, 1f, 0f);
            if (mark.fade <= 0f && mark.view.gameObject.activeSelf) mark.view.gameObject.SetActive(false);
        }

        FadeFlash(dt);
    }

    private void UpdateQuizStatus()
    {
        statusText.text = $"Sheets {quizSpawned}/{QuizTargets}  ·  Cleared {quizCleared}  ·  <color=#E8746C>Hits {hits}</color>";
    }

    private void ClearQuiz()
    {
        foreach (QuizMark mark in marks)
        {
            if (mark.view != null) Destroy(mark.view.gameObject);
        }

        marks.Clear();
    }

    private bool ScreenToLayer(Vector2 screen, out Vector2 local)
    {
        Canvas canvas = quizLayer.GetComponentInParent<Canvas>();
        Camera camera = canvas != null && canvas.rootCanvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.rootCanvas.worldCamera : null;
        return RectTransformUtility.ScreenPointToLocalPointInRectangle(quizLayer, screen, camera, out local);
    }

    // -------------------
    // Input
    // -------------------
    private static bool ClickDown(out Vector2 screen)
    {
#if ENABLE_INPUT_SYSTEM
        Mouse mouse = Mouse.current;
        if (mouse != null)
        {
            screen = mouse.position.ReadValue();
            return mouse.leftButton.wasPressedThisFrame;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        screen = Input.mousePosition;
        return Input.GetMouseButtonDown(0);
#else
        screen = Vector2.zero;
        return false;
#endif
    }

    private static Vector2 ReadMove()
    {
        Vector2 move = Vector2.zero;
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) move.x -= 1f;
            if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) move.x += 1f;
            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) move.y -= 1f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) move.y += 1f;
            return move;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) move.x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) move.x += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) move.y -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) move.y += 1f;
#endif
        return move;
    }

    private static bool ReadFocus()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            return keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
#else
        return false;
#endif
    }

    // -------------------
    // Bantuan UI
    // -------------------
    private static float Sq(float value) => value * value;

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0.5f);
        Image image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = raycast;
        return rect;
    }

    private static void Stretch(RectTransform rect, float padding)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(padding, padding);
        rect.offsetMax = new Vector2(-padding, -padding);
    }

    private static void AnchorTop(RectTransform rect, float y, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, y);
        rect.sizeDelta = size;
    }

    // Lingkaran (hole = 0) atau cincin (hole = jari-jari dalam relatif) dengan tepi halus.
    private static Sprite MakeCircle(int size, float hole)
    {
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float radius = size / 2f - 1f;
        float inner = radius * hole;
        Vector2 center = new Vector2(size / 2f, size / 2f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), center);
                float alpha = Mathf.Clamp01(radius - distance + 0.5f);
                if (hole > 0f) alpha *= Mathf.Clamp01(distance - inner + 0.5f);
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        return Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
    }
}

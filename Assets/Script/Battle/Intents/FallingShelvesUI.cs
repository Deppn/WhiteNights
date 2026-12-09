using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Minigame Falling Shelves di tengah pertarungan terakhir (proposal subbab
// 3.1.2.5.1, tampilan mengikuti Gambar 3.22): hindari rak dan berkas yang
// jatuh sampai waktu habis. Tiap benturan mengurangi HP semua yang masih
// berdiri (lewat callback BattleManager). Dibuat saat runtime oleh
// BattleUIController dengan gaya canvas battle yang ada.
[DisallowMultipleComponent]
public sealed class FallingShelvesUI : MonoBehaviour
{
    [SerializeField] private float IntroTime = 1.1f;
    [SerializeField] private float ResultHold = 1.1f;

    [SerializeField] private Color Warm = new Color(0.96f, 0.93f, 0.84f);
    [SerializeField] private Color Gold = new Color(1f, 0.82f, 0.4f);
    [SerializeField] private Color Muted = new Color(0.71f, 0.67f, 0.6f);
    [SerializeField] private Color Good = new Color(0.55f, 0.95f, 0.6f);
    [SerializeField] private Color Bad = new Color(1f, 0.47f, 0.42f);
    [SerializeField] private Color ShelfColor = new Color(0.5f, 0.34f, 0.2f);
    [SerializeField] private Color LetterColor = new Color(0.93f, 0.88f, 0.74f);

    private BattleUIController controller;
    private RectTransform root;
    private RectTransform arena;
    private RectTransform player;
    private Image playerImage;
    private Image hitFlash;
    private TMP_Text timerText;
    private TMP_Text hitsText;
    private TMP_Text centerText;
    private Sprite roundSprite;
    private readonly List<Image> pool = new List<Image>();
    private FallingShelvesSim sim;
    private float flash;

    public static FallingShelvesUI Active { get; private set; }

    public bool IsPlaying { get; private set; }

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
        TMP_FontAsset font = controller.turnLabelText != null ? controller.turnLabelText.font : null;
        Sprite panelSprite = BattleLanternUI.FindSprite(canvas, "ui_panel");
        Sprite slotSprite = BattleLanternUI.FindSprite(canvas, "ui_slot");
        Sprite glowSprite = BattleLanternUI.FindSprite(canvas, "ui_glow");
        roundSprite = BattleLanternUI.FindSprite(canvas, "ui_round_white") ?? CircleSprite();
        Sprite white = BattleLanternUI.WhiteSprite();

        // Latar gelap menutupi battle dan menahan klik.
        root = NewImage("FallingShelves", canvas, white, new Color(0f, 0f, 0f, 0.78f), true);
        root.anchorMin = Vector2.zero;
        root.anchorMax = Vector2.one;
        root.offsetMin = root.offsetMax = Vector2.zero;

        RectTransform window = NewImage("Window", root, panelSprite, Color.white, false);
        window.anchorMin = window.anchorMax = window.pivot = new Vector2(0.5f, 0.5f);
        window.anchoredPosition = new Vector2(0f, 60f);
        window.sizeDelta = new Vector2(1180f, 760f);

        // Isi jendela buram penuh (sprite panel agak transparan); bingkai tetap terlihat.
        RectTransform backing = NewImage("Backing", window, white, new Color(0.06f, 0.055f, 0.075f, 1f), false);
        Stretch(backing, 0f);
        backing.offsetMin = new Vector2(10f, 10f);
        backing.offsetMax = new Vector2(-10f, -10f);

        TMP_Text title = BattleLanternUI.MakeText("Title", window, font, "Falling Shelves", 40, FontStyles.Bold, Gold);
        title.alignment = TextAlignmentOptions.Center;
        title.characterSpacing = 6f;
        BattleLanternUI.Place(title.rectTransform, 300f, -22f, 580f, 50f);

        RectTransform timerBox = NewImage("TimerBox", window, slotSprite, Color.white, false);
        BattleLanternUI.Place(timerBox, 40f, -24f, 230f, 46f);
        timerText = BattleLanternUI.MakeText("Timer", timerBox, font, string.Empty, 22, FontStyles.Normal, Warm);
        Stretch(timerText.rectTransform, 16f);

        RectTransform hitsBox = NewImage("HitsBox", window, slotSprite, Color.white, false);
        BattleLanternUI.Place(hitsBox, 1180f - 40f - 290f, -24f, 290f, 46f);
        hitsText = BattleLanternUI.MakeText("Hits", hitsBox, font, string.Empty, 19, FontStyles.Normal, Warm);
        Stretch(hitsText.rectTransform, 16f);

        arena = NewImage("Arena", window, white, new Color(0.025f, 0.022f, 0.03f, 1f), false);
        arena.anchorMin = arena.anchorMax = arena.pivot = new Vector2(0.5f, 0.5f);
        arena.anchoredPosition = new Vector2(0f, 6f);
        arena.sizeDelta = new Vector2(FallingShelvesSim.ArenaWidth, FallingShelvesSim.ArenaHeight);
        arena.gameObject.AddComponent<RectMask2D>();

        RectTransform glow = NewImage("PlayerGlow", arena, glowSprite != null ? glowSprite : white,
            new Color(Gold.r, Gold.g, Gold.b, glowSprite != null ? 0.45f : 0.12f), false);
        glow.sizeDelta = new Vector2(96f, 96f);

        player = NewImage("Player", arena, roundSprite != null ? roundSprite : white, new Color(1f, 0.95f, 0.8f), false);
        player.sizeDelta = Vector2.one * FallingShelvesSim.PlayerRadius * 2f;
        playerImage = player.GetComponent<Image>();
        glow.SetParent(player, false);
        glow.anchoredPosition = Vector2.zero;
        glow.SetAsFirstSibling();

        hitFlash = NewImage("HitFlash", arena, white, new Color(Bad.r, Bad.g, Bad.b, 0f), false).GetComponent<Image>();
        Stretch(hitFlash.rectTransform, 0f);

        centerText = BattleLanternUI.MakeText("Center", arena, font, string.Empty, 44, FontStyles.Bold, Gold);
        centerText.alignment = TextAlignmentOptions.Center;
        Stretch(centerText.rectTransform, 0f);

        RectTransform hintBox = NewImage("HintBox", window, slotSprite, Color.white, false);
        hintBox.anchorMin = hintBox.anchorMax = hintBox.pivot = new Vector2(0.5f, 0f);
        hintBox.anchoredPosition = new Vector2(0f, 26f);
        hintBox.sizeDelta = new Vector2(760f, 46f);
        TMP_Text hint = BattleLanternUI.MakeText("Hint", hintBox, font,
            "Dodge until time runs out  ·  WASD / Arrows  ·  Shift: slow", 19, FontStyles.Normal, Muted);
        hint.alignment = TextAlignmentOptions.Center;
        Stretch(hint.rectTransform, 12f);

        root.gameObject.SetActive(false);
        MedievalUITheme.Apply(root.gameObject);
    }

    private static Sprite circle;

    // Lingkaran halus untuk cahaya lentera pemain (tidak semua canvas punya sprite bulat).
    private static Sprite CircleSprite()
    {
        if (circle != null)
        {
            return circle;
        }

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear };
        float radius = size / 2f - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(size / 2f, size / 2f));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance + 0.5f)));
            }
        }

        texture.Apply();
        circle = Sprite.Create(texture, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f));
        return circle;
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color, bool raycast)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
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
        rect.offsetMin = new Vector2(padding, 0f);
        rect.offsetMax = new Vector2(-padding, 0f);
    }

    // -------------------
    // Jalannya minigame
    // -------------------

    // onHit: dipanggil tiap benturan, mengembalikan false kalau seluruh tim
    // sudah ber-HP 0 (minigame berhenti). done: jumlah benturan.
    public IEnumerator Play(Func<bool> onHit, Action<int> done)
    {
        sim = new FallingShelvesSim(Environment.TickCount);
        IsPlaying = true;
        flash = 0f;
        root.gameObject.SetActive(true);
        root.SetAsLastSibling();

        centerText.text = "The shelves are collapsing!";
        centerText.color = Gold;
        for (float wait = IntroTime; wait > 0f; wait -= Time.unscaledDeltaTime)
        {
            Render(0f);
            yield return null;
        }

        centerText.text = string.Empty;

        while (!sim.Finished)
        {
            float dt = Time.unscaledDeltaTime;
            if (sim.Step(dt, ReadMove(), ReadFocus()))
            {
                flash = 1f;
                if (onHit != null && !onHit())
                {
                    sim.Stop();
                }
            }

            Render(dt);
            yield return null;
        }

        centerText.text = sim.Hits == 0 ? "Survived!" : "Hits: " + sim.Hits;
        centerText.color = sim.Hits == 0 ? Good : Bad;
        for (float wait = ResultHold; wait > 0f; wait -= Time.unscaledDeltaTime)
        {
            Render(Time.unscaledDeltaTime);
            yield return null;
        }

        root.gameObject.SetActive(false);
        IsPlaying = false;
        done?.Invoke(sim.Hits);
    }

    // Render pratinjau di editor: simulasi berjalan beberapa detik tanpa input.
    public void ShowPreview(int seed, float seconds, Vector2 playerMove)
    {
        sim = new FallingShelvesSim(seed);
        for (float t = 0f; t < seconds; t += 1f / 60f)
        {
            sim.Step(1f / 60f, playerMove, false);
        }

        root.gameObject.SetActive(true);
        root.SetAsLastSibling();
        centerText.text = string.Empty;
        flash = 0f;
        Render(0f);
    }

    private void Render(float dt)
    {
        timerText.text = $"Time  00:{Mathf.CeilToInt(sim.TimeLeft):00}";
        hitsText.text = $"Hits {sim.Hits}  ·  <color=#E8746C>-10% HP each</color>";

        player.anchoredPosition = sim.Player;
        bool blink = sim.Invulnerable > 0f && Mathf.Repeat(sim.Invulnerable * 10f, 1f) < 0.5f;
        playerImage.color = new Color(1f, 0.95f, 0.8f, blink ? 0.35f : 1f);

        flash = Mathf.Max(0f, flash - dt * 3f);
        hitFlash.color = new Color(Bad.r, Bad.g, Bad.b, flash * 0.35f);

        IReadOnlyList<FallingShelvesSim.Hazard> hazards = sim.Hazards;
        while (pool.Count < hazards.Count)
        {
            RectTransform rect = NewImage("Hazard" + pool.Count, arena, BattleLanternUI.WhiteSprite(), Color.white, false);
            rect.SetSiblingIndex(0);
            pool.Add(rect.GetComponent<Image>());
        }

        for (int i = 0; i < pool.Count; i++)
        {
            bool used = i < hazards.Count;
            pool[i].gameObject.SetActive(used);
            if (!used) continue;

            FallingShelvesSim.Hazard hazard = hazards[i];
            var rect = (RectTransform)pool[i].transform;
            rect.anchoredPosition = hazard.position;
            rect.sizeDelta = hazard.size;

            if (!hazard.Falling)
            {
                // Peringatan sebelum rak jatuh: berkedip merah di atas arena.
                float pulse = 0.25f + 0.35f * Mathf.Abs(Mathf.Sin(hazard.warning * 18f));
                pool[i].color = new Color(Bad.r, Bad.g, Bad.b, pulse);
            }
            else
            {
                pool[i].color = hazard.shelf ? ShelfColor : LetterColor;
            }
        }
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
}

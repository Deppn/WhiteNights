using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Panel QTE bertahan: muncul sebelum serangan musuh bertanda QTE mengenai
// sasaran. Berhasil = damage serangan itu -50% untuk semua hit dan sasaran.
// Dibuat saat runtime oleh BattleUIController dengan gaya canvas yang ada;
// BattleManager menjalankan Run() lalu memakai hasilnya.
[DisallowMultipleComponent]
public sealed class DefensiveQteUI : MonoBehaviour
{
    private const float LeadIn = 0.45f;
    private const float ResultHold = 0.6f;
    private const float BarWidth = 640f;
    private const float KeySize = 66f;
    private const int MaxKeys = 8;

    private static readonly Color Warm = new Color(0.96f, 0.93f, 0.84f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.4f);
    private static readonly Color Muted = new Color(0.71f, 0.67f, 0.6f);
    private static readonly Color Good = new Color(0.55f, 0.95f, 0.6f);
    private static readonly Color Bad = new Color(1f, 0.47f, 0.42f);
    private static readonly Color KeyIdle = new Color(0.16f, 0.17f, 0.24f, 0.95f);

    private BattleUIController controller;
    private RectTransform panel;
    private TMP_Text title;
    private TMP_Text hint;
    private RectTransform timingRoot;
    private RectTransform zone;
    private RectTransform marker;
    private TMP_Text timingKey;
    private RectTransform sequenceRoot;
    private readonly List<Image> keyBoxes = new List<Image>();
    private readonly List<TMP_Text> keyTexts = new List<TMP_Text>();
    private Image timerFill;
    private DefensiveQteSession session;
    private string successText;
    private string failText;
    private readonly System.Random random = new System.Random();

    public static DefensiveQteUI Active { get; private set; }

    public bool IsRunning { get; private set; }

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
        Sprite barBack = BattleLanternUI.FindSprite(canvas, "ui_bar_back");
        Sprite slot = BattleLanternUI.FindSprite(canvas, "ui_slot", "ui_chip_fill");
        Sprite white = BattleLanternUI.WhiteSprite();

        panel = NewImage("DefensiveQtePanel", canvas, panelSprite, Color.white);
        panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.5f);
        panel.pivot = new Vector2(0.5f, 0.5f);
        // Di bawah tengah, di atas HUD party, supaya musuh tetap terlihat.
        panel.anchoredPosition = new Vector2(0f, -270f);
        panel.sizeDelta = new Vector2(820f, 182f);

        title = BattleLanternUI.MakeText("Title", panel, font, string.Empty, 26, FontStyles.Bold, Gold);
        title.alignment = TextAlignmentOptions.Center;
        BattleLanternUI.Place(title.rectTransform, 30f, -16f, 760f, 34f);

        hint = BattleLanternUI.MakeText("Hint", panel, font, string.Empty, 19, FontStyles.Normal, Warm);
        hint.alignment = TextAlignmentOptions.Center;
        BattleLanternUI.Place(hint.rectTransform, 30f, -52f, 760f, 28f);

        // Timing: bar, area sasaran, penanda, dan tombol yang diminta.
        timingRoot = NewRect("Timing", panel);
        BattleLanternUI.Place(timingRoot, 0f, -88f, 820f, 80f);

        RectTransform bar = NewImage("Bar", timingRoot, barBack != null ? barBack : white, barBack != null ? Color.white : KeyIdle);
        BattleLanternUI.Place(bar, 90f, -26f, BarWidth, 30f);

        zone = NewImage("Zone", bar, white, new Color(Good.r, Good.g, Good.b, 0.75f));
        zone.anchorMin = new Vector2(0f, 0f);
        zone.anchorMax = new Vector2(0f, 1f);
        zone.pivot = new Vector2(0f, 0.5f);
        zone.offsetMin = new Vector2(0f, 3f);
        zone.offsetMax = new Vector2(0f, -3f);

        marker = NewImage("Marker", bar, white, Warm);
        marker.anchorMin = new Vector2(0f, 0.5f);
        marker.anchorMax = new Vector2(0f, 0.5f);
        marker.pivot = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = new Vector2(8f, 46f);

        RectTransform keyBox = NewImage("KeyBox", timingRoot, slot, Color.white);
        BattleLanternUI.Place(keyBox, 14f, -10f, 62f, 62f);
        timingKey = BattleLanternUI.MakeText("Key", keyBox, font, string.Empty, 34, FontStyles.Bold, Gold);
        Stretch(timingKey.rectTransform);
        timingKey.alignment = TextAlignmentOptions.Center;

        // Sequence: deretan tombol dan sisa waktu.
        sequenceRoot = NewRect("Sequence", panel);
        BattleLanternUI.Place(sequenceRoot, 0f, -84f, 820f, 94f);

        for (int i = 0; i < MaxKeys; i++)
        {
            RectTransform box = NewImage("Key" + i, sequenceRoot, slot, Color.white);
            box.sizeDelta = new Vector2(KeySize, KeySize);
            box.anchorMin = box.anchorMax = new Vector2(0.5f, 1f);
            box.pivot = new Vector2(0.5f, 1f);
            keyBoxes.Add(box.GetComponent<Image>());

            TMP_Text glyph = BattleLanternUI.MakeText("Glyph", box, font, string.Empty, 34, FontStyles.Bold, Warm);
            Stretch(glyph.rectTransform);
            glyph.alignment = TextAlignmentOptions.Center;
            keyTexts.Add(glyph);
        }

        RectTransform timerBack = NewImage("Timer", sequenceRoot, barBack != null ? barBack : white, barBack != null ? Color.white : KeyIdle);
        BattleLanternUI.Place(timerBack, 170f, -74f, 480f, 14f);
        RectTransform timer = NewImage("Fill", timerBack, white, Gold);
        Stretch(timer);
        timer.offsetMin = new Vector2(2f, 2f);
        timer.offsetMax = new Vector2(-2f, -2f);
        timerFill = timer.GetComponent<Image>();
        timerFill.type = Image.Type.Filled;
        timerFill.fillMethod = Image.FillMethod.Horizontal;

        panel.gameObject.SetActive(false);
        MedievalUITheme.Apply(panel.gameObject);
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        var rect = (RectTransform)go.transform;
        rect.SetParent(parent, false);
        return rect;
    }

    private static RectTransform NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rect = NewRect(name, parent);
        Image image = rect.gameObject.AddComponent<Image>();
        image.sprite = sprite;
        image.type = sprite != null && sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        image.color = color;
        image.raycastTarget = false;
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    // -------------------
    // Jalannya QTE
    // -------------------
    public IEnumerator Run(SkillData move, EnemyBattle attacker, Action<bool> done)
    {
        Begin(GuardTitle(move, attacker), new DefensiveQteSession(move.qteTemplate, move.qteLength, random),
            "Guarded!  Damage −50%", "Missed");
        yield return Play(done);
    }

    private static string GuardTitle(SkillData move, EnemyBattle attacker)
    {
        string who = attacker != null ? BattleUIController.ShortName(attacker.characterName) + ": " : string.Empty;
        return "Guard!  " + who + (move != null ? move.skillName : string.Empty);
    }

    private IEnumerator Play(Action<bool> done)
    {
        for (float wait = LeadIn; wait > 0f; wait -= Time.unscaledDeltaTime)
        {
            yield return null;
        }

        while (session.Result == QteResult.Running)
        {
            int direction = ReadDirection();
            if (direction >= 0)
            {
                session.Press(direction);
            }

            session.Tick(Time.unscaledDeltaTime);
            Refresh();
            yield return null;
        }

        bool success = session.Result == QteResult.Success;
        ShowResult(success);

        for (float wait = ResultHold; wait > 0f; wait -= Time.unscaledDeltaTime)
        {
            yield return null;
        }

        panel.gameObject.SetActive(false);
        IsRunning = false;
        done?.Invoke(success);
    }

    private void Begin(string titleText, DefensiveQteSession newSession, string success, string fail)
    {
        session = newSession;
        successText = success;
        failText = fail;
        IsRunning = true;

        title.text = titleText;
        hint.text = session.IsTiming
            ? $"Press {DefensiveQteSession.Glyph(session.Keys[0])} / {DefensiveQteSession.KeyName(session.Keys[0])} when the marker is in the zone"
            : "Press the keys in order (arrows or WASD)";
        hint.color = Warm;
        hint.fontStyle = FontStyles.Normal;

        timingRoot.gameObject.SetActive(session.IsTiming);
        sequenceRoot.gameObject.SetActive(!session.IsTiming);
        zone.anchoredPosition = new Vector2(session.ZoneStart * BarWidth, 0f);
        zone.sizeDelta = new Vector2(DefensiveQteSession.TimingZoneWidth * BarWidth, zone.sizeDelta.y);
        timingKey.text = DefensiveQteSession.Glyph(session.Keys[0]);

        float rowWidth = session.Keys.Count * KeySize + (session.Keys.Count - 1) * 14f;
        for (int i = 0; i < keyBoxes.Count; i++)
        {
            bool used = i < session.Keys.Count;
            keyBoxes[i].gameObject.SetActive(used);
            if (!used) continue;

            var rect = (RectTransform)keyBoxes[i].transform;
            rect.anchoredPosition = new Vector2(-rowWidth / 2f + KeySize / 2f + i * (KeySize + 14f), 0f);
            keyTexts[i].text = DefensiveQteSession.Glyph(session.Keys[i]);
        }

        panel.gameObject.SetActive(true);
        panel.SetAsLastSibling();
        Refresh();
    }

    private void Refresh()
    {
        if (session == null)
        {
            return;
        }

        marker.anchoredPosition = new Vector2(session.Marker * BarWidth, 0f);
        bool inZone = session.Marker >= session.ZoneStart && session.Marker <= session.ZoneEnd;
        marker.GetComponent<Image>().color = inZone ? Good : Warm;
        timerFill.fillAmount = session.TimeLeft01;

        for (int i = 0; i < session.Keys.Count && i < keyBoxes.Count; i++)
        {
            bool done = i < session.Index;
            bool current = i == session.Index && session.Result == QteResult.Running;
            bool failed = i == session.Index && session.Result == QteResult.Fail;
            // Kotak tetap bergaya panel; warna dan ukuran tombol yang berubah.
            keyTexts[i].color = failed ? Bad : done ? Good : current ? Gold : Muted;
            keyBoxes[i].transform.localScale = Vector3.one * (current || failed ? 1.12f : 1f);
        }
    }

    private void ShowResult(bool success)
    {
        Refresh();
        // Hasil menggantikan petunjuk.
        hint.text = success ? successText : failText;
        hint.color = success ? Good : Bad;
        hint.fontStyle = FontStyles.Bold;
    }

    // Render pratinjau di editor: keadaan QTE di tengah jalan (tanpa input).
    public void ShowPreview(SkillData move, EnemyBattle attacker, float elapsed, int keysPressed, int seed)
    {
        var preview = new DefensiveQteSession(move.qteTemplate, move.qteLength, new System.Random(seed));
        Begin(GuardTitle(move, attacker), preview, string.Empty, string.Empty);

        for (int i = 0; i < keysPressed && i < preview.Keys.Count - 1; i++)
        {
            preview.Press(preview.Keys[i]);
        }

        preview.Tick(elapsed);
        Refresh();
    }

    private static int ReadDirection()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        if (keyboard != null)
        {
            if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) return 0;
            if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) return 1;
            if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) return 2;
            if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) return 3;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) return 0;
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) return 1;
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) return 2;
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) return 3;
#endif
        return -1;
    }
}

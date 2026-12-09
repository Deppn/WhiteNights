using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Pengatur tombol F untuk semua benda interaktif. Dulu tiap benda membaca F sendiri,
/// jadi bila dua trigger bertumpuk (mis. NPC di samping item atau meja minigame),
/// keduanya jalan bersamaan. Sekarang benda yang pemainnya dalam jangkauan memanggil
/// <see cref="Pressed"/> (setelah cek jangkauan) alih-alih membaca F:
/// - satu kandidat: langsung jalan (satu frame kemudian, tidak terasa);
/// - dua atau lebih: muncul menu kecil untuk memilih salah satu
///   (W/S atau panah, angka 1-4, klik; F/Enter memilih, Esc batal).
/// </summary>
public sealed class InteractionChoice : MonoBehaviour
{
    private struct Candidate
    {
        public Component owner;
        public string label;
    }

    private static InteractionChoice runner;
    private static readonly List<Candidate> pending = new List<Candidate>();
    private static int pendingFrame = -1;
    private static Component forced;
    private static int forcedFrom = -1;
    private static int consumedFrame = -1;

    private readonly List<Candidate> options = new List<Candidate>();
    private readonly List<Image> rows = new List<Image>();
    private GameObject canvasObject;
    private RectTransform list;
    private int selected;
    private bool open;
    private int openedFrame;
    private PlayerWalk frozenWalker;

    private static int closedFrame = -1;

    /// <summary>Menu pilihan sedang tampil, atau baru ditutup frame ini (Esc tidak ikut membuka menu Pause).</summary>
    public static bool IsOpen => runner != null && runner.open;

    public static bool BlocksEscape => IsOpen || closedFrame == Time.frameCount;

    /// <summary>
    /// Dipanggil benda interaktif setiap frame setelah ia memastikan pemain dalam jangkauan.
    /// True satu kali saat benda ini yang dipilih (langsung bila sendirian, atau lewat menu).
    /// </summary>
    public static bool Pressed(Component owner, string prompt = null, string subject = null)
    {
        if (owner == null) return false;
        int frame = Time.frameCount;

        if (forced == owner && frame >= forcedFrom && frame <= forcedFrom + 3)
        {
            forced = null;
            return true;
        }

        if (IsOpen || frame == consumedFrame || !InteractKeyDown()) return false;

        // F tidak memulai interaksi baru saat minigame, dialog, menu lain, cutscene,
        // atau pindah scene sedang berjalan (mis. bicara dengan NPC di tengah minigame).
        if (GameUiState.BlocksField) return false;

        if (pendingFrame != frame)
        {
            pending.Clear();
            pendingFrame = frame;
        }

        foreach (Candidate candidate in pending)
            if (candidate.owner == owner) return false;

        pending.Add(new Candidate { owner = owner, label = Label(owner, prompt, subject) });
        EnsureRunner();
        return false;
    }

    // "[F] Talk" + "Nesta" -> "Talk: Nesta".
    private static string Label(Component owner, string prompt, string subject)
    {
        string text = string.IsNullOrWhiteSpace(prompt) ? string.Empty : prompt.Replace("[F]", string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text)) text = "Interact";
        if (!string.IsNullOrWhiteSpace(subject) && !text.Contains(subject)) text += ": " + subject.Trim();
        return text;
    }

    private static string Pretty(Component owner)
    {
        string name = owner.gameObject.name;
        foreach (string prefix in new[] { "MG_", "Pickup_", "Puzzle_", "NPC_", "Quest_" })
            if (name.StartsWith(prefix)) name = name.Substring(prefix.Length);
        var text = new System.Text.StringBuilder();
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i] == '_' ? ' ' : name[i];
            if (i > 0 && char.IsUpper(c) && char.IsLower(name[i - 1])) text.Append(' ');
            text.Append(c);
        }

        return text.ToString().Trim();
    }

    private static void EnsureRunner()
    {
        if (runner != null) return;
        var go = new GameObject("[InteractionChoice]");
        DontDestroyOnLoad(go);
        runner = go.AddComponent<InteractionChoice>();
    }

    private void OnEnable() => SceneManager.sceneLoaded += OnSceneLoaded;

    private void OnDisable() => SceneManager.sceneLoaded -= OnSceneLoaded;

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        Close();
        pending.Clear();
        forced = null;
    }

    private void LateUpdate()
    {
        if (pendingFrame != Time.frameCount || pending.Count == 0) return;
        var found = new List<Candidate>();
        foreach (Candidate candidate in pending)
            if (candidate.owner != null) found.Add(candidate);
        pending.Clear();

        if (found.Count == 1)
        {
            Choose(found[0].owner);
            return;
        }

        if (found.Count > 1) Open(found);
    }

    private static void Choose(Component owner)
    {
        forced = owner;
        forcedFrom = Time.frameCount + 1;
    }

    // -------------------
    // Menu
    // -------------------
    private void Open(List<Candidate> found)
    {
        options.Clear();
        // Label sama (mis. dua "Talk"): tambahkan nama bendanya.
        foreach (Candidate candidate in found)
        {
            Candidate entry = candidate;
            if (found.FindAll(other => other.label == candidate.label).Count > 1) entry.label += " (" + Pretty(candidate.owner) + ")";
            options.Add(entry);
        }

        if (options.Count > 4) options.RemoveRange(4, options.Count - 4);
        Build();
        selected = 0;
        Highlight();
        open = true;
        openedFrame = Time.frameCount;
        if (GameHUD.Instance != null) GameHUD.Instance.ClearPrompt();

        frozenWalker = FindAnyObjectByType<PlayerWalk>();
        if (frozenWalker != null && frozenWalker.enabled)
        {
            frozenWalker.enabled = false;
            if (frozenWalker.animator != null) frozenWalker.animator.SetFloat("Speed", 0f);
        }
        else frozenWalker = null;
    }

    private void Close()
    {
        if (!open) return;
        open = false;
        closedFrame = Time.frameCount;
        if (canvasObject != null) canvasObject.SetActive(false);
        if (frozenWalker != null) frozenWalker.enabled = true;
        frozenWalker = null;
    }

    private void Update()
    {
        if (!open) return;
        // Pilihan yang hilang (benda dihancurkan) ditutup saja.
        if (options.Exists(o => o.owner == null)) { Close(); return; }
        if (Time.frameCount == openedFrame) return;

        if (Down(true)) Move(-1);
        if (Down(false)) Move(1);
        for (int i = 0; i < options.Count; i++)
            if (NumberDown(i + 1)) { selected = i; Confirm(); return; }
        if (InteractKeyDown() || EnterDown()) { Confirm(); return; }
        if (CancelDown()) Close();
    }

    private void Move(int step)
    {
        selected = (selected + step + options.Count) % options.Count;
        Highlight();
    }

    private void Confirm()
    {
        Component owner = options[selected].owner;
        consumedFrame = Time.frameCount;
        Close();
        Choose(owner);
    }

    private void Highlight()
    {
        MedievalUITheme theme = MedievalUITheme.Current;
        for (int i = 0; i < rows.Count; i++)
        {
            bool on = i == selected;
            Sprite sprite = theme != null ? theme.Get(on ? "ui_plate_lit" : "ui_plate") : null;
            rows[i].sprite = sprite;
            rows[i].color = sprite != null ? Color.white : (on ? new Color(0.45f, 0.36f, 0.2f, 0.95f) : new Color(0.16f, 0.13f, 0.1f, 0.92f));
            var text = rows[i].GetComponentInChildren<TextMeshProUGUI>();
            if (text != null) text.color = on ? MedievalUITheme.Gold : MedievalUITheme.Parchment;
        }
    }

    private void Build()
    {
        MedievalUITheme theme = MedievalUITheme.Current;
        if (canvasObject == null)
        {
            canvasObject = new GameObject("InteractionChoiceCanvas");
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450;
            var scaler = canvasObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObject.AddComponent<GraphicRaycaster>();

            var panel = new GameObject("Panel", typeof(RectTransform), typeof(Image)).GetComponent<RectTransform>();
            panel.SetParent(canvasObject.transform, false);
            panel.anchorMin = panel.anchorMax = new Vector2(0.5f, 0.3f);
            panel.pivot = new Vector2(0.5f, 0.5f);
            var panelImage = panel.GetComponent<Image>();
            Sprite panelSprite = theme != null ? theme.Get("ui_panel") : null;
            panelImage.sprite = panelSprite;
            panelImage.type = Image.Type.Sliced;
            panelImage.color = panelSprite != null ? Color.white : new Color(0.08f, 0.06f, 0.05f, 0.95f);

            Text(panel, "Title", "Choose an action", 30f, new Vector2(0f, -28f), MedievalUITheme.Gold, theme != null ? theme.headingFont : null);
            Text(panel, "Hint", "W/S or 1-4  ·  F / Enter to choose  ·  Esc to cancel", 20f, new Vector2(0f, 0f), new Color(0.85f, 0.78f, 0.6f), theme != null ? theme.bodyFont : null, true);

            list = new GameObject("Options", typeof(RectTransform)).GetComponent<RectTransform>();
            list.SetParent(panel, false);
            list.anchorMin = list.anchorMax = new Vector2(0.5f, 1f);
            list.pivot = new Vector2(0.5f, 1f);
            list.anchoredPosition = new Vector2(0f, -62f);
        }

        canvasObject.SetActive(true);
        foreach (Image row in rows) if (row != null) Destroy(row.gameObject);
        rows.Clear();

        const float rowHeight = 58f, width = 560f;
        for (int i = 0; i < options.Count; i++)
        {
            int index = i;
            var row = new GameObject("Option_" + i, typeof(RectTransform), typeof(Image), typeof(Button)).GetComponent<RectTransform>();
            row.SetParent(list, false);
            row.anchorMin = row.anchorMax = new Vector2(0.5f, 1f);
            row.pivot = new Vector2(0.5f, 1f);
            row.sizeDelta = new Vector2(width - 40f, rowHeight - 8f);
            row.anchoredPosition = new Vector2(0f, -i * rowHeight);
            var image = row.GetComponent<Image>();
            image.type = Image.Type.Sliced;
            var button = row.GetComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.onClick.AddListener(() => { selected = index; Confirm(); });
            var hover = row.gameObject.AddComponent<UnityEngine.EventSystems.EventTrigger>();
            var enter = new UnityEngine.EventSystems.EventTrigger.Entry { eventID = UnityEngine.EventSystems.EventTriggerType.PointerEnter };
            enter.callback.AddListener(_ => { selected = index; Highlight(); });
            hover.triggers.Add(enter);
            var label = Text(row, "Label", $"{i + 1}   {options[i].label}", 26f, Vector2.zero, MedievalUITheme.Parchment, theme != null ? theme.bodyFont : null);
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = new Vector2(22f, 0f);
            label.rectTransform.offsetMax = new Vector2(-22f, 0f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            rows.Add(image);
        }

        var panelRect = (RectTransform)list.parent;
        panelRect.sizeDelta = new Vector2(width, 62f + options.Count * rowHeight + 46f);
    }

    private static TextMeshProUGUI Text(RectTransform parent, string name, string value, float size, Vector2 position, Color color, TMP_FontAsset font, bool bottom = false)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.anchorMin = new Vector2(0f, bottom ? 0f : 1f);
        text.rectTransform.anchorMax = new Vector2(1f, bottom ? 0f : 1f);
        text.rectTransform.pivot = new Vector2(0.5f, bottom ? 0f : 1f);
        text.rectTransform.sizeDelta = new Vector2(0f, size + 12f);
        text.rectTransform.anchoredPosition = position + (bottom ? new Vector2(0f, 14f) : Vector2.zero);
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        text.raycastTarget = false;
        return text;
    }

    // -------------------
    // Input
    // -------------------
    private static bool InteractKeyDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F)) return true;
#endif
        return false;
    }

    private static bool Down(bool up)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null && (up ? k.wKey.wasPressedThisFrame || k.upArrowKey.wasPressedThisFrame : k.sKey.wasPressedThisFrame || k.downArrowKey.wasPressedThisFrame))
            return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (up ? Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) : Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow))
            return true;
#endif
        return false;
    }

    private static bool NumberDown(int number)
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k != null)
        {
            switch (number)
            {
                case 1: if (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame) return true; break;
                case 2: if (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame) return true; break;
                case 3: if (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame) return true; break;
                case 4: if (k.digit4Key.wasPressedThisFrame || k.numpad4Key.wasPressedThisFrame) return true; break;
            }
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Alpha0 + number)) return true;
#endif
        return false;
    }

    private static bool EnterDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && (Keyboard.current.enterKey.wasPressedThisFrame || Keyboard.current.numpadEnterKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Return)) return true;
#endif
        return false;
    }

    private static bool CancelDown()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }
}

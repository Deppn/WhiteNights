using System;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tutorial dasar di awal permainan (Village Day, Day 1): jalan, lari, melihat
/// sekeliling, zoom, kursor, interaksi, dan menu. Satu petunjuk di bawah layar;
/// lanjut otomatis begitu pemain mencoba (atau setelah beberapa detik untuk
/// langkah opsional). Berhenti selama cutscene/dialog/menu. Sekali per New Game.
/// Dibuat otomatis (tanpa objek di scene) dan bertahan antar-scene.
/// </summary>
public sealed class FieldTutorial : MonoBehaviour
{
    private sealed class Step
    {
        public string text;
        public float skipAfter; // 0 = tunggu sampai dicoba
        public Func<FieldTutorial, bool> done;
    }

    private static FieldTutorial instance;
    private Step[] steps;
    private int index;
    private float stepTime;
    private float praiseUntil;
    private Vector3 lastPosition;
    private float moved, runTime, lastYaw, turned;
    private PlayerWalk walk;
    private GameObject panel;
    private TMP_Text label, counter;

    private string DoneKey => "FieldTutorial_Done_" + QuestManager.Generation;

    /// <summary>New Game / Select Day tanpa menutup game: tutorial mulai lagi dari langkah pertama.</summary>
    public static void ResetForNewGame()
    {
        if (instance == null) return;
        instance.index = 0;
        instance.stepTime = 0f;
        instance.praiseUntil = 0f;
        instance.moved = instance.runTime = instance.turned = 0f;
        instance.walk = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("FieldTutorial");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FieldTutorial>();
    }

    private void Awake()
    {
        steps = new[]
        {
            new Step { text = "Use <b>W A S D</b> to walk.", done = t => t.moved > 2.5f },
            new Step { text = "Hold <b>Shift</b> while walking to run.", skipAfter = 8f, done = t => t.runTime > 0.6f },
            new Step { text = GameSettings.MouseLook ? "Move the <b>mouse</b> to look around." : "Hold the <b>right mouse button</b> and drag to look around.", done = t => t.turned > 60f },
            new Step { text = "Scroll the <b>mouse wheel</b> to zoom the camera in and out.", skipAfter = 8f, done = t => Scrolled() },
            new Step { text = "Hold <b>Alt</b> to show the cursor when you need to click.", skipAfter = 8f, done = t => Held(Key.Alt) },
            new Step { text = "When <b>[F]</b> appears, press <b>F</b> to talk to people or use things.", skipAfter = 10f, done = t => Held(Key.F) },
            new Step { text = "<b>J</b> opens the Journal, <b>Tab</b> your Bag, <b>Esc</b> the Menu.", skipAfter = 10f, done = t => Held(Key.J) || Held(Key.Tab) || Held(Key.Esc) },
            new Step { text = "That's all. Follow the objective at the top right.", skipAfter = 4f, done = t => false }
        };
        Build();
    }

    private void Update()
    {
        bool active = SceneManager.GetActiveScene().name == "Village Day" && StoryProgressManager.CurrentStage == 0 &&
                      PlayerPrefs.GetInt(DoneKey, 0) == 0 && index < steps.Length;
        if (!active) { panel.SetActive(false); return; }

        if (walk == null || !walk.gameObject.activeInHierarchy)
        {
            walk = FindAnyObjectByType<PlayerWalk>();
            if (walk != null) lastPosition = walk.transform.position;
        }

        // Berhenti selama cutscene, dialog, menu, atau pindah scene.
        bool canPlay = walk != null && walk.enabled && walk.gameObject.activeInHierarchy && Time.timeScale > 0f &&
                       !StoryCutsceneDirector.IsAnyCutscenePlaying && TownNPC.ActiveConversation == null && !ScenePortal.IsAnyTravelInProgress;
        panel.SetActive(canPlay || Time.unscaledTime < praiseUntil);
        if (!canPlay) { if (walk != null) lastPosition = walk.transform.position; return; }

        Track();
        stepTime += Time.deltaTime;
        Step step = steps[index];
        label.text = Time.unscaledTime < praiseUntil ? "<color=#FFDB71>Nice!</color>" : step.text;
        counter.text = index < steps.Length - 1 ? $"TUTORIAL  {index + 1} / {steps.Length - 1}" : "TUTORIAL";
        if (Time.unscaledTime < praiseUntil) return;

        if (step.done(this) || (step.skipAfter > 0f && stepTime >= step.skipAfter))
        {
            bool praised = step.skipAfter <= 0f || stepTime < step.skipAfter;
            index++;
            stepTime = 0f;
            if (praised && index < steps.Length) praiseUntil = Time.unscaledTime + 0.8f;
            if (index >= steps.Length)
            {
                PlayerPrefs.SetInt(DoneKey, 1);
                PlayerPrefs.Save();
            }
        }
    }

    // Jarak jalan, lama berlari, dan putaran kamera sejak langkah dimulai.
    private void Track()
    {
        Vector3 position = walk.transform.position;
        float step = Vector3.Distance(new Vector3(position.x, 0f, position.z), new Vector3(lastPosition.x, 0f, lastPosition.z));
        lastPosition = position;
        if (index == 0) moved += step;
        if (index == 1 && step > 0.001f && Held(Key.Shift)) runTime += Time.deltaTime;

        Camera camera = Camera.main;
        if (camera != null)
        {
            float yaw = camera.transform.eulerAngles.y;
            if (index == 2) turned += Mathf.Abs(Mathf.DeltaAngle(lastYaw, yaw));
            lastYaw = yaw;
        }
    }

    private enum Key { Alt, F, J, Tab, Esc, Shift }

    private static bool Held(Key key)
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null)
        {
            switch (key)
            {
                case Key.Alt: return keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
                case Key.F: return keyboard.fKey.isPressed;
                case Key.J: return keyboard.jKey.isPressed;
                case Key.Tab: return keyboard.tabKey.isPressed;
                case Key.Esc: return keyboard.escapeKey.isPressed;
                case Key.Shift: return keyboard.leftShiftKey.isPressed || keyboard.rightShiftKey.isPressed;
            }
        }
#endif
        switch (key)
        {
            case Key.Alt: return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            case Key.F: return Input.GetKey(KeyCode.F);
            case Key.J: return Input.GetKey(KeyCode.J);
            case Key.Tab: return Input.GetKey(KeyCode.Tab);
            case Key.Esc: return Input.GetKey(KeyCode.Escape);
            default: return Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
        }
    }

    private static bool Scrolled()
    {
#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse != null) return Mathf.Abs(mouse.scroll.ReadValue().y) > 0.01f;
#endif
        return Mathf.Abs(Input.mouseScrollDelta.y) > 0.01f;
    }

    private void Build()
    {
        var canvasObject = new GameObject("FieldTutorialCanvas", typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        panel = new GameObject("TutorialHint", typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)panel.transform;
        rect.SetParent(canvasObject.transform, false);
        // Tengah bawah, di atas bilah tombol HUD.
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = new Vector2(0f, 130f);
        rect.sizeDelta = new Vector2(820f, 112f);
        Image back = panel.GetComponent<Image>();
        back.raycastTarget = false;
        Sprite sprite = MedievalUITheme.Resolve("ui_tooltip");
        if (sprite != null) MedievalUITheme.SetImage(back, sprite);
        else back.color = new Color(0.1f, 0.08f, 0.06f, 0.92f);

        counter = Text("TutorialHeader", rect, 18f, MedievalUITheme.Gold, new Vector2(0f, 30f), new Vector2(760f, 28f));
        label = Text("Hint", rect, 28f, MedievalUITheme.Parchment, new Vector2(0f, -12f), new Vector2(760f, 56f));
        panel.SetActive(false);
    }

    private static TMP_Text Text(string name, RectTransform parent, float size, Color color, Vector2 position, Vector2 box)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.rectTransform.SetParent(parent, false);
        text.rectTransform.anchoredPosition = position;
        text.rectTransform.sizeDelta = box;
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

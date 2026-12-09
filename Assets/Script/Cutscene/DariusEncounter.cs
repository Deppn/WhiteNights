using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[System.Serializable]
public sealed class DariusLine
{
    public string speaker;
    [TextArea(1, 3)] public string text;

    public DariusLine(string speaker, string text)
    {
        this.speaker = speaker;
        this.text = text;
    }
}

/// <summary>
/// Bos rahasia Darius di scene Easter. Pemain tiba lewat lingkaran di Dungeon 1.2
/// (SecretBossGate): Darius menyapa, battle dimulai, lalu setelah HP-nya habis
/// Darius mengalah (bukan kalah) dan pemain dikembalikan ke Vault dengan cahaya putih.
/// Semua dialog dan pengaturan bisa diubah di Inspector.
/// </summary>
public sealed class DariusEncounter : MonoBehaviour
{
    private const string YieldedKey = "SecretBoss_DariusYielded";
    private const string ReturnSceneKey = "SecretBoss_ReturnScene";
    private const string ReturnSpawnKey = "SecretBoss_ReturnSpawn";

    [Header("Battle")]
    public BattleEncounterData encounter;
    public string battleScene = "Battle";
    [Tooltip("Id battle ini; dipakai untuk tahu bahwa battle sudah dimenangkan.")]
    public string battleTriggerId = "Secret_Darius";

    [Header("Kembali (bila tidak lewat lingkaran)")]
    public string defaultReturnScene = "Dungeon 1.2";
    public string defaultReturnSpawnId = "Dungeon1_2_FromEaster";

    [Header("Waktu")]
    [Tooltip("Jeda setelah pemain sampai di dekat Darius sebelum Darius bicara (detik).")]
    [Min(0f)] public float talkDelay = 0.3f;

    [Tooltip("Dialog dimulai saat pemain berjalan sedekat ini ke Darius (meter).")]
    [Min(0.5f)] public float talkDistance = 2.2f;

    [Header("Dialog saat tiba di ruangan")]
    public DariusLine[] arrivalLines =
    {
        new DariusLine("Wren", "Wait... how did we end up here?"),
        new DariusLine("Corin", "This isn't the Vault anymore. It looks like some kind of arcade."),
        new DariusLine("Ivo", "Someone is standing over there. Let's go and ask.")
    };

    [Header("Dialog sebelum battle")]
    public DariusLine[] introLines =
    {
        new DariusLine("Darius", "Well, well. Ivo, Wren, Corin. You found the circle I hid in the Vault."),
        new DariusLine("Wren", "Who are you? And why does this room look like an arcade?"),
        new DariusLine("Darius", "Darius. I teach game development. Every minigame you played this week was tested in this room."),
        new DariusLine("Corin", "So you're the one who made the drums that hard."),
        new DariusLine("Darius", "Consider this your final exam. No intents. No warnings. Just keep up with the hammer."),
        new DariusLine("Ivo", "Lamp up, everyone!")
    };

    [Header("Dialog setelah battle (Darius mengalah)")]
    public DariusLine[] yieldLines =
    {
        new DariusLine("Darius", "Alright, alright. I yield."),
        new DariusLine("Darius", "Not because you beat me. My hands are just tired from grading."),
        new DariusLine("Wren", "That sounded a lot like losing."),
        new DariusLine("Darius", "It's called mercy. You pass. Now go, before I ask for another revision.")
    };

    [Header("Setelah Darius mengalah")]
    [Tooltip("Komponen minigame di ruangan ini yang baru bisa dimainkan setelah Darius mengalah.")]
    public Behaviour[] lockedUntilYield;

    [Tooltip("Prompt untuk kembali ke Vault lewat Darius.")]
    public string returnPrompt = "Return to the Vault";

    [Tooltip("Jarak bicara dengan Darius untuk kembali (meter).")]
    [Min(0.5f)] public float interactDistance = 1.8f;

    [Header("Sprite")]
    [Tooltip("Sprite Darius saat mengalah (mis. menghadap depan, diam). Boleh kosong.")]
    public Sprite yieldSprite;

    public static bool HasYielded => PlayerPrefs.GetInt(YieldedKey, 0) == 1;

    /// <summary>Darius sedang menahan gerak pemain (dialog atau menunggu battle).</summary>
    public static bool HoldsPlayer { get; private set; }

    public static void SetReturnPoint(string scene, string spawnId)
    {
        PlayerPrefs.SetString(ReturnSceneKey, scene ?? string.Empty);
        PlayerPrefs.SetString(ReturnSpawnKey, spawnId ?? string.Empty);
        PlayerPrefs.Save();
    }

    private GameObject fallbackPanel;
    private TMP_Text fallbackSpeaker;
    private TMP_Text fallbackText;

    private bool busy;
    private bool promptShown;

    private void Start()
    {
        SetMinigamesUnlocked(HasYielded);

        if (HasYielded)
        {
            ShowYieldPose();
            return;
        }

        if (BattleState.IsTriggerCleared(battleTriggerId)) StartCoroutine(AfterBattle());
        else StartCoroutine(BeforeBattle());
    }

    private void OnDestroy()
    {
        HoldsPlayer = false;
    }

    private IEnumerator BeforeBattle()
    {
        busy = true;
        HoldsPlayer = true;
        yield return WaitForScreen();

        // Baru tiba: party bingung berada di mana.
        WhiteGlareTravel.SetPlayerControl(false);
        yield return PlayLines(arrivalLines);
        HoldsPlayer = false;
        WhiteGlareTravel.SetPlayerControl(true);

        // Pemain berjalan sendiri; dialog Darius mulai saat sudah dekat.
        while (!PlayerIsNear(talkDistance)) yield return null;

        HoldsPlayer = true;
        WhiteGlareTravel.SetPlayerControl(false);
        FacePlayer();

        yield return PlayLines(introLines);

        Transform player = FindPlayer();
        Vector3 position = player != null ? player.position : transform.position + transform.forward * 2f;
        Quaternion rotation = player != null ? player.rotation : Quaternion.identity;

        // Gerak dinyalakan lagi sebelum battle: battle mencatat keadaan PlayerWalk lalu
        // memulihkannya, jadi bila masih terkunci pemain tidak bisa bergerak setelah
        // Retreat ke desa atau Retry.
        HoldsPlayer = false;
        WhiteGlareTravel.SetPlayerControl(true);
        BattleState.BeginBattle(battleScene, battleTriggerId, position, rotation, encounter, BattleAdvantage.Normal, false, 0);
    }

    private IEnumerator AfterBattle()
    {
        busy = true;
        HoldsPlayer = true;
        ShowYieldPose();
        yield return WaitForScreen();
        WhiteGlareTravel.SetPlayerControl(false);
        FacePlayer();

        yield return PlayLines(yieldLines);

        PlayerPrefs.SetInt(YieldedKey, 1);
        PlayerPrefs.Save();

        // Continue setelah ini membawa pemain kembali ke Vault, bukan ke ruang Darius.
        ReturnPoint(out string scene, out string spawn);
        if (GameProgressManager.Instance != null) GameProgressManager.Instance.SaveDestination(scene, spawn);

        // Ruangan bebas dijelajahi: minigame terbuka, bicara dengan Darius untuk pulang.
        SetMinigamesUnlocked(true);
        HoldsPlayer = false;
        WhiteGlareTravel.SetPlayerControl(true);
        busy = false;
    }

    private void Update()
    {
        if (busy || !HasYielded || WhiteGlareTravel.IsTraveling) return;

        if (!PlayerIsNear(interactDistance) || StoryCutsceneDirector.IsAnyCutscenePlaying)
        {
            ClearPrompt();
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt("[F] " + returnPrompt);
            promptShown = true;
        }

        if (InteractionChoice.Pressed(this, returnPrompt, "Darius"))
        {
            ClearPrompt();
            busy = true;
            ReturnPoint(out string scene, out string spawn);
            if (!WhiteGlareTravel.Go(scene, spawn)) busy = false;
        }
    }

    private void ClearPrompt()
    {
        if (!promptShown) return;
        if (GameHUD.Instance != null) GameHUD.Instance.ClearPrompt();
        promptShown = false;
    }

    private void ReturnPoint(out string scene, out string spawn)
    {
        scene = PlayerPrefs.GetString(ReturnSceneKey, string.Empty);
        spawn = PlayerPrefs.GetString(ReturnSpawnKey, string.Empty);
        if (string.IsNullOrWhiteSpace(scene)) { scene = defaultReturnScene; spawn = defaultReturnSpawnId; }
    }

    private void SetMinigamesUnlocked(bool unlocked)
    {
        if (lockedUntilYield == null) return;
        foreach (Behaviour minigame in lockedUntilYield)
        {
            if (minigame != null) minigame.enabled = unlocked;
        }
    }

    private static IEnumerator WaitForScreen()
    {
        while (WhiteGlareTravel.IsTraveling ||
               (SceneFadeController.Instance != null && SceneFadeController.Instance.IsCovering) ||
               ScenePortal.IsAnyTravelInProgress)
        {
            yield return null;
        }
    }

    private IEnumerator PlayLines(DariusLine[] lines)
    {
        yield return new WaitForSeconds(talkDelay);
        if (lines == null) yield break;

        foreach (DariusLine line in lines)
        {
            if (line == null || string.IsNullOrWhiteSpace(line.text)) continue;

            Show(line.speaker, line.text);
            yield return null;
            while (!AdvancePressed()) yield return null;

            CutsceneSubtitlePresenter presenter = CutsceneSubtitlePresenter.Instance;
            if (presenter != null && presenter.IsTyping)
            {
                presenter.CompleteCurrentLine();
                yield return null;
                while (!AdvancePressed()) yield return null;
            }

            yield return null;
        }

        Hide();
    }

    private void Show(string speaker, string text)
    {
        CutsceneSubtitlePresenter presenter = CutsceneSubtitlePresenter.Instance;
        if (presenter != null)
        {
            presenter.ShowLine(speaker, text);
            return;
        }

        EnsureFallbackPanel();
        fallbackPanel.SetActive(true);
        fallbackSpeaker.text = speaker;
        fallbackText.text = text;
    }

    private void Hide()
    {
        if (CutsceneSubtitlePresenter.Instance != null) CutsceneSubtitlePresenter.Instance.HideLine();
        if (fallbackPanel != null) fallbackPanel.SetActive(false);
    }

    // Panel dialog cadangan bila scene tidak punya CutsceneSubtitlePresenter.
    private void EnsureFallbackPanel()
    {
        if (fallbackPanel != null) return;

        var canvasObject = new GameObject("DariusDialogue", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);

        fallbackPanel = new GameObject("Panel", typeof(RectTransform), typeof(Image));
        fallbackPanel.transform.SetParent(canvasObject.transform, false);
        var rect = (RectTransform)fallbackPanel.transform;
        rect.anchorMin = new Vector2(0.15f, 0.04f);
        rect.anchorMax = new Vector2(0.85f, 0.26f);
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        fallbackPanel.GetComponent<Image>().color = new Color(0.06f, 0.06f, 0.1f, 0.9f);

        fallbackSpeaker = NewText("Speaker", fallbackPanel.transform, 34f, MedievalUITheme.Gold, new Vector2(0f, 0.7f), Vector2.one);
        fallbackText = NewText("Text", fallbackPanel.transform, 30f, MedievalUITheme.Parchment, Vector2.zero, new Vector2(1f, 0.72f));
    }

    private static TMP_Text NewText(string name, Transform parent, float size, Color color, Vector2 min, Vector2 max)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rect = (RectTransform)go.transform;
        rect.anchorMin = min;
        rect.anchorMax = max;
        rect.offsetMin = new Vector2(36f, 12f);
        rect.offsetMax = new Vector2(-36f, -12f);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.fontSize = size;
        text.color = color;
        text.textWrappingMode = TextWrappingModes.Normal;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static bool AdvancePressed()
    {
#if ENABLE_INPUT_SYSTEM
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.fKey.wasPressedThisFrame)) return true;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame) return true;
        return false;
#else
        return Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.F) || Input.GetMouseButtonDown(0);
#endif
    }

    private void ShowYieldPose()
    {
        if (yieldSprite == null) return;
        SpriteFrameLoop loop = GetComponentInChildren<SpriteFrameLoop>();
        if (loop != null) loop.enabled = false;
        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null) sprite.sprite = yieldSprite;
    }

    private void FacePlayer()
    {
        Transform player = FindPlayer();
        if (player == null) return;

        Vector3 toDarius = transform.position - player.position;
        toDarius.y = 0f;
        if (toDarius.sqrMagnitude > 0.01f) player.rotation = Quaternion.LookRotation(toDarius);
    }

    private bool PlayerIsNear(float distance)
    {
        Transform player = FindPlayer();
        if (player == null) return false;

        Vector3 offset = player.position - transform.position;
        offset.y = 0f;
        return offset.sqrMagnitude <= distance * distance;
    }

    private static Transform FindPlayer()
    {
        PlayerWalk walk = FindAnyObjectByType<PlayerWalk>(FindObjectsInactive.Include);
        return walk != null ? walk.transform : null;
    }
}

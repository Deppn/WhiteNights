using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Kursor gaya Genshin di field: saat berjalan bebas kursor dikunci dan
/// disembunyikan, gerakan mouse langsung memutar kamera. Tahan Alt untuk
/// memunculkan kursor. Kursor otomatis muncul lagi saat cutscene, dialog,
/// minigame, inventory, jurnal, menu pause, battle, dan main menu.
/// Dibuat otomatis (tanpa objek di scene) dan bertahan antar-scene.
/// </summary>
[DefaultExecutionOrder(-500)]
public sealed class FieldCursor : MonoBehaviour
{
    public static bool IsLocked { get; private set; }

    // Frame saat kursor terakhir dikunci. Penguncian memindahkan kursor ke tengah
    // layar, dan gerakan mouse beberapa frame pertama ikut membawa lompatan itu.
    private static int lockedFrame = -100;

    /// <summary>Mouse-look boleh membaca gerakan mouse (kursor terkunci, lompatan penguncian sudah lewat).</summary>
    public static bool LookReady => IsLocked && Time.frameCount > lockedFrame + 2;

    /// <summary>
    /// Loading, layar hitam, atau pindah scene (penempatan di spawn terjadi saat layar
    /// masih hitam): kamera tidak menerima input, supaya sudut kamera (dan cutscene
    /// saat tiba) tetap sudut awal scene.
    /// </summary>
    public static bool InTransition =>
        ScenePortal.IsAnyTravelInProgress ||
        MainMenuController.IsTransitioning ||
        (SceneFadeController.Instance != null && SceneFadeController.Instance.IsCovering);

    private static FieldCursor instance;
    private PlayerWalk walk;
    private float nextWalkSearch;
    private Texture2D customCursor;
    private bool cursorApplied;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("FieldCursor");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<FieldCursor>();
    }

    private void Awake()
    {
        // Kursor menu dari pack Wenrexa Magic Crystal (diimpor sebagai tipe Cursor).
        customCursor = Resources.Load<Texture2D>("UI/Cursor_Menu");
    }

    private void LateUpdate()
    {
        bool lockIt = ShouldLock();
        if (lockIt != IsLocked || Cursor.lockState != (lockIt ? CursorLockMode.Locked : CursorLockMode.None))
        {
            if (lockIt && !IsLocked) lockedFrame = Time.frameCount;
            IsLocked = lockIt;
            Cursor.lockState = lockIt ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !lockIt;
        }

        if (!cursorApplied && customCursor != null)
        {
            Cursor.SetCursor(customCursor, new Vector2(4f, 4f), CursorMode.Auto);
            cursorApplied = true;
        }
    }

    private void OnApplicationFocus(bool focused)
    {
        if (!focused)
        {
            IsLocked = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    private bool ShouldLock()
    {
        if (!Application.isFocused || !GameSettings.FreeCamera || !GameSettings.MouseLook) return false;
        if (AltHeld()) return false;

        string scene = SceneManager.GetActiveScene().name;
        if (scene == "Mainmenu" || scene == "Battle") return false;
        if (Time.timeScale <= 0f || BattleState.battleStarting || EndingCredits.IsRolling) return false;
        if (StoryCutsceneDirector.IsAnyCutscenePlaying || FieldStrike.IsBlockedByGame()) return false;
        // Menu yang diklik dengan mouse: pilihan lantai saat naik tangga Vault, menu interaksi F, jurnal, pause.
        if (FloorChoiceMenu.IsOpen || InteractionChoice.IsOpen || QuestJournal.IsOpen || PauseMenu.IsOpen) return false;

        OctopathCamera camera = OctopathCamera.Instance;
        if (camera == null || !camera.IsFree) return false;

        if ((walk == null || !walk.gameObject.activeInHierarchy) && Time.unscaledTime >= nextWalkSearch)
        {
            nextWalkSearch = Time.unscaledTime + 0.5f;
            walk = FindAnyObjectByType<PlayerWalk>();
        }

        return walk != null && walk.enabled && walk.gameObject.activeInHierarchy;
    }

    private static bool AltHeld()
    {
#if ENABLE_INPUT_SYSTEM
        var keyboard = UnityEngine.InputSystem.Keyboard.current;
        if (keyboard != null) return keyboard.leftAltKey.isPressed || keyboard.rightAltKey.isPressed;
#endif
        return Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
    }
}

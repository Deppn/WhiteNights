using System;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum InteractionMode
{
    Interact = 0,
    Inspect = 1
}

// Singleton global, mem-bootstrap diri sendiri -- tidak perlu ditaruh
// manual di scene atau prefab manapun. Scroll mouse (arah mana pun)
// menukar mode Interact <-> Inspect, mirip tombol E "interact/inspect"
// di Genshin Impact.
[DefaultExecutionOrder(-100)]
public sealed class InteractionModeController : MonoBehaviour
{
    public static InteractionModeController Instance { get; private set; }

    public static event Action<InteractionMode> ModeChanged;

    [Tooltip(
        "Minimum nilai scroll dalam satu frame supaya dianggap input " +
        "ganti mode, bukan noise kecil dari mouse."
    )]
    [Min(0.01f)]
    [SerializeField]
    private float scrollThreshold = 0.05f;

    public InteractionMode CurrentMode { get; private set; } =
        InteractionMode.Interact;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
        {
            return;
        }

        GameObject managerObject =
            new GameObject(nameof(InteractionModeController));

        managerObject.AddComponent<InteractionModeController>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (IsUIBlocking())
        {
            return;
        }

        float scroll = ReadScrollDelta();

        if (Mathf.Abs(scroll) >= scrollThreshold)
        {
            ToggleMode();
        }
    }

    public void ToggleMode()
    {
        SetMode(
            CurrentMode == InteractionMode.Interact
                ? InteractionMode.Inspect
                : InteractionMode.Interact
        );
    }

    public void SetMode(InteractionMode mode)
    {
        if (CurrentMode == mode)
        {
            return;
        }

        CurrentMode = mode;
        ModeChanged?.Invoke(mode);
    }

    // Dipakai bersama oleh InteractionModeController sendiri (supaya
    // scroll tidak ikut menukar mode saat menu terbuka) dan InspectableObject
    // (supaya prompt/teks amati tidak muncul di tengah cutscene/menu lain).
    public static bool IsUIBlocking()
    {
        if (
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen
        )
        {
            return true;
        }

        if (
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            return true;
        }

        if (StoryCutsceneDirector.IsAnyCutscenePlaying)
        {
            return true;
        }

        if (ProgressiveNPCDialogue.ActiveConversation != null)
        {
            return true;
        }

        return false;
    }

    private float ReadScrollDelta()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null)
        {
            return Mouse.current.scroll.ReadValue().y;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetAxis("Mouse ScrollWheel") * 100f;
#else
        return 0f;
#endif
    }
}

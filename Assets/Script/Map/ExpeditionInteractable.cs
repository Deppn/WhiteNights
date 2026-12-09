using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Dasar titik interaksi alur ekspedisi (tujuan dungeon, api unggun, kasur):
/// prompt [F] saat MC berada dalam radius, dan diam selama cutscene, dialog,
/// atau inventory terbuka.
/// </summary>
public abstract class ExpeditionInteractable : MonoBehaviour
{
    [Min(0.3f)]
    public float radius = 1.5f;

    private bool promptShown;

    /// <summary>Teks prompt saat ini. Kosong = tidak ada prompt.</summary>
    protected abstract string CurrentPrompt { get; }

    /// <summary>False: prompt tetap tampil sebagai info, tetapi F diabaikan.</summary>
    protected virtual bool CanUse => true;

    protected abstract void Use();

    protected virtual void Update()
    {
        if (IsBlocked() || !PlayerInRange())
        {
            ClearPrompt();
            return;
        }

        string prompt = CurrentPrompt;

        if (string.IsNullOrWhiteSpace(prompt))
        {
            ClearPrompt();
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(prompt);
            promptShown = true;
        }

        if (CanUse && InteractionChoice.Pressed(this, prompt))
        {
            ClearPrompt();
            Use();
        }
    }

    protected virtual void OnDisable()
    {
        ClearPrompt();
    }

    protected static bool IsBlocked()
    {
        return
            StoryCutsceneDirector.IsAnyCutscenePlaying ||
            ScenePortal.IsAnyTravelInProgress ||
            PartyDepartureInteraction.Active != null ||
            TownNPC.ActiveConversation != null ||
            NPCDialogueInteractable.ActiveConversation != null ||
            (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen);
    }

    protected bool PlayerInRange()
    {
        Transform body = PlayerBody();

        if (body == null)
        {
            return false;
        }

        Vector3 offset = body.position - transform.position;

        if (Mathf.Abs(offset.y) > 2.5f)
        {
            return false;
        }

        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius;
    }

    /// <summary>
    /// Posisi yang terlihat di layar. Rig menggerakkan root Player, tetapi
    /// sprite MC berada di child yang bergeser dari root tersebut.
    /// </summary>
    protected static Transform PlayerBody()
    {
        Transform root = PersistentPlayerRig.Instance != null
            ? PersistentPlayerRig.Instance.PlayerTransform
            : null;

        PlayerWalk walk = root != null
            ? root.GetComponentInChildren<PlayerWalk>(true)
            : Object.FindAnyObjectByType<PlayerWalk>();

        if (walk != null && walk.spriteRenderer != null)
        {
            return walk.spriteRenderer.transform;
        }

        return root != null ? root : walk != null ? walk.transform : null;
    }

    protected void ClearPrompt()
    {
        if (promptShown && GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }

        promptShown = false;
    }

    protected static void Notify(string message)
    {
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(message);
        }
        else
        {
            Debug.Log("[Expedition] " + message);
        }
    }

    private static bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F))
        {
            return true;
        }
#endif
        return false;
    }

#if UNITY_EDITOR
    protected virtual void OnDrawGizmosSelected()
    {
        UnityEditor.Handles.color = new Color(1f, 0.75f, 0.3f, 0.9f);
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, radius);
    }
#endif
}

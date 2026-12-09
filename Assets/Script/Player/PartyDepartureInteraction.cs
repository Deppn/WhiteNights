using UnityEngine;
using UnityEngine.Events;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>Only Confirm starts following. Cancel leaves the party in town.</summary>
public sealed class PartyDepartureInteraction : MonoBehaviour
{
    public static PartyDepartureInteraction Active { get; private set; }
    public Transform interactionPoint;
    [Min(0.5f)] public float interactionRadius = 2f;
    public GameObject confirmationPanel;
    [Tooltip("Opsional: cutscene ajakan yang harus selesai sebelum berangkat.")]
    public StoryCutsceneDirector requiredCutscene;
    [Header("Tujuan Setelah Konfirmasi")]
    [Tooltip("Scene yang langsung dimuat setelah Confirm. Kosongkan bila On Confirmed sudah memanggil ScenePortal/cutscene sendiri, supaya tidak pindah dua kali.")]
    public string destinationScene = "Forest";
    [Tooltip("Spawn ID (SceneSpawnPoint) di scene tujuan.")]
    public string destinationSpawnId = "Forest_FromVillage";
    public UnityEvent onConfirmed = new UnityEvent();
    private PlayerWalk walker;
    private bool restoreWalk, promptShown, satchelOpen;
    private int openedFrame;
    private void Awake() { if (confirmationPanel != null) confirmationPanel.SetActive(false); }
    private void Update()
    {
        if (Active == this)
        {
            if (!satchelOpen && Time.frameCount > openedFrame && CancelPressed()) Cancel();
            return;
        }
        if (Active != null || StoryCutsceneDirector.IsAnyCutscenePlaying || TownNPC.ActiveConversation != null || NPCDialogueInteractable.ActiveConversation != null) { ClearPrompt(); return; }
        // One trip per day: after departing or coming home the cart/gate stays closed until tomorrow.
        if (ExpeditionFlow.Phase != ExpeditionPhase.Town) { ClearPrompt(); return; }
        if (walker == null) walker = FindAnyObjectByType<PlayerWalk>();
        var player = PersistentPlayerRig.Instance != null ? PersistentPlayerRig.Instance.PlayerTransform : walker != null ? walker.transform : null;
        var point = interactionPoint != null ? interactionPoint : transform;
        if (player == null || walker == null || !walker.enabled || Vector3.Distance(player.position, point.position) > interactionRadius) { ClearPrompt(); return; }
        if (requiredCutscene != null && !requiredCutscene.IsCompleted) { ClearPrompt(); return; }
        if (GameHUD.Instance != null) { GameHUD.Instance.SetPrompt("[F] Prepare to leave"); promptShown = true; }
        if (InteractionChoice.Pressed(this, "[F] Prepare to leave")) OpenConfirmation();
    }
    public void OpenConfirmation()
    {
        if (Active != null || StoryCutsceneDirector.IsAnyCutscenePlaying || ExpeditionFlow.Phase != ExpeditionPhase.Town || (requiredCutscene != null && !requiredCutscene.IsCompleted)) return;
        if (confirmationPanel == null) { Debug.LogError("[Party] Panel konfirmasi belum terpasang. Gunakan Party Builder.", this); return; }
        if (walker == null) walker = FindAnyObjectByType<PlayerWalk>();
        restoreWalk = walker != null && walker.enabled;
        if (walker != null)
        {
            walker.enabled = false;
            if (walker.animator != null) walker.animator.SetFloat("Speed", 0f);
        }
        Active = this; openedFrame = Time.frameCount; ClearPrompt(); confirmationPanel.SetActive(true);
    }
    public void Confirm()
    {
        if (Active != this || satchelOpen) return;

        // Lanternworks: kalau charm yang dimiliki lebih dari 3, pilih dulu
        // isi Lantern Satchel untuk malam ini. Kalau <= 3, semuanya dibawa.
        if (Lanternworks.NeedsSatchelChoice)
        {
            satchelOpen = true;
            if (confirmationPanel != null) confirmationPanel.SetActive(false);
            LanternSatchelPanel.Open(
                () => { satchelOpen = false; Depart(); },
                () => { satchelOpen = false; if (confirmationPanel != null) confirmationPanel.SetActive(true); }
            );
            return;
        }

        Lanternworks.EnsureSatchel();
        Depart();
    }

    private void Depart()
    {
        if (Active != this) return;
        var party = PartyTravelController.EnsureExists();
        if (party == null || !party.ConfirmDeparture()) { Debug.LogError("[Party] Bangun sistem party melalui Tools/Party/Party Builder.", this); return; }
        ExpeditionFlow.Depart();
        if (!string.IsNullOrWhiteSpace(destinationScene)) ScenePortal.TravelTo(destinationScene, destinationSpawnId, null, this);
        Close(); onConfirmed?.Invoke();
    }
    public void Cancel() { if (Active == this) Close(); }
    private void Close()
    {
        if (confirmationPanel != null) confirmationPanel.SetActive(false);
        if (walker != null && restoreWalk) walker.enabled = true;
        restoreWalk = false; if (Active == this) Active = null;
    }
    private void OnDisable() { if (Active == this) Close(); ClearPrompt(); }
    private void ClearPrompt() { if (promptShown && GameHUD.Instance != null) GameHUD.Instance.ClearPrompt(); promptShown = false; }
    private static bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F)) return true;
#endif
        return false;
    }
    private static bool CancelPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }
#if UNITY_EDITOR
    private void OnDrawGizmosSelected() { UnityEditor.Handles.color = Color.cyan; UnityEditor.Handles.DrawWireDisc(interactionPoint != null ? interactionPoint.position : transform.position, Vector3.up, interactionRadius); }
#endif
}

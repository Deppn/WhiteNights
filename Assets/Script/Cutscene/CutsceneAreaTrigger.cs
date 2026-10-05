using System.Collections.Generic;
using UnityEngine;

/// <summary>Starts an eligible cutscene once per visit to this area.</summary>
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class CutsceneAreaTrigger : MonoBehaviour
{
    public StoryCutsceneDirector director;
    private readonly HashSet<Collider> players = new HashSet<Collider>();
    private bool attempted;

    private void Reset() => Configure();
    private void Awake() => Configure();
    private void Configure()
    {
        GetComponent<BoxCollider>().isTrigger = true;
        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
    }
    private static bool IsPlayer(Collider other) =>
        other.GetComponentInParent<PlayerWalk>() != null ||
        other.GetComponentInParent<PersistentPlayerRig>() != null;

    private void OnTriggerEnter(Collider other)
    {
        if (!IsPlayer(other)) return;
        players.Add(other);
        TryPlay();
    }
    private void OnTriggerStay(Collider other)
    {
        if (!IsPlayer(other)) return;
        players.Add(other);
        TryPlay();
    }
    private void OnTriggerExit(Collider other)
    {
        players.Remove(other);
        if (players.Count == 0) attempted = false;
    }
    private void OnDisable() { players.Clear(); attempted = false; }
    public void TryPlay()
    {
        if (!isActiveAndEnabled || attempted || director == null || !director.isActiveAndEnabled ||
            !director.CanPlayNow || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            TownNPC.ActiveConversation != null || NPCDialogueInteractable.ActiveConversation != null ||
            ProgressiveNPCDialogue.ActiveConversation != null || PartyDepartureInteraction.Active != null ||
            (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen) ||
            (ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen)) return;
        attempted = true;
        director.PlayCutscene();
    }
}

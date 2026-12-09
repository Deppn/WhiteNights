using System.Collections.Generic;
using UnityEngine;

/// <summary>Starts an eligible cutscene once per visit to this area.</summary>
/// Pemain yang muncul sudah di dalam kotak (spawn, teleport) tidak selalu memicu
/// OnTriggerEnter, dan OnTriggerStay berhenti saat pemain diam. Karena itu kotak juga
/// diperiksa berkala; percobaan dianggap selesai hanya bila cutscene benar-benar mulai,
/// jadi pemblokir sesaat (layar memuat, popup, cutscene lain) tidak menggagalkannya.
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class CutsceneAreaTrigger : MonoBehaviour
{
    private const float PollInterval = 0.25f;

    public StoryCutsceneDirector director;
    private readonly HashSet<Collider> players = new HashSet<Collider>();
    private readonly Collider[] overlap = new Collider[16];
    private BoxCollider box;
    private bool attempted;
    private float nextPoll;

    private void Reset() => Configure();
    private void Awake() => Configure();
    private void Configure()
    {
        box = GetComponent<BoxCollider>();
        box.isTrigger = true;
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

    private void Update()
    {
        if (attempted || director == null || Time.unscaledTime < nextPoll) return;
        nextPoll = Time.unscaledTime + PollInterval;
        if (PlayerInside()) TryPlay();
    }

    private bool PlayerInside()
    {
        players.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
        if (players.Count > 0) return true;
        if (box == null) box = GetComponent<BoxCollider>();
        Vector3 center = transform.TransformPoint(box.center);
        Vector3 half = Vector3.Scale(box.size, transform.lossyScale) * 0.5f;
        int count = Physics.OverlapBoxNonAlloc(center, half, overlap, transform.rotation, Physics.AllLayers, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
        {
            if (overlap[i] != null && IsPlayer(overlap[i]))
            {
                players.Add(overlap[i]);
                return true;
            }
        }
        return false;
    }

    public void TryPlay()
    {
        if (!isActiveAndEnabled || attempted || director == null || !director.isActiveAndEnabled ||
            !director.CanPlayNow || StoryCutsceneDirector.IsAnyCutscenePlaying || FieldCursor.InTransition ||
            TownNPC.ActiveConversation != null || NPCDialogueInteractable.ActiveConversation != null ||
            ProgressiveNPCDialogue.ActiveConversation != null || PartyDepartureInteraction.Active != null ||
            (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen) ||
            (ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen)) return;
        director.PlayCutscene();
        // Dianggap selesai hanya bila cutscene benar-benar berjalan (atau menunggu popup);
        // selain itu dicoba lagi pada pemeriksaan berikutnya.
        attempted = director.IsPlaying || StoryCutsceneDirector.IsAnyCutscenePlaying;
    }
}

using System.Collections;
using UnityEngine;

/// <summary>
/// Wren/Corin yang sudah ditaruh di scene (mis. di Forest dekat gerobak). Saat party
/// tiba lewat titik spawn tertentu, versi ini yang terlihat dan dipakai cutscene
/// kedatangan; setelah cutscene selesai, versi perjalanan mengambil alih dari tempat
/// ini lalu berjalan menyusul ke belakang MC. Di kedatangan lain versi ini disembunyikan.
/// </summary>
[RequireComponent(typeof(StoryNPCActor))]
public sealed class PartyArrivalStandIn : MonoBehaviour
{
    public StoryCutsceneActorSlot slot = StoryCutsceneActorSlot.FemaleFriend;

    [Tooltip("Hanya dipakai bila pemain masuk scene lewat Spawn Id ini (kosong = semua kedatangan).")]
    public string arrivalSpawnId = "Forest_FromVillage";

    [Tooltip("Bila tidak ada cutscene yang mulai dalam waktu ini (detik), pendamping langsung ikut MC.")]
    [Min(0f)] public float waitForCutscene = 3f;

    private StoryNPCActor actor;

    private IEnumerator Start()
    {
        actor = GetComponent<StoryNPCActor>();
        PartyTravelController party = PartyTravelController.Instance;

        // Belum ikut perjalanan: biarkan berdiri seperti NPC biasa.
        if (party == null || !party.IsMember(slot)) yield break;

        PersistentPlayerRig rig = PersistentPlayerRig.Instance;
        string arrival = rig != null ? rig.LastArrivalSpawnId : string.Empty;
        if (!string.IsNullOrWhiteSpace(arrivalSpawnId) && arrival != arrivalSpawnId.Trim())
        {
            // Pendamping datang bersama MC; versi scene tidak boleh kembar.
            actor.HideActor();
            yield break;
        }

        party.RegisterStandIn(slot, actor);

        for (float t = 0f; t < waitForCutscene && !StoryCutsceneDirector.IsAnyCutscenePlaying; t += Time.deltaTime)
        {
            yield return null;
        }

        while (StoryCutsceneDirector.IsAnyCutscenePlaying) yield return null;

        party.ReleaseStandIn(slot);
    }
}

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Menyiapkan posisi aktor sebelum cutscene berikutnya: layar memudar ke
/// hitam, MC dan pendamping/NPC dipindah ke titik awal, cutscene diputar,
/// lalu layar terang lagi. Dipakai rangkaian ending Village Night supaya
/// tidak ada perjalanan jauh antaradegan (aktor tidak bisa tersangkut).
/// Play On Start: dipakai adegan pertama setelah scene dimuat (tanpa fade,
/// karena perpindahan scene sudah memudar sendiri).
/// If Already Played: kalau cutscene berikutnya sudah pernah selesai (mis.
/// pemain keluar di tengah ending lalu Continue), langsung lanjut ke tahap
/// berikutnya supaya rangkaian tidak buntu.
/// </summary>
[DisallowMultipleComponent]
public sealed class CutsceneStage : MonoBehaviour
{
    [System.Serializable]
    public sealed class Placement
    {
        public StoryCutsceneActorSlot actor = StoryCutsceneActorSlot.SceneNPC;
        [Tooltip("Untuk SceneNPC: id NPC (mis. halm, mara).")]
        public string npcId;
        public Transform point;
    }

    public StoryCutsceneDirector next;
    public bool playOnStart;
    public Transform playerPoint;
    public List<Placement> actors = new List<Placement>();
    public UnityEvent ifAlreadyPlayed = new UnityEvent();
    [Tooltip("Sisi kamera saat aktor ditempatkan (Keep = tidak diubah), supaya kamera tidak mulai di balik tembok/pohon.")]
    public CutsceneCameraSide cameraSide = CutsceneCameraSide.Keep;

    [Header("Fade")]
    public bool fade = true;
    [Min(0f)] public float fadeOut = 0.8f;
    [Min(0f)] public float hold = 0.4f;
    [Min(0f)] public float fadeIn = 0.9f;

    private bool running;

    private void Start()
    {
        if (playOnStart) StartCoroutine(Routine(false));
    }

    public void Play()
    {
        if (!running) StartCoroutine(Routine(fade));
    }

    private IEnumerator Routine(bool useFade)
    {
        running = true;

        if (next != null && StoryCutsceneDirector.HasCompletedId(next.CutsceneId))
        {
            running = false;
            ifAlreadyPlayed?.Invoke();
            yield break;
        }

        // Tunggu spawn pemain dan NPC selesai menempatkan diri.
        float wait = 0f;
        while (wait < 5f && PersistentPlayerRig.Instance != null && PersistentPlayerRig.Instance.IsSpawning)
        {
            wait += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return null;

        SceneFadeController fader = useFade ? SceneFadeController.EnsureExists() : null;
        if (fader != null && fadeOut > 0f) yield return fader.FadeToBlack(fadeOut, fadeIn);

        Place();
        if (hold > 0f) yield return new WaitForSecondsRealtime(hold);

        if (next != null) next.PlayCutscene();
        if (fader != null) yield return fader.FadeFromBlack(fadeIn);
        running = false;
    }

    private void Place()
    {
        // Titik MC ada di permukaan tanah: kaki di titik itu, bukan pivot (pivot di tanah = jatuh ke bawah map).
        if (playerPoint != null && PersistentPlayerRig.Instance != null)
            PersistentPlayerRig.Instance.PlaceFeetAt(playerPoint.position, playerPoint.rotation);

        if (cameraSide != CutsceneCameraSide.Keep && OctopathCamera.Instance != null)
            OctopathCamera.Instance.SetSide((CameraSide)((int)cameraSide - 1), true);

        foreach (Placement placement in actors)
        {
            if (placement == null || placement.point == null) continue;
            StoryNPCActor actor = Resolve(placement);
            if (actor == null) continue;
            actor.StopMovement();
            actor.SnapToPoint(placement.point);
        }
    }

    private static StoryNPCActor Resolve(Placement placement)
    {
        if (placement.actor == StoryCutsceneActorSlot.FemaleFriend || placement.actor == StoryCutsceneActorSlot.MaleFriend)
        {
            StoryNPCActor party = PartyTravelController.Instance != null ? PartyTravelController.Instance.GetActor(placement.actor) : null;
            if (party != null) return party;
            foreach (PartyTownActor town in FindObjectsByType<PartyTownActor>(FindObjectsInactive.Include))
                if (town.slot == placement.actor) return town.GetComponent<StoryNPCActor>();
            string id = placement.actor == StoryCutsceneActorSlot.FemaleFriend ? "wren" : "corin";
            return FindNpc(id);
        }

        return FindNpc(placement.npcId);
    }

    private static StoryNPCActor FindNpc(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        foreach (TownNPC npc in FindObjectsByType<TownNPC>(FindObjectsInactive.Include))
            if (npc.npcId == id) return npc.GetComponent<StoryNPCActor>();
        foreach (StoryNPCActor actor in FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include))
            if (actor.ActorId == id) return actor;
        return null;
    }
}

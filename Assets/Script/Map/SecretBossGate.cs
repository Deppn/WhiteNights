using UnityEngine;

/// <summary>
/// Lingkaran bos rahasia di ruang Balik Pintu Besi (Dungeon 1.2). Saat pemain
/// masuk ke lingkaran, cahaya putih menyilaukan lalu pemain berpindah ke ruang
/// Darius (scene Easter). Setelah Darius mengalah, lingkaran tidak aktif lagi.
/// </summary>
[RequireComponent(typeof(Collider))]
public sealed class SecretBossGate : MonoBehaviour
{
    [Header("Tujuan")]
    public string targetScene = "Easter";
    public string targetSpawnId = "Easter_Darius";

    [Header("Kembali setelah selesai")]
    [Tooltip("Scene dan titik spawn tempat pemain dikembalikan setelah Darius mengalah.")]
    public string returnScene = "Dungeon 1.2";
    public string returnSpawnId = "Dungeon1_2_FromEaster";

    [Header("Syarat")]
    [Tooltip("Story Stage minimum (7 = setelah tamat). 0 = tanpa syarat.")]
    [Min(0)] public int minimumStoryStage = 0;

    public string playerTag = "Player";

    private void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag) && !other.transform.root.CompareTag(playerTag)) return;
        if (WhiteGlareTravel.IsTraveling) return;
        if (StoryCutsceneDirector.IsAnyCutscenePlaying) return;
        if (minimumStoryStage > 0 && StoryProgressManager.CurrentStage < minimumStoryStage) return;

        DariusEncounter.SetReturnPoint(returnScene, returnSpawnId);
        WhiteGlareTravel.Go(targetScene, targetSpawnId);
    }
}

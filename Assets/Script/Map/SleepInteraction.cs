using UnityEngine;

/// <summary>
/// Kasur di rumah MC. Setelah pulang dari ekspedisi, tidur menaikkan story
/// stage satu tingkat (hari berikutnya) lalu memuat pagi di Village Day.
/// Sebelum ekspedisi, kasur dipakai untuk Rest: HP Ivo, Wren, dan Corin
/// pulih penuh tanpa EXP (proposal subbab 3.1.2.2.4). Tidur ganti hari
/// sendiri tidak memulihkan HP.
/// </summary>
[DisallowMultipleComponent]
public sealed class SleepInteraction : ExpeditionInteractable
{
    public string sleepPrompt = "[F] Tidur";

    [Tooltip("Ditampilkan saat belum boleh tidur dan HP party penuh. Kosong = tanpa prompt.")]
    public string notYetPrompt = "Belum waktunya tidur.";

    [Header("Rest")]
    [Tooltip("Ditampilkan sebelum ekspedisi bila ada anggota party yang terluka.")]
    public string restPrompt = "[F] Rest (pulihkan HP party)";

    public string restMessage = "Ivo, Wren, dan Corin beristirahat. HP pulih penuh.";

    [Tooltip("OFF: bisa tidur kapan saja, berguna untuk testing.")]
    public bool onlyAfterExpedition = true;

    [Header("Pagi Berikutnya")]
    public string morningScene = "Village Day";

    [Tooltip("Spawn ID (SceneSpawnPoint) tempat MC bangun.")]
    public string morningSpawnId = "Home_Morning";

    private bool CanSleep => !onlyAfterExpedition || ExpeditionFlow.IsResting;

    private bool CanRest => !CanSleep && PartyProgress.IsHurt;

    protected override string CurrentPrompt =>
        CanSleep ? sleepPrompt : CanRest ? restPrompt : notYetPrompt;

    protected override bool CanUse => CanSleep || CanRest;

    protected override void Use()
    {
        if (!CanSleep)
        {
            PartyProgress.RestAll();
            Notify(restMessage);
            return;
        }

        ScenePortal.TravelTo(morningScene, morningSpawnId, StartNextDay, this);
    }

    // Runs while the screen is black, before the morning scene loads.
    private static void StartNextDay()
    {
        PartyTravelController.Instance?.ReturnToTown();
        StoryProgressManager.SetStageAtLeast(StoryProgressManager.CurrentStage + 1);
    }
}

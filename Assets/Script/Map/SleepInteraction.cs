using UnityEngine;

/// <summary>
/// Kasur di rumah MC. Setelah pulang dari ekspedisi, tidur menaikkan story
/// stage satu tingkat (hari berikutnya), memulihkan HP party, lalu memuat pagi
/// di Village Day. Sebelum ekspedisi, kasur dipakai untuk Rest bila ada yang
/// terluka: HP Ivo, Wren, dan Corin pulih penuh tanpa EXP (proposal subbab
/// 3.1.2.2.4). Sejak 31 Okt (playtest) tidur juga memulihkan HP, jadi pulang
/// dalam keadaan terluka cukup sekali ke kasur (dulu Sleep lalu Rest lagi besok pagi).
/// </summary>
[DisallowMultipleComponent]
public sealed class SleepInteraction : ExpeditionInteractable
{
    public string sleepPrompt = "[F] Sleep (restore party HP, next day)";

    [Tooltip("Ditampilkan saat belum boleh tidur dan HP party penuh. Kosong = tanpa prompt.")]
    public string notYetPrompt = "It's not time to sleep yet.";

    [Header("Rest")]
    [Tooltip("Ditampilkan sebelum ekspedisi bila ada anggota party yang terluka.")]
    public string restPrompt = "[F] Rest (restore party HP)";

    public string restMessage = "Ivo, Wren and Corin rest. HP fully restored.";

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
        PartyProgress.RestAll();
        PartyTravelController.Instance?.ReturnToTown();
        StoryProgressManager.SetStageAtLeast(StoryProgressManager.CurrentStage + 1);
    }
}

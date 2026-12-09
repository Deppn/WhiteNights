using UnityEngine;

/// <summary>Titik pulang di Forest; juga dapat dipanggil melalui UnityEvent.</summary>
[DisallowMultipleComponent]
public sealed class ReturnToVillageInteraction : ExpeditionInteractable
{
    public string villageScene = "Village Day";
    public string villageSpawnId = "Village_FromForest";
    public bool requireExpeditionGoal = true;
    public string returnPrompt = "[F] Return to the village";
    public string lockedMessage = "Finish the dungeon objective before heading home.";

    public bool CanReturn => !requireExpeditionGoal ||
        ExpeditionFlow.Phase == ExpeditionPhase.GoalReached ||
        ExpeditionFlow.Phase == ExpeditionPhase.Resting;

    protected override string CurrentPrompt => CanReturn ? returnPrompt : lockedMessage;
    protected override bool CanUse => CanReturn;
    protected override void Use() => ReturnToVillage();

    /// <summary>Pasang fungsi ini pada tombol atau event cutscene untuk pulang dengan fade.</summary>
    public void ReturnToVillage()
    {
        if (IsBlocked()) return;
        if (!CanReturn) { Notify(lockedMessage); return; }
        if (ScenePortal.TravelTo(villageScene, villageSpawnId, FinishExpedition, this)) ClearPrompt();
    }

    // Change party/save state only after the destination passes validation and the screen fades out.
    private static void FinishExpedition()
    {
        PartyTravelController.Instance?.ReturnToTown();
        ExpeditionFlow.ReturnHome();
    }
}

using UnityEngine;
using UnityEngine.Events;

public enum ExpeditionGoalMode
{
    [Tooltip("Pemain menekan F di dekat objek ini.")]
    Interact = 0,

    [Tooltip("Pemain cukup masuk ke radius objek ini.")]
    EnterArea = 1,

    [Tooltip("Hanya lewat UnityEvent, mis. On Cutscene Finished memanggil ReachGoal().")]
    Manual = 2
}

/// <summary>
/// Objek tujuan di dungeon. Setelah tersentuh, objective berubah menjadi
/// "Kembali ke desa" dan portal pulang (Require Expedition Goal) terbuka.
/// </summary>
[DisallowMultipleComponent]
public sealed class ExpeditionGoal : ExpeditionInteractable
{
    public ExpeditionGoalMode mode = ExpeditionGoalMode.Interact;

    public string interactionPrompt = "[F] Inspect";

    [Tooltip("Objective di HUD selama scene ini aktif dan tujuan belum tercapai.")]
    [TextArea(1, 3)]
    public string objectiveText = "Explore the dungeon and find the objective.";

    public string reachedMessage = "Objective reached. Time to head back to the village.";

    public UnityEvent onGoalReached;

    private static bool Reached =>
        ExpeditionFlow.Phase == ExpeditionPhase.GoalReached ||
        ExpeditionFlow.Phase == ExpeditionPhase.Resting;

    private void OnEnable()
    {
        if (!string.IsNullOrWhiteSpace(objectiveText))
        {
            ExpeditionFlow.GoalObjectiveOverride = objectiveText;
        }
    }

    protected override void OnDisable()
    {
        base.OnDisable();

        if (ExpeditionFlow.GoalObjectiveOverride == objectiveText)
        {
            ExpeditionFlow.GoalObjectiveOverride = null;
        }
    }

    protected override string CurrentPrompt =>
        !Reached && mode == ExpeditionGoalMode.Interact ? interactionPrompt : null;

    protected override void Update()
    {
        if (mode == ExpeditionGoalMode.Manual)
        {
            return;
        }

        if (mode == ExpeditionGoalMode.EnterArea)
        {
            if (!Reached && !IsBlocked() && PlayerInRange())
            {
                Use();
            }

            return;
        }

        base.Update();
    }

    /// <summary>Untuk UnityEvent, mis. On Cutscene Finished milik N1_12.</summary>
    public void ReachGoal()
    {
        Use();
    }

    protected override void Use()
    {
        if (Reached)
        {
            return;
        }

        ExpeditionFlow.ReachGoal();
        Notify(reachedMessage);
        onGoalReached?.Invoke();
    }
}

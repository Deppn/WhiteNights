using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryProgressSetter : MonoBehaviour
{
    [Min(0)]
    [SerializeField]
    private int targetStoryStage;

    [Tooltip(
        "ON = hanya menaikkan progres dan tidak pernah menurunkannya. " +
        "Disarankan tetap ON."
    )]
    [SerializeField]
    private bool onlyMoveForward = true;

    public void ApplyConfiguredStage()
    {
        if (onlyMoveForward)
        {
            StoryProgressManager.SetStageAtLeast(
                targetStoryStage
            );
        }
        else
        {
            StoryProgressManager.SetStage(
                targetStoryStage,
                true
            );
        }
    }

    public void SetStageFromEvent(int newStage)
    {
        if (onlyMoveForward)
        {
            StoryProgressManager.SetStageAtLeast(newStage);
        }
        else
        {
            StoryProgressManager.SetStage(newStage, true);
        }
    }

    public void AdvanceOneStage()
    {
        StoryProgressManager.SetStage(
            StoryProgressManager.CurrentStage + 1,
            true
        );
    }

    [ContextMenu("Apply Story Stage")]
    private void ApplyFromContextMenu()
    {
        ApplyConfiguredStage();
    }

    [ContextMenu("Debug Current Story Stage")]
    private void DebugCurrentStage()
    {
        Debug.Log(
            $"[StoryProgressSetter] Current Stage = " +
            StoryProgressManager.CurrentStage,
            this
        );
    }
}

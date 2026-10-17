using UnityEngine;

/// <summary>
/// Mengaktifkan objek target hanya selama story stage berada di rentang
/// [From Stage, Until Stage). Dipakai untuk objek yang berbeda per malam di
/// scene yang dilewati berkali-kali, mis. goal ekspedisi tiap malam.
/// Pasang di objek induk yang selalu aktif; target adalah child-nya.
/// </summary>
[DisallowMultipleComponent]
public sealed class StoryStageActive : MonoBehaviour
{
    [Min(0)] public int fromStage;

    [Tooltip("-1 = tanpa batas atas.")]
    public int untilStage = -1;

    public GameObject[] targets = new GameObject[0];

    private void OnEnable()
    {
        StoryProgressManager.StoryStageChanged += Apply;
        Apply(StoryProgressManager.CurrentStage);
    }

    private void OnDisable()
    {
        StoryProgressManager.StoryStageChanged -= Apply;
    }

    private void Apply(int stage)
    {
        bool active = stage >= fromStage && (untilStage < 0 || stage < untilStage);

        foreach (GameObject target in targets)
        {
            if (target != null && target.activeSelf != active)
            {
                target.SetActive(active);
            }
        }
    }
}

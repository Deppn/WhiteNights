using UnityEngine;

/// <summary>
/// Menyembunyikan objek ini bila cutscene tertentu sudah pernah selesai.
/// Dipakai monster tutorial Malam I (battle setelah N1_11) supaya tidak muncul
/// lagi setelah N1_12, termasuk saat Select Day langsung ke Day 2 ke atas.
/// </summary>
public sealed class HideWhenCutsceneDone : MonoBehaviour
{
    [Tooltip("Cutscene Id; objek disembunyikan bila cutscene ini sudah selesai.")]
    public string cutsceneId = "N1_12_AfterTutorial";

    private void Awake()
    {
        if (StoryCutsceneDirector.HasCompletedId(cutsceneId)) gameObject.SetActive(false);
    }
}

using System;
using UnityEngine;

/// <summary>
/// Penerima AnimationEvent "OnBattleImpact" di objek pemilik Animator
/// (tanpa penerima, Unity mencatat error "has no receiver"). Waktu benturan
/// sendiri dibaca BattleTiming dari clip; komponen ini hanya meneruskan event
/// untuk efek tambahan (suara, partikel) lewat Impacted.
/// </summary>
[DisallowMultipleComponent]
public sealed class BattleImpactRelay : MonoBehaviour
{
    public event Action Impacted;

    public void OnBattleImpact() => Impacted?.Invoke();

    public static void Ensure(Animator animator)
    {
        if (animator != null && animator.GetComponent<BattleImpactRelay>() == null)
            animator.gameObject.AddComponent<BattleImpactRelay>();
    }
}

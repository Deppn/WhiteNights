using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Waktu benturan serangan. Clip serangan/skill diberi AnimationEvent
/// "OnBattleImpact" tepat di frame pukulan mengenai sasaran (dipasang lewat
/// Tools > Battle > Pasang Timing Benturan, bisa digeser di jendela Animation).
/// Damage, angka, kilat, dan getar baru diterapkan saat clip mencapai waktu
/// itu. Clip tanpa event memakai ImpactFallbackFraction dari panjang clip.
/// </summary>
public static class BattleTiming
{
    public const string ImpactEvent = "OnBattleImpact";
    public const float ImpactFallbackFraction = 0.45f;
    public const float MultiHitSpacing = 0.12f;
    public const float MaxRecovery = 1.2f;

    // Tanpa Animator/trigger: benturan dan akhir aksi memakai jeda tetap.
    const float NoClipImpact = 0.3f;
    const float NoClipRecover = 0.25f;

    public static List<float> ImpactTimes(AnimationClip clip)
    {
        var times = new List<float>();
        if (clip == null) return times;

        foreach (AnimationEvent animationEvent in clip.events)
        {
            if (animationEvent.functionName == ImpactEvent) times.Add(animationEvent.time);
        }

        if (times.Count == 0) times.Add(clip.length * ImpactFallbackFraction);
        times.Sort();
        return times;
    }

    public static bool HasTrigger(Animator animator, string trigger)
    {
        if (animator == null || animator.runtimeAnimatorController == null || string.IsNullOrWhiteSpace(trigger))
            return false;

        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            if (parameter.type == AnimatorControllerParameterType.Trigger && parameter.name == trigger) return true;
        }

        return false;
    }

    /// <summary>
    /// Memicu trigger, lalu memanggil onHit(i) tepat saat clip aksi mencapai
    /// benturan ke-i (i = 0 .. hits-1), dan selesai setelah clip habis.
    /// Benturan melebihi jumlah event diberi jarak MultiHitSpacing.
    /// trigger null = tanpa animasi (jeda tetap).
    /// </summary>
    public static IEnumerator PlayTimed(Animator animator, string trigger, int hits, Action<int> onHit, float maxWait)
    {
        hits = Mathf.Max(1, hits);
        float deadline = Time.time + Mathf.Max(0.5f, maxWait);
        AnimationClip clip = null;
        int actionHash = 0;

        if (trigger != null && HasTrigger(animator, trigger))
        {
            // Aksi sebelumnya (clip tanpa loop) mungkin masih diputar karena
            // giliran tidak menunggu ekornya; tunggu sampai habis dulu.
            for (float waited = 0f; waited < 3f; waited += Time.deltaTime)
            {
                AnimatorClipInfo[] playing = animator.GetCurrentAnimatorClipInfo(0);
                bool busy = animator.IsInTransition(0) ||
                    (playing.Length > 0 && !playing[0].clip.isLooping && animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f);
                if (!busy) break;
                yield return null;
            }

            int idleHash = animator.GetCurrentAnimatorStateInfo(0).fullPathHash;
            animator.SetTrigger(trigger);

            // Transisi tanpa exit time pindah di update Animator berikutnya;
            // controller lama yang masih memakai exit time ikut ditunggu.
            for (float waited = 0f; waited < 1.2f; waited += Time.deltaTime)
            {
                yield return null;
                AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
                if (animator.IsInTransition(0) || state.fullPathHash == idleHash) continue;

                AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
                if (clips.Length > 0) clip = clips[0].clip;
                actionHash = state.fullPathHash;
                break;
            }

            if (clip == null) animator.ResetTrigger(trigger);
        }

        List<float> times = clip != null ? ImpactTimes(clip) : new List<float> { NoClipImpact };
        float clipStart = Time.time - ClipTime(animator, actionHash, clip);
        if (clip != null) deadline = Mathf.Max(deadline, clipStart + clip.length + 1f);

        for (int hit = 0; hit < hits; hit++)
        {
            float at = hit < times.Count
                ? times[hit]
                : times[times.Count - 1] + (hit - times.Count + 1) * MultiHitSpacing;

            while (Time.time < deadline)
            {
                // Selama state aksi masih jalan, ikuti waktu clip-nya (ikut
                // kecepatan Animator); setelah keluar, pakai jam biasa.
                float now = InState(animator, actionHash) ? ClipTime(animator, actionHash, clip) : Time.time - clipStart;
                if (now >= at) break;
                yield return null;
            }

            onHit?.Invoke(hit);
        }

        if (clip == null)
        {
            yield return new WaitForSeconds(NoClipRecover);
            yield break;
        }

        // Sisa clip setelah benturan terakhir ditunggu paling lama MaxRecovery;
        // ekor yang lebih panjang (mis. Emerald Direwolf: kilat + satu siklus
        // idle 3,2 dtk) tetap diputar Animator sementara giliran berlanjut.
        float recoverUntil = Time.time + MaxRecovery;
        while (Time.time < deadline && Time.time < recoverUntil && InState(animator, actionHash) &&
               animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f)
        {
            yield return null;
        }
    }

    static bool InState(Animator animator, int hash) =>
        hash != 0 && animator != null && animator.GetCurrentAnimatorStateInfo(0).fullPathHash == hash;

    static float ClipTime(Animator animator, int hash, AnimationClip clip) =>
        clip != null && InState(animator, hash) ? animator.GetCurrentAnimatorStateInfo(0).normalizedTime * clip.length : 0f;
}

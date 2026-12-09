using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tujuan utama yang tampil di HUD ("Tujuan: ...") dan jurnal (J).
/// Di dungeon memakai objektif ekspedisi (ExpeditionFlow). Di desa, petunjuk
/// diambil dari cutscene wajib berikutnya, supaya pemain selalu tahu harus ke
/// mana dan tidak buntu (mis. Hari 7: antar surat ke Nesta).
/// TryGetTarget memberi tempat tujuan yang sama untuk Wayfinding.
/// </summary>
public static class StoryObjective
{
    public static string Current
    {
        get
        {
            string expedition = ExpeditionFlow.ObjectiveText;
            if (!string.IsNullOrWhiteSpace(expedition)) return expedition;
            return TownObjective(false, out _);
        }
    }

    /// <summary>Tempat objektif utama di scene aktif. False bila tujuannya tidak ada di scene ini.</summary>
    public static bool TryGetTarget(out Vector3 position)
    {
        Transform target = Target();
        position = target != null ? target.position : Vector3.zero;
        return target != null;
    }

    /// <summary>Objek tujuan objektif utama di scene aktif, atau null.</summary>
    public static Transform Target() => string.IsNullOrWhiteSpace(ExpeditionFlow.ObjectiveText)
        ? Pick(TownObjective(true, out Transform town), town)
        : ExpeditionTarget();

    private static Transform Pick(string objective, Transform target) =>
        string.IsNullOrWhiteSpace(objective) ? null : target;

    private static bool Done(string id) => StoryCutsceneDirector.HasCompletedId(id);

    private static string TownObjective(bool findTarget, out Transform target)
    {
        target = null;
        int stage = StoryProgressManager.CurrentStage;

        if (stage >= 7) return "The adventure is over. The village and the pass are free to explore.";

        if (stage >= 6)
        {
            if (Done("N7_01_Deliver")) return string.Empty;
            if (findTarget) target = Npc("nesta");
            return "Deliver Anselm's letter to Nesta near the post office.";
        }

        if (stage <= 0)
        {
            if (!Done("N1_01_LeaveHouse")) return string.Empty;
            if (!Done("N1_04_Opening"))
            {
                if (findTarget) target = Area("N1_04_Opening");
                return "Go to the festival square.";
            }
            if (!Done("N1_05_Corin"))
            {
                if (findTarget) target = Find<ChantTypingMinigame>();
                return "Recite the Dream Gate Litany in the square [F].";
            }
            if (!Done("N1_06_Nesta"))
            {
                if (findTarget) target = Npc("nesta");
                return "Talk to Nesta, sitting on the rock near the post office.";
            }
            if (!Done("N1_07_Horse"))
            {
                if (findTarget) target = Area("N1_07_Horse");
                return "Go to the town gate.";
            }
            if (findTarget) target = Find<PartyDepartureInteraction>();
            return "Meet Wren at the cart by the gate to set out for the pass.";
        }

        if (findTarget) target = Find<PartyDepartureInteraction>();
        return "Help the villagers, then meet Wren at the cart by the gate to set out for the pass.";
    }

    // Ekspedisi: tujuan dungeon, lalu tangga turun; setelah tujuan tercapai tangga naik,
    // titik pulang di Forest, dan kasur di desa.
    private static Transform ExpeditionTarget()
    {
        string scene = SceneManager.GetActiveScene().name;
        switch (ExpeditionFlow.Phase)
        {
            case ExpeditionPhase.Exploring:
                return Find<ExpeditionGoal>() ?? Portal(target => FloorChoiceMenu.IsUpward(target, scene));
            case ExpeditionPhase.GoalReached:
                return Find<ReturnToVillageInteraction>() ?? Portal(target => FloorChoiceMenu.IsUpward(scene, target));
            case ExpeditionPhase.Resting:
                return Find<SleepInteraction>();
            default:
                return null;
        }
    }

    private static Transform Portal(System.Func<string, bool> wanted)
    {
        foreach (ScenePortal portal in Object.FindObjectsByType<ScenePortal>(FindObjectsSortMode.None))
            if (portal.isActiveAndEnabled && wanted(portal.TargetSceneName)) return portal.transform;
        return null;
    }

    private static Transform Area(string cutsceneId)
    {
        foreach (CutsceneAreaTrigger area in Object.FindObjectsByType<CutsceneAreaTrigger>(FindObjectsSortMode.None))
            if (area.director != null && area.director.CutsceneId == cutsceneId) return area.transform;
        return null;
    }

    public static Transform Npc(string npcId)
    {
        if (string.IsNullOrWhiteSpace(npcId)) return null;
        foreach (TownNPC npc in Object.FindObjectsByType<TownNPC>(FindObjectsSortMode.None))
            if (npc.IsPresent && npc.npcId == npcId.Trim()) return npc.transform;
        return null;
    }

    private static Transform Find<T>() where T : Component
    {
        foreach (T item in Object.FindObjectsByType<T>(FindObjectsSortMode.None))
            if (item.gameObject.activeInHierarchy) return item.transform;
        return null;
    }
}

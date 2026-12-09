using System;
using UnityEngine;

/// <summary>Tahap perjalanan dalam satu hari.</summary>
public enum ExpeditionPhase
{
    /// <summary>Pagi/siang di desa, belum berangkat.</summary>
    Town = 0,
    /// <summary>Sudah berangkat: di Forest atau Dungeon, tujuan belum tercapai.</summary>
    Exploring = 1,
    /// <summary>Tujuan dungeon tercapai, jalan pulang terbuka.</summary>
    GoalReached = 2,
    /// <summary>Sudah pulang ke desa. Aktivitas terbatas sampai tidur.</summary>
    Resting = 3
}

/// <summary>
/// Alur harian ala Persona: desa -> Forest -> Dungeon -> pulang -> tidur.
/// Disimpan per hari di PlayerPrefs, jadi otomatis kembali ke Town saat
/// hari berganti (tidur menaikkan story stage) dan terhapus saat New Game.
/// </summary>
public static class ExpeditionFlow
{
    public const string DefaultExploringObjective = "Go to the dungeon.";
    public const string GoalReachedObjective = "Return to the village.";
    public const string RestingObjective = "Go home and sleep.";

    /// <summary>Dipanggil setiap tahap berubah.</summary>
    public static event Action PhaseChanged;

    private static string Key =>
        "Expedition_Phase_" + QuestManager.Generation + "_" + QuestManager.CurrentDay;

    private static int cachedFrame = -1;
    private static ExpeditionPhase cachedPhase;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cachedFrame = -1;
        GoalObjectiveOverride = null;
        PhaseChanged = null;
    }

    // Read by every TownNPC each frame, so look the key up once per frame.
    public static ExpeditionPhase Phase
    {
        get
        {
            if (cachedFrame != Time.frameCount)
            {
                cachedFrame = Time.frameCount;
                cachedPhase = (ExpeditionPhase)PlayerPrefs.GetInt(Key, (int)ExpeditionPhase.Town);
            }

            return cachedPhase;
        }
    }

    /// <summary>Sudah pulang hari ini; desa dalam mode terbatas.</summary>
    public static bool IsResting => Phase == ExpeditionPhase.Resting;

    /// <summary>Teks objective tambahan dari ExpeditionGoal di scene aktif.</summary>
    public static string GoalObjectiveOverride { get; set; }

    public static string ObjectiveText
    {
        get
        {
            switch (Phase)
            {
                case ExpeditionPhase.Exploring:
                    return string.IsNullOrWhiteSpace(GoalObjectiveOverride)
                        ? DefaultExploringObjective
                        : GoalObjectiveOverride;
                case ExpeditionPhase.GoalReached:
                    return GoalReachedObjective;
                case ExpeditionPhase.Resting:
                    return RestingObjective;
                default:
                    return string.Empty;
            }
        }
    }

    /// <summary>Konfirmasi berangkat di desa.</summary>
    public static void Depart()
    {
        if (Phase == ExpeditionPhase.Town)
        {
            SetPhase(ExpeditionPhase.Exploring);
        }
    }

    /// <summary>
    /// Objek tujuan di dungeon tersentuh. Dari Town juga diterima supaya
    /// scene Dungeon bisa dites langsung tanpa berangkat dari desa.
    /// </summary>
    public static void ReachGoal()
    {
        if (Phase == ExpeditionPhase.Town || Phase == ExpeditionPhase.Exploring)
        {
            SetPhase(ExpeditionPhase.GoalReached);
        }
    }

    /// <summary>
    /// Mundur setelah kalah battle: pulang ke desa tanpa menyelesaikan malam ini,
    /// jadi pemain bisa beristirahat lalu berangkat lagi (hari tidak berganti).
    /// </summary>
    public static void Retreat()
    {
        if (Phase == ExpeditionPhase.Exploring || Phase == ExpeditionPhase.GoalReached)
        {
            SetPhase(ExpeditionPhase.Town);
        }
    }

    /// <summary>Tiba kembali di desa.</summary>
    public static void ReturnHome()
    {
        SetPhase(ExpeditionPhase.Resting);
    }

    private static void SetPhase(ExpeditionPhase phase)
    {
        PlayerPrefs.SetInt(Key, (int)phase);
        PlayerPrefs.Save();
        cachedFrame = -1;
        PhaseChanged?.Invoke();
    }
}

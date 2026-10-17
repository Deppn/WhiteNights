using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections.Generic;

// Siapa yang menyerang lebih dulu di field (sistem simbol ala Persona).
// PlayerFirst: MC menebas simbol -> party jalan duluan di ronde 1.
// EnemyFirst: simbol menyergap/menabrak dari belakang -> musuh duluan.
public enum BattleAdvantage
{
    Normal = 0,
    PlayerFirst = 1,
    EnemyFirst = 2
}

public static class BattleState
{
    // Diisi BeginBattle dan dibaca BattleManager di ronde 1. Retry memuat
    // ulang scene battle tanpa BeginBattle, jadi keadaannya tetap sama.
    public static BattleAdvantage activeAdvantage;

    public static string returnScene;
    public static Vector3 playerPosition;
    public static Quaternion playerRotation = Quaternion.identity;

    // ON begitu BeginBattle dipanggil, dimatikan lagi setelah posisi ini
    // benar-benar diterapkan (lihat PersistentPlayerRig.OnSceneLoaded).
    // Dipakai sebagai penanda "ada posisi kembali yang perlu dipulihkan",
    // supaya tidak salah pakai default Vector3.zero sebagai sentinel.
    public static bool hasPendingReturnPosition;

    public static HashSet<string> clearedTriggers = new HashSet<string>();

    public static string currentTriggerID;

    public static bool battleStarting = false;

    // Skenario musuh untuk battle yang akan dimuat (battle1/2/3/boss, dst).
    // Diisi oleh BattleTrigger/StoryBattleTrigger sebelum LoadScene, lalu
    // dibaca (dan dikosongkan) oleh BattleSetup begitu battle scene aktif.
    public static BattleEncounterData pendingEncounter;

    // Encounter yang sedang dimainkan. Diisi BattleSetup dari
    // pendingEncounter, dan TIDAK dikosongkan saat battle scene dimuat --
    // supaya tombol Retry di panel Game Over bisa memuat ulang scene ini
    // dengan susunan musuh yang sama persis. Dikosongkan lagi begitu
    // battle selesai (menang) atau pemain keluar ke main menu.
    public static BattleEncounterData activeEncounter;

    // Cutscene Id yang diminta dimainkan begitu pemain kembali ke room
    // setelah memenangkan pertarungan, TANPA lewat Story Stage. Diisi
    // BattleManager saat menang, lalu dibaca dan dikosongkan oleh
    // StoryCutsceneDirector yang Cutscene Id-nya cocok.
    //
    // Dipakai untuk cutscene yang memang cuma buntut sebuah pertarungan
    // dan tidak menandai kemajuan cerita apa pun.
    public static string pendingCutsceneId;

    // Dipanggil StoryCutsceneDirector. Mengembalikan true sekali saja,
    // untuk director yang Id-nya cocok, lalu titipannya dihapus supaya
    // tidak ikut jalan lagi pada pemuatan scene berikutnya.
    public static bool ConsumeCutsceneRequest(string cutsceneId)
    {
        if (
            string.IsNullOrWhiteSpace(pendingCutsceneId) ||
            string.IsNullOrWhiteSpace(cutsceneId)
        )
        {
            return false;
        }

        if (
            !string.Equals(
                pendingCutsceneId.Trim(),
                cutsceneId.Trim(),
                System.StringComparison.OrdinalIgnoreCase
            )
        )
        {
            return false;
        }

        pendingCutsceneId = null;
        return true;
    }

    // Dipakai bersama oleh BattleTrigger (collider) dan StoryBattleTrigger (story stage)
    // supaya logika pindah ke scene battle tidak duplikat di dua tempat.
    public static void BeginBattle(
        string battleSceneName,
        string triggerID,
        Vector3 returnPosition,
        Quaternion returnRotation,
        BattleEncounterData encounter = null,
        BattleAdvantage advantage = BattleAdvantage.Normal
    )
    {
        if (battleStarting) return;

        battleStarting = true;
        activeAdvantage = advantage;
        returnScene = SceneManager.GetActiveScene().name;
        playerPosition = returnPosition;
        playerRotation = returnRotation;
        hasPendingReturnPosition = true;
        currentTriggerID = triggerID;
        pendingEncounter = encounter;

        SceneManager.LoadScene(battleSceneName);
    }

    // clearedTriggers cuma hidup selama aplikasi berjalan. Dipanggil dari
    // EnemyBattle begitu musuh kalah supaya status battle yang sudah
    // dimenangkan juga bertahan lewat reload scene maupun buka-tutup game,
    // sama seperti SolvedPuzzle_/CompletedMinigame_ di sistem lain.
    public static void MarkTriggerCleared(string triggerID)
    {
        if (string.IsNullOrEmpty(triggerID)) return;

        clearedTriggers.Add(triggerID);

        PlayerPrefs.SetInt("ClearedBattleTrigger_" + triggerID, 1);
        PlayerPrefs.Save();
    }

    public static bool IsTriggerCleared(string triggerID)
    {
        if (string.IsNullOrEmpty(triggerID)) return false;

        if (clearedTriggers.Contains(triggerID)) return true;

        return PlayerPrefs.GetInt("ClearedBattleTrigger_" + triggerID, 0) == 1;
    }
}
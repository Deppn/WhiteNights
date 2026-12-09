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
    // Kabut dan ambient area asal, untuk warna arena battle (BattleArena).
    public static BattleArena.FieldMood fieldMood;
    public static Vector3 playerPosition;
    public static Quaternion playerRotation = Quaternion.identity;

    // ON begitu BeginBattle dipanggil, dimatikan lagi setelah posisi ini
    // benar-benar diterapkan (lihat PersistentPlayerRig.OnSceneLoaded).
    // Dipakai sebagai penanda "ada posisi kembali yang perlu dipulihkan",
    // supaya tidak salah pakai default Vector3.zero sebagai sentinel.
    public static bool hasPendingReturnPosition;

    // Sudut kamera field saat battle dimulai; dipulihkan bersama posisi kembali.
    public static OctopathCamera.View cameraView;
    public static bool hasCameraView;

    public static HashSet<string> clearedTriggers = new HashSet<string>();

    public static string currentTriggerID;

    public static bool battleStarting = false;

    // ON bila battle ini boleh ditinggal kabur (simbol musuh biasa di field).
    public static bool canFlee;

    // Tambahan level musuh dari simbol di field (elite EnemySpawnZone).
    public static int activeLevelBonus;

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

    /// <summary>
    /// Kosongkan status battle di memori saat sesi baru dimulai dari main menu.
    /// clearedTriggers hidup selama aplikasi berjalan: tanpa ini, New Game atau
    /// Select Day setelah bermain menganggap battle cerita sudah dimenangkan,
    /// sehingga battle dan cutscene sesudahnya tidak pernah muncul. Battle yang
    /// memang sudah dimenangkan tetap terbaca dari PlayerPrefs (IsTriggerCleared).
    /// </summary>
    public static void ResetSession()
    {
        clearedTriggers.Clear();
        currentTriggerID = null;
        returnScene = null;
        pendingEncounter = null;
        activeEncounter = null;
        pendingCutsceneId = null;
        hasPendingReturnPosition = false;
        hasCameraView = false;
        battleStarting = false;
        canFlee = false;
        activeLevelBonus = 0;
        activeAdvantage = BattleAdvantage.Normal;
        AreaVisit.ResetSession();
        ItemPickupPopup.ClearPendingNotices();
    }

    /// <summary>Scene pertarungan (bukan titik lanjut untuk Continue).</summary>
    public static bool IsBattleScene(string sceneName) =>
        sceneName == "Battle" || sceneName == "BattleScene" ||
        (BattleManager.instance != null && BattleManager.instance.gameObject.scene.name == sceneName);

    // Dipakai bersama oleh BattleTrigger (collider) dan StoryBattleTrigger (story stage)
    // supaya logika pindah ke scene battle tidak duplikat di dua tempat.
    public static void BeginBattle(
        string battleSceneName,
        string triggerID,
        Vector3 returnPosition,
        Quaternion returnRotation,
        BattleEncounterData encounter = null,
        BattleAdvantage advantage = BattleAdvantage.Normal,
        bool fleeable = false,
        int levelBonus = 0
    )
    {
        if (battleStarting) return;

        // Sedang pindah lantai/scene (fade portal, cahaya putih): battle di tengah
        // perpindahan bertabrakan dengan scene tujuan dan titik spawn yang sudah
        // diantrekan, lalu pemain kembali dari battle ke posisi tanpa lantai.
        if (ScenePortal.IsAnyTravelInProgress || WhiteGlareTravel.IsTraveling) return;

        // Tas/jurnal yang masih terbuka ikut terbawa ke scene battle dan menutupi tombolnya.
        GameUiState.CloseMenus();

        battleStarting = true;
        activeAdvantage = advantage;
        canFlee = fleeable && (encounter == null || (encounter.allowFlee && !encounter.IsStoryBattle));
        activeLevelBonus = levelBonus;
        AreaVisit.NoteBattleScene(battleSceneName);
        returnScene = SceneManager.GetActiveScene().name;
        fieldMood = BattleArena.FieldMood.Capture();
        playerPosition = returnPosition;
        playerRotation = returnRotation;
        hasPendingReturnPosition = true;
        hasCameraView = OctopathCamera.Instance != null;
        if (hasCameraView) cameraView = OctopathCamera.Instance.CaptureView();
        currentTriggerID = triggerID;
        pendingEncounter = encounter;

        // Layar field pecah menjadi kepingan bercahaya, scene battle dimuat di baliknya.
        if (!BattleTransition.Play(battleSceneName)) SceneManager.LoadScene(battleSceneName);
    }

    // clearedTriggers cuma hidup selama aplikasi berjalan. Dipanggil dari
    // EnemyBattle begitu musuh kalah supaya status battle yang sudah
    // dimenangkan juga bertahan lewat reload scene maupun buka-tutup game,
    // sama seperti SolvedPuzzle_/CompletedMinigame_ di sistem lain.
    public static void MarkTriggerCleared(string triggerID)
    {
        if (string.IsNullOrEmpty(triggerID)) return;

        clearedTriggers.Add(triggerID);
        AreaVisit.MarkDefeated(triggerID);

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
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Satu "kunjungan" ke sebuah area (scene field). Musuh biasa yang kalah
/// hanya hilang selama kunjungan itu: kembali dari battle ke area yang sama
/// tidak menghidupkan mereka lagi, tetapi begitu pemain pindah ke area lain
/// lalu masuk lagi, semuanya muncul kembali.
///
/// Kunjungan baru dimulai setiap kali scene non-battle dimuat, kecuali scene
/// itu adalah area yang baru saja ditinggalkan untuk battle. Simbol musuh
/// memeriksa status ini di Awake, sebelum sceneLoaded dipanggil; isinya saat
/// itu hanya milik area sebelumnya (ID simbol memuat nama scene), jadi tidak
/// ada yang salah terhapus.
/// </summary>
public static class AreaVisit
{
    private static readonly HashSet<string> defeated = new HashSet<string>();
    private static readonly HashSet<string> fled = new HashSet<string>();
    private static readonly Dictionary<string, object> layouts = new Dictionary<string, object>();

    private static string visitScene;
    private static string battleScene;
    private static bool inBattle;

    // Naik setiap kunjungan baru. Dipakai EnemySpawnZone sebagai seed acak
    // supaya susunan musuh tetap sama ketika pemain kembali dari battle.
    public static int VisitNumber { get; private set; }

    public static string CurrentScene => visitScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        defeated.Clear();
        fled.Clear();
        layouts.Clear();
        visitScene = null;
        battleScene = null;
        inBattle = false;
        VisitNumber = 0;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    /// <summary>
    /// Lupakan kunjungan dan musuh yang kalah dari sesi sebelumnya (New Game,
    /// Select Day, Continue dari main menu tanpa menutup game).
    /// </summary>
    public static void ResetSession()
    {
        defeated.Clear();
        fled.Clear();
        layouts.Clear();
        visitScene = null;
        battleScene = null;
        inBattle = false;
    }

    // Dipanggil BattleState.BeginBattle: scene ini adalah scene battle.
    public static void NoteBattleScene(string sceneName)
    {
        battleScene = sceneName;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Additive)
        {
            HandleSceneLoaded(scene.name);
        }
    }

    // Dipisah dari callback supaya bisa diuji tanpa memuat scene sungguhan.
    public static void HandleSceneLoaded(string sceneName)
    {
        if (!string.IsNullOrEmpty(battleScene) && sceneName == battleScene)
        {
            inBattle = true;
            return;
        }

        bool backFromBattle = inBattle && sceneName == visitScene;
        inBattle = false;

        if (!backFromBattle)
        {
            StartNewVisit(sceneName);
        }
    }

    public static void StartNewVisit(string sceneName)
    {
        visitScene = sceneName;
        defeated.Clear();
        fled.Clear();
        layouts.Clear();
        VisitNumber++;
    }

    public static void MarkDefeated(string triggerID)
    {
        if (!string.IsNullOrEmpty(triggerID)) defeated.Add(triggerID);
    }

    public static bool IsDefeated(string triggerID) =>
        !string.IsNullOrEmpty(triggerID) && defeated.Contains(triggerID);

    // Party kabur dari simbol ini: simbolnya diam sebentar setelah kembali.
    public static void MarkFled(string triggerID)
    {
        if (!string.IsNullOrEmpty(triggerID)) fled.Add(triggerID);
    }

    public static bool ConsumeFled(string triggerID) =>
        !string.IsNullOrEmpty(triggerID) && fled.Remove(triggerID);

    // Susunan acak sebuah zona spawn untuk kunjungan ini (lihat EnemySpawnZone).
    public static T Layout<T>(string zoneId, System.Func<T> create) where T : class
    {
        if (layouts.TryGetValue(zoneId, out object existing) && existing is T kept)
        {
            return kept;
        }

        T made = create();
        layouts[zoneId] = made;
        return made;
    }
}

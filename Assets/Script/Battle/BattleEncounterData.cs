using System.Collections.Generic;
using UnityEngine;

// Data 1 skenario battle (battle1, battle2, battle3, battle boss, dst).
// Dipasang di BattleTrigger/StoryBattleTrigger yang bersangkutan. Scene
// Battle-nya tetap satu -- yang beda cuma musuh mana yang dimunculkan.
[CreateAssetMenu(
    fileName = "NewBattleEncounter",
    menuName = "Battle/Battle Encounter"
)]
public class BattleEncounterData : ScriptableObject
{
    [Header("Identitas")]
    public string encounterName = "Battle 1";

    [Header("Musuh")]
    [Tooltip(
        "Urutan sejajar dengan Enemy Spawns di BattleSetup. Kalau jumlah " +
        "musuh di sini lebih sedikit dari jumlah Enemy Spawns, sisanya " +
        "tidak dipakai. Kalau lebih banyak dari Enemy Spawns, kelebihannya " +
        "diabaikan -- pastikan Enemy Spawns cukup untuk encounter terbesar."
    )]
    public List<GameObject> enemyPrefabs = new List<GameObject>();

    [Tooltip(
        "Opsional: posisi tiap musuh (urutan sama dengan Enemy Prefabs), " +
        "relatif ke Formation Anchor di BattleSetup. Diisi lewat Tools > " +
        "Battle > Formasi Musuh. Kosong = pakai Enemy Spawns scene Battle. " +
        "Dengan formasi, encounter boleh berisi lebih dari 3 musuh."
    )]
    public List<Vector3> formation = new List<Vector3>();

    [Tooltip(
        "Skala semua musuh encounter ini (kaki tetap menapak lantai). " +
        "Monster Octopath dibuat seukuran boss; grup 2-3 musuh biasanya " +
        "perlu dikecilkan supaya tidak saling menutupi. Diisi otomatis " +
        "oleh Susun Otomatis di Tools > Battle > Formasi Musuh."
    )]
    [Range(0.3f, 1.5f)]
    public float formationScale = 1f;

    [Header("EXP")]
    [Tooltip(
        "Level saran area (Tabel 3.21). Karakter di atas level ini mendapat " +
        "EXP 10% lebih sedikit per level selisih, minimal 40%. " +
        "0 = ikut malam saat ini (Night I-VII: 1, 3, 6, 8, 11, 14, 15)."
    )]
    [Min(0)]
    public int recommendedLevel = 0;

    [Header("Kesulitan")]
    [Tooltip(
        "Tambahan level musuh di atas level saran (EnemyScaling). Statistik " +
        "prefab = level 1; tiap level menambah HP 6%, ATK 8%, DEF 4%. " +
        "Pakai 1-3 untuk encounter elite."
    )]
    [Range(0, 5)]
    public int levelBonus = 0;

    [Tooltip(
        "ON: party boleh kabur (Flee) dari battle ini bila dimulai dari simbol " +
        "musuh biasa. Battle cerita, bos, dan encounter yang menaikkan Story " +
        "Stage atau memutar cutscene tidak pernah bisa ditinggalkan."
    )]
    public bool allowFlee = true;

    // Encounter penting cerita: tidak muncul lagi dan tidak bisa ditinggal kabur.
    public bool IsStoryBattle =>
        storyStageAfterVictory > 0 ||
        !string.IsNullOrWhiteSpace(cutsceneAfterVictory) ||
        HasBoss();

    private bool HasBoss()
    {
        foreach (GameObject prefab in enemyPrefabs)
        {
            EnemyBattle enemy = prefab != null ? prefab.GetComponent<EnemyBattle>() : null;
            if (enemy != null && enemy.HasPhases) return true;
        }

        return false;
    }

    [Header("Hadiah")]
    [Tooltip(
        "Lantern Charm Vault yang didapat saat battle ini PERTAMA KALI " +
        "dimenangkan. Charm-nya dimiliki permanen dan langsung masuk " +
        "Lantern Satchel malam itu sebagai bonus di luar jatah 3. " +
        "None = tanpa charm. Daftar dan malam yang disarankan ada di " +
        "LanternCharmCatalog (keterangan Found In)."
    )]
    [LanternCharmId]
    public string rewardCharmId = "";

    [Header("Setelah Menang")]
    [Tooltip(
        "Story Stage yang diterapkan begitu seluruh musuh kalah. " +
        "0 = tidak mengubah apa pun.\n\n" +
        "Inilah cara memicu cutscene setelah battle: isi angka di sini, " +
        "lalu setel Play At Or After Story Stage pada StoryCutsceneDirector " +
        "di room tujuan dengan angka yang sama. Begitu pemain kembali ke " +
        "room, cutscene-nya jalan sendiri.\n\n" +
        "Nilainya ditaruh di encounter, bukan di BattleManager, karena " +
        "scene Battle dipakai bersama seluruh pertarungan -- tanpa ini " +
        "semua kemenangan akan menaikkan stage yang sama."
    )]
    [Min(0)]
    public int storyStageAfterVictory = 0;

    [Tooltip(
        "Cutscene Id yang langsung dimainkan begitu pemain kembali ke " +
        "room, TANPA menyentuh Story Stage sama sekali.\n\n" +
        "Pakai ini untuk cutscene yang memang cuma buntut pertarungan " +
        "dan tidak menandai kemajuan cerita. Isi dengan Cutscene Id " +
        "milik StoryCutsceneDirector di room tujuan, persis sama " +
        "ejaannya. Kosongkan kalau tidak ada.\n\n" +
        "Bisa dipakai bersamaan dengan Story Stage After Victory di " +
        "atas, atau sendirian."
    )]
    public string cutsceneAfterVictory = "";
}

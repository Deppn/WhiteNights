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

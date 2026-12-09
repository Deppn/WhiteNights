using System;
using UnityEngine;

/// <summary>
/// Memulai permainan baru langsung di pagi hari tertentu (menu Select Day).
/// Dipanggil setelah New Game mereset progres: story stage = hari - 1,
/// cutscene malam-malam sebelumnya ditandai selesai, level party sama dengan
/// level saran malam itu (HP penuh), dan barang cerita dari dungeon malam
/// sebelumnya diberikan (bagian lentera untuk frame Lanternworks dan skill,
/// kunci yang sudah diperbaiki).
/// Quest desa dari hari-hari sebelumnya ditandai selesai (dengan hadiahnya).
/// Rantai kunci Vault ikut diselesaikan: Rusty Key (malam 1) ditempa jadi Repaired
/// Key (malam 1), membuka laci Dungeon 1.2 jadi Vault Key (malam 2), membuka pintu
/// ke Dungeon 2.1 (malam 3). Dulu Select Day memberi Repaired Key mulai hari 3 dan
/// tidak pernah Vault Key, jadi pintu ke Dungeon 2.1 terkunci.
/// </summary>
public static class DayJump
{
    private static readonly string[] Nights = { "Malam I", "Malam II", "Malam III", "Malam IV", "Malam V", "Malam VI", "Malam VII" };

    // Didapat di malam itu, jadi dimiliki mulai hari berikutnya; usedUp = malam barang
    // itu habis dipakai (0 = tetap disimpan).
    private static readonly (int night, int usedUp, string itemId)[] StoryItems =
    {
        (1, 2, "RepairedKey"),
        (2, 0, "VaultKey"),
        (3, 0, "CoreFlame_Wisdom"),
        (4, 0, "CoreFlame_Death"),
        (5, 0, "CoreFlame_Time"),
        (6, 0, "CoreFlame_World")
    };

    // Penanda PlayerPrefs untuk hal yang sudah dikerjakan pada hari/malam itu.
    // Minigame desa ikut ditandai selesai supaya cahaya penandanya (LootGlow) padam;
    // dulu Litany hari 1 tetap bersinar di alun-alun setelah Select Day hari 2.
    private static readonly (int night, string key)[] StoryFlags =
    {
        (1, "CompletedMinigame_ChantTyping_Scene1_OneLevel"),
        (3, "CompletedMinigame_MG_VillageDay_OdellSafe"),
        (4, "CompletedMinigame_MG_VillageDay_BramDrums"),
        (5, "CompletedMinigame_MG_VillageDay_TobinDoor"),
        (1, "CollectedPickup_Pickup_D1_1_RustyKey"),
        (1, "CompletedMinigame_MG_D1_1_ForgeRhythm"),
        (2, "SolvedPuzzle_Puzzle_D1_2_DrawerLock"),
        (3, "UnlockedDoor_Door_D1_2_VaultKey"),
        (3, DoorHingeFixed.OpenedPrefix + "Door_D1_2_VaultKey")
    };

    [Serializable]
    private sealed class CutsceneList
    {
        [Serializable]
        public sealed class Scene
        {
            public string id;
            public string night;
        }

        public Scene[] cutscenes = Array.Empty<Scene>();
    }

    public static void Apply(int day)
    {
        day = Mathf.Clamp(day, 1, 7);
        StoryProgressManager.SetStage(day - 1, true);

        TextAsset source = Resources.Load<TextAsset>("Story/NoctisAlba_CutsceneLog");
        CutsceneList list = source != null ? JsonUtility.FromJson<CutsceneList>(source.text) : null;
        foreach (CutsceneList.Scene scene in list?.cutscenes ?? Array.Empty<CutsceneList.Scene>())
        {
            int night = Array.IndexOf(Nights, scene.night) + 1;
            if (night >= 1 && night < day) PlayerPrefs.SetInt("CompletedStoryCutscene_" + scene.id, 1);
        }

        // Quest dari hari yang dilewati dianggap sudah dikerjakan (hadiahnya diberikan),
        // supaya tanda "!" quest hari-hari sebelumnya tidak tertinggal di desa.
        // Dijalankan sebelum EXP disetel, jadi EXP hadiah quest tidak menggeser level saran.
        InventoryManager items = InventoryManager.Instance;
        foreach (TownNPCEntry npc in QuestManager.Catalog.npcs ?? Array.Empty<TownNPCEntry>())
        {
            foreach (TownQuest quest in npc?.quests ?? Array.Empty<TownQuest>())
            {
                if (quest == null || quest.day >= day || QuestManager.GetState(quest.id) == TownQuestState.Completed) continue;
                QuestManager.StartQuest(quest.id);
                QuestManager.CompleteQuest(quest.id, itemId => items != null ? items.FindItemData(itemId) : null);
            }
        }

        foreach (PartyMemberId id in (PartyMemberId[])Enum.GetValues(typeof(PartyMemberId)))
            PartyProgress.DebugSetExp(id, PartyProgress.ExpForLevel(id, PartyProgress.RecommendedLevel(null)));
        PartyProgress.RestAll();

        foreach ((int night, string key) in StoryFlags)
            if (night < day) PlayerPrefs.SetInt(key, 1);

        InventoryManager inventory = InventoryManager.Instance;
        if (inventory != null)
        {
            foreach ((int night, int usedUp, string itemId) in StoryItems)
            {
                if (night >= day || (usedUp > 0 && usedUp < day)) continue;
                InventoryItemData item = inventory.FindItemData(itemId);
                if (item != null && !inventory.HasItem(item, 1)) inventory.AddItem(item, 1);
            }
        }

        PlayerPrefs.Save();
    }
}

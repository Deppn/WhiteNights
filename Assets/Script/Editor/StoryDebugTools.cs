using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Uji alur cerita tanpa main dari awal (hanya saat Play mode):
/// Tools > Story > Debug: Lompat ke Hari N. Story stage di-set ke awal hari
/// itu, cutscene hari-hari sebelumnya ditandai selesai, item cerita dan charm
/// Vault yang semestinya sudah didapat diberikan, level party dinaikkan ke
/// level saran malam itu, lalu pagi dimuat di Village Day (Home_Morning).
/// </summary>
public static class StoryDebugTools
{
    private static readonly string[] Romans = { "I", "II", "III", "IV", "V", "VI", "VII" };

    [MenuItem("Tools/Story/Debug: Lompat ke Hari 2")] private static void Day2() => Debug.Log(Jump(2));
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 3")] private static void Day3() => Debug.Log(Jump(3));
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 4")] private static void Day4() => Debug.Log(Jump(4));
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 5")] private static void Day5() => Debug.Log(Jump(5));
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 6")] private static void Day6() => Debug.Log(Jump(6));
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 7")] private static void Day7() => Debug.Log(Jump(7));

    [MenuItem("Tools/Story/Debug: Lompat ke Hari 2", true)]
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 3", true)]
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 4", true)]
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 5", true)]
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 6", true)]
    [MenuItem("Tools/Story/Debug: Lompat ke Hari 7", true)]
    private static bool CanJump() => EditorApplication.isPlaying;

    public static string Jump(int day)
    {
        if (!EditorApplication.isPlaying) return "Jalankan saat Play mode.";

        var log = new StringBuilder("[Story Debug] Lompat ke Hari " + day + ":\n");

        // Cutscene malam-malam sebelumnya selesai.
        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText("Assets/Story/NoctisAlba_Cutscenes.json"));
        int done = 0;
        foreach (Entry entry in catalog.cutscenes)
        {
            int night = Array.IndexOf(Romans, (entry.night ?? string.Empty).Replace("Malam ", string.Empty).Trim()) + 1;
            if (night <= 0 || night >= day) continue;
            PlayerPrefs.SetInt("CompletedStoryCutscene_" + entry.id, 1);
            done++;
        }
        log.AppendLine($"- {done} cutscene sebelumnya ditandai selesai");

        // Item cerita yang semestinya sudah dimiliki.
        Give(log, day >= 3, "VaultKey");
        Give(log, day >= 4, "CoreFlame_Wisdom");
        Give(log, day >= 5, "CoreFlame_Death");
        Give(log, day >= 6, "CoreFlame_Time");
        Give(log, day >= 7, "CoreFlame_World");
        if (day >= 3) PlayerPrefs.SetInt("UnlockedDoor_Door_D1_2_VaultKey", 1);

        // Charm Vault dari battle malam-malam sebelumnya.
        foreach (string guid in AssetDatabase.FindAssets("t:BattleEncounterData"))
        {
            var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(AssetDatabase.GUIDToAssetPath(guid));
            if (string.IsNullOrEmpty(encounter.rewardCharmId) || encounter.name.Length < 2 || encounter.name[0] != 'N') continue;
            if (!int.TryParse(encounter.name.Substring(1, 1), out int night) || night >= day) continue;
            Lanternworks.SetFoundForTesting(encounter.rewardCharmId, true);
            log.AppendLine("- charm " + encounter.rewardCharmId);
        }

        // Story stage awal hari itu (fase ekspedisi otomatis baru per hari).
        StoryProgressManager.SetStage(day - 1, true);

        // Level party minimal = level saran malam itu.
        int level = PartyProgress.RecommendedLevel(null);
        foreach (PartyMemberId id in Enum.GetValues(typeof(PartyMemberId)).Cast<PartyMemberId>())
        {
            if (PartyProgress.Level(id) < level) PartyProgress.DebugSetExp(id, PartyProgress.ExpForLevel(id, level));
        }
        PartyProgress.RestAll();
        log.AppendLine($"- party minimal Lv {level}, HP penuh");

        PlayerPrefs.Save();
        bool travelled = ScenePortal.TravelTo("Village Day", "Home_Morning");
        log.AppendLine(travelled ? "- memuat Village Day (Home_Morning)" : "- GAGAL memuat Village Day (sedang pindah scene?)");
        return log.ToString();
    }

    private static void Give(StringBuilder log, bool when, string itemId)
    {
        if (!when || InventoryManager.Instance == null) return;
        InventoryItemData item = AssetDatabase.FindAssets("t:InventoryItemData")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<InventoryItemData>)
            .FirstOrDefault(i => i != null && i.itemId == itemId);
        if (item == null || InventoryManager.Instance.HasItemById(itemId, 1)) return;
        InventoryManager.Instance.AddItem(item, 1);
        log.AppendLine("- item " + item.itemName);
    }

    [Serializable] private sealed class Catalog { public Entry[] cutscenes; }
    [Serializable] private sealed class Entry { public string id; public string night; }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = SceneSetupKit;

/// <summary>
/// Pemeriksa alur cerita Hari 1-7 tanpa Play mode: setiap cutscene punya
/// pemicu, syaratnya pasti bisa terpenuhi (tidak bergantung pada adegan
/// opsional), goal tiap malam tercapai lewat event, dan portal antar-area
/// terbuka pada malamnya. Hasil: Artifacts/SceneSetup/flow_check.md.
/// Bridge: flow-check|all
/// </summary>
public static class StoryFlowCheck
{
    private static readonly string[] Scenes = { "Village Day", "Forest", "Dungeon 1.1", "Dungeon 1.2", "Dungeon 2.1", "Dungeon 3.1", "Dungeon 4.1", "Dungeon 5.1" };
    private static readonly HashSet<string> Deferred = new HashSet<string> { "N7_03_Families", "N7_04_NoWish", "N7_05_Ending" };

    private sealed class Info
    {
        public string id, scene, trigger;
        public int from, until;
        public string[] required;
        public bool optional;
    }

    public static string Run()
    {
        var infos = new Dictionary<string, Info>();
        var chained = new Dictionary<string, string>();   // id -> pemicu dari event lain
        var goals = new List<string>();
        var portals = new List<string>();
        var log = new StringBuilder();

        // Pemicu dari data: NPC harian, quest diterima, battle (cutscene setelah menang).
        var npcCutscenes = new HashSet<string>();
        var questCutscenes = new HashSet<string>();
        foreach (TownNPCEntry npc in QuestManager.Catalog.npcs)
        {
            foreach (TownNPCDay day in npc.days ?? new TownNPCDay[0]) if (!string.IsNullOrEmpty(day.cutscene)) npcCutscenes.Add(day.cutscene);
            foreach (TownQuest quest in npc.quests ?? new TownQuest[0]) if (!string.IsNullOrEmpty(quest?.cutscene)) questCutscenes.Add(quest.cutscene);
        }

        var battleCutscenes = new Dictionary<string, string>();
        foreach (string guid in AssetDatabase.FindAssets("t:BattleEncounterData"))
        {
            var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(AssetDatabase.GUIDToAssetPath(guid));
            if (!string.IsNullOrEmpty(encounter.cutsceneAfterVictory)) battleCutscenes[encounter.cutsceneAfterVictory] = encounter.name;
        }

        foreach (string sceneName in Scenes)
        {
            Scene scene = K.Open(sceneName);
            try
            {
                var areas = K.All<CutsceneAreaTrigger>(scene).ToList();
                foreach (MonoBehaviour behaviour in K.All<MonoBehaviour>(scene).Where(b => b != null))
                {
                    // Event yang memanggil PlayCutscene / ReachGoal dari komponen lain.
                    foreach (string field in new[] { "onCutsceneFinished", "onMinigameCompleted", "onItemPickedUp", "onPuzzleSolved" })
                    {
                        var property = new SerializedObject(behaviour).FindProperty(field + ".m_PersistentCalls.m_Calls");
                        for (int i = 0; property != null && i < property.arraySize; i++)
                        {
                            var call = property.GetArrayElementAtIndex(i);
                            var target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                            string method = call.FindPropertyRelative("m_MethodName").stringValue;
                            if (method == "PlayCutscene" && target is StoryCutsceneDirector next)
                                chained[Id(next)] = behaviour.GetType().Name + " " + (behaviour is StoryCutsceneDirector d ? Id(d) : behaviour.name);
                            if (method == "ReachGoal" && target is ExpeditionGoal goal)
                            {
                                var gate = goal.GetComponentInParent<StoryStageActive>(true);
                                goals.Add($"{sceneName}: {goal.name} (stage {(gate != null ? gate.fromStage + "-" + gate.untilStage : "selalu")}) <- {(behaviour is StoryCutsceneDirector d2 ? Id(d2) : behaviour.name)}.{field}");
                            }
                        }
                    }

                    if (behaviour is StoryCutsceneDirector director)
                    {
                        var so = new SerializedObject(director);
                        var info = new Info
                        {
                            id = Id(director),
                            scene = sceneName,
                            from = so.FindProperty("playAtOrAfterStoryStage").intValue,
                            until = so.FindProperty("doNotPlayAtOrAfterStoryStage").intValue,
                            required = director.requiredCutsceneIds ?? new string[0]
                        };
                        if (so.FindProperty("playAutomaticallyOnSceneStart").boolValue) info.trigger = "Auto";
                        else if (areas.Any(a => a.director == director)) info.trigger = "Area";
                        infos[info.id] = info;
                    }

                    if (behaviour is ScenePortal portal)
                    {
                        var pso = new SerializedObject(portal);
                        portals.Add($"{sceneName} -> {pso.FindProperty("targetSceneName").stringValue}: mulai stage {portal.minimumStoryStage}");
                    }
                }
            }
            finally
            {
                K.CloseIfNotActive(scene);
            }
        }

        // Lengkapi pemicu & tandai cutscene opsional (bisa tidak pernah dimainkan).
        foreach (Info info in infos.Values)
        {
            if (info.trigger == null && chained.TryGetValue(info.id, out string by)) info.trigger = "Event (" + by + ")";
            if (info.trigger == null && battleCutscenes.TryGetValue(info.id, out string battle)) info.trigger = "Battle (" + battle + ")";
            if (info.trigger == null && npcCutscenes.Contains(info.id)) info.trigger = "NPC [F]";
            if (info.trigger == null && questCutscenes.Contains(info.id)) info.trigger = "Quest diterima";
            info.optional = info.trigger == "NPC [F]" || info.trigger == "Quest diterima" || (info.trigger != null && info.trigger.StartsWith("Area") && info.scene == "Village Day");
        }

        log.AppendLine("# Pemeriksaan alur cerita " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        log.AppendLine();
        log.AppendLine("Opsional = cutscene yang bisa terlewat (bicara NPC, quest, area di kota). Cutscene wajib tidak boleh mensyaratkan cutscene opsional.");
        log.AppendLine();

        var catalog = JsonUtility.FromJson<Catalog>(File.ReadAllText("Assets/Story/NoctisAlba_Cutscenes.json"));
        int problems = 0;
        foreach (CatalogEntry entry in catalog.cutscenes)
        {
            if (Deferred.Contains(entry.id)) continue;
            if (!infos.TryGetValue(entry.id, out Info info))
            {
                log.AppendLine($"- MASALAH: `{entry.id}` belum punya director");
                problems++;
                continue;
            }

            var notes = new List<string>();
            if (info.trigger == null) notes.Add("TIDAK ADA PEMICU");
            foreach (string req in info.required)
            {
                if (!infos.TryGetValue(req, out Info r)) { notes.Add($"syarat {req} TIDAK ADA"); continue; }
                if (r.from > info.from) notes.Add($"syarat {req} baru bisa di stage {r.from} (> {info.from})");
                if (r.optional && !info.optional) notes.Add($"syarat {req} OPSIONAL padahal {info.id} wajib");
            }

            if (notes.Count > 0) problems++;
            log.AppendLine($"- {(notes.Count > 0 ? "MASALAH" : "OK")} `{info.id}` [{info.scene}] stage {info.from}-{info.until}, pemicu: {info.trigger ?? "-"}{(info.optional ? " (opsional)" : "")}" +
                           $"{(info.required.Length > 0 ? ", syarat: " + string.Join(", ", info.required) : "")}{(notes.Count > 0 ? " — " + string.Join("; ", notes) : "")}");
        }

        log.AppendLine();
        log.AppendLine("## Goal per malam");
        foreach (string goal in goals.Distinct()) log.AppendLine("- " + goal);
        log.AppendLine();
        log.AppendLine("## Portal");
        foreach (string portal in portals) log.AppendLine("- " + portal);

        string report = $"Masalah: {problems}\n" + log;
        Directory.CreateDirectory("Artifacts/SceneSetup");
        File.WriteAllText("Artifacts/SceneSetup/flow_check.md", report);
        return report;
    }

    private static string Id(StoryCutsceneDirector director) => new SerializedObject(director).FindProperty("cutsceneId").stringValue;

    [Serializable] private sealed class Catalog { public CatalogEntry[] cutscenes; }
    [Serializable] private sealed class CatalogEntry { public string id; public string night; }
}

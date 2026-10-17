using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Audit isi semua scene game (kecuali prototipe 1-5): skrip/prefab hilang,
/// referensi rusak atau kosong, portal dan spawn, cutscene, quest trigger, NPC
/// kota, battle, dan marker rancangan dungeon (DungeonMarker) yang belum diisi.
/// Hanya membaca. Scene yang belum terbuka dibuka additive lalu ditutup lagi
/// tanpa disimpan; scene yang sudah terbuka diperiksa apa adanya.
/// Hasil: Artifacts/SceneAudit/report.md (bridge: audit-scenes).
/// </summary>
public static class SceneAuditTools
{
    private const string Folder = "Artifacts/SceneAudit";
    private const float MarkerRadius = 10f;
    private static readonly HashSet<string> Prototype = new HashSet<string> { "1", "2", "3", "4", "5" };
    private static readonly Regex CutsceneId = new Regex(@"\b(?:N\d_\d\d_[A-Za-z]+|EX_\d\d_[A-Za-z]+)\b");

    private sealed class Placed
    {
        public string kind;
        public string path;
        public Vector3 position;
        public string detail;
    }

    private sealed class SceneData
    {
        public string name;
        public string path;
        public bool inBuild;
        public bool buildEnabled;
        public bool wasOpen;
        public readonly List<string> problems = new List<string>();
        public readonly List<string> notes = new List<string>();
        public readonly Dictionary<string, List<string>> unassigned = new Dictionary<string, List<string>>();
        public readonly HashSet<string> spawnIds = new HashSet<string>();
        public readonly List<(string source, string scene, string spawn)> exits = new List<(string, string, string)>();
        public readonly Dictionary<string, string> cutscenes = new Dictionary<string, string>();
        public readonly Dictionary<string, List<string>> questTriggers = new Dictionary<string, List<string>>();
        public readonly HashSet<string> townNpcs = new HashSet<string>();
        public readonly List<string> battles = new List<string>();
        public readonly List<Placed> placed = new List<Placed>();
        public readonly List<(DungeonMarkerType type, string note, string path, Vector3 position)> markers =
            new List<(DungeonMarkerType, string, string, Vector3)>();
        public readonly List<(string id, string path)> pickupIds = new List<(string, string)>();
        public readonly List<(string id, string path)> gateIds = new List<(string, string)>();
        public readonly Dictionary<string, int> counts = new Dictionary<string, int>();
    }

    [Serializable]
    private sealed class CutsceneCatalog
    {
        public CutsceneEntry[] cutscenes;
    }

    [Serializable]
    private sealed class CutsceneEntry
    {
        public string id;
        public string title;
        public string night;
        public string scene;
    }

    [MenuItem("Tools/Audit/Audit Semua Scene")]
    public static void RunFromMenu() => Debug.Log(Run());

    public static string Run()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return "Keluar dari Play mode dulu.";
        }

        EditorBuildSettingsScene[] build = EditorBuildSettings.scenes;
        List<string> paths = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => !Prototype.Contains(Path.GetFileNameWithoutExtension(p)))
            .OrderBy(p => p)
            .ToList();

        var scenes = new List<SceneData>();
        foreach (string path in paths)
        {
            var data = new SceneData { name = Path.GetFileNameWithoutExtension(path), path = path };
            EditorBuildSettingsScene entry = build.FirstOrDefault(b => b.path == path);
            data.inBuild = entry != null;
            data.buildEnabled = entry != null && entry.enabled;

            Scene scene = SceneManager.GetSceneByPath(path);
            data.wasOpen = scene.IsValid() && scene.isLoaded;
            bool opened = false;

            try
            {
                if (!data.wasOpen)
                {
                    scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                    opened = true;
                }

                AuditScene(scene, data);
            }
            catch (Exception exception)
            {
                data.problems.Add("Audit gagal: " + exception.Message);
            }
            finally
            {
                if (opened && scene.IsValid())
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }

            scenes.Add(data);
        }

        string report = BuildReport(scenes, build);
        Directory.CreateDirectory(Folder);
        File.WriteAllText(Path.Combine(Folder, "report.md"), report);
        return report;
    }

    // -------------------
    // Per scene
    // -------------------
    private static void AuditScene(Scene scene, SceneData data)
    {
        GameObject[] roots = scene.GetRootGameObjects();
        var objects = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).Select(t => t.gameObject).ToList();

        foreach (GameObject go in objects)
        {
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (missing > 0)
            {
                data.problems.Add($"Skrip hilang ({missing}) di `{PathOf(go)}`");
            }

            if (PrefabUtility.IsPrefabAssetMissing(go) && PrefabUtility.IsOutermostPrefabInstanceRoot(go))
            {
                data.problems.Add($"Prefab sumbernya terhapus: `{PathOf(go)}`");
            }
        }

        foreach (MonoBehaviour behaviour in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
        {
            if (behaviour == null)
            {
                continue;
            }

            try
            {
                CheckReferences(behaviour, data);
                Collect(behaviour, data);
            }
            catch (Exception exception)
            {
                data.problems.Add($"Gagal membaca {behaviour.GetType().Name} di `{PathOf(behaviour.gameObject)}`: {exception.Message}");
            }
        }

        foreach (string duplicate in data.spawnIds.Where(id => id.EndsWith("#dup")).ToList())
        {
            data.problems.Add("Spawn Id ganda: " + duplicate.Replace("#dup", string.Empty));
        }
    }

    private static void Count(SceneData data, string key)
    {
        data.counts[key] = data.counts.TryGetValue(key, out int value) ? value + 1 : 1;
    }

    private static void Collect(MonoBehaviour behaviour, SceneData data)
    {
        string type = behaviour.GetType().Name;
        string path = PathOf(behaviour.gameObject);
        var so = new SerializedObject(behaviour);
        string S(string name) => so.FindProperty(name)?.stringValue ?? string.Empty;
        UnityEngine.Object O(string name) => so.FindProperty(name)?.objectReferenceValue;
        Vector3 position = behaviour.transform.position;

        switch (behaviour)
        {
            case ScenePortal _:
                Count(data, "ScenePortal");
                data.exits.Add(($"ScenePortal `{path}`", S("targetSceneName"), S("targetSpawnId")));
                return;

            case PartyDepartureInteraction _:
                Count(data, "PartyDepartureInteraction");
                data.exits.Add(($"Gerobak `{path}`", S("destinationScene"), S("destinationSpawnId")));
                if (O("confirmationPanel") == null) data.problems.Add($"Gerobak `{path}`: Confirmation Panel kosong");
                return;

            case ReturnToVillageInteraction _:
                Count(data, "ReturnToVillageInteraction");
                data.exits.Add(($"Pulang ke village `{path}`", S("villageScene"), S("villageSpawnId")));
                return;

            case SleepInteraction _:
                Count(data, "SleepInteraction");
                data.exits.Add(($"Tidur `{path}`", S("morningScene"), S("morningSpawnId")));
                return;

            case SceneSpawnPoint _:
                string spawn = S("spawnId");
                if (!data.spawnIds.Add(spawn)) data.spawnIds.Add(spawn + "#dup");
                return;

            case SceneSpawnManager _:
                data.problems.Add($"SceneSpawnManager lama masih terpasang di `{path}` (sudah tidak dipakai, hapus komponennya)");
                return;

            case StoryCutsceneDirector _:
                Count(data, "StoryCutsceneDirector");
                string id = S("cutsceneId").Trim();
                if (string.IsNullOrEmpty(id)) data.problems.Add($"StoryCutsceneDirector tanpa Cutscene Id di `{path}`");
                else if (data.cutscenes.ContainsKey(id)) data.problems.Add($"Cutscene Id ganda `{id}` di `{path}` dan `{data.cutscenes[id]}`");
                else data.cutscenes[id] = path;
                return;

            case QuestObjectiveTrigger trigger:
                Count(data, "QuestObjectiveTrigger");
                if (!data.questTriggers.TryGetValue(trigger.questId ?? string.Empty, out List<string> list))
                {
                    data.questTriggers[trigger.questId ?? string.Empty] = list = new List<string>();
                }

                list.Add(trigger.objectiveId);
                data.placed.Add(new Placed { kind = "Item", path = path, position = position, detail = "QuestObjectiveTrigger " + trigger.questId });
                return;

            case TownNPC npc:
                Count(data, "TownNPC");
                data.townNpcs.Add(npc.npcId);
                return;

            case RoamingEnemy _:
            case BattleTrigger _:
            case StoryBattleTrigger _:
                Count(data, "Battle");
                var encounter = O("encounter") as BattleEncounterData;
                string battleScene = S("battleSceneName");
                data.battles.Add($"`{path}` ({type}) → {(encounter != null ? "**" + encounter.name + "**" : "encounter kosong")}, scene `{battleScene}`");
                if (battleScene != "Battle") data.problems.Add($"{type} `{path}`: Battle Scene Name = `{battleScene}` (harus `Battle`)");
                data.placed.Add(new Placed { kind = "Battle", path = path, position = position, detail = encounter != null ? encounter.name : "(kosong)" });
                return;

            case WorldItemPickup _:
                Count(data, "WorldItemPickup");
                var item = O("itemData") as InventoryItemData;
                data.pickupIds.Add((S("pickupId"), path));
                data.placed.Add(new Placed { kind = "Item", path = path, position = position, detail = item != null ? item.name : "(item kosong)" });
                if (item == null) data.problems.Add($"WorldItemPickup `{path}`: Item Data kosong");
                return;

            case StoryCutsceneItemReward _:
                data.placed.Add(new Placed { kind = "Item", path = path, position = position, detail = type });
                return;

            case MinigameUnlockGate _:
                Count(data, "MinigameUnlockGate");
                data.gateIds.Add((S("gateId"), path));
                data.placed.Add(new Placed { kind = "Minigame", path = path, position = position, detail = S("gateId") });
                data.placed.Add(new Placed { kind = "Puzzle", path = path, position = position, detail = S("gateId") });
                return;

            case PuzzleItemSocket _:
            case HiddenClueReveal _:
            case DungeonShelfShortcut _:
                Count(data, type);
                data.placed.Add(new Placed { kind = "Puzzle", path = path, position = position, detail = type });
                return;

            case ExpeditionGoal _:
                Count(data, "ExpeditionGoal");
                return;

            case CampfireRestPoint _:
                Count(data, "CampfireRestPoint");
                return;

            case PersistentGameSystems _:
                Count(data, "PersistentGameSystems");
                return;

            case PersistentPlayerRig _:
                Count(data, "PersistentPlayerRig");
                return;

            case DungeonMarker marker:
                data.markers.Add((marker.type, marker.note, path, position));
                return;
        }

        if (type.EndsWith("Minigame"))
        {
            Count(data, "Minigame");
            data.placed.Add(new Placed { kind = "Minigame", path = path, position = position, detail = type });
            data.placed.Add(new Placed { kind = "Puzzle", path = path, position = position, detail = type });
        }
    }

    // Referensi rusak (objek yang ditunjuk sudah dihapus) selalu masalah.
    // Referensi kosong hanya dicatat untuk field yang tidak bertanda opsional.
    private static void CheckReferences(MonoBehaviour behaviour, SceneData data)
    {
        Type type = behaviour.GetType();
        if (type.Assembly.GetName().Name != "Assembly-CSharp" || behaviour is DungeonMarker)
        {
            return;
        }

        var so = new SerializedObject(behaviour);
        SerializedProperty property = so.GetIterator();
        bool enterChildren = true;

        while (property.NextVisible(enterChildren))
        {
            enterChildren = true;

            if (property.propertyType != SerializedPropertyType.ObjectReference || property.name == "m_Script")
            {
                continue;
            }

            if (property.objectReferenceValue != null)
            {
                continue;
            }

            if (property.objectReferenceInstanceIDValue != 0)
            {
                data.problems.Add($"Referensi rusak (Missing) {type.Name}.{property.propertyPath} di `{PathOf(behaviour.gameObject)}`");
                continue;
            }

            if (property.depth != 0 || IsOptional(type, property.name))
            {
                continue;
            }

            string key = type.Name + "." + property.name;
            if (!data.unassigned.TryGetValue(key, out List<string> list))
            {
                data.unassigned[key] = list = new List<string>();
            }

            list.Add(PathOf(behaviour.gameObject));
        }
    }

    private static readonly string[] OptionalWords = { "opsional", "optional", "kosong", "boleh", "fallback", "otomatis", "jika ada", "kalau ada" };

    private static bool IsOptional(Type type, string fieldName)
    {
        for (Type t = type; t != null && t != typeof(MonoBehaviour); t = t.BaseType)
        {
            FieldInfo field = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (field == null) continue;

            string tooltip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? string.Empty;
            string lower = tooltip.ToLowerInvariant();
            return OptionalWords.Any(lower.Contains);
        }

        return false;
    }

    // -------------------
    // Laporan
    // -------------------
    private static string BuildReport(List<SceneData> scenes, EditorBuildSettingsScene[] build)
    {
        var report = new StringBuilder();
        var byName = scenes.ToDictionary(s => s.name, s => s, StringComparer.OrdinalIgnoreCase);
        var allNames = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" })
            .Select(g => Path.GetFileNameWithoutExtension(AssetDatabase.GUIDToAssetPath(g)))
            .ToHashSet(StringComparer.Ordinal);

        report.AppendLine("# Audit scene " + DateTime.Now.ToString("yyyy-MM-dd HH:mm"));
        report.AppendLine();

        // Build Settings
        report.AppendLine("## Build Settings");
        foreach (SceneData scene in scenes)
        {
            if (!scene.inBuild) report.AppendLine($"- BELUM masuk Build Settings: `{scene.name}`");
            else if (!scene.buildEnabled) report.AppendLine($"- Ada tapi nonaktif di Build Settings: `{scene.name}`");
        }

        foreach (EditorBuildSettingsScene entry in build)
        {
            if (!File.Exists(entry.path)) report.AppendLine($"- Entri Build Settings menunjuk file yang tidak ada: `{entry.path}`");
        }

        report.AppendLine();

        // Portal dan spawn lintas scene
        report.AppendLine("## Portal, gerobak, pulang, tidur (tujuan & spawn)");
        foreach (SceneData scene in scenes)
        {
            foreach ((string source, string target, string spawn) in scene.exits)
            {
                string status;
                if (string.IsNullOrWhiteSpace(target)) status = "TUJUAN KOSONG";
                else if (!allNames.Contains(target)) status = $"scene `{target}` TIDAK ADA (cek ejaan, mis. `VIllage Night`)";
                else if (!byName.TryGetValue(target, out SceneData targetScene)) status = $"→ `{target}` (scene prototipe/tidak diaudit)";
                else if (!targetScene.inBuild || !targetScene.buildEnabled) status = $"→ `{target}` belum aktif di Build Settings";
                else if (string.IsNullOrWhiteSpace(spawn)) status = $"→ `{target}`, Spawn Id kosong";
                else if (!targetScene.spawnIds.Contains(spawn)) status = $"→ `{target}`: spawn `{spawn}` BELUM ADA di scene tujuan";
                else status = "OK";

                if (status != "OK") report.AppendLine($"- [{scene.name}] {source}: {status}");
            }
        }

        report.AppendLine();

        // Cutscene
        report.AppendLine("## Cutscene (NoctisAlba_Cutscenes.json)");
        var catalogAsset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Story/NoctisAlba_Cutscenes.json");
        CutsceneCatalog catalog = catalogAsset != null ? JsonUtility.FromJson<CutsceneCatalog>(catalogAsset.text) : null;
        var allDirectors = scenes.SelectMany(s => s.cutscenes.Keys.Select(id => (id, scene: s.name))).ToList();
        if (catalog?.cutscenes != null)
        {
            foreach (CutsceneEntry entry in catalog.cutscenes)
            {
                var found = allDirectors.Where(d => d.id == entry.id).Select(d => d.scene).ToList();
                if (found.Count == 0) report.AppendLine($"- BELUM ADA director: `{entry.id}` ({entry.night}, rencana scene: {entry.scene}) — {entry.title}");
            }

            var known = new HashSet<string>(catalog.cutscenes.Select(c => c.id));
            foreach ((string id, string scene) in allDirectors.Where(d => !known.Contains(d.id) && CutsceneId.IsMatch(d.id)))
            {
                report.AppendLine($"- Director `{id}` di {scene} tidak ada di JSON");
            }
        }

        report.AppendLine();

        // Quest kota
        report.AppendLine("## Quest kota (NoctisAlba_TownNPCs.json)");
        TownNPCCatalog npcCatalog = QuestManager.Catalog;
        var townNpcs = scenes.Where(s => s.name.StartsWith("Village", StringComparison.OrdinalIgnoreCase) || s.name.StartsWith("VIllage", StringComparison.Ordinal))
            .SelectMany(s => s.townNpcs).ToHashSet();
        var triggers = scenes.SelectMany(s => s.questTriggers).GroupBy(p => p.Key)
            .ToDictionary(g => g.Key, g => g.SelectMany(p => p.Value).ToList());

        if (npcCatalog?.npcs != null)
        {
            foreach (TownNPCEntry npc in npcCatalog.npcs)
            {
                if (npc == null) continue;
                if (!townNpcs.Contains(npc.id)) report.AppendLine($"- NPC `{npc.id}` ({npc.name}) belum ada sebagai TownNPC di Village Day/Night");

                foreach (TownQuest quest in npc.quests ?? Array.Empty<TownQuest>())
                {
                    if (quest == null) continue;
                    string kind = (quest.type ?? "talk").ToLowerInvariant();

                    if (kind == "talk")
                    {
                        if (!string.IsNullOrEmpty(quest.target) && !townNpcs.Contains(quest.target))
                            report.AppendLine($"- Quest `{quest.id}` (D{quest.day}, {quest.title}): NPC tujuan `{quest.target}` belum ada");
                    }
                    else
                    {
                        int needed = Mathf.Max(1, kind == "collect" ? quest.count : 1);
                        int have = triggers.TryGetValue(quest.id, out List<string> ids) ? ids.Count : 0;
                        if (have < needed)
                            report.AppendLine($"- Quest `{quest.id}` (D{quest.day}, {quest.title}, {kind}): trigger {have}/{needed}. Setup: {quest.setup}");
                    }

                    if (!string.IsNullOrEmpty(quest.cutscene) && !allDirectors.Any(d => d.id == quest.cutscene))
                        report.AppendLine($"- Quest `{quest.id}`: cutscene `{quest.cutscene}` belum punya director");
                }
            }
        }

        foreach (KeyValuePair<string, List<string>> pair in triggers)
        {
            if (npcCatalog?.npcs != null && !npcCatalog.npcs.Any(n => n?.quests != null && n.quests.Any(q => q?.id == pair.Key)))
                report.AppendLine($"- QuestObjectiveTrigger memakai questId `{pair.Key}` yang tidak ada di JSON ({pair.Value.Count} buah)");
        }

        report.AppendLine();

        // Id simpanan ganda lintas scene
        report.AppendLine("## Id simpanan ganda");
        foreach (var group in scenes.SelectMany(s => s.pickupIds.Select(p => (p.id, where: s.name + " " + p.path))).GroupBy(p => p.id).Where(g => g.Count() > 1))
            report.AppendLine($"- Pickup Id `{group.Key}` dipakai {group.Count()}x: {string.Join("; ", group.Select(g => g.where))}");
        foreach (var group in scenes.SelectMany(s => s.gateIds.Select(p => (p.id, where: s.name + " " + p.path))).GroupBy(p => p.id).Where(g => g.Count() > 1))
            report.AppendLine($"- Gate Id `{group.Key}` dipakai {group.Count()}x: {string.Join("; ", group.Select(g => g.where))}");
        report.AppendLine();

        // Encounter
        report.AppendLine("## Encounter battle");
        foreach (string guid in AssetDatabase.FindAssets("t:BattleEncounterData"))
        {
            var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(AssetDatabase.GUIDToAssetPath(guid));
            bool used = scenes.Any(s => s.placed.Any(p => p.kind == "Battle" && p.detail == encounter.name));
            report.AppendLine($"- `{AssetDatabase.GUIDToAssetPath(guid)}`: {encounter.enemyPrefabs.Count} musuh, charm `{(string.IsNullOrEmpty(encounter.rewardCharmId) ? "-" : encounter.rewardCharmId)}`, " +
                $"{(used ? "dipakai di scene" : "BELUM dipakai di scene mana pun (bisa juga lewat prefab simbol)")}");
        }

        report.AppendLine();

        // Per scene
        foreach (SceneData scene in scenes)
        {
            report.AppendLine($"## {scene.name}{(scene.wasOpen ? " (sedang terbuka di editor)" : string.Empty)}");
            report.AppendLine("Isi: " + (scene.counts.Count == 0 ? "-" : string.Join(", ", scene.counts.OrderBy(p => p.Key).Select(p => p.Key + " " + p.Value))));

            foreach (string problem in scene.problems.Distinct().Take(40)) report.AppendLine("- MASALAH: " + problem);
            if (scene.problems.Distinct().Count() > 40) report.AppendLine($"- ... {scene.problems.Distinct().Count() - 40} masalah lain");

            foreach (string battle in scene.battles) report.AppendLine("- Battle: " + battle);

            foreach ((DungeonMarkerType type, string note, string path, Vector3 position) in scene.markers)
            {
                string status = MarkerStatus(scene, type, note, position);
                if (status != null) report.AppendLine($"- Marker {type} \"{note}\" (`{path}`): {status}");
            }

            foreach (KeyValuePair<string, List<string>> pair in scene.unassigned.OrderBy(p => p.Key))
            {
                report.AppendLine($"- Kosong: {pair.Key} ({pair.Value.Count}x) mis. `{pair.Value[0]}`");
            }

            report.AppendLine();
        }

        return report.ToString();
    }

    // null = sudah terisi (tidak dilaporkan).
    private static string MarkerStatus(SceneData scene, DungeonMarkerType type, string note, Vector3 position)
    {
        switch (type)
        {
            case DungeonMarkerType.Cutscene:
                var ids = CutsceneId.Matches(note ?? string.Empty).Cast<Match>().Select(m => m.Value).ToList();
                var missing = ids.Where(id => !scene.cutscenes.ContainsKey(id)).ToList();
                return missing.Count == 0 ? null : "director belum ada: " + string.Join(", ", missing);

            case DungeonMarkerType.Note:
                return null;
        }

        string kind = type.ToString();
        Placed nearest = scene.placed
            .Where(p => p.kind == kind)
            .OrderBy(p => Flat(p.position - position))
            .FirstOrDefault();

        if (nearest != null && Flat(nearest.position - position) <= MarkerRadius)
        {
            return null;
        }

        return nearest == null
            ? "BELUM DIPASANG (tidak ada komponen " + kind + " di scene ini)"
            : $"BELUM DIPASANG (terdekat {Flat(nearest.position - position):0} m: `{nearest.path}` {nearest.detail})";
    }

    private static float Flat(Vector3 delta) => new Vector2(delta.x, delta.z).magnitude;

    private static string PathOf(GameObject go)
    {
        var parts = new List<string>();
        for (Transform t = go.transform; t != null; t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }
}

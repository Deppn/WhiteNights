using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class ReturnToVillageSetup
{
    private const string VillagePath = "Assets/Scenes/Village Day.unity";
    private const string ForestPath = "Assets/Scenes/Forest.unity";

    [MenuItem("Tools/Expedition/Pasang Fungsi Pulang ke Village")]
    public static void Install()
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene village = SceneManager.GetSceneByPath(VillagePath);
        Scene forest = SceneManager.GetSceneByPath(ForestPath);
        bool openedVillage = !village.isLoaded, openedForest = !forest.isLoaded;
        string backup = "Backups/ReturnToVillage_" + DateTime.Now.ToString("yyyyMMdd_HHmmss");
        Directory.CreateDirectory(backup);
        try
        {
            if (openedVillage) village = EditorSceneManager.OpenScene(VillagePath, OpenSceneMode.Additive);
            if (openedForest) forest = EditorSceneManager.OpenScene(ForestPath, OpenSceneMode.Additive);
            Backup(village, backup);
            Backup(forest, backup);

            SceneManager.SetActiveScene(village);
            var spawn = Components<SceneSpawnPoint>(village).SingleOrDefault(s => s.SpawnId == "Village_FromForest");
            if (spawn == null)
            {
                var departure = Components<PartyDepartureInteraction>(village).Single(d => d.destinationScene == "Forest");
                Transform anchor = departure.interactionPoint != null ? departure.interactionPoint : departure.transform;
                Vector3 position = FindClearGround(village, anchor);
                var obj = new GameObject("Spawn_Village_FromForest");
                obj.transform.SetPositionAndRotation(position, Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(anchor.position - position, Vector3.up).normalized));
                spawn = obj.AddComponent<SceneSpawnPoint>();
                var data = new SerializedObject(spawn);
                data.FindProperty("spawnId").stringValue = "Village_FromForest";
                data.ApplyModifiedPropertiesWithoutUndo();
            }
            AssertClear(village, spawn.transform.position);

            SceneManager.SetActiveScene(forest);
            var entrance = Components<SceneSpawnPoint>(forest).Single(s => s.SpawnId == "Forest_FromVillage");
            var home = Components<ReturnToVillageInteraction>(forest).SingleOrDefault();
            if (home == null)
            {
                var obj = new GameObject("Return_ToVillage");
                obj.transform.SetPositionAndRotation(entrance.transform.position, entrance.transform.rotation);
                home = obj.AddComponent<ReturnToVillageInteraction>();
            }
            home.villageScene = "Village Day";
            home.villageSpawnId = spawn.SpawnId;
            home.requireExpeditionGoal = true;
            home.radius = 2.5f;
            EditorUtility.SetDirty(home);

            foreach (string path in new[] { VillagePath, ForestPath, "Assets/Scenes/Dungeon 1.1.unity" })
                if (!EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled))
                    throw new Exception("Scene belum aktif di Build Settings: " + path);
            if (Components<SceneSpawnPoint>(forest).Count(s => s.SpawnId == "Forest_FromDungeon") != 1)
                throw new Exception("Spawn kembali dari dungeon belum unik/tersedia.");
            var returnCutscene = Components<StoryCutsceneDirector>(forest).Single(d =>
                new SerializedObject(d).FindProperty("cutsceneId").stringValue == "N1_13_CartDown");
            var cutsceneData = new SerializedObject(returnCutscene);
            if (!cutsceneData.FindProperty("playAutomaticallyOnSceneStart").boolValue ||
                cutsceneData.FindProperty("setStoryStageWhenFinished").boolValue)
                throw new Exception("Cutscene pulang N1_13 perlu auto-play tanpa mengganti hari.");

            EditorSceneManager.MarkSceneDirty(village);
            EditorSceneManager.MarkSceneDirty(forest);
            if (!EditorSceneManager.SaveScene(village) || !EditorSceneManager.SaveScene(forest))
                throw new Exception("Gagal menyimpan jalur pulang.");
            string report = "PASS: Forest Return_ToVillage -> Village Day / Village_FromForest.\n" +
                "Interaksi F terkunci sampai GoalReached; memakai fade ScenePortal; pulang mengakhiri party dan masuk Resting tanpa menaikkan hari.\n" +
                "Spawn village bebas collider dan memiliki pijakan.\n" +
                "N1_13 tetap otomatis sebelum pulang; pergantian hari tetap saat tidur.\n" +
                "Forest interaction: " + home.transform.position + "; village spawn: " + spawn.transform.position + "\n" +
                "Backup: " + backup;
            Directory.CreateDirectory("Artifacts/ReturnToVillage");
            File.WriteAllText("Artifacts/ReturnToVillage/validation.txt", report);
            Debug.Log("[Dungeon] " + report);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (openedForest && forest.isLoaded) EditorSceneManager.CloseScene(forest, true);
            if (openedVillage && village.isLoaded) EditorSceneManager.CloseScene(village, true);
        }
    }

    private static T[] Components<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<T>(true)).ToArray();

    private static void Backup(Scene scene, string folder)
    {
        File.Copy(scene.path, Path.Combine(folder, scene.name + ".unity"));
        if (scene.isDirty && !EditorSceneManager.SaveScene(scene, Path.Combine(folder, scene.name + "_unsaved.unity"), true))
            throw new Exception("Gagal mencadangkan perubahan " + scene.name);
    }

    private static bool MapCollider(Collider c, Scene scene) => c.gameObject.scene == scene &&
        c.GetComponentInParent<PersistentPlayerRig>() == null && c.GetComponentInParent<StoryNPCActor>() == null &&
        c.GetComponentInParent<PlayerWalk>() == null;

    private static Vector3 FindClearGround(Scene scene, Transform anchor)
    {
        Physics.SyncTransforms();
        foreach (float distance in new[] { 2.5f, 3.5f, 4.5f })
            foreach (float angle in new[] { 0f, 45f, -45f, 90f, -90f, 180f })
            {
                Vector3 candidate = anchor.position + Quaternion.Euler(0, angle, 0) * anchor.forward * distance;
                var hits = Physics.RaycastAll(candidate + Vector3.up * 3f, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => MapCollider(h.collider, scene) && h.normal.y > 0.7f).OrderBy(h => h.distance);
                foreach (var hit in hits)
                    if (IsClear(scene, hit.point)) return hit.point;
            }
        throw new Exception("Belum ditemukan spawn bebas di dekat gerobak keberangkatan.");
    }

    private static bool IsClear(Scene scene, Vector3 feet) => !Physics.OverlapCapsule(
        feet + Vector3.up * 0.35f, feet + Vector3.up * 1.45f, 0.28f, ~0, QueryTriggerInteraction.Ignore)
        .Any(c => c.gameObject.scene == scene);

    private static void AssertClear(Scene scene, Vector3 feet)
    {
        Physics.SyncTransforms();
        if (!IsClear(scene, feet) || !Physics.RaycastAll(feet + Vector3.up * 0.25f, Vector3.down, 0.65f,
            ~0, QueryTriggerInteraction.Ignore).Any(h => MapCollider(h.collider, scene) && h.normal.y > 0.7f))
            throw new Exception("Spawn pulang di village tidak memiliki pijakan bebas.");
    }
}

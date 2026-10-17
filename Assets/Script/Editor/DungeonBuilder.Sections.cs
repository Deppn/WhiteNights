using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class DungeonBuilder
{
    private static void MigrateDungeonScene()
    {
        const string legacy = "Assets/Scenes/Dungeon.unity";
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null &&
            AssetDatabase.LoadAssetAtPath<SceneAsset>(legacy) != null)
        {
            string error = AssetDatabase.MoveAsset(legacy, ScenePath);
            if (!string.IsNullOrEmpty(error)) throw new Exception(error);
        }
        EditorBuildSettings.scenes = EditorBuildSettings.scenes
            .Select(s => s.path == legacy ? new EditorBuildSettingsScene(ScenePath, true) : s)
            .GroupBy(s => s.path).Select(g => g.First()).ToArray();
    }

    // Both stair mouths use the same kit. 1.1 descends east; 1.2 returns upstairs west.
    // A sloping collider lets the CharacterController walk smoothly over the steps.
    private static void BuildSectionStair(Build b, bool lower)
    {
        Rect room = b.rooms[lower ? "R4" : "R3"];
        float edge = lower ? room.xMin : room.xMax;
        float z = room.center.y;
        float sign = lower ? -1f : 1f;
        float width = b.corridor;
        const float landing = 2.5f;
        const float depth = 7f;
        const float rise = 2.8f;
        float bottom = lower ? 0f : -rise;
        float end = edge + sign * (landing + depth);
        Transform stairRoot = Child(b.corridors, lower ? "Entrance_FromDungeon1_1" : "Entrance_DownToDungeon1_2");
        AddGap(b, lower ? "R4" : "R3", lower ? 'W' : 'E', z - width / 2, z + width / 2);

        Rect apron = Rect.MinMaxRect(Mathf.Min(edge, edge + sign * landing), z - width / 2,
            Mathf.Max(edge, edge + sign * landing), z + width / 2);
        BuildFloor(b, apron, Child(stairRoot, "Floor"), _ => CorridorTile);

        Vector3 centre = new Vector3(edge + sign * (landing + depth / 2), bottom, z);
        var steps = Stairs(stairRoot, centre, Vector3.left);
        Bounds stairBounds = WorldBounds(steps);
        steps.transform.localScale = Vector3.Scale(steps.transform.localScale,
            RisingDirection(Prefab("SM_Env_Stairs_01")).x != 0
                ? new Vector3(depth / stairBounds.size.x, rise / stairBounds.size.y, width / stairBounds.size.z)
                : new Vector3(width / stairBounds.size.z, rise / stairBounds.size.y, depth / stairBounds.size.x));
        stairBounds = WorldBounds(steps);
        steps.transform.position += new Vector3(centre.x - stairBounds.center.x,
            bottom + b.floorSurface - stairBounds.min.y, z - stairBounds.center.z);
        foreach (Collider collider in steps.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(collider);

        var ramp = Child(stairRoot, "StairRamp");
        float angle = Mathf.Atan2(rise, depth) * Mathf.Rad2Deg;
        ramp.rotation = Quaternion.Euler(0, 0, -angle);
        ramp.position = new Vector3(centre.x, bottom + b.floorSurface + rise / 2 + 0.07f, z) - ramp.up * 0.1f;
        ramp.gameObject.AddComponent<BoxCollider>().size = new Vector3(Mathf.Sqrt(depth * depth + rise * rise), 0.2f, width);

        Rect destination = Rect.MinMaxRect(Mathf.Min(end, end + sign * landing), z - width / 2,
            Mathf.Max(end, end + sign * landing), z + width / 2);
        Transform endFloor = Child(stairRoot, "DestinationLanding");
        BuildFloor(b, destination, endFloor, _ => CorridorTile);
        endFloor.position += Vector3.up * (lower ? rise : -rise);

        Transform walls = Child(stairRoot, "Walls");
        float xMin = Mathf.Min(edge, end + sign * landing), xMax = Mathf.Max(edge, end + sign * landing);
        for (int side = -1; side <= 1; side += 2)
        {
            Transform wallParent = Child(walls, "StairSide_" + side);
            BuildWallRun(b, wallParent, true, z + side * width / 2, xMin, xMax, "Wall_Stair");
            wallParent.position += Vector3.up * bottom;
            wallParent.localScale = new Vector3(1, 1.6f, 1);
        }
        Transform cap = Child(walls, "EndCap");
        BuildWallRun(b, cap, false, end + sign * landing, z - width / 2, z + width / 2, "Wall_End");
        cap.position += Vector3.up * (lower ? rise : -rise);

        float endY = b.floorSurface + (lower ? rise : -rise);
        ScenePortal sectionPortal = CreateSectionPortal(b.gameplay, lower ? "Portal_UpToDungeon1_1" : "Portal_DownToDungeon1_2",
            new Vector3(end + sign * 0.9f, endY + 1.3f, z),
            new Vector3(1.6f, 3f, width - 0.4f), lower ? "Dungeon 1.1" : "Dungeon 1.2",
            lower ? "Dungeon1_1_From1_2" : "Dungeon1_2_From1_1");
        if (!lower) SetupFirstNightBarrier(stairRoot, sectionPortal);

        Vector3 spawn = new Vector3(edge - sign * 2.4f, b.floorSurface, z);
        CreateSectionSpawn(b.gameplay, lower ? "Dungeon1_2_From1_1" : "Dungeon1_1_From1_2", spawn, lower ? 90f : 270f);
        if (lower) b.spawn = spawn;
        foreach (float distance in new[] { 1.2f, landing + depth - 0.3f })
        {
            float y = distance < landing ? b.floorSurface : endY;
            var torch = Place("SM_Prop_TorchStick_01", stairRoot,
                new Vector3(edge + sign * distance, y, z + width / 2 - 0.65f), 0, Vector3.one);
            Vector3 flame = WorldBounds(torch).center;
            flame.y = WorldBounds(torch).max.y;
            AddKitEffect("FX_Fire", stairRoot, flame, 0.3f);
            AddPointLight(stairRoot, flame + Vector3.up * 0.3f, 10f, 3f, TorchColor);
        }
    }

    private static void CreateSectionSpawn(Transform parent, string id, Vector3 position, float yaw)
    {
        Transform t = Child(parent, "Spawn_" + id);
        t.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
        var data = new SerializedObject(t.gameObject.AddComponent<SceneSpawnPoint>());
        data.FindProperty("spawnId").stringValue = id;
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static ScenePortal CreateSectionPortal(Transform parent, string name, Vector3 position,
        Vector3 size, string scene, string spawn)
    {
        Transform t = Child(parent, name);
        t.position = position;
        var portal = t.gameObject.AddComponent<ScenePortal>();
        t.GetComponent<BoxCollider>().size = size;
        var data = new SerializedObject(portal);
        data.FindProperty("targetSceneName").stringValue = scene;
        data.FindProperty("targetSpawnId").stringValue = spawn;
        data.FindProperty("fadeToBlackDuration").floatValue = 0.65f;
        data.FindProperty("fadeFromBlackDuration").floatValue = 0.65f;
        data.FindProperty("blackHoldDuration").floatValue = 0.2f;
        data.ApplyModifiedPropertiesWithoutUndo();
        return portal;
    }

    [MenuItem("Tools/Expedition/Dungeon/Bangun dan Validasi Dungeon 1.1 + 1.2")]
    public static void RebuildSectionsBatch()
    {
        BuildArea("terima");
        ConnectForestEntrance();
        ValidateImmersiveArea();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea1/1.1"), ScenePath);
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea1/1.2"), LowerScenePath);
    }

    public static void ValidateSectionsAndCapture()
    {
        ValidateImmersiveArea();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea1/1.1"), ScenePath);
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea1/1.2"), LowerScenePath);
        Scene forest = OpenOrCreateScene(out bool opened, "Assets/Scenes/Forest.unity");
        try
        {
            Physics.SyncTransforms();
            var portal = forest.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ScenePortal>())
                .First(p => p.name == "Portal_ToDungeon1_1");
            ValidatePortalDestination(portal);
            Vector3 feet = portal.transform.position - Vector3.up * 1.4f;
            var hits = Physics.RaycastAll(feet + Vector3.up * 3f, Vector3.down, 12f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.gameObject.scene == forest).OrderBy(h => h.distance).ToArray();
            Debug.Log("[Dungeon] Forest entrance ground: " + string.Join(", ", hits.Select(h => h.collider.name + " @ " + h.point)));
        }
        finally { if (opened) EditorSceneManager.CloseScene(forest, true); }
    }

    private static void ConnectForestEntrance()
    {
        const string forestPath = "Assets/Scenes/Forest.unity";
        Scene forest = OpenOrCreateScene(out bool opened, forestPath);
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            SceneManager.SetActiveScene(forest);
            var portals = forest.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ScenePortal>(true)).ToArray();
            bool connected = false;
            foreach (var portal in portals)
            {
                var data = new SerializedObject(portal);
                string target = data.FindProperty("targetSceneName").stringValue;
                if (target != "Dungeon" && target != "Dungeon 1.1") continue;
                data.FindProperty("targetSceneName").stringValue = "Dungeon 1.1";
                data.FindProperty("targetSpawnId").stringValue = "Dungeon_FromForest";
                data.ApplyModifiedPropertiesWithoutUndo();
                connected = true;
            }
            if (!connected)
            {
                var spawn = forest.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnPoint>(true))
                    .First(s => s.SpawnId == "Forest_FromDungeon");
                Vector3 at = spawn.transform.position - spawn.transform.forward * 3.5f;
                CreateSectionPortal(null, "Portal_ToDungeon1_1", at + Vector3.up * 1.4f,
                    new Vector3(3f, 3f, 1.5f), "Dungeon 1.1", "Dungeon_FromForest");
            }
            EditorSceneManager.MarkSceneDirty(forest);
            EditorSceneManager.SaveScene(forest);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(forest, true);
        }
    }
}

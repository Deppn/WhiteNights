using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class DungeonBuilder
{
    // Dressing stays against the perimeter: the room centres and doorway axes
    // remain available for the party, camera rotation and encounter staging.
    private static void DressImmersiveRoom(Build b, RoomData room, Dressing d)
    {
        Transform set = Child(d.decor, "Atmosphere_" + room.id);
        Rect r = d.rect;
        bool secret = room.id == "EX";

        // A foundation behind the irregular tiles prevents black cracks through the floor.
        SizedProp("SM_Env_Tile_Simple_01", set, new Vector3(r.center.x, -0.27f, r.center.y),
            new Vector3(r.width, 0.22f, r.height));

        // Masonry ribs and suspended chains give the formerly flat boxes depth.
        if (room.kind != "stairs")
        {
            foreach (float u in new[] { 0.18f, 0.82f })
            {
                Vector3 at = new Vector3(Mathf.Lerp(r.xMin, r.xMax, u), 0f, r.yMax - 0.15f);
                GameObject rib = SizedProp("SM_Env_Pillar_Square_03", set, at,
                    new Vector3(0.7f, b.wallHeight, 0.65f));
                foreach (Renderer renderer in rib.GetComponentsInChildren<Renderer>()) ApplyConeHole(renderer);
                FitBoxCollider(rib);
                rib.layer = b.obsLayer;
            }

            // A hanging banner sits above the walking space, not across a doorway.
            if (room.id == "R1" || room.id == "R4" || secret)
                SizedProp("SM_Prop_Wall_Banner_03", set,
                    new Vector3(r.xMin + r.width * 0.3f, 2.55f, r.yMax - 0.45f), new Vector3(0.9f, 1.65f, 0.2f));

            for (int i = 0; i < 2; i++)
                SizedProp("SM_Prop_Chain_01", set,
                    new Vector3(r.xMin + r.width * (i == 0 ? 0.25f : 0.75f), 3.25f, r.yMax - 1.2f),
                    new Vector3(0.14f, 1.7f, 0.14f));

            // Timber headers along the rear wall suggest a supported ceiling while
            // leaving the camera's overhead view and rotating sightlines open.
            SizedProp("SM_Env_Basement_Support_Beam_01", set,
                new Vector3(r.center.x, 4.45f, r.yMax - 0.32f), new Vector3(r.width - 0.8f, 0.34f, 0.4f));
            AddRoomKeyLight(set, r, secret);
        }

        // Scatter at the corners only; deterministic placements survive rebuilds.
        for (int i = 0; i < 4; i++)
        {
            float u = i % 2 == 0 ? 0.04f : 0.96f;
            float v = i < 2 ? 0.06f : 0.94f;
            Vector3 at = d.At(u, v);
            SizedProp(i % 2 == 0 ? "SM_Env_Brick_Rubble_02" : "SM_Env_Rubble_Plank_01",
                set, at, new Vector3(1.1f, 0.22f, 0.7f), 29f * i);
            if (!secret && i < 2)
                SizedProp("SM_Env_Moss_Patch_01", set, at + Vector3.up * 0.015f,
                    new Vector3(1.35f, 0.035f, 0.8f), 43f * i);
        }

        if (b.areaId == "basah")
        {
            AddWetAtmosphere(b, room, d, set);
            return;
        }

        if (b.areaId == "ujung")
        {
            AddFinalAreaAtmosphere(b, room, d, set);
            return;
        }

        GameObject dust = AddKitEffect(secret ? "FX_Ghost_Dust" : "FX_Dust_Large_Soft", set,
            new Vector3(r.center.x, 1.65f, r.center.y), 1f);
        ConfigureMotes(dust, new Vector3(Mathf.Max(1, r.width - 3), 2.6f, Mathf.Max(1, r.height - 3)), secret);

        switch (room.id)
        {
            case "R1":
                // Abandoned receiving dock: two stacks, trolley, broken packing case.
                CargoStack(set, d.At(0.52f, 0.87f), 1);
                CargoStack(set, d.At(0.93f, 0.18f), 3);
                d.Prop("SM_Prop_Minecart_01", 0.14f, 0.14f, 88f);
                d.Prop("SM_Prop_Barrel_Broken_01", 0.45f, 0.08f, 25f, false);
                SizedProp("SM_Env_Roots_01", set, d.At(0.03f, 0.94f), new Vector3(1.4f, 2.7f, 1f));
                LightShaft(set, new Vector3(r.xMin + 2.5f, 4.6f, r.yMax - 1.3f));
                break;
            case "R2":
                CargoStack(set, d.At(0.08f, 0.22f), 2);
                CargoStack(set, d.At(0.90f, 0.72f), 5);
                GameObject packing = d.Prop("SM_Prop_Table_01", 0.48f, 0.12f);
                d.On(packing, "SM_Item_BookPile_01", -0.4f);
                d.On(packing, "SM_Item_Inkwell_01", 0.45f);
                d.Prop("SM_Prop_Barrel_Broken_02", 0.72f, 0.16f, 70f, false);
                break;
            case "R3":
                d.Prop("SM_Prop_Bench_01", 0.72f, 0.12f, 90f);
                CargoStack(set, d.At(0.09f, 0.73f), 7);
                GameObject weights = d.Prop("SM_Prop_Table_01", 0.18f, 0.12f);
                d.On(weights, "SM_Prop_Weight_01", -0.4f);
                d.On(weights, "SM_Prop_Weight_01", 0.4f, 0, 90f);
                d.On(weights, "SM_Item_Book_01", 0, 0.3f, 25f);
                LightShaft(set, new Vector3(r.xMin + 2, 4.6f, r.yMax - 1));
                break;
            case "R4":
                d.Prop("SM_Prop_Bookcase_02", 0.13f, 0.08f, 0f);
                d.Prop("SM_Prop_Bookcase_03", 0.83f, 0.08f, 0f);
                d.Prop("SM_Item_BookPile_01", 0.47f, 0.12f, 40f, false);
                GameObject chandelier = SizedProp("SM_Prop_Candle_Chandelier_01", set,
                    new Vector3(r.center.x, 3.7f, r.center.y), new Vector3(1.6f, 0.6f, 1.6f));
                AddPointLight(set, chandelier.transform.position - Vector3.up * 0.4f, 7f, 1.1f, TorchColor);
                break;
            case "R5":
                // Old ceremonial checkpoint: paired guards, railings, sealed iron gate.
                d.Prop("SM_Prop_WeaponRack_01", 0.07f, 0.16f, 90f);
                d.Prop("SM_Prop_Bench_01", 0.90f, 0.17f, -20f);
                SizedProp("SM_Prop_Wall_Banner_01", set, d.At(0.08f, 0.9f) + Vector3.up * 2.7f,
                    new Vector3(0.8f, 1.6f, 0.15f));
                SizedProp("SM_Prop_Wall_Banner_01", set, d.At(0.92f, 0.9f) + Vector3.up * 2.7f,
                    new Vector3(0.8f, 1.6f, 0.15f));
                break;
            case "B1":
                d.Prop("SM_Prop_Bookcase_02", 0.07f, 0.5f, 90f);
                d.Prop("SM_Prop_Bookcase_03", 0.93f, 0.5f, -90f);
                GameObject archiveDesk = d.Prop("SM_Prop_Table_01", 0.45f, 0.18f);
                d.On(archiveDesk, "SM_Item_Book_01", 0.35f, 0, 25f);
                d.On(archiveDesk, "SM_Item_Inkwell_01", -0.35f);
                d.Prop("SM_Item_BookPile_01", 0.1f, 0.2f, -30f, false);
                d.Prop("SM_Prop_Lantern_02", 0.75f, 0.18f, 0, false);
                LightShaft(set, new Vector3(r.xMin + 2, 4.5f, r.yMax - 1.5f));
                break;
            case "EX":
                d.Prop("SM_Prop_Skeleton_Slave_Wall_Sitting_01", 0.1f, 0.86f, 130f, false);
                d.Prop("SM_Prop_Coffin_01", 0.9f, 0.84f, -12f);
                GameObject energy = AddKitEffect("FX_Magic_Swirl", set, d.At(0.5f, 0.45f) + Vector3.up * 0.3f, 0.8f);
                foreach (ParticleSystem ps in energy.GetComponentsInChildren<ParticleSystem>())
                {
                    var main = ps.main;
                    main.startColor = new Color(0.5f, 0.18f, 0.1f, 0.22f);
                    main.maxParticles = Mathf.Min(main.maxParticles, 45);
                }
                break;
            case "N":
                SizedProp("SM_Env_Roots_02", set, d.At(0.88f, 0.93f), new Vector3(1.4f, 2.8f, 0.5f));
                d.Prop("SM_Prop_Lantern_02", 0.45f, 0.88f, 0, false);
                break;
        }
    }

    private static GameObject SizedProp(string name, Transform parent, Vector3 at, Vector3 size, float yaw = 0)
    {
        Bounds bounds = PrefabBounds(Prefab(name));
        return Place(name, parent, at, yaw, new Vector3(
            size.x / Mathf.Max(0.01f, bounds.size.x), size.y / Mathf.Max(0.01f, bounds.size.y),
            size.z / Mathf.Max(0.01f, bounds.size.z)));
    }

    private static void AddRoomKeyLight(Transform parent, Rect room, bool secret)
    {
        GameObject lamp = new GameObject("Room_Key_Shadow");
        lamp.transform.SetParent(parent, false);
        lamp.transform.position = new Vector3(room.center.x, 4.6f, room.yMax - 1.5f);
        lamp.transform.rotation = Quaternion.Euler(62, 180, 0);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = 115;
        light.innerSpotAngle = 70;
        light.range = Mathf.Max(13f, room.height + 3f);
        light.intensity = 2.6f;
        light.color = secret ? new Color(0.9f, 0.24f, 0.11f) : new Color(1f, 0.77f, 0.48f);
        light.shadows = LightShadows.Soft;
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline == null)
            light.shadowResolution = UnityEngine.Rendering.LightShadowResolution.Low;
        light.shadowBias = 0.035f;
    }

    private static void CargoStack(Transform parent, Vector3 at, int seed)
    {
        GameObject bottom = SizedProp("SM_Prop_Crate_Wood_01", parent, at, new Vector3(1.25f, 1.05f, 1.1f), seed * 7);
        FitBoxCollider(bottom);
        GameObject top = SizedProp("SM_Prop_Crate_Wood_03", parent, at + new Vector3(0.06f, 1.05f, 0.02f),
            new Vector3(0.95f, 0.8f, 0.9f), -seed * 11);
        FitBoxCollider(top);
        Place("SM_Item_BookPile_01", parent, at + Vector3.up * 1.85f, seed * 15, Vector3.one * 0.7f);
    }

    // Keep prefab particle origins intact (mesh bounds are unsuitable for VFX).
    private static GameObject AddKitEffect(string name, Transform parent, Vector3 at, float scale)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(Prefab(name), parent);
        go.name = "VFX_" + name;
        go.transform.position = at;
        go.transform.localScale = Vector3.one * scale;
        if (name == "CandleFlame")
        {
            // This prefab references an absent legacy GUID although its material is supplied.
            var flameMaterial = AssetDatabase.LoadAssetAtPath<Material>(KitFolder + "/Materials/Misc/FX_CandleFlame.mat");
            foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
                renderer.sharedMaterial = flameMaterial;
        }
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>(true))
        {
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.maxParticles = Mathf.Min(main.maxParticles, 90);
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(17 + Mathf.Abs(at.x * 31f + at.z * 13f));
        }
        return go;
    }

    private static void ConfigureMotes(GameObject go, Vector3 volume, bool secret)
    {
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.05f);
            main.startSpeed = 0.045f;
            main.startLifetime = 10f;
            main.startColor = secret ? new Color(0.6f, 0.24f, 0.16f, 0.18f) : new Color(0.8f, 0.73f, 0.58f, 0.24f);
            main.maxParticles = 70;
            var emission = ps.emission;
            emission.rateOverTime = 5f;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = volume;
        }
    }

    private static void LightShaft(Transform parent, Vector3 at)
    {
        // The kit's skinned light-ray mesh has a missing legacy material GUID.
        // Give only these instances a restrained URP variant; leave the vendor asset intact.
        var shaft = SizedProp("FX_LightRayCube", parent, at - Vector3.up * 4.2f,
            new Vector3(0.75f, 4.2f, 0.75f));
        shaft.name = "VFX_LightShaft";
        const string materialPath = "Assets/Materials/Dungeon_ShaftLight.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(KitFolder + "/Materials/Misc/FX_LightRay.mat"));
            material.name = "Dungeon_ShaftLight";
            material.SetColor("_BaseColor", new Color(0.4f, 0.6f, 0.85f, 0.035f));
            material.SetColor("_EmissionColor", Color.black);
            material.DisableKeyword("_EMISSION");
            AssetDatabase.CreateAsset(material, materialPath);
        }
        foreach (Renderer renderer in shaft.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        SizedProp("SM_Env_Grate_01", parent, at, new Vector3(1.5f, 0.12f, 1.1f));
        GameObject lamp = new GameObject("Cool_Shaft_Light");
        lamp.transform.SetParent(parent, false);
        lamp.transform.position = at - Vector3.up * 0.2f;
        lamp.transform.rotation = Quaternion.Euler(80, 15, 0);
        Light light = lamp.AddComponent<Light>();
        light.type = LightType.Spot;
        light.spotAngle = 52;
        light.innerSpotAngle = 28;
        light.range = 9;
        light.intensity = 4;
        light.color = new Color(0.5f, 0.68f, 1f);
        light.shadows = LightShadows.None;
    }

    // Runs in a separate batch editor only when the project is not open elsewhere.
    public static void RebuildImmersiveBatch()
    {
        BuildArea("terima");
        ValidateImmersiveArea();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea1"));
    }

    public static void ValidateImmersiveArea()
    {
        var report = new System.Text.StringBuilder();
        foreach (string path in new[] { ScenePath, LowerScenePath })
        {
            Scene scene = OpenOrCreateScene(out bool opened, path);
            try
            {
                var root = scene.GetRootGameObjects().First(g => g.name == "Dungeon_Area_terima");
                var all = root.GetComponentsInChildren<Transform>(true);
                bool lower = path == LowerScenePath;
                string[] expected = lower ? new[] { "R4", "R5", "EX", "N" } : new[] { "R1", "R2", "R3", "B1" };
                string[] actual = all.Where(t => t.parent == root.transform && t.name.StartsWith("Room_"))
                    .Select(t => t.name.Split('_')[1]).ToArray();
                if (!expected.OrderBy(x => x).SequenceEqual(actual.OrderBy(x => x))) throw new Exception("Incorrect rooms in " + path);
                var broken = root.GetComponentsInChildren<Renderer>(true)
                    .Where(r => r.sharedMaterials.Any(m => m == null || m.shader == null || !m.shader.isSupported)).ToArray();
                if (broken.Length != 0) throw new Exception("Broken materials: " + string.Join(", ", broken.Select(r => r.name)));
                if (!lower)
                    foreach (string required in new[] { "Spawn_Dungeon_FromForest", "Portal_ToForest", "Goal_Day1_RuangTerima",
                        "Point_KakiTangga", "Point_LenteraHalm", "Point_TengahRuangPeti" })
                        if (!all.Any(t => t.name == required)) throw new Exception("Missing gameplay: " + required);
                foreach (var wall in root.GetComponentsInChildren<BoxCollider>().Where(c => c.name.StartsWith("Wall_")))
                    if (!wall.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Wall_Footing_")))
                        throw new Exception("Missing wall footing: " + wall.name);
                var portals = root.GetComponentsInChildren<ScenePortal>();
                var spawns = root.GetComponentsInChildren<SceneSpawnPoint>();
                Physics.SyncTransforms();
                foreach (var spawn in spawns)
                    foreach (var portal in portals)
                        if (portal.GetComponent<BoxCollider>().bounds.Contains(spawn.transform.position + Vector3.up))
                            throw new Exception("Spawn overlaps portal: " + spawn.SpawnId);
                foreach (var portal in portals) ValidatePortalDestination(portal);
                report.AppendLine(scene.name + ": " + string.Join(", ", actual));
                report.AppendLine("Materials supported; wall footings present; reciprocal portal targets resolve; spawns outside triggers.");
                report.AppendLine("VFX instances: " + all.Count(t => t.name.StartsWith("VFX_")));
                report.AppendLine(ValidateWalkingRoutes(root));
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
        Directory.CreateDirectory("Artifacts/DungeonArea1");
        File.WriteAllText("Artifacts/DungeonArea1/validation.txt", report.ToString());
        Debug.Log("[Dungeon] " + report);
    }

    private static void ValidatePortalDestination(ScenePortal portal)
    {
        var data = new SerializedObject(portal);
        string name = data.FindProperty("targetSceneName").stringValue;
        string id = data.FindProperty("targetSpawnId").stringValue;
        string path = "Assets/Scenes/" + name + ".unity";
        if (!EditorBuildSettings.scenes.Any(s => s.path == path && s.enabled))
            throw new Exception("Portal scene disabled or absent: " + name);
        var destination = OpenOrCreateScene(out bool opened, path);
        try
        {
            if (!destination.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnPoint>(true)).Any(s => s.SpawnId == id))
                throw new Exception("Missing destination spawn: " + name + " / " + id);
        }
        finally { if (opened) EditorSceneManager.CloseScene(destination, true); }
    }

    private static string ValidateWalkingRoutes(GameObject root, string[] requiredRooms = null)
    {
        Physics.SyncTransforms();
        var all = root.GetComponentsInChildren<Transform>();
        var floors = root.GetComponentsInChildren<BoxCollider>().Where(c => c.name == "FloorCollider" || c.name == "StairRamp").ToArray();
        // EX and N are intentionally separated by quest gates in Area 1.
        // Validate their destination IDs separately, not as currently open walking routes.
        bool BehindArea1Gate(Component component) => requiredRooms == null &&
            component.GetComponentsInParent<Transform>().Any(t => t.name.StartsWith("Room_N_") || t.name.StartsWith("Room_EX_"));
        var spawnPoints = root.GetComponentsInChildren<SceneSpawnPoint>().Where(s => !BehindArea1Gate(s)).ToArray();
        const float step = 0.5f;
        Vector2Int Grid(Vector3 p) => new Vector2Int(Mathf.RoundToInt(p.x / step), Mathf.RoundToInt(p.z / step));
        var positions = new Dictionary<Vector2Int, Vector3>();
        bool Free(Vector2Int cell)
        {
            Vector3 p = new Vector3(cell.x * step, 0, cell.y * step);
            var ray = new Ray(p + Vector3.up * 12f, Vector3.down);
            float surface = float.NegativeInfinity;
            foreach (var floor in floors)
                if (floor.Raycast(ray, out RaycastHit hit, 30f)) surface = Mathf.Max(surface, hit.point.y);
            if (float.IsNegativeInfinity(surface)) return false;
            p.y = surface;
            // A 0.56 m capsule with a little foot clearance on the 22-degree ramp.
            if (Physics.OverlapCapsule(p + Vector3.up * 0.46f, p + Vector3.up * 1.35f, 0.28f, ~0, QueryTriggerInteraction.Ignore)
                // Check permanent geometry with story barriers open. Their locked/unlocked
                // collision states are verified separately by ValidateFirstNightBarrier.
                .Any(c => c.transform.IsChildOf(root.transform) && !floors.Contains(c) &&
                    c.GetComponentInParent<StoryStageBarrier>() == null)) return false;
            positions[cell] = p;
            return true;
        }
        var visited = new HashSet<Vector2Int>();
        var tested = new HashSet<Vector2Int>();
        var pending = new Queue<Vector2Int>();
        Vector2Int start = Grid(spawnPoints[0].transform.position);
        if (!Free(start)) throw new Exception("Dungeon spawn overlaps a solid prop.");
        visited.Add(start); tested.Add(start); pending.Enqueue(start);
        var offsets = new[] { Vector2Int.left, Vector2Int.right, Vector2Int.up, Vector2Int.down };
        while (pending.Count > 0)
        {
            Vector2Int current = pending.Dequeue();
            foreach (var offset in offsets)
            {
                Vector2Int next = current + offset;
                if (tested.Contains(next)) continue;
                if (!Free(next)) { tested.Add(next); continue; }
                if (Mathf.Abs(positions[next].y - positions[current].y) > 0.4f) continue;
                tested.Add(next); visited.Add(next); pending.Enqueue(next);
            }
        }
        foreach (var room in all.Where(t => t.parent == root.transform &&
            (requiredRooms != null ? requiredRooms.Any(id => t.name.StartsWith("Room_" + id + "_")) :
            (t.name.StartsWith("Room_R") || t.name.StartsWith("Room_B1_")))))
            if (!visited.Any(cell => Vector2.Distance(new Vector2(positions[cell].x, positions[cell].z),
                new Vector2(room.position.x, room.position.z)) < 1.5f))
                throw new Exception("No walking route to " + room.name);
        foreach (var spawn in spawnPoints)
            if (!visited.Contains(Grid(spawn.transform.position))) throw new Exception("Unreachable spawn: " + spawn.SpawnId);
        foreach (var portal in root.GetComponentsInChildren<ScenePortal>().Where(p => !BehindArea1Gate(p)))
            if (!visited.Any(cell => portal.GetComponent<BoxCollider>().bounds.Contains(positions[cell] + Vector3.up)))
                throw new Exception("Unreachable portal: " + portal.name);
        return "Walking clearance passed: all open rooms, all spawns and both stair/Forest portals (0.56 m capsule). Locked EX/N excluded.";
    }
}

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class DungeonBuilder
{
    public const string Area3ScenePath = "Assets/Scenes/Dungeon 3.1.unity";

    [MenuItem("Tools/Expedition/Dungeon/Bangun Area 3 (Ruang Basah)")]
    public static void BuildArea3AndCapture()
    {
        // A fresh batch editor starts with an untitled scene; establish a saved
        // scene before the builder opens the new area additively.
        if (Application.isBatchMode)
            EditorSceneManager.OpenScene(Area2ScenePath, OpenSceneMode.Single);
        BuildArea("basah");
        ConnectArea2ToArea3();
        ValidateArea3();
        ValidateArea2();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea3"), Area3ScenePath);
    }

    private static void DressArea3(Build b, RoomData room, Dressing d)
    {
        d.LitProp("SM_Prop_TorchStick_01", 0.1f, 0.15f, 12, 2.7f);
        d.LitProp("SM_Prop_TorchStick_01", 0.9f, 0.85f, 12, 2.7f);
        if (room.kind != "stairs")
        {
            SizedProp("SM_Env_Roots_01", d.decor, d.At(0.09f, 0.86f), new Vector3(2.2f, 0.18f, 2.1f));
            SizedProp("SM_Env_Roots_02", d.decor, d.At(0.9f, 0.15f), new Vector3(1.6f, 0.16f, 1.8f), 165);
            for (int i = 0; i < 3; i++)
                SizedProp("SM_Env_Moss_Patch_01", d.decor, d.At(0.18f + i * 0.3f, 0.88f),
                    new Vector3(2.8f, 0.035f, 1.5f), i * 49);
        }
        switch (room.id)
        {
            case "X1":
                float depth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.center.x, 0, d.rect.yMax - depth / 2 - 0.3f), Vector3.forward);
                ArchiveLabel(d.decor, "SIMPANG RAK", d.At(0.8f, 0.72f) + Vector3.up * 2.1f);
                break;
            case "B1":
                ArchiveShelf(b, d, 0.15f, 0.8f, 0);
                ArchiveShelf(b, d, 0.83f, 0.8f, 0);
                WetPool(b, d, "EntryPuddle", 0.22f, 0.26f, 5.3f, 3.3f, false);
                d.Prop("SM_Prop_Barrel_Broken_01", 0.17f, 0.2f, 20, false);
                for (int i = 0; i < 6; i++) d.Prop("SM_Item_BookPile_01", 0.2f + i * 0.09f, 0.15f, i * 31, false);
                d.Point("Point_N4_05_WetRoom", 0.5f, 0.66f);
                d.Point("Point_Battle_Snowolf_Entry", 0.5f, 0.4f);
                ArchiveLabel(d.decor, "RUANG BASAH", d.At(0.72f, 0.12f) + Vector3.up * 2.3f);
                break;
            case "B2":
                // Four shallow basins leave broad, level stone crossing lanes.
                foreach (float u in new[] { 0.28f, 0.72f })
                    foreach (float v in new[] { 0.3f, 0.7f })
                        WetPool(b, d, "ValveBasin", u, v, 8.2f, 5.1f, true);
                for (int i = 0; i < 3; i++)
                {
                    float u = 0.27f + i * 0.23f;
                    WetValve(d, d.At(u, 0.94f), i + 1);
                    d.Point("Point_Valve_" + (i + 1), u, 0.85f);
                }
                ArchiveLabel(d.decor, "KATUP  II - I - III", d.At(0.5f, 0.95f) + Vector3.up * 3.65f, 0, 5);
                d.Point("Point_SequenceSwitchPuzzle", 0.5f, 0.76f);
                LightShaft(d.decor, d.At(0.32f, 0.7f) + Vector3.up * 4.6f);
                LightShaft(d.decor, d.At(0.72f, 0.3f) + Vector3.up * 4.6f);
                break;
            case "B3":
                WetPool(b, d, "DripChannel_West", 0.22f, 0.5f, 3.3f, 8f, false);
                WetPool(b, d, "DripChannel_East", 0.78f, 0.5f, 3.3f, 8f, false);
                for (int i = 0; i < 3; i++)
                {
                    var beam = SizedProp("SM_Env_Basement_Support_Beam_01", d.decor,
                        d.At(0.2f + i * 0.3f, 0.5f) + Vector3.up * 4.35f, new Vector3(0.3f, 0.4f, d.rect.height - 0.8f));
                    beam.name = "Damp_Ceiling_Beam_" + i;
                    WetDrips(d.decor, d.At(0.22f + i * 0.27f, 0.65f), new Vector3(1.7f, 0.1f, 3));
                }
                d.Prop("SM_Prop_Barrel_Broken_02", 0.12f, 0.84f, 75, false);
                d.Point("Point_Battle_Snowolf_Drips", 0.5f, 0.5f);
                break;
            case "B4":
                // A supported broken roof frame surrounds the opening; no floating stones.
                Vector3 roofCentre = d.At(0.5f, 0.58f);
                foreach (int x in new[] { -1, 1 })
                    foreach (int z in new[] { -1, 1 })
                    {
                        var support = SizedProp("SM_Env_Pillar_Square_03", d.decor,
                            roofCentre + new Vector3(x * 4.5f, 0, z * 4.2f), new Vector3(0.7f, 4.55f, 0.7f));
                        FitBoxCollider(support);
                        support.layer = b.obsLayer;
                        CollectConeHole(b, support);
                    }
                foreach (int sign in new[] { -1, 1 })
                {
                    SizedProp("SM_Env_Basement_Support_Beam_01", d.decor,
                        roofCentre + new Vector3(0, 4.3f, sign * 4.2f), new Vector3(9.8f, 0.3f, 0.55f));
                    SizedProp("SM_Env_Basement_Support_Beam_01", d.decor,
                        roofCentre + new Vector3(sign * 4.5f, 4.3f, 0), new Vector3(0.55f, 0.3f, 9));
                    for (int i = -1; i <= 1; i++)
                    {
                        SizedProp("SM_Env_Rock_Flat_02", d.decor,
                            roofCentre + new Vector3(i * 3, 4.58f, sign * 4.2f), new Vector3(3.2f, 0.4f, 1.5f), i * 8);
                        SizedProp("SM_Env_Rock_Flat_01", d.decor,
                            roofCentre + new Vector3(sign * 4.5f, 4.58f, i * 2.7f), new Vector3(1.5f, 0.4f, 2.9f), i * 6);
                    }
                }
                LightShaft(d.decor, d.At(0.5f, 0.58f) + Vector3.up * 5.15f);
                AddPointLight(d.decor, d.At(0.5f, 0.58f) + Vector3.up * 3.8f, 18, 3, new Color(0.42f, 0.67f, 1));
                WetPool(b, d, "RoofRainPuddle", 0.5f, 0.62f, 8, 7, false);
                WetDrips(d.decor, d.At(0.5f, 0.58f), new Vector3(5, 0.1f, 5));
                foreach (float u in new[] { 0.18f, 0.82f })
                {
                    var rock = SizedProp("SM_Env_Rock_Flat_01", d.decor, d.At(u, 0.2f), new Vector3(3, 1.1f, 2.5f), u * 90);
                    FitBoxCollider(rock);
                }
                d.Point("Point_Battle_Snowolf_Roof", 0.5f, 0.5f);
                d.Point("Point_WindShield_Reward", 0.5f, 0.72f);
                break;
            case "D1":
                WetPool(b, d, "FloodedArchive", 0.5f, 0.47f, d.rect.width - 4, d.rect.height - 4, false);
                // Low, continuous timber surface is cosmetic over the level collision floor.
                for (int i = 0; i < 9; i++)
                    SizedProp("SM_Prop_Plank_01", d.decor, d.At(0.5f, 0.15f + i * 0.08f),
                        new Vector3(3, 0.1f, 0.85f), i % 2 == 0 ? -2 : 2);
                ArchiveShelf(b, d, 0.14f, 0.72f, 0);
                ArchiveShelf(b, d, 0.86f, 0.75f, 0);
                d.Prop("SM_Prop_Chest_Wood_01", 0.78f, 0.15f, 180);
                d.Prop("SM_Env_Rubble_Plank_01", 0.22f, 0.3f, 32, false);
                d.Point("Point_PapanTitian", 0.5f, 0.5f);
                d.Point("Point_LetterAndOil", 0.78f, 0.25f);
                break;
            case "D2":
                for (int i = 0; i < 3; i++)
                    WetValve(d, d.At(0.23f + i * 0.27f, 0.85f), i + 1);
                ArchiveDesk(d, 0.24f, 0.23f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.8f, 0.23f, 180);
                d.Prop("SM_Prop_Barrel_01", 0.84f, 0.55f);
                WetPool(b, d, "PumpLeak", 0.24f, 0.58f, 3.2f, 3, false);
                ArchiveLabel(d.decor, "POMPA / RAK SELATAN", d.At(0.5f, 0.94f) + Vector3.up * 3.3f, 0, 5);
                d.Point("Point_Key_RakSelatan", 0.28f, 0.28f);
                break;
            case "X2":
                float stairDepth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.xMax - stairDepth / 2 - 0.4f, 0, d.rect.center.y), Vector3.right);
                ArchiveLabel(d.decor, "RAK WINDHAVEN", d.At(0.2f, 0.9f) + Vector3.up * 2.1f, 0, 4);
                var marker = d.Point("Area4_ConnectionReserved", 0.3f, 0.5f).gameObject.AddComponent<DungeonMarker>();
                marker.note = "Tangga lanjutan ke Dungeon 4.1 / Rak Windhaven; portal menunggu scene Area 4.";
                break;
        }
    }

    private static void WetValve(Dressing d, Vector3 at, int number)
    {
        var pipe = SizedProp("SM_Prop_Tech_Pipe_01", d.decor, at, new Vector3(1, 2.8f, 0.7f));
        pipe.name = "PumpPipe_" + number;
        FitBoxCollider(pipe);
        const string wheel = "SM_Env_Wood_Construction_Wheel_01";
        Vector3 size = PrefabBounds(Prefab(wheel)).size;
        Vector3 axle = size.x < size.y && size.x < size.z ? Vector3.right :
            size.y < size.z ? Vector3.up : Vector3.forward;
        var valve = Place(wheel, d.decor, at, 0, Vector3.one * (0.95f / Mathf.Max(size.x, size.y, size.z)));
        valve.transform.rotation = Quaternion.FromToRotation(axle, Vector3.forward);
        Bounds wheelBounds = WorldBounds(valve);
        valve.transform.position += at + new Vector3(0, 1.55f, -0.45f) - wheelBounds.center;
        valve.name = "ValveWheel_" + number;
        ArchiveLabel(d.decor, number.ToString(), at + new Vector3(0, 2.8f, -0.6f), 0, 0.8f);
    }

    private static void WetPool(Build b, Dressing d, string name, float u, float v, float width, float depth, bool rim)
    {
        Vector3 at = d.At(u, v) + Vector3.up * 0.035f;
        var water = SizedProp("SM_Env_Sewer_Water_01", d.decor, at, new Vector3(width, 0.035f, depth));
        water.name = "Water_" + name;
        const string path = "Assets/Materials/Dungeon_WetWater.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            var shader = Shader.Find("Dungeon/WetWater");
            if (shader == null) throw new Exception("Dungeon water shader missing.");
            material = new Material(shader) { name = "Dungeon_WetWater" };
            AssetDatabase.CreateAsset(material, path);
        }
        foreach (Renderer renderer in water.GetComponentsInChildren<Renderer>())
        {
            renderer.sharedMaterials = renderer.sharedMaterials.Select(_ => material).ToArray();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        foreach (Collider collider in water.GetComponentsInChildren<Collider>()) UnityEngine.Object.DestroyImmediate(collider);
        if (!rim) return;
        foreach (int sign in new[] { -1, 1 })
        {
            SizedProp("SM_Env_Tile_Simple_01", d.decor, at + Vector3.right * sign * (width / 2 + 0.13f),
                new Vector3(0.26f, 0.12f, depth + 0.52f));
            SizedProp("SM_Env_Tile_Simple_01", d.decor, at + Vector3.forward * sign * (depth / 2 + 0.13f),
                new Vector3(width, 0.12f, 0.26f));
        }
    }

    private static void AddWetAtmosphere(Build b, RoomData room, Dressing d, Transform set)
    {
        if (room.kind == "stairs") return;
        GameObject mist = AddKitEffect("FX_Dust_Large_Soft", set, d.At(0.5f, 0.5f) + Vector3.up * 0.3f, 1);
        mist.name = "VFX_LowWaterMist";
        ConfigureMotes(mist, new Vector3(d.rect.width - 4, 0.35f, d.rect.height - 4), false);
        foreach (ParticleSystem ps in mist.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startSize = new ParticleSystem.MinMaxCurve(1.2f, 2.5f);
            main.startColor = new Color(0.38f, 0.58f, 0.65f, 0.035f);
            main.startSpeed = 0.03f;
            main.maxParticles = 35;
            var emission = ps.emission;
            emission.rateOverTime = 2;
        }
        WetDrips(set, d.At(0.18f, 0.78f), new Vector3(2, 0.1f, 1.5f));
        LightShaft(set, d.At(0.82f, 0.8f) + Vector3.up * 4.5f);
        AddPointLight(set, d.At(0.5f, 0.5f) + Vector3.up * 2.8f, 19, 1.8f, new Color(0.3f, 0.65f, 0.8f));
    }

    private static void WetDrips(Transform parent, Vector3 floor, Vector3 volume)
    {
        var go = AddKitEffect("FX_Dust_Small_Cube", parent, floor + Vector3.up * 4.2f, 1);
        go.name = "VFX_CeilingDrips";
        foreach (ParticleSystem ps in go.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startLifetime = 1.5f;
            main.startSpeed = 0;
            main.startSize = new ParticleSystem.MinMaxCurve(0.022f, 0.04f);
            main.startColor = new Color(0.46f, 0.7f, 0.88f, 0.6f);
            main.gravityModifier = 0.35f;
            main.maxParticles = 40;
            var emission = ps.emission;
            emission.rateOverTime = 8;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = volume;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = false;
            var noise = ps.noise;
            noise.enabled = false;
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 2;
            renderer.velocityScale = 0.025f;
        }
    }

    private static bool BuildArea3Sluice(Build b, Rect corridor, LinkData link, Transform parent)
    {
        if (link.kind != "gate") return false;
        var gate = SizedProp("SM_Env_Portcullis_01", parent,
            new Vector3(corridor.center.x, b.floorSurface + 3.3f, corridor.center.y),
            new Vector3(b.corridor - 0.2f, 2, 0.35f), 90);
        gate.name = "SluiceGate_ParkedOpen";
        FitBoxCollider(gate);
        var note = gate.AddComponent<DungeonMarker>();
        note.type = DungeonMarkerType.Puzzle;
        note.note = "Katup Air: gerbang diparkir terbuka untuk eksplorasi map; belum terhubung puzzle.";
        return true;
    }

    private static void SetupArea3Entrance(Build b)
    {
        Rect entry = b.rooms["X1"], room = b.rooms["B1"];
        b.spawn = new Vector3(entry.center.x, b.floorSurface, room.yMax - 3);
        CreateSectionSpawn(b.gameplay, "Dungeon3_1_From2_1", b.spawn, 180);
        CreateSectionPortal(b.gameplay, "Portal_BackToDungeon2_1",
            new Vector3(entry.center.x, b.floorSurface + 1.3f, entry.yMin + 0.65f),
            new Vector3(b.corridor - 0.3f, 3, 1.1f), "Dungeon 2.1", "Dungeon2_1_From3_1");
    }

    private static void ConnectArea2ToArea3()
    {
        ConnectStairExit(Area2ScenePath, "X1", "Area3_Connection", "Dungeon 3.1", "Dungeon3_1_From2_1",
            "Dungeon2_1_From3_1", "Portal_ToDungeon3_1", "Area3_ConnectionReserved");
    }

    // Both ends use the existing stair's actual orientation, including user transforms.
    private static void ConnectStairExit(string sourcePath, string roomId, string connectionName,
        string targetScene, string targetSpawn, string returnSpawn, string portalName, string markerName)
    {
        Scene previous = SceneManager.GetActiveScene();
        Scene scene = OpenOrCreateScene(out bool opened, sourcePath);
        try
        {
            if (scene.isDirty) throw new Exception(sourcePath + " memiliki perubahan belum tersimpan; sambungan belum ditulis.");
            SceneManager.SetActiveScene(scene);
            Transform room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>())
                .First(t => t.name.StartsWith("Room_" + roomId + "_"));
            Transform connection = room.Find(connectionName) ?? Child(room, connectionName);
            var floor = room.GetComponentsInChildren<BoxCollider>().First(c => c.name == "FloorCollider");
            var stairs = room.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("SM_Env_Stairs_01"));
            Bounds bounds = WorldBounds(stairs.gameObject);
            Vector3 climb = Vector3.ProjectOnPlane(stairs.TransformDirection(RisingDirection(Prefab("SM_Env_Stairs_01"))), Vector3.up).normalized;
            float extent = Mathf.Abs(climb.x) * bounds.extents.x + Mathf.Abs(climb.z) * bounds.extents.z;
            Vector3 foot = bounds.center - climb * extent;
            foot.y = floor.bounds.max.y;
            var portal = connection.GetComponentInChildren<ScenePortal>();
            if (portal == null) portal = CreateSectionPortal(connection, portalName, foot,
                new Vector3(3.5f, 3, 1.2f), targetScene, targetSpawn);
            portal.transform.SetPositionAndRotation(foot - climb * 0.8f + Vector3.up * 1.3f, Quaternion.LookRotation(climb));
            Vector3 scale = connection.lossyScale;
            portal.transform.localScale = new Vector3(1 / scale.x, 1 / scale.y, 1 / scale.z);
            portal.GetComponent<BoxCollider>().size = new Vector3(3.5f, 3, 1.2f);
            var spawn = connection.GetComponentInChildren<SceneSpawnPoint>();
            if (spawn == null)
            {
                CreateSectionSpawn(connection, returnSpawn, foot, 0);
                spawn = connection.GetComponentInChildren<SceneSpawnPoint>();
            }
            spawn.transform.SetPositionAndRotation(foot - climb * 3.8f, Quaternion.LookRotation(-climb));
            foreach (var marker in room.GetComponentsInChildren<DungeonMarker>())
                if (marker.name == markerName) marker.note = "Terhubung ke " + targetScene + " melalui " + connectionName + ".";
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static void ValidateArea3()
    {
        Scene scene = OpenOrCreateScene(out bool opened, Area3ScenePath);
        try
        {
            var root = scene.GetRootGameObjects().First(g => g.name == "Dungeon_Area_basah");
            string[] expected = { "X1", "B1", "B2", "B3", "B4", "D1", "D2", "X2" };
            var rooms = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Room_")).ToArray();
            if (!rooms.Select(t => t.name.Split('_')[1]).OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)))
                throw new Exception("Area 3 room list mismatch.");
            if (root.transform.Find("Corridors").childCount != 7) throw new Exception("Area 3 corridor list mismatch.");
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject) > 0)
                    throw new Exception("Missing script: " + t.name);
            foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                if (renderer.sharedMaterials.Any(m => m == null || m.shader == null || !m.shader.isSupported))
                    throw new Exception("Unsupported material: " + renderer.name);
            foreach (var wall in root.GetComponentsInChildren<BoxCollider>().Where(c => c.name.StartsWith("Wall_")))
                if (!wall.GetComponentsInChildren<Transform>().Any(t => t.name.StartsWith("Wall_Footing_")))
                    throw new Exception("Missing wall footing: " + wall.name);
            foreach (var portal in root.GetComponentsInChildren<ScenePortal>()) ValidatePortalDestination(portal);
            Physics.SyncTransforms();
            foreach (var spawn in root.GetComponentsInChildren<SceneSpawnPoint>())
                foreach (var portal in root.GetComponentsInChildren<ScenePortal>())
                    if (portal.GetComponent<BoxCollider>().bounds.Contains(spawn.transform.position + Vector3.up))
                        throw new Exception("Area 3 spawn overlaps portal.");
            ValidateWalkingRoutes(root, expected);
            Directory.CreateDirectory("Artifacts/DungeonArea3");
            string report = "Dungeon 3.1 / Ruang Basah: 8 rooms, 7 corridors.\n" +
                "Materials supported; no missing scripts; wall footings intact.\n" +
                "0.56 m capsule clearance: all 8 room centres, entry spawn and return portal reachable.\n" +
                "Dungeon 3.1 -> Dungeon 2.1 scene and spawn resolved; spawn outside portal.\n" +
                "Water is visual shallow flooding; valve puzzle, battles and rewards are placement markers.\n" +
                "VFX systems: " + root.GetComponentsInChildren<ParticleSystem>().Length;
            File.WriteAllText("Artifacts/DungeonArea3/validation.txt", report);
            Debug.Log("[Dungeon] " + report);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}

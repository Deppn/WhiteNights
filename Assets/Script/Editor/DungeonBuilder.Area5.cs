using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static partial class DungeonBuilder
{
    public const string Area5ScenePath = "Assets/Scenes/Dungeon 5.1.unity";

    [MenuItem("Tools/Expedition/Dungeon/Bangun Area 5 (Ruang Bakar dan Ujung)")]
    public static void BuildArea5AndCapture()
    {
        // Area 4 was prepared earlier but may not yet exist because its build failed.
        // Build that missing prerequisite; never regenerate an existing Area 4 here.
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Area4ScenePath) == null) BuildArea4AndCapture();
        if (Application.isBatchMode) EditorSceneManager.OpenScene(Area4ScenePath, OpenSceneMode.Single);
        BuildArea("ujung");
        ConnectArea4ToArea5();
        ValidateArea5();
        ValidateArea4();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea5"), Area5ScenePath);
    }

    private static void DressArea5(Build b, RoomData room, Dressing d)
    {
        bool furnace = room.id == "F1", nest = room.id == "U";
        d.LitProp("SM_Prop_TorchStick_01", 0.1f, 0.18f, furnace || nest ? 17 : 10, 2.8f);
        d.LitProp("SM_Prop_TorchStick_01", 0.9f, 0.83f, furnace || nest ? 17 : 10, 2.8f);
        if (room.id.StartsWith("L"))
        {
            // Shallow book stacks frame a clear central lane in the smaller rooms.
            ArchiveShelf(b, d, 0.2f, 0.87f, 0);
            ArchiveShelf(b, d, 0.8f, 0.14f, 180);
            PaperTrail(d, 0.16f, 0.48f, 0.84f, 0.52f, 12);
        }
        switch (room.id)
        {
            case "X3":
                float depth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.center.x, 0, d.rect.yMax - depth / 2 - 0.3f), Vector3.forward);
                ArchiveLabel(d.decor, "RAK WINDHAVEN", d.At(0.78f, 0.76f) + Vector3.up * 2.1f, 0, 4);
                break;
            case "F1":
                // Keep the north entrance/spawn clear between the two rear hearths.
                foreach (float u in new[] { 0.22f, 0.78f }) FurnaceStation(b, d, d.At(u, 0.87f));
                FurnaceStation(b, d, d.At(0.5f, 0.12f));
                ArchiveLabel(d.decor, "RUANG BAKAR", d.At(0.5f, 0.96f) + Vector3.up * 4.4f, 0, 5);
                CargoStack(d.decor, d.At(0.12f, 0.28f), 12);
                CargoStack(d.decor, d.At(0.86f, 0.22f), 13);
                d.Prop("SM_Prop_Minecart_01", 0.15f, 0.6f, 90);
                d.Prop("SM_Prop_Minecart_01", 0.85f, 0.6f, -90);
                ArchiveDesk(d, 0.3f, 0.16f);
                ArchiveDesk(d, 0.7f, 0.16f);
                // Central floor is intentionally clear for the long Monarch encounter.
                d.Point("Point_N6_03_Furnace", 0.5f, 0.4f);
                d.Point("Point_Battle_Monarch", 0.5f, 0.62f);
                d.Point("Point_Gate_AfterMonarch", 0.9f, 0.5f);
                break;
            case "L1":
            case "L2":
            case "L4":
            case "L7":
                SizedProp("SM_Env_Rubble_Plank_01", d.decor, d.At(0.8f, 0.82f), new Vector3(1.2f, 0.15f, 0.75f), 25);
                if (room.id == "L1")
                {
                    ArchiveLabel(d.decor, "LORONG ARSIP", d.At(0.56f, 0.9f) + Vector3.up * 2.7f, 0, 3.2f);
                    d.Point("Point_NarrowPassageCamera", 0.5f, 0.5f);
                }
                if (room.id == "L4") ArchiveLabel(d.decor, "CERUK SURAT", d.At(0.26f, 0.15f) + Vector3.up * 2.6f);
                break;
            case "L3":
                PaperTrail(d, 0.5f, 0.5f, 0.5f, 0.92f, 15);
                AddPaperWind(d.decor, d.At(0.5f, 0.62f), Vector3.forward);
                d.Prop("SM_Prop_Lantern_02", 0.38f, 0.78f, 0, false);
                AddPointLight(d.decor, d.At(0.38f, 0.78f) + Vector3.up, 6, 1.8f, TorchColor);
                d.Point("Point_ArahNyala", 0.5f, 0.64f);
                break;
            case "L6":
                ArchiveDesk(d, 0.48f, 0.72f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.76f, 0.65f, 180);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.57f, 0.8f, 11, 3);
                ArchiveLabel(d.decor, "PERBEKALAN LENTERA", d.At(0.5f, 0.92f) + Vector3.up * 3.2f, 0, 4.8f);
                d.Point("Point_WickSet", 0.48f, 0.59f);
                d.Point("Point_MandatoryWickPickup", 0.5f, 0.45f);
                break;
            case "L8":
                ArchiveDesk(d, 0.25f, 0.68f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.74f, 0.75f, 180);
                CargoStack(d.decor, d.At(0.14f, 0.28f), 9);
                d.Point("Point_Battle_Snowolf_Letters", 0.5f, 0.46f);
                d.Point("Point_LetterAndOil_Final", 0.7f, 0.66f);
                break;
            case "L5":
                var table = d.Prop("SM_Prop_Table_01", 0.5f, 0.78f);
                d.On(table, "SM_Prop_Lantern_02");
                d.On(table, "SM_Item_Book_01", -0.7f, 0.1f);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.35f, 0.77f, 10, 3);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.65f, 0.77f, 10, 3);
                ArchiveLabel(d.decor, "RAKIT LENTERA", d.At(0.5f, 0.93f) + Vector3.up * 3.2f, 0, 4.5f);
                d.Point("Point_AssembleFullLantern", 0.5f, 0.62f);
                d.Point("Point_FullLanternGate", 0.9f, 0.5f);
                break;
            case "U":
                DressDreamNest(b, d);
                break;
        }
    }

    private static void FurnaceStation(Build b, Dressing d, Vector3 at)
    {
        var hearth = SizedProp("SM_Prop_Forge_FirePit_01", d.decor, at, new Vector3(3.6f, 1.4f, 2.8f));
        FitBoxCollider(hearth);
        hearth.layer = b.obsLayer;
        CollectConeHole(b, hearth);
        var hood = SizedProp("SM_Prop_Forge_Ventilation_01", d.decor, at + Vector3.up * 2.7f, new Vector3(3.8f, 1.5f, 3));
        foreach (Renderer renderer in hood.GetComponentsInChildren<Renderer>()) ApplyConeHole(renderer);
        SizedProp("SM_Prop_Forge_Ventilation_Pipe_01", d.decor, at + new Vector3(0, 4.1f, 0.5f), new Vector3(0.8f, 1, 0.8f));
        AddKitEffect("FX_Fire_02", d.decor, at + Vector3.up * 1.1f, 0.75f);
        AddPointLight(d.decor, at + Vector3.up * 2.1f, 16, 4, new Color(1, 0.4f, 0.1f));
        var smoke = AddKitEffect("FX_Dust_Large_Soft", d.decor, at + Vector3.up * 2, 1);
        smoke.name = "VFX_FurnaceSmoke";
        ConfigureMotes(smoke, new Vector3(2.5f, 0.4f, 1.8f), false);
        foreach (var ps in smoke.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = new Color(0.2f, 0.17f, 0.15f, 0.12f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.8f, 1.5f);
            main.startLifetime = 4;
            main.startSpeed = 0;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0;
            velocity.y = 0.45f;
            velocity.z = 0;
        }
    }

    private static void DressDreamNest(Build b, Dressing d)
    {
        Vector2[] locations = { new Vector2(0.18f, 0.16f), new Vector2(0.5f, 0.1f), new Vector2(0.82f, 0.16f),
            new Vector2(0.1f, 0.3f), new Vector2(0.9f, 0.32f), new Vector2(0.12f, 0.8f),
            new Vector2(0.4f, 0.9f), new Vector2(0.72f, 0.9f), new Vector2(0.9f, 0.7f) };
        for (int i = 0; i < locations.Length; i++)
        {
            Vector3 at = d.At(locations[i].x, locations[i].y);
            var fallen = SizedProp("SM_Prop_Bookcase_03", d.decor, at, new Vector3(3.4f, 3.5f, 1), i * 39);
            fallen.transform.Rotate(0, 0, i % 2 == 0 ? 68 : -22, Space.Self);
            fallen.transform.position += Vector3.up * (b.floorSurface - WorldBounds(fallen).min.y);
            FitBoxCollider(fallen);
            fallen.layer = b.obsLayer;
            CollectConeHole(b, fallen);
            SizedProp("SM_Env_Rubble_Plank_01", d.decor, at + Vector3.forward * 1.2f, new Vector3(2.5f, 0.3f, 1.8f), i * 21);
            d.Prop("SM_Item_BookPile_01", locations[i].x, locations[i].y, i * 27, false);
        }
        PaperTrail(d, 0.17f, 0.5f, 0.7f, 0.7f, 22);
        foreach (float u in new[] { 0.2f, 0.8f })
        {
            var crystal = SizedProp("SM_Prop_Tech_Crystal_01", d.decor, d.At(u, 0.72f), new Vector3(1.2f, 2.8f, 1.2f));
            FitBoxCollider(crystal);
            AddPointLight(d.decor, d.At(u, 0.72f) + Vector3.up * 2.2f, 18, 2.3f, new Color(0.3f, 0.5f, 1));
        }
        LightShaft(d.decor, d.At(0.5f, 0.72f) + Vector3.up * 4.6f);
        var glow = AddKitEffect("FX_Ghost_Dust", d.decor, d.At(0.5f, 0.55f) + Vector3.up, 1);
        ConfigureMotes(glow, new Vector3(14, 2, 14), false);
        foreach (var ps in glow.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = new Color(0.4f, 0.65f, 1, 0.3f);
        }
        d.Point("Point_N6_04_Nest", 0.3f, 0.5f);
        Transform bossPoint = d.Point(FarEndWiring.BossPoint, 0.5f, 0.62f);
        // Simbol Dream Dragon di sarang: disentuh = battle bos Far End.
        FarEndWiring.PlaceSymbol(bossPoint.parent, bossPoint.position);
        d.Point("Point_FallingShelves_Phase2", 0.5f, 0.5f);
        d.Point("Point_N6_05_Letters", 0.55f, 0.78f);
        d.Point("Point_AnselmLetters", 0.55f, 0.84f);
    }

    private static void AddPaperWind(Transform parent, Vector3 at, Vector3 direction)
    {
        var paper = AddKitEffect("FX_Dust_Small_Cube", parent, at + Vector3.up * 0.6f, 1);
        paper.name = "VFX_PaperWind_TowardWick";
        foreach (var ps in paper.GetComponentsInChildren<ParticleSystem>())
        {
            var main = ps.main;
            main.startColor = new Color(0.8f, 0.69f, 0.48f, 0.7f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.1f, 0.2f);
            main.startLifetime = 4;
            main.startSpeed = 0;
            main.gravityModifier = 0;
            main.maxParticles = 25;
            var emission = ps.emission;
            emission.rateOverTime = 4;
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3, 0.8f, 2);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = direction.x * 0.75f;
            velocity.y = 0.04f;
            velocity.z = direction.z * 0.75f;
        }
    }

    private static void AddFinalAreaAtmosphere(Build b, RoomData room, Dressing d, Transform set)
    {
        if (room.kind == "stairs") return;
        var dust = AddKitEffect("FX_Dust_Large_Soft", set, d.At(0.5f, 0.5f) + Vector3.up * 1.5f, 1);
        ConfigureMotes(dust, new Vector3(d.rect.width - 3, 2.4f, d.rect.height - 3), false);
        if (room.id == "F1")
        {
            foreach (var ps in dust.GetComponentsInChildren<ParticleSystem>())
            {
                var main = ps.main;
                main.startColor = new Color(1, 0.43f, 0.13f, 0.45f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.045f);
            }
        }
        else
        {
            AddPointLight(set, d.At(0.5f, 0.5f) + Vector3.up * 3, room.id == "U" ? 24 : 10,
                1.6f, new Color(0.36f, 0.5f, 0.76f));
            if (room.id == "L3" || room.id == "L6" || room.id == "L5")
                LightShaft(set, d.At(0.72f, 0.76f) + Vector3.up * 4.5f);
        }
    }

    private static void SetupArea5Entrance(Build b)
    {
        Rect entry = b.rooms["X3"], room = b.rooms["F1"];
        b.spawn = new Vector3(entry.center.x, b.floorSurface, room.yMax - 3);
        CreateSectionSpawn(b.gameplay, "Dungeon5_1_From4_1", b.spawn, 180);
        CreateSectionPortal(b.gameplay, "Portal_BackToDungeon4_1",
            new Vector3(entry.center.x, b.floorSurface + 1.3f, entry.yMin + 0.65f),
            new Vector3(b.corridor - 0.3f, 3, 1.1f), "Dungeon 4.1", "Dungeon4_1_From5_1");
    }

    private static void ConnectArea4ToArea5()
    {
        ConnectStairExit(Area4ScenePath, "X3", "Area5_Connection", "Dungeon 5.1", "Dungeon5_1_From4_1",
            "Dungeon4_1_From5_1", "Portal_ToDungeon5_1", "Area5_ConnectionReserved");
    }

    public static void ValidateArea5()
    {
        Scene scene = OpenOrCreateScene(out bool opened, Area5ScenePath);
        try
        {
            var root = scene.GetRootGameObjects().First(g => g.name == "Dungeon_Area_ujung");
            string[] expected = { "X3", "F1", "L1", "L2", "L3", "L4", "L5", "L6", "L7", "L8", "U" };
            var rooms = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Room_")).ToArray();
            if (!rooms.Select(t => t.name.Split('_')[1]).OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)))
                throw new Exception("Area 5 room list mismatch.");
            if (root.transform.Find("Corridors").childCount != 10) throw new Exception("Area 5 corridor list mismatch.");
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
                        throw new Exception("Area 5 spawn overlaps portal.");
            ValidateWalkingRoutes(root, expected);
            Directory.CreateDirectory("Artifacts/DungeonArea5");
            string report = "Dungeon 5.1: 11 rooms, 10 corridors.\n" +
                "Materials supported; no missing scripts; wall footings intact.\n" +
                "0.56 m capsule clearance: all rooms, entry spawn and return portal reachable.\n" +
                "Dungeon 5.1 -> Dungeon 4.1 target scene and spawn resolved.\n" +
                "Combat, lantern crafting, boss phases and ending are placement markers.\n" +
                "VFX systems: " + root.GetComponentsInChildren<ParticleSystem>().Length;
            File.WriteAllText("Artifacts/DungeonArea5/validation.txt", report);
            Debug.Log("[Dungeon] " + report);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}

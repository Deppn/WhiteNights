using System;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static partial class DungeonBuilder
{
    public const string Area2ScenePath = "Assets/Scenes/Dungeon 2.1.unity";

    [MenuItem("Tools/Expedition/Dungeon/Bangun Area 2 (Simpang Rak)")]
    public static void BuildArea2AndCapture()
    {
        BuildArea("simpang");
        ConnectArea1ToArea2();
        ValidateArea2();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea2"), Area2ScenePath);
    }

    private static void ArchiveShelf(Build b, Dressing d, float u, float v, float yaw, string city = null)
    {
        var go = SizedProp("SM_Prop_Bookcase_02", d.decor, d.At(u, v), new Vector3(3.2f, 3.15f, 0.85f), yaw + 180);
        FitBoxCollider(go);
        go.layer = b.obsLayer;
        CollectConeHole(b, go);
        if (city != null)
        {
            Vector3 front = Quaternion.Euler(0, yaw, 0) * Vector3.back;
            ArchiveLabel(d.decor, city, d.At(u, v) + Vector3.up * 2.75f + front * 0.5f, yaw, 2.75f);
        }
    }

    private static void ArchiveLabel(Transform parent, string text, Vector3 at, float yaw = 0, float width = 3f)
    {
        var board = SizedProp("SM_Prop_Crate_Wood_01", parent, at - Vector3.up * 0.2f,
            new Vector3(width, 0.5f, 0.12f), yaw);
        board.name = "LabelBoard_" + text;
        Transform label = Child(parent, "Label_" + text);
        label.position = at + Quaternion.Euler(0, yaw, 0) * Vector3.back * 0.08f;
        label.rotation = Quaternion.Euler(0, yaw, 0);
        var tmp = label.gameObject.AddComponent<TextMeshPro>();
        tmp.text = text;
        tmp.font = TMP_Settings.defaultFontAsset;
        tmp.fontSize = 2.3f;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.color = new Color(1f, 0.83f, 0.48f);
        tmp.rectTransform.sizeDelta = new Vector2(width - 0.15f, 0.45f);
    }

    private static void ArchiveDesk(Dressing d, float u, float v, float yaw = 0)
    {
        var desk = d.Prop("SM_Prop_Table_01", u, v, yaw);
        d.On(desk, "SM_Item_BookPile_01", -0.45f, 0.1f, 15f);
        d.On(desk, "SM_Item_Book_01", 0.3f, -0.15f, -20f);
        d.On(desk, "SM_Item_Inkwell_01", 0.65f, 0.15f);
    }

    private static void DressArea2(Build b, RoomData room, Dressing d)
    {
        bool stair = room.kind == "stairs";
        d.LitProp("SM_Prop_TorchStick_01", 0.12f, 0.15f, 13f, 3f);
        d.LitProp("SM_Prop_TorchStick_01", 0.88f, 0.85f, 13f, 3f);
        if (!stair)
        {
            // Long shelves live at the perimeter. Keep both doorway axes clear.
            ArchiveShelf(b, d, 0.22f, 0.91f, 0);
            ArchiveShelf(b, d, 0.78f, 0.91f, 0);
            if (room.id == "C" || room.id == "LS")
            {
                ArchiveShelf(b, d, 0.08f, 0.32f, 90);
                ArchiveShelf(b, d, 0.92f, 0.32f, -90);
            }
            for (int i = 0; i < 5; i++)
                d.Prop("SM_Item_BookPile_01", 0.13f + i * 0.16f, 0.1f,
                    i * 37, false);
            LightShaft(d.decor, d.At(0.15f, 0.78f) + Vector3.up * 4.5f);
        }

        switch (room.id)
        {
            case "E0":
                float depth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.center.x, 0, d.rect.yMax - depth / 2 - 0.3f), Vector3.forward);
                ArchiveLabel(d.decor, "RUANG TERIMA", d.At(0.76f, 0.8f) + Vector3.up * 2.1f);
                break;
            case "C":
                ArchiveShelf(b, d, 0.22f, 0.23f, 180, "WINDHAVEN");
                ArchiveShelf(b, d, 0.78f, 0.23f, 180, "MILL LANE");
                ArchiveShelf(b, d, 0.1f, 0.72f, 90, "ARSIP BARAT");
                ArchiveShelf(b, d, 0.9f, 0.72f, -90, "RUANG JAGA");
                ArchiveDesk(d, 0.27f, 0.68f);
                ArchiveDesk(d, 0.73f, 0.68f);
                d.FitInside(d.Prop("SM_Prop_Rug_01", 0.5f, 0.5f, 0, false), 5f);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.28f, 0.38f, 12, 2);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.72f, 0.38f, 12, 2);
                var chandelier = SizedProp("SM_Prop_Candle_Chandelier_01", d.decor,
                    d.At(0.5f, 0.5f) + Vector3.up * 4f, new Vector3(2.6f, 0.8f, 2.6f));
                AddPointLight(d.decor, chandelier.transform.position - Vector3.up * 0.3f, 18, 2.8f, TorchColor);
                d.Point("Point_N3_03_Shelves", 0.5f, 0.6f);
                d.Point("Point_ShelfLabelMatch", 0.28f, 0.5f);
                break;
            case "W1":
                ArchiveShelf(b, d, 0.08f, 0.5f, 90);
                var fallen = SizedProp("SM_Prop_Bookcase_03", d.decor, d.At(0.29f, 0.72f), new Vector3(3.8f, 2.9f, 0.9f), 180);
                fallen.transform.Rotate(0, 0, 65, Space.Self);
                Bounds fallenBounds = WorldBounds(fallen);
                fallen.transform.position += Vector3.up * (b.floorSurface - fallenBounds.min.y);
                FitBoxCollider(fallen);
                for (int i = 0; i < 12; i++)
                    d.Prop("SM_Item_BookPile_01", 0.2f + (i % 4) * 0.14f, 0.65f + (i / 4) * 0.07f, i * 23, false);
                CargoStack(d.decor, d.At(0.85f, 0.17f), 9);
                d.Point("Point_SortingRush", 0.5f, 0.5f);
                d.Point("Point_BrassLens", 0.27f, 0.62f);
                break;
            case "W2":
                ArchiveShelf(b, d, 0.12f, 0.25f, 90);
                ArchiveShelf(b, d, 0.88f, 0.22f, -90);
                CargoStack(d.decor, d.At(0.12f, 0.78f), 6);
                d.Prop("SM_Prop_Minecart_01", 0.72f, 0.2f, 90);
                d.Point("Point_Battle_ShadowWardens", 0.5f, 0.5f);
                break;
            case "Ec":
                ArchiveShelf(b, d, 0.65f, 0.15f, 180);
                d.Prop("SM_Env_Rubble_Plank_01", 0.24f, 0.78f, 24, false);
                ArchiveLabel(d.decor, "RUANG TENGAH  <", d.At(0.72f, 0.87f) + Vector3.up * 2.1f);
                break;
            case "E1":
                ArchiveDesk(d, 0.22f, 0.7f);
                d.Prop("SM_Prop_WeaponRack_01", 0.12f, 0.2f, 90);
                d.Prop("SM_Prop_Bench_01", 0.8f, 0.22f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.8f, 0.73f, 180);
                d.LitProp("SM_Prop_Brazier_01", 0.48f, 0.87f, 14f, 3f);
                d.Point("Point_Battle_Elite", 0.5f, 0.5f);
                break;
            case "E2":
                ArchiveDesk(d, 0.74f, 0.68f);
                d.Prop("SM_Prop_Bench_01", 0.24f, 0.72f);
                d.Prop("SM_Prop_Lantern_02", 0.27f, 0.65f, 0, false);
                AddPointLight(d.decor, d.At(0.28f, 0.66f) + Vector3.up, 7, 2f, TorchColor);
                SizedProp("SM_Env_Roots_01", d.decor, d.At(0.9f, 0.1f), new Vector3(1.8f, 3, 1));
                d.Point("Point_Halm", 0.25f, 0.62f);
                d.Point("Point_N3_04_FindHalm", 0.5f, 0.55f);
                break;
            case "LS":
                ArchiveShelf(b, d, 0.14f, 0.5f, 90);
                ArchiveShelf(b, d, 0.86f, 0.5f, -90);
                d.Prop("SM_Prop_Chest_Wood_01", 0.35f, 0.7f, 180);
                d.Prop("SM_Prop_Barrel_01", 0.67f, 0.72f);
                ArchiveLabel(d.decor, "SURAT TERTAHAN", d.At(0.5f, 0.9f) + Vector3.up * 2.7f, 0, 4f);
                d.Point("Point_OilAndLetters", 0.4f, 0.65f);
                break;
            case "X1":
                float stairDepth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.center.x, 0, d.rect.yMin + stairDepth / 2 + 0.3f), Vector3.back);
                SizedProp("SM_Env_Roots_02", d.decor, d.At(0.86f, 0.2f), new Vector3(1, 2.8f, 1));
                ArchiveLabel(d.decor, "RUANG BASAH", d.At(0.2f, 0.4f) + Vector3.up * 2.1f);
                var note = d.Point("Area3_ConnectionReserved", 0.5f, 0.6f).gameObject.AddComponent<DungeonMarker>();
                note.note = "Tangga lanjutan ke Dungeon 3.1 / Ruang Basah. Portal dipasang setelah Area 3 dibuat.";
                break;
        }
    }

    private static bool BuildArea2Shelf(Build b, Rect corridor, LinkData link, Transform parent)
    {
        if (link.a != "C" || (link.b != "W1" && link.b != "Ec")) return false;
        bool shortcut = link.b == "Ec";
        Vector3 at = shortcut
            ? new Vector3(b.rooms["Ec"].xMin, b.floorSurface, corridor.center.y)
            : new Vector3(b.rooms["C"].xMin + 1.2f, b.floorSurface, corridor.center.y + b.corridor + 1f);
        var shelf = SizedProp("SM_Prop_Bookcase_01", parent, at,
            new Vector3(b.corridor + 0.6f, 3.4f, 0.8f), 90);
        shelf.name = shortcut ? "ShortcutShelf_East" : "ShelfGate_West_Parked";
        FitBoxCollider(shelf);
        shelf.layer = b.obsLayer;
        CollectConeHole(b, shelf);
        var marker = shelf.AddComponent<DungeonMarker>();
        marker.type = DungeonMarkerType.Puzzle;
        marker.note = shortcut ? "Dorong dari timur untuk membuka jalan pintas permanen."
            : "Shelf Label Match: rak diparkir terbuka untuk eksplorasi map; hubungkan puzzle saat implementasi quest.";
        if (shortcut)
        {
            var interaction = Child(b.gameplay, "Interaction_EastShelf");
            interaction.position = at;
            var component = interaction.gameObject.AddComponent<DungeonShelfShortcut>();
            component.shelf = shelf.transform;
            // Park inside the east room, clear of its north wall and the walking axis.
            component.slideOffset = new Vector3(1.2f, 0, 4f);
            component.radius = 2.6f;
        }
        return true;
    }

    private static void SetupArea2Entrance(Build b)
    {
        Rect entry = b.rooms["E0"], hub = b.rooms["C"];
        b.spawn = new Vector3(entry.center.x, b.floorSurface, hub.yMax - 2.8f);
        CreateSectionSpawn(b.gameplay, "Dungeon2_1_From1_2", b.spawn, 180);
        CreateSectionPortal(b.gameplay, "Portal_BackToDungeon1_2",
            new Vector3(entry.center.x, b.floorSurface + 1.3f, entry.yMin + 0.65f),
            new Vector3(b.corridor - 0.3f, 3, 1.1f), "Dungeon 1.2", "Dungeon1_2_From2_1");
    }

    private static void ConnectArea1ToArea2()
    {
        Scene scene = OpenOrCreateScene(out bool opened, LowerScenePath);
        Scene previous = SceneManager.GetActiveScene();
        try
        {
            if (scene.isDirty) throw new Exception("Dungeon 1.2 memiliki perubahan belum tersimpan; sambungan belum ditulis.");
            SceneManager.SetActiveScene(scene);
            Transform room = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>())
                .First(t => t.name.StartsWith("Room_N_"));
            Transform existing = room.Find("Area2_Connection");
            Transform connection = existing != null ? existing : Child(room, "Area2_Connection");
            var floor = room.GetComponentsInChildren<BoxCollider>().First(c => c.name == "FloorCollider");
            Bounds bounds = floor.bounds;
            var stairs = room.GetComponentsInChildren<Transform>().First(t => t.name.StartsWith("SM_Env_Stairs_01"));
            Bounds stairBounds = WorldBounds(stairs.gameObject);
            // The user may rotate or scale the whole existing dungeon. Follow the
            // actual stair mesh direction instead of assuming world-east here.
            Vector3 climb = stairs.TransformDirection(RisingDirection(Prefab("SM_Env_Stairs_01"))).normalized;
            climb.y = 0;
            climb.Normalize();
            float extent = Mathf.Abs(climb.x) * stairBounds.extents.x + Mathf.Abs(climb.z) * stairBounds.extents.z;
            Vector3 foot = stairBounds.center - climb * extent;
            float y = bounds.max.y;
            foot.y = y;
            var portal = connection.GetComponentInChildren<ScenePortal>();
            if (portal == null) portal = CreateSectionPortal(connection, "Portal_ToDungeon2_1", foot,
                new Vector3(3.5f, 3, 1.2f), "Dungeon 2.1", "Dungeon2_1_From1_2");
            portal.transform.SetPositionAndRotation(foot - climb * 0.8f + Vector3.up * 1.3f, Quaternion.LookRotation(climb));
            Vector3 parentScale = connection.lossyScale;
            portal.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f / parentScale.z);
            portal.GetComponent<BoxCollider>().size = new Vector3(3.5f, 3, 1.2f);
            var spawn = connection.GetComponentInChildren<SceneSpawnPoint>();
            if (spawn == null)
            {
                CreateSectionSpawn(connection, "Dungeon1_2_From2_1", foot, 0);
                spawn = connection.GetComponentInChildren<SceneSpawnPoint>();
            }
            spawn.transform.SetPositionAndRotation(foot - climb * 3.8f, Quaternion.LookRotation(-climb));
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
        }
        finally
        {
            if (previous.IsValid() && previous.isLoaded) SceneManager.SetActiveScene(previous);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static void ValidateArea2()
    {
        Scene scene = OpenOrCreateScene(out bool opened, Area2ScenePath);
        try
        {
            var root = scene.GetRootGameObjects().First(g => g.name == "Dungeon_Area_simpang");
            string[] expected = { "E0", "C", "W1", "W2", "Ec", "E1", "E2", "LS", "X1" };
            var rooms = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Room_")).ToArray();
            if (!rooms.Select(t => t.name.Split('_')[1]).OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)))
                throw new Exception("Area 2 room list mismatch.");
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
                        throw new Exception("Spawn overlaps portal.");
            string[] openRooms = expected.Where(id => id != "LS").ToArray();
            ValidateWalkingRoutes(root, openRooms);
            var shortcut = root.GetComponentInChildren<DungeonShelfShortcut>();
            if (shortcut.CanOpenFrom(shortcut.transform.position + Vector3.left) ||
                !shortcut.CanOpenFrom(shortcut.transform.position + Vector3.right))
                throw new Exception("Shortcut side check failed.");
            Vector3 before = shortcut.shelf.position;
            bool ShelfBlocksCentre() => Physics.RaycastAll(shortcut.transform.position + Vector3.up + Vector3.left * 2,
                Vector3.right, 4, ~0, QueryTriggerInteraction.Ignore)
                .Any(hit => hit.collider.transform.IsChildOf(shortcut.shelf));
            if (!ShelfBlocksCentre()) throw new Exception("Closed shelf does not block the shortcut.");
            try
            {
                shortcut.shelf.position += shortcut.slideOffset;
                ValidateWalkingRoutes(root, openRooms);
                if (ShelfBlocksCentre()) throw new Exception("Opened shelf still blocks the shortcut.");
            }
            finally { shortcut.shelf.position = before; Physics.SyncTransforms(); }
            Scene lower = OpenOrCreateScene(out bool lowerOpened, LowerScenePath);
            try
            {
                var outgoing = lower.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ScenePortal>())
                    .First(p => p.name == "Portal_ToDungeon2_1");
                ValidatePortalDestination(outgoing);
                var returning = lower.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnPoint>())
                    .First(p => p.SpawnId == "Dungeon1_2_From2_1");
                Physics.SyncTransforms();
                if (outgoing.GetComponent<BoxCollider>().bounds.Contains(returning.transform.position + Vector3.up))
                    throw new Exception("Area 1 return spawn overlaps outgoing portal.");
                Vector3 a = returning.transform.position + Vector3.up;
                Vector3 delta = outgoing.transform.position - a;
                var obstructions = Physics.RaycastAll(a, delta.normalized, delta.magnitude, ~0, QueryTriggerInteraction.Ignore)
                    .Where(hit => hit.collider.gameObject.scene == lower).ToArray();
                if (obstructions.Length > 0)
                    throw new Exception("Area 1 return landing obstructed: " + string.Join(", ", obstructions.Select(h => h.collider.name)) +
                        " from " + a + " to " + outgoing.transform.position);
            }
            finally { if (lowerOpened) EditorSceneManager.CloseScene(lower, true); }
            Directory.CreateDirectory("Artifacts/DungeonArea2");
            string report = "Dungeon 2.1 / Simpang Rak: 9 rooms, 9 corridors.\n" +
                "Supported materials; no missing scripts; wall footings intact.\n" +
                "0.56 m capsule walking clearance: all 8 open rooms and return portal, shortcut closed and open.\n" +
                "East-only shortcut rule passed. South archive intentionally locked.\n" +
                "Dungeon 1.2 <-> Dungeon 2.1 target scenes and spawn IDs verified.\n" +
                "Quest/battle/minigame/cutscene positions are markers; no automatic story advancement.\n" +
                "VFX systems: " + root.GetComponentsInChildren<ParticleSystem>().Length;
            File.WriteAllText("Artifacts/DungeonArea2/validation.txt", report);
            Debug.Log("[Dungeon] " + report);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}

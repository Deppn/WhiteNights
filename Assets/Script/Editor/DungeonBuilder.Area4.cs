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
    public const string Area4ScenePath = "Assets/Scenes/Dungeon 4.1.unity";

    [MenuItem("Tools/Expedition/Dungeon/Bangun Area 4 (Rak Windhaven)")]
    public static void BuildArea4AndCapture()
    {
        if (Application.isBatchMode) EditorSceneManager.OpenScene(Area3ScenePath, OpenSceneMode.Single);
        BuildArea("windhaven");
        ConnectArea3ToArea4();
        ValidateArea4();
        ValidateArea3();
        ValidateArea2();
        CapturePreviews(Path.GetFullPath("Artifacts/DungeonArea4"), Area4ScenePath);
    }

    private static void DressArea4(Build b, RoomData room, Dressing d)
    {
        d.LitProp("SM_Prop_Candle_Stand_01", 0.12f, 0.15f, 13, 3);
        d.LitProp("SM_Prop_TorchStick_01", 0.9f, 0.86f, 12, 2.7f);
        if (room.kind != "stairs")
        {
            // Shelf pairs frame entrances without crossing either doorway axis.
            if (room.id != "K4" && room.id != "K6")
            {
                ArchiveShelf(b, d, 0.24f, 0.89f, 0);
                ArchiveShelf(b, d, 0.76f, 0.89f, 0);
            }
            PaperTrail(d, 0.22f, 0.2f, 0.75f, 0.29f, 10);
            LightShaft(d.decor, d.At(0.2f, 0.76f) + Vector3.up * 4.55f);
        }
        switch (room.id)
        {
            case "X2":
                float depth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.center.x, 0, d.rect.yMax - depth / 2 - 0.3f), Vector3.forward);
                ArchiveLabel(d.decor, "RUANG BASAH", d.At(0.8f, 0.72f) + Vector3.up * 2.1f);
                break;
            case "K1":
                ArchiveShelf(b, d, 0.16f, 0.35f, 90, "WINDHAVEN");
                CargoStack(d.decor, d.At(0.82f, 0.24f), 2);
                ArchiveLabel(d.decor, "ARSIP WINDHAVEN", d.At(0.5f, 0.92f) + Vector3.up * 3.5f, 0, 5);
                d.Point("Point_Battle_ShadowWarden_Entry", 0.5f, 0.5f);
                break;
            case "K2":
                ArchiveLabel(d.decor, "PAPAN NAMA  >", d.At(0.5f, 0.92f) + Vector3.up * 3.5f, 0, 4);
                ArchiveLabel(d.decor, "ARSIP BUKU BESAR", d.At(0.25f, 0.12f) + Vector3.up * 2.1f, 0, 3.8f);
                d.Prop("SM_Prop_Minecart_01", 0.85f, 0.2f, 90);
                d.Prop("SM_Prop_Barrel_01", 0.15f, 0.68f);
                PaperTrail(d, 0.5f, 0.42f, 0.5f, 0.08f, 8);
                break;
            case "K3":
                ArchiveDesk(d, 0.22f, 0.28f);
                var faded = Child(d.decor, "FadedLabel_Display");
                ArchiveLabel(faded, "M I L L   L A N E", d.At(0.5f, 0.91f) + Vector3.up * 2.35f, 0, 4.6f);
                foreach (var text in faded.GetComponentsInChildren<TMPro.TextMeshPro>()) text.color = new Color(0.36f, 0.32f, 0.24f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.77f, 0.26f, 180);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.57f, 0.83f, 7, 1.7f);
                d.Point("Point_HiddenClueReveal", 0.5f, 0.76f);
                d.Point("Point_ReflectorPlate", 0.77f, 0.36f);
                break;
            case "K4":
                EmptyArchiveShelf(b, d.decor, d.At(0.25f, 0.89f), "MILL LANE", 3.3f, 3.4f);
                EmptyArchiveShelf(b, d.decor, d.At(0.75f, 0.89f), "MILL LANE", 3.3f, 3.4f);
                d.Prop("SM_Prop_Chest_Wood_01", 0.82f, 0.2f, 165);
                PaperTrail(d, 0.5f, 0.8f, 0.83f, 0.5f, 15);
                PaperTrail(d, 0.5f, 0.8f, 0.5f, 0.95f, 5);
                d.Point("Point_EmptyMillLaneShelf", 0.5f, 0.77f);
                d.Point("Point_Battle_ShadowWarden_MillLane", 0.5f, 0.45f);
                break;
            case "K5":
                foreach (float u in new[] { 0.12f, 0.88f })
                    foreach (float v in new[] { 0.28f, 0.72f })
                    {
                        var shelf = SizedProp("SM_Prop_Bookcase_03", d.decor, d.At(u, v),
                            new Vector3(3.2f, 4.35f, 0.8f), u < 0.5f ? 270 : 90);
                        FitBoxCollider(shelf);
                        shelf.layer = b.obsLayer;
                        CollectConeHole(b, shelf);
                    }
                var ladder = SizedProp("SM_Prop_Ladder_01", d.decor, d.At(0.25f, 0.84f), new Vector3(0.8f, 3.6f, 0.5f));
                FitBoxCollider(ladder);
                d.LitProp("SM_Prop_Brazier_01", 0.5f, 0.87f, 15, 3);
                d.Point("Point_Battle_Elite_WardensMonarch", 0.5f, 0.5f);
                break;
            case "K6":
                ArchiveShelf(b, d, 0.12f, 0.74f, 90);
                ArchiveShelf(b, d, 0.88f, 0.74f, -90);
                ArchiveDesk(d, 0.25f, 0.24f);
                ArchiveDesk(d, 0.75f, 0.24f);
                StationMapBoard(d, d.At(0.5f, 0.91f));
                d.LitProp("SM_Prop_Candle_Stand_01", 0.35f, 0.8f, 12, 3);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.65f, 0.8f, 12, 3);
                var chandelier = SizedProp("SM_Prop_Candle_Chandelier_01", d.decor,
                    d.At(0.5f, 0.52f) + Vector3.up * 4.1f, new Vector3(2.2f, 0.7f, 2.2f));
                AddPointLight(d.decor, chandelier.transform.position - Vector3.up * 0.2f, 19, 3.2f, TorchColor);
                d.Point("Point_N5_03_Map", 0.5f, 0.56f);
                d.Point("Point_PictureRearrange", 0.5f, 0.78f);
                break;
            case "K7":
                ArchiveDesk(d, 0.22f, 0.3f);
                ArchiveDesk(d, 0.76f, 0.3f, 20);
                ArchiveShelf(b, d, 0.08f, 0.61f, 90, "BUKU BESAR");
                d.Prop("SM_Prop_Chest_Wood_01", 0.5f, 0.84f);
                for (int i = 0; i < 5; i++) d.Prop("SM_Item_BookPile_01", 0.18f + i * 0.14f, 0.12f, i * 35, false);
                d.Point("Point_LedgerPage_14C", 0.26f, 0.4f);
                d.Point("Point_Battle_ShadowWarden_Ledgers", 0.5f, 0.55f);
                break;
            case "K8":
                ArchiveShelf(b, d, 0.1f, 0.45f, 90, "14 - C");
                ArchiveShelf(b, d, 0.9f, 0.45f, -90, "SURAT TERTAHAN");
                d.Prop("SM_Prop_Chest_Wood_01", 0.5f, 0.8f, 180);
                CargoStack(d.decor, d.At(0.2f, 0.2f), 5);
                CargoStack(d.decor, d.At(0.8f, 0.2f), 8);
                d.Point("Point_DialCombo_143", 0.5f, 0.7f);
                d.Point("Point_FennLetterAndOil", 0.5f, 0.8f);
                break;
            case "K9":
                ArchiveShelf(b, d, 0.1f, 0.45f, 90);
                ArchiveShelf(b, d, 0.9f, 0.45f, -90);
                ArchiveMirror(d, d.At(0.31f, 0.85f), -24);
                ArchiveMirror(d, d.At(0.7f, 0.85f), 24);
                PaperTrail(d, 0.5f, 0.1f, 0.5f, 0.78f, 12);
                d.Prop("SM_Prop_Chest_Wood_01", 0.78f, 0.23f, 175);
                d.Point("Point_LightBeamPuzzle", 0.5f, 0.6f);
                d.Point("Point_ReflectedLetterAndOil", 0.78f, 0.35f);
                break;
            case "X3":
                float stairDepth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                Stairs(d.decor, new Vector3(d.rect.xMax - stairDepth / 2 - 0.4f, 0, d.rect.center.y), Vector3.right);
                ArchiveLabel(d.decor, "RUANG BAKAR", d.At(0.22f, 0.87f) + Vector3.up * 2.1f, 0, 4);
                d.LitProp("SM_Prop_Brazier_01", 0.78f, 0.18f, 14, 3.2f);
                var note = d.Point("Area5_ConnectionReserved", 0.35f, 0.5f).gameObject.AddComponent<DungeonMarker>();
                note.note = "Lanjutan ke Dungeon 5.1 / Ruang Bakar; portal menunggu Area 5.";
                break;
        }
    }

    private static Material ArchiveMaterial(string name, Color color, float metallic = 0)
    {
        string path = "Assets/Materials/Dungeon_" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material != null) return material;
        material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Dungeon_" + name };
        material.SetColor("_BaseColor", color);
        material.SetFloat("_Metallic", metallic);
        material.SetFloat("_Smoothness", metallic > 0 ? 0.8f : 0.12f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    private static GameObject ArchiveDetail(Transform parent, string name, Vector3 position, Vector3 size, Material material)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        go.transform.localScale = size;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.GetComponent<Renderer>().sharedMaterial = material;
        return go;
    }

    private static void PaperTrail(Dressing d, float fromU, float fromV, float toU, float toV, int count)
    {
        Material paper = ArchiveMaterial("ArchivePaper", new Color(0.65f, 0.55f, 0.36f));
        for (int i = 0; i < count; i++)
        {
            Vector3 at = Vector3.Lerp(d.At(fromU, fromV), d.At(toU, toV), i / (float)Mathf.Max(1, count - 1));
            at += new Vector3(Mathf.Sin(i * 5.3f) * 0.38f, 0.045f, Mathf.Cos(i * 3.7f) * 0.22f);
            var page = ArchiveDetail(d.decor, "LooseLetter_" + i, at, new Vector3(0.24f, 0.009f, 0.34f), paper);
            page.transform.rotation = Quaternion.Euler(0, i * 43, 0);
        }
    }

    private static void EmptyArchiveShelf(Build b, Transform parent, Vector3 at, string label, float width, float height)
    {
        Transform shelf = Child(parent, "EmptyShelf_" + label.Replace(' ', '_'));
        foreach (int side in new[] { -1, 1 })
            SizedProp("SM_Prop_Plank_01", shelf, at + Vector3.right * side * width / 2,
                new Vector3(0.15f, height, 0.9f));
        for (int i = 0; i <= 4; i++)
            SizedProp("SM_Prop_Plank_01", shelf, at + Vector3.up * i * (height - 0.12f) / 4,
                new Vector3(width, 0.12f, 0.9f));
        FitBoxCollider(shelf.gameObject);
        shelf.gameObject.layer = b.obsLayer;
        CollectConeHole(b, shelf.gameObject);
        ArchiveLabel(parent, label, at + new Vector3(0, height + 0.3f, -0.5f), 0, width);
    }

    private static void StationMapBoard(Dressing d, Vector3 at)
    {
        var board = SizedProp("SM_Prop_Crate_Wood_01", d.decor, at + Vector3.up * 0.8f, new Vector3(5.4f, 3.1f, 0.22f));
        board.name = "StationMap_Display";
        FitBoxCollider(board);
        Material parchment = ArchiveMaterial("MapParchment", new Color(0.77f, 0.66f, 0.43f));
        Material ink = ArchiveMaterial("MapInk", new Color(0.15f, 0.11f, 0.075f));
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                Vector3 centre = at + new Vector3((col - 1) * 1.5f, 1.25f + row * 0.88f, -0.15f);
                ArchiveDetail(d.decor, "MapFragment_" + (row * 3 + col + 1), centre, new Vector3(1.43f, 0.81f, 0.03f), parchment);
                ArchiveDetail(d.decor, "MapTrack_H", centre + Vector3.back * 0.025f, new Vector3(1.43f, 0.035f, 0.012f), ink);
                if (col != 1 || row == 1)
                    ArchiveDetail(d.decor, "MapTrack_V", centre + Vector3.back * 0.025f, new Vector3(0.035f, 0.81f, 0.012f), ink);
                ArchiveDetail(d.decor, "MapStation", centre + Vector3.back * 0.035f, new Vector3(0.2f, 0.15f, 0.012f), ink);
            }
        ArchiveLabel(d.decor, "PETA STASIUN WINDHAVEN", at + new Vector3(0, 4.1f, -0.15f), 0, 5.5f);
    }

    private static void ArchiveMirror(Dressing d, Vector3 at, float yaw)
    {
        Transform root = Child(d.decor, "Mirror_Display");
        var backing = SizedProp("SM_Prop_Crate_Wood_01", root, at + Vector3.up * 1.2f, new Vector3(1.35f, 1.8f, 0.15f));
        FitBoxCollider(backing);
        ArchiveDetail(root, "ReflectorSurface", at + new Vector3(0, 2.1f, -0.1f), new Vector3(1.1f, 1.55f, 0.04f),
            ArchiveMaterial("ArchiveReflector", new Color(0.36f, 0.49f, 0.53f), 0.8f));
        root.RotateAround(at, Vector3.up, yaw);
        AddPointLight(d.decor, at + new Vector3(0, 2, -1), 5, 1.4f, new Color(0.6f, 0.73f, 1));
    }

    private static bool BuildArea4Gate(Build b, Rect corridor, bool horizontal, LinkData link, Transform parent)
    {
        if (link.kind != "gate") return false;
        var gate = SizedProp("SM_Env_Portcullis_01", parent,
            new Vector3(corridor.center.x, b.floorSurface + 3.3f, corridor.center.y),
            new Vector3(b.corridor - 0.25f, 2, 0.35f), horizontal ? 90 : 0);
        gate.name = "ArchiveGate_ParkedOpen_" + link.b;
        FitBoxCollider(gate);
        var marker = gate.AddComponent<DungeonMarker>();
        marker.type = DungeonMarkerType.Puzzle;
        marker.note = link.label + ": gerbang terangkat untuk eksplorasi; belum terhubung puzzle.";
        return true;
    }

    private static void SetupArea4Entrance(Build b)
    {
        Rect entry = b.rooms["X2"], room = b.rooms["K1"];
        b.spawn = new Vector3(entry.center.x, b.floorSurface, room.yMax - 3);
        CreateSectionSpawn(b.gameplay, "Dungeon4_1_From3_1", b.spawn, 180);
        CreateSectionPortal(b.gameplay, "Portal_BackToDungeon3_1",
            new Vector3(entry.center.x, b.floorSurface + 1.3f, entry.yMin + 0.65f),
            new Vector3(b.corridor - 0.3f, 3, 1.1f), "Dungeon 3.1", "Dungeon3_1_From4_1");
    }

    private static void ConnectArea3ToArea4()
    {
        ConnectStairExit(Area3ScenePath, "X2", "Area4_Connection", "Dungeon 4.1", "Dungeon4_1_From3_1",
            "Dungeon3_1_From4_1", "Portal_ToDungeon4_1", "Area4_ConnectionReserved");
    }

    public static void ValidateArea4()
    {
        Scene scene = OpenOrCreateScene(out bool opened, Area4ScenePath);
        try
        {
            var root = scene.GetRootGameObjects().First(g => g.name == "Dungeon_Area_windhaven");
            string[] expected = { "X2", "K1", "K2", "K3", "K4", "K5", "K6", "K7", "K8", "K9", "X3" };
            var rooms = root.transform.Cast<Transform>().Where(t => t.name.StartsWith("Room_")).ToArray();
            if (!rooms.Select(t => t.name.Split('_')[1]).OrderBy(x => x).SequenceEqual(expected.OrderBy(x => x)))
                throw new Exception("Area 4 room list mismatch.");
            if (root.transform.Find("Corridors").childCount != 10) throw new Exception("Area 4 corridor list mismatch.");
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
                        throw new Exception("Area 4 spawn overlaps portal.");
            ValidateWalkingRoutes(root, expected);
            Scene previous = OpenOrCreateScene(out bool previousOpened, Area3ScenePath);
            try
            {
                var exit = previous.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ScenePortal>())
                    .First(p => p.name == "Portal_ToDungeon4_1");
                ValidatePortalDestination(exit);
                var spawn = previous.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SceneSpawnPoint>())
                    .First(s => s.SpawnId == "Dungeon3_1_From4_1");
                if (exit.GetComponent<BoxCollider>().bounds.Contains(spawn.transform.position + Vector3.up))
                    throw new Exception("Area 3 return spawn overlaps portal.");
            }
            finally { if (previousOpened) EditorSceneManager.CloseScene(previous, true); }
            Directory.CreateDirectory("Artifacts/DungeonArea4");
            string report = "Dungeon 4.1 / Rak Windhaven: 11 rooms (9 archives + 2 stairs), 10 corridors.\n" +
                "Materials supported; no missing scripts; wall footings intact.\n" +
                "0.56 m capsule clearance: all 11 rooms, entry spawn and return portal reachable.\n" +
                "Dungeon 3.1 <-> Dungeon 4.1 targets and spawn IDs resolved; spawns outside portals.\n" +
                "Puzzle gates parked open; battles, puzzles, cutscene and rewards are placement markers.\n" +
                "VFX systems: " + root.GetComponentsInChildren<ParticleSystem>().Length;
            File.WriteAllText("Artifacts/DungeonArea4/validation.txt", report);
            Debug.Log("[Dungeon] " + report);
        }
        finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
    }
}

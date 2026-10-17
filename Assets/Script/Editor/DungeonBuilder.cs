using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Menyusun scene Dungeon dari Story/NoctisAlba_DungeonLayout.json memakai kit
/// POLYGON Dungeon. Ukuran potongan kit diukur langsung dari mesh-nya, jadi
/// tidak bergantung pada letak pivot. Bangun ulang hanya menghapus dan membuat
/// ulang root area yang bersangkutan; objek lain di scene tidak disentuh.
/// </summary>
public static partial class DungeonBuilder
{
    public const string ScenePath = "Assets/Scenes/Dungeon 1.1.unity";
    public const string LowerScenePath = "Assets/Scenes/Dungeon 1.2.unity";

    private const string LayoutPath = "Assets/Story/NoctisAlba_DungeonLayout.json";
    private const string KitFolder = "Assets/PolygonDungeon";
    private const string ConeHoleFolder = "Assets/PolygonDungeon/Materials/URP_ConeHole";
    private const string RigPrefabPath = "Assets/Character/PersistentPlayerRig 1.prefab";
    private const string ConeHoleShader = "Custom/URP/Cone Hole Point Light";
    private const float TargetUnitMeters = 5f;
    private const float WallThickness = 0.6f;

    private const string WallPiece = "SM_Env_Wall_01_DoubleSided";
    private const string CornerPillar = "SM_Env_Pillar_Square_01";
    private const string DoorPillar = "SM_Env_Pillar_Square_02";
    private static readonly string[] RoomTiles = { "SM_Env_Tiles_01", "SM_Env_Tiles_02", "SM_Env_Tiles_03" };
    private const string CorridorTile = "SM_Env_Tiles_04";

    private static readonly Color TorchColor = new Color(1f, 0.62f, 0.32f);

    [Serializable] private class LayoutData { public AreaData[] areas; }
    [Serializable] private class AreaData { public string id; public string name; public float layoutScale = 1f; public RoomData[] rooms; public LinkData[] links; }
    [Serializable] private class RoomData { public string id; public string name; public string kind; public string scene; public float x; public float y; public float w; public float h; public MarkerData[] markers; }
    [Serializable] private class MarkerData { public string t; public string text; }
    [Serializable] private class LinkData { public string a; public string b; public string kind; public string label; }

    private sealed class Build
    {
        public string areaId;
        public float tileX, tileZ, unit, corridor, wallHeight;
        // Height of the visible tile surface above y=0 (tiles rest on y=0 like the kit intends).
        public float floorSurface;
        public int obsLayer;
        public Transform root, corridors, gameplay;
        public Vector3 spawn;
        public readonly Dictionary<string, Rect> rooms = new Dictionary<string, Rect>();
        public readonly Dictionary<string, List<Vector2>> gaps = new Dictionary<string, List<Vector2>>();
        public readonly List<Renderer> coneHoleRenderers = new List<Renderer>();
    }

    private static readonly Dictionary<string, GameObject> prefabCache = new Dictionary<string, GameObject>();
    private static readonly Dictionary<GameObject, Bounds> boundsCache = new Dictionary<GameObject, Bounds>();
    private static readonly Dictionary<Material, Material> coneHoleCache = new Dictionary<Material, Material>();

    [MenuItem("Tools/Expedition/Dungeon/Bangun Area 1 (Ruang Terima)")]
    private static void BuildArea1Menu()
    {
        BuildArea("terima");
    }

    [MenuItem("Tools/Expedition/Dungeon/Simpan Preview Screenshot")]
    private static void CaptureMenu()
    {
        string folder = Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/DungeonPreview"));
        CapturePreviews(folder);
        EditorUtility.RevealInFinder(folder);
    }

    // ------------------------------------------------------------------ build

    public static void BuildArea(string areaId)
    {
        if (areaId == "terima")
        {
            MigrateDungeonScene();
            BuildSection(areaId, ScenePath);
            BuildSection(areaId, LowerScenePath);
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(Area2ScenePath) != null) ConnectArea1ToArea2();
        }
        else
        {
            var layout = JsonUtility.FromJson<LayoutData>(File.ReadAllText(LayoutPath));
            int index = Array.FindIndex(layout.areas, a => a.id == areaId);
            if (index < 0) throw new ArgumentException("Unknown dungeon area: " + areaId);
            BuildSection(areaId, "Assets/Scenes/Dungeon " + (index + 1) + ".1.unity");
            if (areaId == "simpang" && AssetDatabase.LoadAssetAtPath<SceneAsset>(Area3ScenePath) != null)
                ConnectArea2ToArea3();
            if (areaId == "basah" && AssetDatabase.LoadAssetAtPath<SceneAsset>(Area4ScenePath) != null)
                ConnectArea3ToArea4();
            if (areaId == "windhaven" && AssetDatabase.LoadAssetAtPath<SceneAsset>(Area5ScenePath) != null)
                ConnectArea4ToArea5();
        }
    }

    private static void BuildSection(string areaId, string scenePath)
    {
        prefabCache.Clear();
        boundsCache.Clear();
        coneHoleCache.Clear();

        EnsureKitConverted();

        AreaData area = LoadArea(areaId);

        if (area == null)
        {
            Debug.LogError("[Dungeon] Area '" + areaId + "' tidak ada di " + LayoutPath);
            return;
        }

        string sceneName = Path.GetFileNameWithoutExtension(scenePath);
        RoomData[] sectionRooms = Array.FindAll(area.rooms, r => string.IsNullOrEmpty(r.scene) || r.scene == sceneName);
        Scene previousActive = SceneManager.GetActiveScene();
        Scene scene = OpenOrCreateScene(out bool openedHere, scenePath);

        try
        {
            SceneManager.SetActiveScene(scene);

            string rootName = "Dungeon_Area_" + area.id;

            foreach (GameObject existing in scene.GetRootGameObjects())
            {
                if (existing.name == rootName)
                {
                    Object.DestroyImmediate(existing);
                }
            }

            var b = new Build { areaId = areaId };
            b.obsLayer = Mathf.Max(0, LayerMask.NameToLayer("Obs"));
            MeasureKit(b);
            b.unit *= Mathf.Max(1f, area.layoutScale);

            b.root = new GameObject(rootName).transform;
            b.corridors = Child(b.root, "Corridors");
            b.gameplay = Child(b.root, "Gameplay");

            foreach (RoomData room in sectionRooms)
            {
                b.rooms[room.id] = Rect.MinMaxRect(
                    room.x * b.unit,
                    -(room.y + room.h) * b.unit,
                    (room.x + room.w) * b.unit,
                    -room.y * b.unit
                );
            }

            // Corridors first: they register the doorway gaps the room walls leave open.
            foreach (LinkData link in area.links)
            {
                if (b.rooms.ContainsKey(link.a) && b.rooms.ContainsKey(link.b)) BuildLink(b, link);
            }

            RoomData start = Array.Find(sectionRooms, r => r.kind == "start");
            if (start != null && areaId == "terima") BuildEntrance(b, start);
            if (areaId == "terima") BuildSectionStair(b, scenePath == LowerScenePath);

            foreach (RoomData room in sectionRooms)
            {
                BuildRoom(b, room);
            }

            if (areaId == "simpang") SetupArea2Entrance(b);
            if (areaId == "basah") SetupArea3Entrance(b);
            if (areaId == "windhaven") SetupArea4Entrance(b);
            if (areaId == "ujung") SetupArea5Entrance(b);

            foreach (Renderer renderer in b.coneHoleRenderers)
            {
                ApplyConeHole(renderer);
            }

            BuildUnderlay(b);
            SetupLighting(b);
            EnsureRig(scene, b.spawn);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, scenePath);
            AddSceneToBuild(scenePath);

            Debug.Log(
                "[Dungeon] Area '" + area.name + "' selesai: " + sectionRooms.Length + " ruangan, " +
                "1 unit layout = " + b.unit.ToString("0.##") + " m, ubin " +
                b.tileX.ToString("0.##") + "x" + b.tileZ.ToString("0.##") + " m, tinggi dinding " +
                b.wallHeight.ToString("0.##") + " m. Disimpan di " + scenePath
            );
        }
        finally
        {
            if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene)
            {
                SceneManager.SetActiveScene(previousActive);
            }

            if (openedHere)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    private static void MeasureKit(Build b)
    {
        Bounds tile = PrefabBounds(Prefab(RoomTiles[0]));
        b.tileX = Mathf.Max(0.5f, tile.size.x);
        b.tileZ = Mathf.Max(0.5f, tile.size.z);

        float tileSize = Mathf.Max(b.tileX, b.tileZ);
        b.unit = Mathf.Max(1f, Mathf.Round(TargetUnitMeters / tileSize)) * tileSize;
        b.corridor = Mathf.Max(1f, Mathf.Round(3.5f / tileSize)) * tileSize;

        Bounds wall = PrefabBounds(Prefab(WallPiece));
        b.wallHeight = Mathf.Max(1f, wall.size.y);
        b.floorSurface = SurfaceHeight(Prefab(RoomTiles[0]));
    }

    private static void BuildLink(Build b, LinkData link)
    {
        if (!b.rooms.TryGetValue(link.a, out Rect a) || !b.rooms.TryGetValue(link.b, out Rect c))
        {
            Debug.LogWarning("[Dungeon] Sambungan " + link.a + "-" + link.b + ": ruangan tidak ditemukan.");
            return;
        }

        float w = b.corridor;
        float zLo = Mathf.Max(a.yMin, c.yMin), zHi = Mathf.Min(a.yMax, c.yMax);
        float xLo = Mathf.Max(a.xMin, c.xMin), xHi = Mathf.Min(a.xMax, c.xMax);
        Rect corridor;
        bool horizontal;

        if (zHi - zLo >= w * 0.5f && (a.xMax <= c.xMin || c.xMax <= a.xMin))
        {
            horizontal = true;
            bool aLeft = a.xMax <= c.xMin;
            Rect left = aLeft ? a : c, right = aLeft ? c : a;
            float zc = (zLo + zHi) * 0.5f;
            corridor = Rect.MinMaxRect(left.xMax, zc - w * 0.5f, right.xMin, zc + w * 0.5f);
            AddGap(b, aLeft ? link.a : link.b, 'E', zc - w * 0.5f, zc + w * 0.5f);
            AddGap(b, aLeft ? link.b : link.a, 'W', zc - w * 0.5f, zc + w * 0.5f);
        }
        else if (xHi - xLo >= w * 0.5f)
        {
            horizontal = false;
            bool aTop = a.yMin >= c.yMax;
            Rect top = aTop ? a : c, bottom = aTop ? c : a;
            float xc = (xLo + xHi) * 0.5f;
            corridor = Rect.MinMaxRect(xc - w * 0.5f, bottom.yMax, xc + w * 0.5f, top.yMin);
            AddGap(b, aTop ? link.a : link.b, 'S', xc - w * 0.5f, xc + w * 0.5f);
            AddGap(b, aTop ? link.b : link.a, 'N', xc - w * 0.5f, xc + w * 0.5f);
        }
        else
        {
            Debug.LogWarning("[Dungeon] Sambungan " + link.a + "-" + link.b + " tidak sejajar; dilewati.");
            return;
        }

        Transform parent = Child(b.corridors, "Corridor_" + link.a + "_" + link.b + "_" + link.kind);
        BuildCorridor(b, corridor, horizontal, parent);
        BuildDoor(b, corridor, horizontal, link, parent);
    }

    private static void BuildCorridor(Build b, Rect corridor, bool horizontal, Transform parent)
    {
        float length = horizontal ? corridor.width : corridor.height;

        if (length < 0.1f)
        {
            return;
        }

        BuildFloor(b, corridor, Child(parent, "Floor"), _ => CorridorTile);

        Transform walls = Child(parent, "Walls");

        if (horizontal)
        {
            BuildWallRun(b, walls, true, corridor.yMax, corridor.xMin, corridor.xMax, "Wall_N");
            BuildWallRun(b, walls, true, corridor.yMin, corridor.xMin, corridor.xMax, "Wall_S");
        }
        else
        {
            BuildWallRun(b, walls, false, corridor.xMin, corridor.yMin, corridor.yMax, "Wall_W");
            BuildWallRun(b, walls, false, corridor.xMax, corridor.yMin, corridor.yMax, "Wall_E");
        }
    }

    private static void BuildDoor(Build b, Rect corridor, bool horizontal, LinkData link, Transform parent)
    {
        if (b.areaId == "simpang" && BuildArea2Shelf(b, corridor, link, parent)) return;
        if (b.areaId == "basah" && BuildArea3Sluice(b, corridor, link, parent)) return;
        if ((b.areaId == "windhaven" || b.areaId == "ujung") && BuildArea4Gate(b, corridor, horizontal, link, parent)) return;
        string prefabName;

        switch (link.kind)
        {
            case "locked":
            case "gate":
                prefabName = "SM_Env_Door_Bars_01";
                break;
            case "barred":
                prefabName = "SM_Env_Portcullis_01";
                break;
            case "blocked":
                prefabName = "SM_Env_Brick_Rubble_01";
                break;
            default:
                return;
        }

        GameObject prefab = Prefab(prefabName);

        if (prefab == null)
        {
            return;
        }

        Bounds size = PrefabBounds(prefab);
        bool doorAlongX = size.size.x >= size.size.z;
        float doorWidth = Mathf.Max(0.1f, doorAlongX ? size.size.x : size.size.z);

        // The door has to span the corridor's width, across its length.
        float yaw = horizontal == doorAlongX ? 90f : 0f;
        float scale = Mathf.Clamp(b.corridor / doorWidth, 0.5f, 2.5f);

        Vector3 at = new Vector3(corridor.center.x, 0f, corridor.center.y);
        GameObject door = PlaceStructure(prefabName, parent, at, yaw, Vector3.one * scale);

        if (door == null)
        {
            return;
        }

        string label = string.IsNullOrWhiteSpace(link.label) ? link.kind : link.label;
        door.name = "Door_" + link.kind + "_" + label;
        door.layer = b.obsLayer;
        FitBoxCollider(door);
        CollectConeHole(b, door);

        var marker = door.AddComponent<DungeonMarker>();
        marker.type = DungeonMarkerType.Puzzle;
        marker.note = DoorNote(link);
    }

    private static string DoorNote(LinkData link)
    {
        switch (link.kind)
        {
            case "locked": return "Terkunci, butuh " + link.label;
            case "barred": return "Dipalang dari dalam (" + link.label + ")";
            case "gate": return "Terbuka setelah puzzle selesai";
            case "blocked": return "Tertutup reruntuhan, dibuka dari sisi seberang";
            default: return link.label;
        }
    }

    /// <summary>
    /// Pintu masuk di sisi barat ruang awal: lorong pendek, tangga naik ke
    /// Forest, portal di kaki tangga, dan spawn di dalam ruangan.
    /// </summary>
    private static void BuildEntrance(Build b, RoomData start)
    {
        Rect room = b.rooms[start.id];
        float w = b.corridor;
        float zc = room.center.y;

        // The stairs climb west, away from the room, back up to the relay station.
        float stairsDepth = ClimbLength(Prefab("SM_Env_Stairs_01"));
        float stubLength = Mathf.Max(b.unit, stairsDepth + 3.5f);
        Rect stub = Rect.MinMaxRect(room.xMin - stubLength, zc - w * 0.5f, room.xMin, zc + w * 0.5f);

        AddGap(b, start.id, 'W', zc - w * 0.5f, zc + w * 0.5f);

        Transform parent = Child(b.corridors, "Entrance_" + start.id);
        BuildCorridor(b, stub, true, parent);
        BuildWallRun(b, Child(parent, "Walls"), false, stub.xMin, stub.yMin, stub.yMax, "Wall_End");

        Stairs(parent, new Vector3(stub.xMin + 0.3f + stairsDepth * 0.5f, 0f, zc), Vector3.left);

        var portal = new GameObject("Portal_ToForest");
        portal.transform.SetParent(b.gameplay, false);
        portal.transform.position = new Vector3(stub.xMin + 0.3f + stairsDepth + 0.5f, 1.5f, zc);
        var scenePortal = portal.AddComponent<ScenePortal>();
        portal.GetComponent<BoxCollider>().size = new Vector3(1.2f, 3f, w);
        var serialized = new SerializedObject(scenePortal);
        serialized.FindProperty("targetSceneName").stringValue = "Forest";
        serialized.FindProperty("targetSpawnId").stringValue = "Forest_FromDungeon";
        serialized.ApplyModifiedPropertiesWithoutUndo();

        b.spawn = new Vector3(room.xMin + 2f, b.floorSurface, zc);
        var spawn = new GameObject("Spawn_Dungeon_FromForest");
        spawn.transform.SetParent(b.gameplay, false);
        spawn.transform.position = b.spawn;
        var spawnPoint = spawn.AddComponent<SceneSpawnPoint>();
        var spawnSerialized = new SerializedObject(spawnPoint);
        spawnSerialized.FindProperty("spawnId").stringValue = "Dungeon_FromForest";
        spawnSerialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void BuildRoom(Build b, RoomData data)
    {
        Rect r = b.rooms[data.id];
        Transform room = new GameObject("Room_" + data.id + "_" + data.name).transform;
        room.SetParent(b.root, false);
        room.position = new Vector3(r.center.x, 0f, r.center.y);

        int seed = data.id.GetHashCode();
        BuildFloor(b, r, Child(room, "Floor"), cell => RoomTiles[Mathf.Abs((cell * 7919) ^ seed) % RoomTiles.Length]);

        Transform walls = Child(room, "Walls");
        BuildWallSide(b, data.id, 'N', r, walls);
        BuildWallSide(b, data.id, 'S', r, walls);
        BuildWallSide(b, data.id, 'E', r, walls);
        BuildWallSide(b, data.id, 'W', r, walls);

        foreach (Vector3 corner in new[]
        {
            new Vector3(r.xMin, 0f, r.yMin), new Vector3(r.xMax, 0f, r.yMin),
            new Vector3(r.xMin, 0f, r.yMax), new Vector3(r.xMax, 0f, r.yMax)
        })
        {
            Pillar(b, walls, CornerPillar, corner);
        }

        var dressing = new Dressing(b, r, Child(room, "Decor"), Child(room, "Lights"));
        DressRoom(b, data, dressing);
        DressImmersiveRoom(b, data, dressing);
        PlaceMarkers(data, r, Child(room, "Markers"));
    }

    // ----------------------------------------------------------- room dressing

    /// <summary>Penempatan dekor dengan koordinat relatif ruangan (0..1 dari barat/selatan).</summary>
    private sealed class Dressing
    {
        private readonly Build build;
        public readonly Rect rect;
        public readonly Transform decor;
        private readonly Transform lights;

        public Dressing(Build build, Rect rect, Transform decor, Transform lights)
        {
            this.build = build;
            this.rect = rect;
            this.decor = decor;
            this.lights = lights;
        }

        // On the visible tile surface, so thin dressing (rugs, moss, floor seals) is not buried.
        public Vector3 At(float u, float v)
        {
            return new Vector3(
                Mathf.Lerp(rect.xMin + 1f, rect.xMax - 1f, u),
                build.floorSurface,
                Mathf.Lerp(rect.yMin + 1f, rect.yMax - 1f, v)
            );
        }

        public GameObject Prop(string prefab, float u, float v, float yaw = 0f, bool solid = true)
        {
            GameObject go = Place(prefab, decor, At(u, v), yaw, Vector3.one);

            if (go != null && solid)
            {
                FitBoxCollider(go);
            }

            return go;
        }

        /// <summary>Mengecilkan benda (mis. karpet panjang) supaya tidak menembus dinding ruangan.</summary>
        public void FitInside(GameObject go, float margin)
        {
            if (go == null)
            {
                return;
            }

            Bounds before = WorldBounds(go);
            float fit = Mathf.Min(
                1f,
                (rect.width - margin * 2f) / Mathf.Max(0.01f, before.size.x),
                (rect.height - margin * 2f) / Mathf.Max(0.01f, before.size.z)
            );

            if (fit >= 1f)
            {
                return;
            }

            go.transform.localScale *= fit;
            Bounds after = WorldBounds(go);
            go.transform.position += new Vector3(
                before.center.x - after.center.x,
                before.min.y - after.min.y,
                before.center.z - after.center.z
            );
        }

        /// <summary>Menaruh benda di atas permukaan benda lain, mis. timbangan di atas meja.</summary>
        public GameObject On(GameObject surface, string prefab, float offsetX = 0f, float offsetZ = 0f, float yaw = 0f)
        {
            if (surface == null)
            {
                return null;
            }

            Bounds top = WorldBounds(surface);
            Vector3 at = new Vector3(top.center.x + offsetX, top.max.y, top.center.z + offsetZ);
            return Place(prefab, decor, at, yaw, Vector3.one);
        }

        public void LitProp(string prefab, float u, float v, float range = 11f, float intensity = 3f, Color? color = null)
        {
            GameObject go = Prop(prefab, u, v);
            Bounds bounds = go != null ? WorldBounds(go) : new Bounds(At(u, v), Vector3.one);
            Vector3 flame = new Vector3(bounds.center.x, bounds.max.y - 0.08f, bounds.center.z);
            bool candle = prefab.Contains("Candle");
            AddKitEffect(candle ? "CandleFlame" : "FX_Fire", decor, flame,
                candle ? 0.3f : prefab.Contains("Brazier") ? 0.65f : 0.3f);
            AddPointLight(lights, flame + Vector3.up * 0.4f, range, intensity, color ?? TorchColor);
        }

        public Transform Point(string name, float u, float v)
        {
            var go = new GameObject(name);
            go.transform.SetParent(build.gameplay, false);
            go.transform.position = At(u, v);
            return go.transform;
        }
    }

    private static void DressRoom(Build b, RoomData room, Dressing d)
    {
        if (b.areaId == "ujung")
        {
            DressArea5(b, room, d);
            return;
        }
        if (b.areaId == "windhaven")
        {
            DressArea4(b, room, d);
            return;
        }
        if (b.areaId == "basah")
        {
            DressArea3(b, room, d);
            return;
        }
        if (b.areaId == "simpang")
        {
            DressArea2(b, room, d);
            return;
        }
        switch (room.id)
        {
            case "R1":
                d.Prop("SM_Prop_Crate_Wood_01", 0.82f, 0.82f);
                d.Prop("SM_Prop_Crate_Wood_02", 0.93f, 0.66f, 20f);
                d.Prop("SM_Prop_Crate_Wood_03", 0.68f, 0.92f, -10f);
                d.Prop("SM_Prop_Crate_Metal_01", 0.94f, 0.92f);
                d.Prop("SM_Prop_Crate_Wood_04", 0.86f, 0.14f, 35f);
                d.Prop("SM_Prop_Barrel_01", 0.7f, 0.1f);
                d.Prop("SM_Item_BookPile_01", 0.4f, 0.16f, 0f, false);
                d.Prop("SM_Prop_Lantern_01", 0.2f, 0.78f, 0f, false);
                d.LitProp("SM_Prop_Brazier_01", 0.5f, 0.94f);
                d.LitProp("SM_Prop_TorchStick_01", 0.3f, 0.06f, 9f, 2.4f);
                d.Point("Point_KakiTangga", 0.08f, 0.5f);
                d.Point("Point_LenteraHalm", 0.2f, 0.7f);
                d.Point("Point_TengahRuangPeti", 0.58f, 0.5f);

                var goal = d.Point("Goal_Day1_RuangTerima", 0.5f, 0.5f).gameObject;
                var expeditionGoal = goal.AddComponent<ExpeditionGoal>();
                expeditionGoal.mode = ExpeditionGoalMode.Manual;
                expeditionGoal.objectiveText = "Selidiki ruang di bawah stasiun relai.";
                break;

            case "R2":
                d.Prop("SM_Prop_Chest_Wood_01", 0.5f, 0.86f, 180f);
                d.Prop("SM_Prop_Crate_Wood_01", 0.1f, 0.88f);
                d.Prop("SM_Prop_Crate_Wood_02", 0.24f, 0.86f, 15f);
                d.Prop("SM_Prop_Crate_Wood_05", 0.9f, 0.88f);
                d.Prop("SM_Prop_Crate_Metal_Open_01", 0.74f, 0.82f, -20f);
                d.Prop("SM_Prop_Crate_Metal_02", 0.9f, 0.16f);
                d.Prop("SM_Prop_Crate_Wood_03", 0.1f, 0.14f, 40f);
                d.Prop("SM_Prop_Barrel_02", 0.26f, 0.1f);
                d.LitProp("SM_Prop_TorchStick_01", 0.5f, 0.08f, 10f, 2.6f);
                break;

            case "R3":
                GameObject scaleTable = d.Prop("SM_Prop_Table_01", 0.72f, 0.81f);
                d.On(scaleTable, "SM_Item_Scale_01");
                d.Prop("SM_Prop_Weight_01", 0.3f, 0.34f);
                d.Prop("SM_Prop_Weight_01", 0.7f, 0.34f, 90f);
                d.Prop("SM_Prop_Barrel_03", 0.1f, 0.88f);
                d.Prop("SM_Prop_Crate_Wood_02", 0.9f, 0.88f, -15f);
                d.LitProp("SM_Prop_Brazier_01", 0.5f, 0.94f);
                break;

            case "R4":
                GameObject deskLeft = d.Prop("SM_Prop_Table_01", 0.25f, 0.76f);
                GameObject deskRight = d.Prop("SM_Prop_Table_01", 0.75f, 0.76f);
                d.On(deskLeft, "SM_Item_BookPile_01", -0.3f);
                d.On(deskLeft, "SM_Item_Inkwell_01", 0.4f);
                d.On(deskRight, "SM_Item_Book_01", 0.2f);
                d.Prop("SM_Prop_Stool_01", 0.25f, 0.64f);
                d.Prop("SM_Prop_Stool_01", 0.75f, 0.64f);
                d.Prop("SM_Prop_Bookcase_01", 0.5f, 0.95f, 180f);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.08f, 0.88f, 9f, 2.4f);
                d.LitProp("SM_Prop_Candle_Stand_01", 0.92f, 0.88f, 9f, 2.4f);
                break;

            case "R5":
                d.Prop("SM_Env_Statue_01", 0.15f, 0.88f, 180f);
                d.Prop("SM_Env_Statue_02", 0.85f, 0.88f, 180f);
                d.FitInside(d.Prop("SM_Prop_Rug_01", 0.5f, 0.5f, 90f, false), 1.4f);
                d.LitProp("SM_Prop_Brazier_01", 0.3f, 0.2f);
                d.LitProp("SM_Prop_Brazier_01", 0.7f, 0.2f);
                break;

            case "B1":
                d.Prop("SM_Prop_Bookcase_01", 0.15f, 0.95f, 180f);
                d.Prop("SM_Prop_Bookcase_02", 0.5f, 0.95f, 180f);
                d.Prop("SM_Prop_Bookcase_03", 0.85f, 0.95f, 180f);
                d.Prop("SM_Item_BookPile_01", 0.3f, 0.3f, 0f, false);
                d.Prop("SM_Prop_Crate_Wood_01", 0.85f, 0.15f);
                d.LitProp("SM_Prop_Candles_01", 0.5f, 0.45f, 8f, 2f);
                break;

            case "EX":
                d.Prop("SM_Env_Stone_Throne_01", 0.5f, 0.9f, 180f);
                d.Prop("SM_Env_Pillar_Round_01", 0.15f, 0.3f);
                d.Prop("SM_Env_Pillar_Round_01", 0.85f, 0.3f);
                d.Prop("SM_Env_Pillar_Round_01", 0.15f, 0.7f);
                d.Prop("SM_Env_Pillar_Round_01", 0.85f, 0.7f);
                d.Prop("SM_Env_BonePile_01", 0.1f, 0.1f, 0f, false);
                d.Prop("SM_Env_BonePile_02", 0.9f, 0.1f, 0f, false);
                d.Prop("SM_Env_Tiles_Pentagram_01", 0.5f, 0.45f, 0f, false);
                d.LitProp("SM_Prop_Brazier_01", 0.35f, 0.85f, 10f, 2.8f, new Color(1f, 0.35f, 0.25f));
                d.LitProp("SM_Prop_Brazier_01", 0.65f, 0.85f, 10f, 2.8f, new Color(1f, 0.35f, 0.25f));
                break;

            default:
                if (room.kind == "stairs")
                {
                    // Onward to the next area: climbs east, away from the corridor.
                    float depth = ClimbLength(Prefab("SM_Env_Stairs_01"));
                    Stairs(d.decor, new Vector3(d.rect.xMax - 0.3f - depth * 0.5f, 0f, d.rect.center.y), Vector3.right);
                }

                d.LitProp("SM_Prop_TorchStick_01", 0.2f, 0.5f, 9f, 2.2f);
                break;
        }
    }

    /// <summary>Menaruh tangga sehingga anak tangganya naik ke arah climb.</summary>
    private static GameObject Stairs(Transform parent, Vector3 center, Vector3 climb)
    {
        GameObject prefab = Prefab("SM_Env_Stairs_01");

        if (prefab == null)
        {
            return null;
        }

        float yaw = Vector3.SignedAngle(RisingDirection(prefab), climb, Vector3.up);
        return PlaceStructure("SM_Env_Stairs_01", parent, center, yaw, Vector3.one);
    }

    private static float ClimbLength(GameObject prefab)
    {
        if (prefab == null)
        {
            return 4f;
        }

        Bounds size = PrefabBounds(prefab);
        return RisingDirection(prefab).x != 0f ? size.size.x : size.size.z;
    }

    /// <summary>
    /// Arah naik tangga dalam ruang lokal prefab: sumbu datar yang paling kuat
    /// berkorelasi dengan tinggi vertex. Pivot dan arah ekspor kit tidak perlu ditebak.
    /// </summary>
    private static Vector3 RisingDirection(GameObject prefab)
    {
        double n = 0, sx = 0, sy = 0, sz = 0, sxy = 0, szy = 0;
        Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;

        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
            {
                continue;
            }

            Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;

            foreach (Vector3 vertex in filter.sharedMesh.vertices)
            {
                Vector3 p = matrix.MultiplyPoint3x4(vertex);
                n++;
                sx += p.x; sy += p.y; sz += p.z;
                sxy += p.x * p.y; szy += p.z * p.y;
            }
        }

        if (n < 3)
        {
            return Vector3.forward;
        }

        double covX = sxy / n - sx / n * (sy / n);
        double covZ = szy / n - sz / n * (sy / n);

        return Math.Abs(covX) >= Math.Abs(covZ)
            ? new Vector3(Math.Sign(covX), 0f, 0f)
            : new Vector3(0f, 0f, Math.Sign(covZ));
    }

    private static void PlaceMarkers(RoomData room, Rect r, Transform parent)
    {
        if (room.markers == null)
        {
            return;
        }

        for (int i = 0; i < room.markers.Length; i++)
        {
            MarkerData marker = room.markers[i];
            float u = room.markers.Length == 1 ? 0.5f : Mathf.Lerp(0.3f, 0.7f, i / (float)(room.markers.Length - 1));

            var go = new GameObject("Marker_" + marker.t + "_" + room.id + "_" + (i + 1));
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(Mathf.Lerp(r.xMin + 1f, r.xMax - 1f, u), 0f, Mathf.Lerp(r.yMin + 1f, r.yMax - 1f, 0.3f));

            var component = go.AddComponent<DungeonMarker>();
            component.type = MarkerType(marker.t);
            component.note = marker.text;
        }
    }

    private static DungeonMarkerType MarkerType(string code)
    {
        switch (code)
        {
            case "B": return DungeonMarkerType.Battle;
            case "P": return DungeonMarkerType.Puzzle;
            case "M": return DungeonMarkerType.Minigame;
            case "I": return DungeonMarkerType.Item;
            case "C": return DungeonMarkerType.Cutscene;
            default: return DungeonMarkerType.Note;
        }
    }

    // ------------------------------------------------------- floors and walls

    private static void BuildFloor(Build b, Rect r, Transform parent, Func<int, string> tileFor)
    {
        int nx = Mathf.Max(1, Mathf.RoundToInt(r.width / b.tileX));
        int nz = Mathf.Max(1, Mathf.RoundToInt(r.height / b.tileZ));
        float cellX = r.width / nx, cellZ = r.height / nz;
        Vector3 stretch = new Vector3(cellX / b.tileX, 1f, cellZ / b.tileZ);

        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < nz; j++)
            {
                PlaceStructure(
                    tileFor(i * 131 + j),
                    parent,
                    new Vector3(r.xMin + (i + 0.5f) * cellX, 0f, r.yMin + (j + 0.5f) * cellZ),
                    0f,
                    stretch
                );
            }
        }

        // Feet stand on the visible tile surface, not on the tiles' base.
        var collider = new GameObject("FloorCollider");
        collider.transform.SetParent(parent, false);
        collider.transform.position = new Vector3(r.center.x, b.floorSurface - 0.25f, r.center.y);
        collider.AddComponent<BoxCollider>().size = new Vector3(r.width, 0.5f, r.height);
    }

    private static void BuildWallSide(Build b, string roomId, char side, Rect r, Transform parent)
    {
        bool alongX = side == 'N' || side == 'S';
        float from = alongX ? r.xMin : r.yMin;
        float to = alongX ? r.xMax : r.yMax;
        float line = side == 'N' ? r.yMax : side == 'S' ? r.yMin : side == 'E' ? r.xMax : r.xMin;

        var gaps = new List<Vector2>();

        if (b.gaps.TryGetValue(roomId + side, out List<Vector2> found))
        {
            gaps.AddRange(found);
        }

        gaps.Sort((p, q) => p.x.CompareTo(q.x));

        float cursor = from;
        int index = 0;

        foreach (Vector2 gap in gaps)
        {
            if (gap.x - cursor > 0.2f)
            {
                BuildWallRun(b, parent, alongX, line, cursor, gap.x, "Wall_" + side + "_" + index++);
            }

            foreach (float edge in new[] { gap.x, gap.y })
            {
                Pillar(b, parent, DoorPillar, alongX ? new Vector3(edge, 0f, line) : new Vector3(line, 0f, edge));
            }

            cursor = Mathf.Max(cursor, gap.y);
        }

        if (to - cursor > 0.2f)
        {
            BuildWallRun(b, parent, alongX, line, cursor, to, "Wall_" + side + "_" + index);
        }
    }

    /// <summary>
    /// Satu deret dinding lurus. Collider ada di objek deret (layer Obs), potongan
    /// dinding menjadi child-nya; CameraObstacleConeFade melubangi semua child itu.
    /// </summary>
    private static void BuildWallRun(Build b, Transform parent, bool alongX, float line, float from, float to, string name)
    {
        float length = to - from;

        if (length < 0.1f)
        {
            return;
        }

        float mid = (from + to) * 0.5f;
        Vector3 center = alongX ? new Vector3(mid, 0f, line) : new Vector3(line, 0f, mid);
        float yaw = alongX ? 0f : 90f;

        var run = new GameObject(name);
        run.transform.SetParent(parent, false);
        run.transform.SetPositionAndRotation(center, Quaternion.Euler(0f, yaw, 0f));
        run.layer = b.obsLayer;

        Bounds piece = PrefabBounds(Prefab(WallPiece));
        bool pieceAlongX = piece.size.x >= piece.size.z;
        float pieceLength = Mathf.Max(0.1f, pieceAlongX ? piece.size.x : piece.size.z);

        // The kit's wall is ~17 cm longer than its 5 m grid step: the ragged brick
        // ends are meant to overlap. Keep that overlap, or every joint shows a slit.
        float overlap = Mathf.Clamp(pieceLength - Mathf.Max(b.tileX, b.tileZ), 0f, 0.5f);
        int count = Mathf.Max(1, Mathf.RoundToInt(length / (pieceLength - overlap)));
        float segment = length / count;
        float stretch = (segment + overlap) / pieceLength;
        Vector3 axis = run.transform.right;

        for (int i = 0; i < count; i++)
        {
            Vector3 at = center + axis * (-length * 0.5f + (i + 0.5f) * segment);
            GameObject go = PlaceStructure(
                WallPiece,
                run.transform,
                at,
                yaw + (pieceAlongX ? 0f : 90f),
                pieceAlongX ? new Vector3(stretch, 1f, 1f) : new Vector3(1f, 1f, stretch)
            );

            CollectConeHole(b, go);
        }

        var box = run.AddComponent<BoxCollider>();
        box.center = new Vector3(0f, b.wallHeight * 0.5f, 0f);
        box.size = new Vector3(length, b.wallHeight, WallThickness);
        BuildWallFooting(b, run.transform, length);
    }

    private static void Pillar(Build b, Transform parent, string prefab, Vector3 at)
    {
        GameObject go = PlaceStructure(prefab, parent, at, 0f, Vector3.one);

        if (go == null)
        {
            return;
        }

        go.layer = b.obsLayer;
        FitBoxCollider(go);
        CollectConeHole(b, go);
    }

    private static void AddGap(Build b, string roomId, char side, float from, float to)
    {
        string key = roomId + side;

        if (!b.gaps.TryGetValue(key, out List<Vector2> list))
        {
            list = new List<Vector2>();
            b.gaps[key] = list;
        }

        list.Add(new Vector2(from, to));
    }

    /// <summary>
    /// Alas batu gelap di bawah seluruh area, tepat di bawah kaki dinding. Saat
    /// cone fade melubangi dinding dekat kamera, yang terlihat di baliknya tanah
    /// gelap, bukan kekosongan hitam. Tanpa collider: lantai punya collider sendiri.
    /// </summary>
    private static void BuildUnderlay(Build b)
    {
        const string materialPath = KitFolder + "/Materials/Dungeon_Underlay.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);

        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Dungeon_Underlay" };
            material.SetColor("_BaseColor", new Color(0.07f, 0.07f, 0.09f));
            material.SetFloat("_Smoothness", 0.05f);
            AssetDatabase.CreateAsset(material, materialPath);
        }

        // Back each floor separately: a single area-wide slab seals the descending stairwell.
        Transform foundations = Child(b.root, "Underlay");
        foreach (BoxCollider floor in b.root.GetComponentsInChildren<BoxCollider>())
        {
            if (floor.name != "FloorCollider") continue;
            GameObject slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slab.name = "FloorFoundation";
            slab.transform.SetParent(foundations, false);
            Object.DestroyImmediate(slab.GetComponent<BoxCollider>());
            // Read transforms directly; physics bounds can lag behind the moved stair landing.
            Bounds bounds = new Bounds(floor.transform.TransformPoint(floor.center),
                Vector3.Scale(floor.size, floor.transform.lossyScale));
            slab.transform.position = new Vector3(bounds.center.x, bounds.max.y - b.floorSurface - 0.24f, bounds.center.z);
            slab.transform.localScale = new Vector3(bounds.size.x + 0.12f, 0.4f, bounds.size.z + 0.12f);
            slab.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    // ------------------------------------------------------ lighting and rig

    private static void SetupLighting(Build b)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.12f, 0.14f, 0.19f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.03f, 0.03f, 0.05f);
        RenderSettings.fogDensity = 0.025f;

        // A dim cool fill keeps sprites readable between the warm torches.
        var fill = new GameObject("Fill_Light");
        fill.transform.SetParent(b.root, false);
        fill.transform.rotation = Quaternion.Euler(62f, -25f, 0f);
        var light = fill.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(0.6f, 0.64f, 0.85f);
        light.intensity = 0.24f;
        light.shadows = LightShadows.None;
    }

    private static void AddPointLight(Transform parent, Vector3 at, float range, float intensity, Color color)
    {
        var go = new GameObject("Point Light");
        go.transform.SetParent(parent, false);
        go.transform.position = at;
        var light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = range;
        light.intensity = intensity;
        light.color = color;
        light.shadows = LightShadows.None;
        go.AddComponent<DungeonLightFlicker>();
    }

    /// <summary>Rig pemain untuk tes langsung di scene ini, sama seperti di Forest.</summary>
    private static void EnsureRig(Scene scene, Vector3 spawn)
    {
        GameObject rig = null;
        foreach (GameObject go in scene.GetRootGameObjects())
        {
            if (go.GetComponentInChildren<PersistentPlayerRig>(true) != null)
            {
                rig = go;
                break;
            }
        }

        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);

        if (prefab == null)
        {
            Debug.LogWarning("[Dungeon] " + RigPrefabPath + " tidak ditemukan; rig tidak dipasang.");
            return;
        }

        if (rig == null) rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        var walk = rig.GetComponentInChildren<PlayerWalk>(true);
        SpriteRenderer sprite = walk != null && walk.spriteRenderer != null
            ? walk.spriteRenderer
            : rig.GetComponentInChildren<SpriteRenderer>(true);

        if (sprite != null)
        {
            Bounds body = sprite.bounds;
            Vector3 feet = new Vector3(body.center.x, body.min.y, body.center.z);
            rig.transform.position += spawn - feet + Vector3.up * 0.05f;
        }
    }

    // -------------------------------------------------------------- helpers

    private static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    /// <summary>
    /// Untuk potongan struktur kit (ubin, dinding, pilar, pintu, tangga): pusat
    /// X/Z dari bounds, tetapi tinggi dari pivot. Kit POLYGON dirancang dengan
    /// pivot di permukaan y=0: ubin duduk di atasnya (permukaan ~+0.08) dan kaki
    /// dinding turun sedikit di bawahnya, jadi dinding tertanam di lantai tanpa
    /// celah. Menyamakan alas dinding dengan puncak ubin justru membuka celah.
    /// Potongan yang pivot-nya di tengah (mis. portcullis) tetap diturunkan
    /// sampai alasnya sedikit di bawah lantai.
    /// </summary>
    private static GameObject PlaceStructure(string prefabName, Transform parent, Vector3 at, float yaw, Vector3 scale)
    {
        GameObject prefab = Prefab(prefabName);

        if (prefab == null)
        {
            return null;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
        go.transform.position = at;

        Bounds bounds = WorldBounds(go);
        float belowPivot = at.y - bounds.min.y;

        go.transform.position += new Vector3(
            at.x - bounds.center.x,
            belowPivot > 0.5f ? at.y - 0.05f - bounds.min.y : 0f,
            at.z - bounds.center.z
        );

        return go;
    }

    /// <summary>Tinggi permukaan atas yang terlihat: median vertex yang menghadap ke atas.</summary>
    private static float SurfaceHeight(GameObject prefab)
    {
        if (prefab == null)
        {
            return 0f;
        }

        var heights = new List<float>();
        Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;

        foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
        {
            if (filter.sharedMesh == null)
            {
                continue;
            }

            Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;
            Vector3[] vertices = filter.sharedMesh.vertices;
            Vector3[] normals = filter.sharedMesh.normals;

            for (int i = 0; i < vertices.Length && normals.Length == vertices.Length; i++)
            {
                if (matrix.MultiplyVector(normals[i]).normalized.y > 0.9f)
                {
                    heights.Add(matrix.MultiplyPoint3x4(vertices[i]).y);
                }
            }
        }

        if (heights.Count == 0)
        {
            return PrefabBounds(prefab).max.y * 0.5f;
        }

        heights.Sort();
        return heights[heights.Count / 2];
    }

    /// <summary>
    /// Menaruh prefab sehingga bounds-nya berpusat di (x, z) dan alasnya di y
    /// (atau puncaknya di y). Dipakai untuk dekor; struktur memakai PlaceStructure.
    /// </summary>
    private static GameObject Place(string prefabName, Transform parent, Vector3 at, float yaw, Vector3 scale, bool topAtY = false)
    {
        GameObject prefab = Prefab(prefabName);

        if (prefab == null)
        {
            return null;
        }

        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.Scale(prefab.transform.localScale, scale);
        go.transform.position = at;

        Bounds bounds = WorldBounds(go);
        go.transform.position += new Vector3(
            at.x - bounds.center.x,
            topAtY ? at.y - bounds.max.y : at.y - bounds.min.y,
            at.z - bounds.center.z
        );

        return go;
    }

    private static GameObject Prefab(string name)
    {
        if (prefabCache.TryGetValue(name, out GameObject cached))
        {
            return cached;
        }

        GameObject found = null;

        foreach (string guid in AssetDatabase.FindAssets(name + " t:Prefab", new[] { KitFolder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (Path.GetFileNameWithoutExtension(path) == name)
            {
                found = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                break;
            }
        }

        if (found == null)
        {
            Debug.LogWarning("[Dungeon] Prefab '" + name + "' tidak ditemukan di " + KitFolder + "; dilewati.");
        }

        prefabCache[name] = found;
        return found;
    }

    private static Bounds PrefabBounds(GameObject prefab)
    {
        if (prefab == null)
        {
            return new Bounds(Vector3.zero, Vector3.one);
        }

        if (boundsCache.TryGetValue(prefab, out Bounds cached))
        {
            return cached;
        }

        GameObject probe = Object.Instantiate(prefab);
        probe.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        Bounds bounds = WorldBounds(probe);
        Object.DestroyImmediate(probe);

        boundsCache[prefab] = bounds;
        return bounds;
    }

    private static Bounds WorldBounds(GameObject go)
    {
        bool any = false;
        var bounds = new Bounds(go.transform.position, Vector3.zero);

        foreach (Renderer renderer in go.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer is ParticleSystemRenderer || renderer is TrailRenderer || renderer is LineRenderer)
            {
                continue;
            }

            if (!any)
            {
                bounds = renderer.bounds;
                any = true;
            }
            else
            {
                bounds.Encapsulate(renderer.bounds);
            }
        }

        return bounds;
    }

    private static void FitBoxCollider(GameObject go)
    {
        var box = go.GetComponent<BoxCollider>();

        if (box == null)
        {
            box = go.AddComponent<BoxCollider>();
        }

        Transform t = go.transform;

        // Transform all mesh bounds corners, not the world size vector: the latter
        // cancels axes around 45 degrees and produces thin/oversized colliders.
        Bounds local = new Bounds();
        bool found = false;
        foreach (MeshFilter filter in go.GetComponentsInChildren<MeshFilter>())
        {
            if (filter.sharedMesh == null) continue;
            Bounds mesh = filter.sharedMesh.bounds;
            Matrix4x4 matrix = t.worldToLocalMatrix * filter.transform.localToWorldMatrix;
            for (int corner = 0; corner < 8; corner++)
            {
                Vector3 p = matrix.MultiplyPoint3x4(mesh.center + Vector3.Scale(mesh.extents,
                    new Vector3((corner & 1) == 0 ? -1 : 1, (corner & 2) == 0 ? -1 : 1, (corner & 4) == 0 ? -1 : 1)));
                if (!found) { local = new Bounds(p, Vector3.zero); found = true; }
                else local.Encapsulate(p);
            }
        }
        if (found) { box.center = local.center; box.size = local.size; }
    }

    private static void CollectConeHole(Build b, GameObject go)
    {
        if (go != null)
        {
            b.coneHoleRenderers.AddRange(go.GetComponentsInChildren<MeshRenderer>(true));
        }
    }

    /// <summary>
    /// Dinding memakai shader cone-hole yang sama dengan tembok desa, supaya
    /// CameraObstacleConeFade bisa melubanginya dari sisi kamera mana pun.
    /// </summary>
    private static void ApplyConeHole(Renderer renderer)
    {
        Material[] materials = renderer.sharedMaterials;
        bool changed = false;

        for (int i = 0; i < materials.Length; i++)
        {
            Material swapped = ConeHoleVariant(materials[i]);

            if (swapped != materials[i])
            {
                materials[i] = swapped;
                changed = true;
            }
        }

        if (changed)
        {
            renderer.sharedMaterials = materials;
        }
    }

    private static Material ConeHoleVariant(Material source)
    {
        if (source == null || source.shader == null || source.shader.name == ConeHoleShader)
        {
            return source;
        }

        if (coneHoleCache.TryGetValue(source, out Material cached))
        {
            return cached;
        }

        string path = ConeHoleFolder + "/" + source.name + "_ConeHole.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);

        if (material == null)
        {
            Shader shader = Shader.Find(ConeHoleShader);

            if (shader == null)
            {
                Debug.LogWarning("[Dungeon] Shader '" + ConeHoleShader + "' tidak ditemukan; dinding tidak bisa dilubangi cone fade.");
                coneHoleCache[source] = source;
                return source;
            }

            if (!AssetDatabase.IsValidFolder(ConeHoleFolder))
            {
                AssetDatabase.CreateFolder(Path.GetDirectoryName(ConeHoleFolder).Replace('\\', '/'), Path.GetFileName(ConeHoleFolder));
            }

            material = new Material(shader) { name = source.name + "_ConeHole" };
            Texture texture = source.HasProperty("_BaseMap") ? source.GetTexture("_BaseMap") : null;

            if (texture == null && source.HasProperty("_MainTex"))
            {
                texture = source.GetTexture("_MainTex");
            }

            material.SetTexture("_BaseMap", texture);
            material.SetColor(
                "_BaseColor",
                source.HasProperty("_BaseColor") ? source.GetColor("_BaseColor")
                    : source.HasProperty("_Color") ? source.GetColor("_Color") : Color.white
            );

            if (material.HasProperty("_Smoothness"))
            {
                material.SetFloat("_Smoothness", 0.1f);
            }

            AssetDatabase.CreateAsset(material, path);
        }

        coneHoleCache[source] = material;
        return material;
    }

    private static void EnsureKitConverted()
    {
        var sample = AssetDatabase.LoadAssetAtPath<Material>(KitFolder + "/Materials/Dungeon_Material_01.mat");

        if (sample != null && sample.shader != null && !sample.shader.name.StartsWith("Universal Render Pipeline"))
        {
            Debug.Log("[Dungeon] Material POLYGON Dungeon masih Built-in; dikonversi ke URP dulu.");
            BuiltinToUrpMaterialConverter.ConvertPolygonDungeon();
        }
    }

    private static AreaData LoadArea(string areaId)
    {
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutPath);

        if (json == null)
        {
            return null;
        }

        LayoutData layout = JsonUtility.FromJson<LayoutData>(json.text);
        return layout?.areas == null ? null : Array.Find(layout.areas, a => a.id == areaId);
    }

    private static Scene OpenOrCreateScene(out bool openedHere, string scenePath = ScenePath)
    {
        Scene loaded = SceneManager.GetSceneByPath(scenePath);

        if (loaded.IsValid() && loaded.isLoaded)
        {
            openedHere = false;
            return loaded;
        }

        openedHere = true;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) != null)
        {
            return EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        }

        Scene created = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        EditorSceneManager.SaveScene(created, scenePath);
        return created;
    }

    private static void AddSceneToBuild(string path)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);

        if (scenes.Exists(s => s.path == path))
        {
            return;
        }

        scenes.Add(new EditorBuildSettingsScene(path, true));
        EditorBuildSettings.scenes = scenes.ToArray();
    }

    // ------------------------------------------------------------- previews

    /// <summary>
    /// Menyimpan screenshot dari atas dan dari sudut kamera game per ruangan,
    /// supaya hasil builder bisa dicek tanpa membuka scene.
    /// </summary>
    /// <summary>
    /// Mencatat ukuran potongan kit: bounds dan tinggi permukaan atas yang
    /// sebenarnya (median vertex di separuh atas), untuk menyetel sambungan.
    /// </summary>
    public static void ReportKit()
    {
        prefabCache.Clear();
        boundsCache.Clear();

        foreach (string name in new[]
        {
            RoomTiles[0], RoomTiles[1], RoomTiles[2], CorridorTile, WallPiece, CornerPillar, DoorPillar,
            "SM_Env_Stairs_01", "SM_Env_Portcullis_01", "SM_Env_Door_Bars_01"
        })
        {
            GameObject prefab = Prefab(name);

            if (prefab == null)
            {
                continue;
            }

            Bounds b = PrefabBounds(prefab);
            var heights = new List<float>();
            Matrix4x4 toRoot = prefab.transform.worldToLocalMatrix;

            foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null)
                {
                    continue;
                }

                Matrix4x4 matrix = toRoot * filter.transform.localToWorldMatrix;
                Vector3[] vertices = filter.sharedMesh.vertices;
                Vector3[] normals = filter.sharedMesh.normals;

                for (int i = 0; i < vertices.Length; i++)
                {
                    if (normals.Length == vertices.Length && matrix.MultiplyVector(normals[i]).normalized.y > 0.9f)
                    {
                        heights.Add(matrix.MultiplyPoint3x4(vertices[i]).y);
                    }
                }
            }

            heights.Sort();
            string surface = heights.Count > 0
                ? "upFaces y min/median/max = " + heights[0].ToString("0.###") + " / " +
                  heights[heights.Count / 2].ToString("0.###") + " / " + heights[heights.Count - 1].ToString("0.###")
                : "no up faces";

            Debug.Log(
                "[Dungeon] " + name + ": center " + b.center.ToString("0.###") + " size " + b.size.ToString("0.###") +
                " min.y " + b.min.y.ToString("0.###") + " max.y " + b.max.y.ToString("0.###") + " | " + surface
            );
        }
    }

    public static void CapturePreviews(string folder, string scenePath = ScenePath)
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scenePath) == null)
        {
            Debug.LogError("[Dungeon] " + ScenePath + " belum ada. Bangun area dulu.");
            return;
        }

        Directory.CreateDirectory(folder);

        Scene previousActive = SceneManager.GetActiveScene();
        Scene scene = OpenOrCreateScene(out bool openedHere, scenePath);

        // Other open scenes (e.g. a demo map at the origin) would show up in the
        // shots, so render a copy inside an isolated preview scene instead.
        Scene preview = EditorSceneManager.NewPreviewScene();

        try
        {
            foreach (GameObject source in scene.GetRootGameObjects())
            {
                if (!source.name.StartsWith("Dungeon_Area_"))
                {
                    continue;
                }

                GameObject root = Object.Instantiate(source);
                root.name = source.name;
                SceneManager.MoveGameObjectToScene(root, preview);

                // VFX do not advance automatically in an editor preview scene.
                foreach (ParticleSystem particles in root.GetComponentsInChildren<ParticleSystem>())
                    particles.Simulate(6f, false, true, true);

                Bounds all = WorldBounds(root);
                float reach = Mathf.Max(all.extents.x * 1.1f, all.extents.z * 2.2f) + 8f;
                Vector3 high = all.center + new Vector3(0f, reach * 0.95f, -reach * 0.3f);

                // The map-wide camera sits far outside the playable fog range.
                bool overviewFog = RenderSettings.fog;
                if (scenePath == Area2ScenePath || scenePath == Area3ScenePath || scenePath == Area4ScenePath || scenePath == Area5ScenePath) RenderSettings.fog = false;
                try { RenderPreview(
                    preview,
                    Path.Combine(folder, root.name + "_top.png"),
                    high,
                    Quaternion.LookRotation(all.center - high),
                    false,
                    0f,
                    2000,
                    1000
                ); }
                finally { RenderSettings.fog = overviewFog; }

                // Walls hidden in the gameplay shots stand in for the cone-fade hole.
                var walls = new List<Renderer>();

                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == "Walls" || t.name.StartsWith("Door_"))
                    {
                        walls.AddRange(t.GetComponentsInChildren<Renderer>(true));
                    }
                }

                foreach (Transform shot in root.GetComponentsInChildren<Transform>(true))
                {
                    bool isRoom = shot.parent == root.transform && shot.name.StartsWith("Room_");
                    bool isEntrance = shot.name.StartsWith("Entrance_");

                    if (!isRoom && !isEntrance)
                    {
                        continue;
                    }

                    string id = isRoom ? shot.name.Split('_')[1] : shot.name;
                    Vector3 c = isRoom ? shot.position : WorldBounds(shot.gameObject).center;
                    c.y = 0f;

                    // Same framing as the gameplay camera: ~5.5 m behind, low, tilted 10 degrees.
                    Vector3 eye = c + new Vector3(0f, 2.4f, -5.8f);
                    var hidden = HideBetween(walls, eye, c + Vector3.up);
                    RenderPreview(preview, Path.Combine(folder, "room_" + id + "_play.png"),
                        eye, Quaternion.Euler(10f, 0f, 0f), false, 0f, 1280, 720);

                    Vector3 overview = c + new Vector3(0f, 11f, -10f);
                    hidden.AddRange(HideBetween(walls, overview, c + Vector3.up));
                    RenderPreview(preview, Path.Combine(folder, "room_" + id + "_overview.png"),
                        overview, Quaternion.LookRotation(c - overview), false, 0f, 1280, 720);

                    if (isEntrance && shot.name.Contains("Dungeon1_"))
                    {
                        foreach (Renderer renderer in hidden) renderer.enabled = true;
                        hidden.Clear();
                        Transform ramp = shot.Find("StairRamp");
                        Bounds rampBounds = ramp.GetComponent<BoxCollider>().bounds;
                        bool descending = shot.name.Contains("DownTo");
                        Vector3 stairEye = new Vector3(descending ? rampBounds.min.x - 2f : rampBounds.max.x + 2f,
                            1.9f, rampBounds.center.z);
                        Vector3 stairTarget = ramp.position + Vector3.up * 0.5f;
                        RenderPreview(preview, Path.Combine(folder, "stairs_" + (descending ? "down" : "up") + ".png"),
                            stairEye, Quaternion.LookRotation(stairTarget - stairEye), false, 0f, 1280, 720);
                    }

                    if (isRoom)
                    {
                        // Close-ups of where the floor meets the north wall and the NE corner.
                        Bounds rb = WorldBounds(shot.gameObject);
                        Vector3 baseTarget = new Vector3(c.x + 1.5f, 0.15f, rb.max.z - 1.2f);
                        Vector3 baseEye = baseTarget + new Vector3(0f, 1.1f, -3.2f);
                        RenderPreview(preview, Path.Combine(folder, "room_" + id + "_base.png"),
                            baseEye, Quaternion.LookRotation(baseTarget - baseEye), false, 0f, 1280, 720);

                        Vector3 cornerTarget = new Vector3(rb.max.x - 1.2f, 0.15f, rb.max.z - 1.2f);
                        Vector3 cornerEye = cornerTarget + new Vector3(-2.6f, 1.3f, -2.6f);
                        RenderPreview(preview, Path.Combine(folder, "room_" + id + "_corner.png"),
                            cornerEye, Quaternion.LookRotation(cornerTarget - cornerEye), false, 0f, 1280, 720);
                    }

                    foreach (Renderer renderer in hidden)
                    {
                        renderer.enabled = true;
                    }
                }
            }

            Debug.Log("[Dungeon] Preview disimpan di " + folder);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);

            if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene)
            {
                SceneManager.SetActiveScene(previousActive);
            }

            if (openedHere)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }

    private static List<Renderer> HideBetween(List<Renderer> walls, Vector3 eye, Vector3 target)
    {
        var hidden = new List<Renderer>();
        Vector3 toTarget = target - eye;
        var ray = new Ray(eye, toTarget.normalized);

        foreach (Renderer renderer in walls)
        {
            if (
                renderer.enabled &&
                renderer.bounds.IntersectRay(ray, out float distance) &&
                distance < toTarget.magnitude
            )
            {
                renderer.enabled = false;
                hidden.Add(renderer);
            }
        }

        return hidden;
    }

    private static void RenderPreview(Scene scene, string file, Vector3 position, Quaternion rotation, bool orthographic, float size, int width, int height)
    {
        var go = new GameObject("__DungeonPreviewCamera");
        SceneManager.MoveGameObjectToScene(go, scene);

        var camera = go.AddComponent<Camera>();
        camera.enabled = false;
        // Use the game render path so URP includes additional-light shadows.
        camera.cameraType = CameraType.Game;
        camera.scene = scene;
        camera.transform.SetPositionAndRotation(position, rotation);
        camera.orthographic = orthographic;
        camera.orthographicSize = size;
        camera.fieldOfView = 60f;
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 600f;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = Color.black;

        var target = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32);
        camera.targetTexture = target;

        var request = new RenderPipeline.StandardRequest { destination = target };

        if (RenderPipeline.SupportsRenderRequest(camera, request))
        {
            RenderPipeline.SubmitRenderRequest(camera, request);
        }
        else
        {
            camera.Render();
        }

        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = target;
        var image = new Texture2D(width, height, TextureFormat.RGB24, false);
        image.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        image.Apply();
        RenderTexture.active = previous;

        File.WriteAllBytes(file, image.EncodeToPNG());

        camera.targetTexture = null;
        Object.DestroyImmediate(image);
        target.Release();
        Object.DestroyImmediate(target);
        Object.DestroyImmediate(go);
    }
}

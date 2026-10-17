using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Penyusun formasi musuh per encounter. Posisi dihitung di layar kamera
/// battle (rasio 16:9): monster besar di belakang, kecil di depan, lalu
/// didorong menjauh sampai sprite-nya tidak saling menutupi, tidak masuk
/// area party, dan tidak tertutup HUD musuh/panel perintah. Hasilnya posisi
/// di lantai (tinggi titik muncul tetap seperti Enemy Spawns) relatif ke
/// Formation Anchor, disimpan di BattleEncounterData.formation.
/// </summary>
public static class BattleFormationBuilder
{
    public const string BattleScene = "Assets/Scenes/Battle.unity";
    const float Aspect = 16f / 9f;

    // Area kaki musuh di viewport (0..1, kiri-bawah = 0): party di kiri layar,
    // HUD musuh kanan-atas, panel perintah kanan-bawah.
    static readonly Rect FeetArea = new Rect(0.5f, 0.15f, 0.36f, 0.31f);
    static readonly Rect PartyArea = new Rect(0f, 0f, 0.44f, 1f);
    static readonly Rect TopUiArea = new Rect(0.22f, 0.82f, 0.56f, 0.18f);

    // HUD musuh kanan-atas: satu slot 76 px + jarak 8 px per musuh (layar 1080 px).
    static Rect EnemyHudArea(int count)
    {
        float height = (24f + count * 84f) / 1080f;
        return new Rect(0.77f, 1f - height, 0.23f, height);
    }
    static readonly Rect CommandArea = new Rect(0.82f, 0f, 0.18f, 0.25f);

    // Susunan awal (u = kiri->kanan area, v = depan->belakang) untuk 1-5 musuh,
    // urut dari slot paling belakang; monster terbesar mendapat slot pertama.
    static readonly Vector2[][] Presets =
    {
        new[] { new Vector2(0.5f, 0.45f) },
        new[] { new Vector2(0.7f, 0.7f), new Vector2(0.28f, 0.25f) },
        new[] { new Vector2(0.55f, 0.85f), new Vector2(0.18f, 0.32f), new Vector2(0.82f, 0.2f) },
        new[] { new Vector2(0.3f, 0.85f), new Vector2(0.78f, 0.78f), new Vector2(0.12f, 0.22f), new Vector2(0.6f, 0.12f) },
        new[] { new Vector2(0.5f, 0.92f), new Vector2(0.1f, 0.55f), new Vector2(0.9f, 0.5f), new Vector2(0.3f, 0.1f), new Vector2(0.72f, 0.08f) },
    };

    public struct Footprint
    {
        public Bounds local;   // bounds sprite relatif ke root (root di titik muncul)
        public string name;
    }

    // -------------------
    // Ukur sprite tiap prefab
    // -------------------
    public static Footprint Measure(GameObject prefab)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            SpriteRenderer[] renderers = go.GetComponentsInChildren<SpriteRenderer>(true)
                .Where(r => r.sprite != null).ToArray();
            Bounds bounds = renderers.Length > 0 ? renderers[0].bounds : new Bounds(Vector3.up, Vector3.one);
            foreach (SpriteRenderer renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);

            var enemy = go.GetComponent<EnemyBattle>();
            return new Footprint { local = bounds, name = enemy != null ? enemy.characterName : prefab.name };
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // -------------------
    // Susun otomatis
    // -------------------
    public struct Arrangement
    {
        public List<Vector3> positions; // relatif ke Formation Anchor
        public float scale;             // BattleEncounterData.formationScale
        public float worstOverlap;      // bagian sprite terkecil yang tertutup (0..1)
        public Vector2[] feet;          // posisi kaki di viewport (untuk laporan)
    }

    /// <summary>
    /// Mencari skala terbesar (mulai maxScale, turun 0,05) yang membuat semua
    /// musuh muat di area musuh tanpa saling menutupi lebih dari 18%.
    /// </summary>
    public static Arrangement AutoArrange(BattleSetup setup, IList<GameObject> prefabs, float spacing = 1f, float maxScale = 1f)
    {
        int count = prefabs.Count;
        var best = new Arrangement { positions = new List<Vector3>(), scale = 1f, worstOverlap = 0f };
        if (count == 0) return best;

        Camera camera = setup.battleCamera;
        Transform anchor = BattleFormation.Anchor(setup);
        float spawnY = SpawnHeight(setup);
        float floorY = FloorHeight(setup, spawnY);
        Footprint[] prints = prefabs.Select(p => p != null ? Measure(p) : default).ToArray();

        float savedAspect = camera.aspect;
        camera.aspect = Aspect;
        try
        {
            Vector2[] chosen = null;
            bool chosenOffScreen = true;
            for (float scale = maxScale; scale >= 0.449f; scale -= 0.05f)
            {
                Footprint[] scaled = prints.Select(p => Scaled(p, scale)).ToArray();
                Vector2[] feet = Layout(camera, scaled, spacing, floorY, spawnY, out float worst, out bool offScreen);
                bool better = chosen == null || (chosenOffScreen && !offScreen) ||
                              (chosenOffScreen == offScreen && worst < best.worstOverlap - 0.02f);
                if (better)
                {
                    chosen = feet;
                    chosenOffScreen = offScreen;
                    best.scale = scale;
                    best.worstOverlap = worst;
                }

                if (worst <= 0.18f && !offScreen) break;
            }

            best.feet = chosen;
            best.positions = chosen.Select(f => anchor.InverseTransformPoint(SpawnFromFeet(camera, f, floorY, spawnY))).ToList();
            best.scale = Mathf.Round(best.scale * 100f) / 100f;
        }
        finally { camera.aspect = savedAspect; }

        return best;
    }

    // Bounds setelah BattleFormation.ApplyScale: mengecil dari root, kaki tetap.
    public static Footprint Scaled(Footprint print, float scale)
    {
        Bounds b = print.local;
        Vector3 min = new Vector3(b.min.x * scale, b.min.y, b.min.z * scale);
        Vector3 max = new Vector3(b.max.x * scale, b.min.y + b.size.y * scale, b.max.z * scale);
        Footprint result = print;
        result.local.SetMinMax(min, max);
        return result;
    }

    // Posisi kaki di viewport: slot awal dari preset (yang paling tinggi di
    // belakang), lalu didorong menjauh dari musuh lain, area party, dan HUD.
    static Vector2[] Layout(Camera camera, Footprint[] prints, float spacing, float floorY, float spawnY,
        out float worst, out bool offScreen)
    {
        int count = prints.Length;
        int[] bySize = Enumerable.Range(0, count).OrderByDescending(i => prints[i].local.size.y).ToArray();
        Vector2[] preset = PresetFor(count);
        var feet = new Vector2[count];
        for (int rank = 0; rank < count; rank++)
        {
            Vector2 uv = preset[rank];
            feet[bySize[rank]] = new Vector2(
                FeetArea.xMin + FeetArea.width * Mathf.Lerp(0.5f, uv.x, Mathf.Clamp(spacing, 0.3f, 1.4f)),
                FeetArea.yMin + FeetArea.height * uv.y);
        }

        var rects = new Rect[count];
        Rect hud = EnemyHudArea(count);
        for (int iteration = 0; iteration < 80; iteration++)
        {
            for (int i = 0; i < count; i++) rects[i] = ScreenRect(camera, prints[i], SpawnFromFeet(camera, feet[i], floorY, spawnY));
            bool moved = false;

            for (int a = 0; a < count; a++)
            {
                for (int b = a + 1; b < count; b++)
                {
                    float overlap = Overlap(rects[a], rects[b], out float overlapX);
                    if (overlap < Allowed(feet[a], feet[b]) * 0.5f) continue;

                    float push = overlapX * 0.25f * spacing;
                    int left = rects[a].center.x <= rects[b].center.x ? a : b, right = left == a ? b : a;
                    feet[left].x -= push;
                    feet[right].x += push;
                    moved = true;
                }
            }

            for (int i = 0; i < count; i++)
            {
                Rect rect = ScreenRect(camera, prints[i], SpawnFromFeet(camera, feet[i], floorY, spawnY));
                // Jangan masuk area party / tertutup HUD; puncak kepala tetap di layar.
                if (rect.xMin < PartyArea.xMax) feet[i].x += (PartyArea.xMax - rect.xMin) * 0.5f;
                if (rect.Overlaps(hud)) feet[i].x -= Mathf.Min(0.02f, rect.xMax - hud.xMin);
                if (rect.Overlaps(TopUiArea) && rect.yMax > TopUiArea.yMin) feet[i].y -= 0.008f;
                if (rect.Overlaps(CommandArea)) feet[i].x -= Mathf.Min(0.02f, rect.xMax - CommandArea.xMin);
                if (rect.yMax > 0.95f) feet[i].y -= 0.01f;
                if (rect.xMax > 0.99f) feet[i].x -= (rect.xMax - 0.99f) * 0.5f;
                feet[i].x = Mathf.Clamp(feet[i].x, 0.45f, 0.95f);
                feet[i].y = Mathf.Clamp(feet[i].y, 0.06f, 0.48f);
            }

            if (!moved && iteration > 10) break;
        }

        worst = 0f;
        offScreen = false;
        for (int i = 0; i < count; i++)
        {
            rects[i] = ScreenRect(camera, prints[i], SpawnFromFeet(camera, feet[i], floorY, spawnY));
            offScreen |= rects[i].xMin < PartyArea.xMax - 0.03f || rects[i].xMax > 1f || rects[i].yMax > 0.97f ||
                         (rects[i].Overlaps(TopUiArea) && rects[i].yMax > TopUiArea.yMin + 0.03f) ||
                         (rects[i].Overlaps(hud) && rects[i].xMax > hud.xMin + 0.04f && rects[i].yMax > hud.yMin + 0.04f);
            for (int j = 0; j < i; j++) worst = Mathf.Max(worst, Overlap(rects[i], rects[j], out _) / Allowed(feet[i], feet[j]) * 0.18f);
        }

        return feet;
    }

    // Musuh di baris berbeda (kaki berjauhan di layar) boleh lebih bertumpuk:
    // yang depan menutupi yang belakang terbaca sebagai kedalaman.
    static float Allowed(Vector2 a, Vector2 b) => Mathf.Abs(a.y - b.y) > 0.1f ? 0.28f : 0.16f;

    // Luas tumpang tindih dibanding sprite yang lebih kecil (0..1).
    static float Overlap(Rect a, Rect b, out float overlapX)
    {
        overlapX = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
        float overlapY = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        if (overlapX <= 0f || overlapY <= 0f) return 0f;
        return overlapX * overlapY / Mathf.Max(1e-5f, Mathf.Min(a.width * a.height, b.width * b.height));
    }

    static Vector2[] PresetFor(int count)
    {
        if (count <= Presets.Length) return Presets[count - 1];

        // Lebih dari 5: dua baris berselang-seling.
        var slots = new Vector2[count];
        for (int i = 0; i < count; i++)
        {
            int perRow = (count + 1) / 2;
            int row = i / perRow, column = i % perRow;
            slots[i] = new Vector2((column + (row == 0 ? 0.5f : 0f)) / perRow, row == 0 ? 0.85f : 0.15f);
        }

        return slots;
    }

    // Titik di lantai di bawah viewport (x, y), dinaikkan ke tinggi titik muncul.
    public static Vector3 SpawnFromFeet(Camera camera, Vector2 viewport, float floorY, float spawnY)
    {
        Ray ray = camera.ViewportPointToRay(new Vector3(viewport.x, viewport.y, 0f));
        float distance = Mathf.Abs(ray.direction.y) > 1e-4f ? (floorY - ray.origin.y) / ray.direction.y : 10f;
        Vector3 foot = ray.GetPoint(Mathf.Max(0.5f, distance));
        return new Vector3(foot.x, spawnY, foot.z);
    }

    public static Rect ScreenRect(Camera camera, Footprint print, Vector3 spawn)
    {
        Bounds b = print.local;
        b.center += spawn;
        Vector2 min = Vector2.one * float.MaxValue, max = Vector2.one * float.MinValue;
        for (int i = 0; i < 8; i++)
        {
            Vector3 corner = new Vector3(
                (i & 1) == 0 ? b.min.x : b.max.x,
                (i & 2) == 0 ? b.min.y : b.max.y,
                (i & 4) == 0 ? b.min.z : b.max.z);
            Vector3 v = camera.WorldToViewportPoint(corner);
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
        }

        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }

    public static float SpawnHeight(BattleSetup setup)
    {
        foreach (Transform spawn in setup.enemySpawns)
        {
            if (spawn != null) return spawn.position.y;
        }

        return BattleFormation.Anchor(setup).position.y;
    }

    // Lantai di bawah titik muncul (raycast); cadangan: 2,48 m di bawahnya,
    // sesuai cara prefab musuh diturunkan supaya menapak.
    public static float FloorHeight(BattleSetup setup, float spawnY)
    {
        Vector3 origin = BattleFormation.Anchor(setup).position;
        origin.y = spawnY + 1f;
        PhysicsScene physics = setup.gameObject.scene.GetPhysicsScene();
        Physics.SyncTransforms();
        if (physics.Raycast(origin, Vector3.down, out RaycastHit hit, 20f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return hit.point.y;
        return spawnY - 2.48f;
    }

    // -------------------
    // Batch: semua encounter
    // -------------------
    public static IEnumerable<BattleEncounterData> AllEncounters() =>
        AssetDatabase.FindAssets("t:BattleEncounterData")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<BattleEncounterData>)
            .Where(e => e != null);

    /// <summary>Menyusun formasi semua encounter (overwrite = juga yang sudah punya formasi).</summary>
    public static string ArrangeAll(bool overwrite)
    {
        var log = new StringBuilder();
        Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
        try
        {
            BattleSetup setup = FindSetup(scene);
            foreach (BattleEncounterData encounter in AllEncounters())
            {
                List<GameObject> prefabs = encounter.enemyPrefabs.Where(p => p != null).ToList();
                if (prefabs.Count == 0) continue;
                if (!overwrite && encounter.formation.Count >= prefabs.Count)
                {
                    log.AppendLine(encounter.name + ": formasi sudah ada (tidak diubah)");
                    continue;
                }

                Undo.RecordObject(encounter, "Susun Formasi Musuh");
                Arrangement arrangement = AutoArrange(setup, prefabs);
                encounter.formation = arrangement.positions;
                encounter.formationScale = arrangement.scale;
                EditorUtility.SetDirty(encounter);
                log.AppendLine(string.Format("{0}: skala {1:0.00}, tumpang tindih {2:P0}, {3}", encounter.name, arrangement.scale,
                    arrangement.worstOverlap, string.Join("  ", encounter.formation.Select(p => p.ToString("F2")))));
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    /// <summary>Uji penyusun pada susunan sulit (3 monster besar, 5 musuh campur) tanpa menyimpan aset.</summary>
    public static string TestLayouts(string folder)
    {
        string root = "Assets/Battle/Monster/prefabs/";
        var tests = new Dictionary<string, string[]>
        {
            { "Uji 3 besar", new[] { "Cateracta", "Heavenwing", "Tyrannodrake" } },
            { "Uji 5 campur", new[] { "Forest Moth", "Lajackal of the Sorrowful Moon", "Emerald Direwolf", "Grotesque Monster", "Forest Moth" } },
            { "Uji 3 campur", new[] { "Forest Moth", "Lajackal of the Sorrowful Moon", "Emerald Direwolf" } },
        };

        var encounters = new List<BattleEncounterData>();
        Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
        try
        {
            BattleSetup setup = FindSetup(scene);
            foreach (KeyValuePair<string, string[]> test in tests)
            {
                var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
                encounter.name = test.Key;
                encounter.enemyPrefabs = test.Value.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(root + n + ".prefab")).ToList();
                Arrangement arrangement = AutoArrange(setup, encounter.enemyPrefabs);
                encounter.formation = arrangement.positions;
                encounter.formationScale = arrangement.scale;
                encounters.Add(encounter);
                Debug.Log("[Monster] " + test.Key + " kaki: " + string.Join("  ", arrangement.feet.Select(f => f.ToString("F2"))) + " ukuran: " + string.Join("  ", encounter.enemyPrefabs.Select(p => Measure(p).local.size.ToString("F1"))));
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        string log = Capture(folder, encounters);
        foreach (BattleEncounterData encounter in encounters) Object.DestroyImmediate(encounter);
        return log;
    }

    public static BattleSetup FindSetup(Scene scene) =>
        scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<BattleSetup>(true)).FirstOrDefault();

    // -------------------
    // Render lineup encounter (kamera battle, 16:9)
    // -------------------
    public static string Capture(string folder, IEnumerable<BattleEncounterData> encounters, int width = 1280)
    {
        Directory.CreateDirectory(folder);
        var log = new StringBuilder();
        int height = Mathf.RoundToInt(width / Aspect);

        foreach (BattleEncounterData encounter in encounters)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
            try
            {
                BattleSetup setup = FindSetup(scene);
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponent<Canvas>() != null) root.SetActive(false);
                }

                for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
                    Place(setup.playerPrefabs[i], setup.playerSpawns[i].position, scene);

                Camera camera = setup.battleCamera;
                camera.scene = scene;
                camera.aspect = Aspect;
                var rects = new List<string>();
                for (int i = 0; i < encounter.enemyPrefabs.Count; i++)
                {
                    GameObject prefab = encounter.enemyPrefabs[i];
                    if (prefab == null) continue;
                    Vector3 spawn = BattleFormation.SpawnPosition(setup, encounter, i);
                    GameObject placed = Place(prefab, spawn, scene);
                    BattleFormation.ApplyScale(placed, BattleFormation.Scale(encounter));
                    Rect r = ScreenRect(camera, Scaled(Measure(prefab), BattleFormation.Scale(encounter)), spawn);
                    rects.Add(string.Format("{0} x{1:0.00}-{2:0.00} y{3:0.00}-{4:0.00}", prefab.name, r.xMin, r.xMax, r.yMin, r.yMax));
                }

                string file = Path.Combine(folder, encounter.name + ".png");
                Object.DestroyImmediate(RenderCamera(camera, width, height, file));
                log.AppendLine(file + "  skala " + BattleFormation.Scale(encounter).ToString("0.00") + "  " + string.Join(" | ", rects));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        return log.ToString();
    }

    static GameObject Place(GameObject prefab, Vector3 position, Scene scene)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        return go;
    }

    public static Texture2D RenderCamera(Camera camera, int width, int height, string file = null)
    {
        var rt = new RenderTexture(width, height, 24);
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture previousTarget = camera.targetTexture;
        camera.targetTexture = rt;
        try
        {
            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            if (file != null) File.WriteAllBytes(file, texture.EncodeToPNG());
            return texture;
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = previousTarget;
            rt.Release();
            Object.DestroyImmediate(rt);
        }
    }
}

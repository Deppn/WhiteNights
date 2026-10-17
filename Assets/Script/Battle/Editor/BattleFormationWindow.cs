using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tools > Battle > Formasi Musuh: mengatur titik muncul musuh per encounter
/// di scene Battle. Musuh dan party tampil sebagai preview (tidak tersimpan
/// ke scene); titik bisa digeser dengan handle lingkaran di Scene view,
/// disusun otomatis dari kamera battle, lalu disimpan ke encounter.
/// </summary>
public sealed class BattleFormationWindow : EditorWindow
{
    [SerializeField] private BattleEncounterData encounter;
    [SerializeField] private List<Vector3> points = new List<Vector3>();
    [SerializeField] private float spacing = 1f;
    [SerializeField] private float scale = 1f;
    [SerializeField] private bool unsaved;

    private readonly List<GameObject> previews = new List<GameObject>();
    private readonly List<float> previewLift = new List<float>();
    private Texture2D shot;
    private Vector2 scroll;

    [MenuItem("Tools/Battle/Formasi Musuh (Battle Builder)")]
    private static void Open()
    {
        var window = GetWindow<BattleFormationWindow>("Formasi Musuh");
        window.minSize = new Vector2(360f, 420f);
    }

    private void OnEnable()
    {
        SceneView.duringSceneGui += OnSceneGUI;
        AssemblyReloadEvents.beforeAssemblyReload += ClearPreviews;
        EditorApplication.playModeStateChanged += OnPlayMode;
        EditorSceneManager.sceneClosing += OnSceneClosing;
        Undo.undoRedoPerformed += OnUndo;
        if (encounter != null) EditorApplication.delayCall += RebuildPreviews;
    }

    private void OnDisable()
    {
        SceneView.duringSceneGui -= OnSceneGUI;
        AssemblyReloadEvents.beforeAssemblyReload -= ClearPreviews;
        EditorApplication.playModeStateChanged -= OnPlayMode;
        EditorSceneManager.sceneClosing -= OnSceneClosing;
        Undo.undoRedoPerformed -= OnUndo;
        ClearPreviews();
        if (shot != null) DestroyImmediate(shot);
    }

    private void OnPlayMode(PlayModeStateChange change)
    {
        if (change == PlayModeStateChange.ExitingEditMode) ClearPreviews();
        if (change == PlayModeStateChange.EnteredEditMode && encounter != null) RebuildPreviews();
    }

    private void OnSceneClosing(Scene scene, bool removing) => ClearPreviews();

    private void OnUndo()
    {
        SyncPreviews();
        Repaint();
        SceneView.RepaintAll();
    }

    private static BattleSetup Setup
    {
        get
        {
            Scene scene = SceneManager.GetActiveScene();
            return scene.IsValid() ? BattleFormationBuilder.FindSetup(scene) : null;
        }
    }

    // -------------------
    // GUI
    // -------------------
    private void OnGUI()
    {
        BattleSetup setup = Setup;
        if (setup == null)
        {
            EditorGUILayout.HelpBox("Buka scene Battle dulu (" + BattleFormationBuilder.BattleScene + ").", MessageType.Info);
            if (GUILayout.Button("Buka Scene Battle") && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(BattleFormationBuilder.BattleScene);
            return;
        }

        if (setup.battleCamera == null)
        {
            EditorGUILayout.HelpBox("BattleSetup belum punya Battle Camera.", MessageType.Warning);
            return;
        }

        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUI.BeginChangeCheck();
        var picked = (BattleEncounterData)EditorGUILayout.ObjectField("Encounter", encounter, typeof(BattleEncounterData), false);
        BattleEncounterData[] all = BattleFormationBuilder.AllEncounters().ToArray();
        int index = System.Array.IndexOf(all, picked);
        int chosen = EditorGUILayout.Popup("Daftar", index, all.Select(e => e.name).ToArray());
        if (chosen != index && chosen >= 0) picked = all[chosen];
        if (EditorGUI.EndChangeCheck() && picked != encounter)
        {
            if (!unsaved || EditorUtility.DisplayDialog("Formasi belum disimpan", "Buang perubahan formasi encounter ini?", "Buang", "Batal"))
            {
                encounter = picked;
                LoadFromEncounter(setup);
            }
        }

        if (encounter == null)
        {
            EditorGUILayout.HelpBox("Pilih Battle Encounter. Musuh dan party tampil sebagai preview di scene (tidak ikut tersimpan).", MessageType.Info);
            EditorGUILayout.EndScrollView();
            return;
        }

        List<GameObject> prefabs = encounter.enemyPrefabs;
        bool hasFormation = encounter.formation.Count >= prefabs.Count && prefabs.Count > 0;
        EditorGUILayout.HelpBox(
            (hasFormation ? "Formasi tersimpan di encounter." : "Belum ada formasi: battle memakai Enemy Spawns scene.") +
            (unsaved ? "\nAda perubahan yang belum disimpan." : string.Empty),
            unsaved ? MessageType.Warning : MessageType.None);

        Transform anchor = BattleFormation.Anchor(setup);
        EditorGUILayout.LabelField("Posisi (relatif ke " + anchor.name + ")", EditorStyles.boldLabel);
        for (int i = 0; i < points.Count; i++)
        {
            string label = (i + 1) + ". " + (i < prefabs.Count && prefabs[i] != null ? prefabs[i].name : "-");
            EditorGUI.BeginChangeCheck();
            Vector3 local = EditorGUILayout.Vector3Field(label, anchor.InverseTransformPoint(points[i]));
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(this, "Geser Titik Musuh");
                Vector3 world = anchor.TransformPoint(local);
                world.y = points[i].y;
                points[i] = world;
                unsaved = true;
                SyncPreviews();
            }
        }

        EditorGUILayout.Space();
        EditorGUI.BeginChangeCheck();
        float newScale = EditorGUILayout.Slider(new GUIContent("Skala musuh", "Kaki tetap menapak lantai"), scale, 0.3f, 1.5f);
        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(this, "Skala Musuh");
            scale = newScale;
            unsaved = true;
            RebuildPreviews();
        }

        spacing = EditorGUILayout.Slider(new GUIContent("Jarak antar musuh", "Dipakai Susun Otomatis"), spacing, 0.5f, 1.4f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button(new GUIContent("Susun Otomatis", "Dari kamera battle: besar di belakang, tidak saling menutupi, tidak tertutup HUD")))
            {
                Undo.RecordObject(this, "Susun Formasi Otomatis");
                BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, prefabs, spacing);
                points = arrangement.positions.Select(anchor.TransformPoint).ToList();
                scale = arrangement.scale;
                Debug.Log(string.Format("[Battle] Susun otomatis {0}: skala {1:0.00}, tumpang tindih terbesar {2:P0}",
                    encounter.name, arrangement.scale, arrangement.worstOverlap));
                unsaved = true;
                RebuildPreviews();
            }

            if (GUILayout.Button("Dari Enemy Spawns"))
            {
                Undo.RecordObject(this, "Formasi dari Enemy Spawns");
                points = Enumerable.Range(0, prefabs.Count)
                    .Select(i => i < setup.enemySpawns.Length && setup.enemySpawns[i] != null ? setup.enemySpawns[i].position : anchor.position)
                    .ToList();
                unsaved = true;
                SyncPreviews();
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            GUI.backgroundColor = unsaved ? new Color(1f, 0.85f, 0.4f) : Color.white;
            if (GUILayout.Button("Simpan ke Encounter")) Save(anchor);
            GUI.backgroundColor = Color.white;

            if (GUILayout.Button("Hapus Formasi") &&
                EditorUtility.DisplayDialog("Hapus formasi", "Encounter ini kembali memakai Enemy Spawns scene Battle?", "Hapus", "Batal"))
            {
                Undo.RecordObject(encounter, "Hapus Formasi");
                encounter.formation.Clear();
                EditorUtility.SetDirty(encounter);
                AssetDatabase.SaveAssetIfDirty(encounter);
                LoadFromEncounter(setup);
            }
        }

        if (GUILayout.Button("Render Preview (kamera battle 16:9)")) RenderShot(setup);

        if (shot != null)
        {
            float width = position.width - 24f;
            Rect rect = GUILayoutUtility.GetRect(width, width * shot.height / shot.width);
            GUI.DrawTexture(rect, shot, ScaleMode.ScaleToFit);
        }

        EditorGUILayout.Space();
        if (GUILayout.Button("Susun Otomatis Semua Encounter yang Belum Punya Formasi"))
        {
            Debug.Log("[Battle] Formasi:\n" + BattleFormationBuilder.ArrangeAll(false));
            if (encounter != null) LoadFromEncounter(setup);
        }

        EditorGUILayout.EndScrollView();
    }

    private void LoadFromEncounter(BattleSetup setup)
    {
        points = encounter == null
            ? new List<Vector3>()
            : Enumerable.Range(0, encounter.enemyPrefabs.Count).Select(i => BattleFormation.SpawnPosition(setup, encounter, i)).ToList();
        scale = BattleFormation.Scale(encounter);
        unsaved = false;
        RebuildPreviews();
        if (shot != null) DestroyImmediate(shot);
    }

    private void Save(Transform anchor)
    {
        Undo.RecordObject(encounter, "Simpan Formasi Musuh");
        encounter.formation = points.Select(anchor.InverseTransformPoint).ToList();
        encounter.formationScale = scale;
        EditorUtility.SetDirty(encounter);
        AssetDatabase.SaveAssetIfDirty(encounter);
        unsaved = false;
        Debug.Log("[Battle] Formasi " + encounter.name + " disimpan: " + string.Join("  ", encounter.formation.Select(p => p.ToString("F2"))));
    }

    private void RenderShot(BattleSetup setup)
    {
        if (shot != null) DestroyImmediate(shot);
        Camera camera = setup.battleCamera;
        float aspect = camera.aspect;
        bool wasActive = camera.gameObject.activeSelf;
        camera.gameObject.SetActive(true);
        camera.aspect = 16f / 9f;
        try { shot = BattleFormationBuilder.RenderCamera(camera, 960, 540); }
        finally
        {
            camera.aspect = aspect;
            camera.ResetAspect();
            camera.gameObject.SetActive(wasActive);
        }
    }

    // -------------------
    // Scene view: handle lingkaran di lantai untuk tiap musuh
    // -------------------
    private void OnSceneGUI(SceneView view)
    {
        BattleSetup setup = Setup;
        if (setup == null || encounter == null || points.Count == 0) return;

        float spawnY = BattleFormationBuilder.SpawnHeight(setup);
        float drop = spawnY - BattleFormationBuilder.FloorHeight(setup, spawnY);

        for (int i = 0; i < points.Count; i++)
        {
            Vector3 foot = points[i] + Vector3.down * drop;
            float size = HandleUtility.GetHandleSize(foot) * 0.35f;

            Handles.color = new Color(0.95f, 0.78f, 0.4f, 1f);
            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.Slider2D(foot, Vector3.up, Vector3.right, Vector3.forward, size, Handles.CircleHandleCap, 0.05f);
            if (EditorGUI.EndChangeCheck())
            {
                Undo.RecordObject(this, "Geser Titik Musuh");
                points[i] = new Vector3(moved.x, points[i].y, moved.z);
                unsaved = true;
                SyncPreviews();
                Repaint();
            }

            Handles.DrawWireDisc(foot, Vector3.up, size * 0.6f);
            string name = i < encounter.enemyPrefabs.Count && encounter.enemyPrefabs[i] != null ? encounter.enemyPrefabs[i].name : "-";
            Handles.Label(foot + Vector3.up * 0.3f, (i + 1) + ". " + name, EditorStyles.whiteBoldLabel);
        }
    }

    // -------------------
    // Preview musuh + party (HideAndDontSave: tidak tersimpan ke scene)
    // -------------------
    private void RebuildPreviews()
    {
        ClearPreviews();
        BattleSetup setup = Setup;
        if (setup == null || encounter == null || EditorApplication.isPlayingOrWillChangePlaymode) return;

        for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
        {
            previews.Add(Spawn(setup.playerPrefabs[i], setup.playerSpawns[i] != null ? setup.playerSpawns[i].position : Vector3.zero));
            previewLift.Add(0f);
        }

        for (int i = 0; i < encounter.enemyPrefabs.Count; i++)
        {
            Vector3 point = i < points.Count ? points[i] : Vector3.zero;
            GameObject go = Spawn(encounter.enemyPrefabs[i], point);
            BattleFormation.ApplyScale(go, scale);
            previews.Add(go);
            previewLift.Add(go != null ? go.transform.position.y - point.y : 0f);
        }

        SceneView.RepaintAll();
    }

    private void SyncPreviews()
    {
        BattleSetup setup = Setup;
        if (setup == null || encounter == null) return;

        int partyCount = Mathf.Min(setup.playerPrefabs.Length, setup.playerSpawns.Length);
        if (previews.Count != partyCount + encounter.enemyPrefabs.Count)
        {
            RebuildPreviews();
            return;
        }

        for (int i = 0; i < points.Count && partyCount + i < previews.Count; i++)
        {
            if (previews[partyCount + i] != null)
                previews[partyCount + i].transform.position = points[i] + Vector3.up * previewLift[partyCount + i];
        }

        SceneView.RepaintAll();
    }

    private static GameObject Spawn(GameObject prefab, Vector3 position)
    {
        if (prefab == null) return null;
        GameObject go = Instantiate(prefab, position, Quaternion.identity);
        go.name = "[Preview] " + prefab.name;
        foreach (Transform t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.hideFlags = HideFlags.HideAndDontSave;
        return go;
    }

    private void ClearPreviews()
    {
        foreach (GameObject go in previews)
        {
            if (go != null) DestroyImmediate(go);
        }

        previews.Clear();
        previewLift.Clear();
    }
}

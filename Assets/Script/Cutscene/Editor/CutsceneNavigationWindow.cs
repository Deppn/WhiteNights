using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using Unity.AI.Navigation.Editor;

public sealed class CutsceneNavigationWindow : EditorWindow
{
    private NavMeshSurface surface;
    private LayerMask geometryLayers = ~0;
    private LayerMask groundLayers = ~0;

    [MenuItem("Tools/Cutscene/Navigasi Cutscene")]
    public static void Open() => GetWindow<CutsceneNavigationWindow>("Navigasi Cutscene");

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Bake membuat peta jalan dari collider lantai, tangga, dan penghalang. NPC/MC dikecualikan agar tidak menjadi penghalang permanen. Jalur ini dipakai saat cutscene; patroli kota tetap memakai pengaturan patrolinya.", MessageType.Info);
        surface = (NavMeshSurface)EditorGUILayout.ObjectField("Surface scene", surface, typeof(NavMeshSurface), true);
        geometryLayers = EditorGUILayout.MaskField("Layer geometri bake", geometryLayers, LayerNames());
        groundLayers = EditorGUILayout.MaskField("Layer lantai karakter", groundLayers, LayerNames());
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("1. Siapkan Navigasi Scene")) Prepare();
            using (new EditorGUI.DisabledScope(surface == null))
                if (GUILayout.Button("2. Bake Jalur Berjalan"))
                {
                    NavMeshAssetManager.instance.StartBakingSurfaces(new Object[] { surface });
                    Selection.activeGameObject = surface.gameObject;
                    Debug.Log("[Cutscene Navigation] Bake dimulai. Tunggu proses selesai, periksa permukaan biru, lalu simpan scene.", surface);
                }
            if (GUILayout.Button("3. Periksa Titik Cutscene")) CheckPoints();
        }
        EditorGUILayout.HelpBox("Titik harus berada dekat lantai pada tingkat yang benar. Pastikan tangga tersambung dalam hasil bake. Bila tangga tidak terbaca, tambahkan collider ramp yang mengikuti tangga lalu bake ulang. Pintu bergerak memerlukan NavMeshObstacle dengan Carving.", MessageType.None);
    }

    private static string[] LayerNames()
    {
        var names = new string[32];
        for (int i = 0; i < names.Length; i++) names[i] = string.IsNullOrEmpty(LayerMask.LayerToName(i)) ? "Layer " + i : LayerMask.LayerToName(i);
        return names;
    }

    private void Prepare()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (surface != null && surface.gameObject.scene != scene)
        { Debug.LogWarning("Pilih Surface pada scene yang sedang aktif."); return; }
        if (surface == null)
            foreach (var candidate in Object.FindObjectsByType<NavMeshSurface>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (candidate.gameObject.scene == scene) { surface = candidate; break; }
        if (surface == null)
        {
            var go = new GameObject("CutsceneNavigation");
            Undo.RegisterCreatedObjectUndo(go, "Siapkan navigasi cutscene");
            surface = Undo.AddComponent<NavMeshSurface>(go);
            surface.collectObjects = CollectObjects.All;
            surface.overrideVoxelSize = true;
            surface.voxelSize = 0.08f;
            surface.buildHeightMesh = true;
        }
        Undo.RecordObject(surface, "Pengaturan navigasi");
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.layerMask = geometryLayers;
        surface.ignoreNavMeshAgent = true;
        surface.ignoreNavMeshObstacle = true;
        foreach (var actor in Object.FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (actor.gameObject.scene != scene) continue;
            Exclude(actor.gameObject);
            Undo.RecordObject(actor, "Navigasi aktor");
            actor.navigation.useNavigation = true;
            actor.navigation.agentTypeId = surface.agentTypeID;
            actor.navigation.groundLayers = groundLayers;
            EditorUtility.SetDirty(actor);
            PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
        }
        foreach (var npc in Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (npc.gameObject.scene == scene) Exclude(npc.gameObject);
        foreach (var player in Object.FindObjectsByType<PlayerWalk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (player.gameObject.scene != scene) continue;
            var rig = player.GetComponentInParent<PersistentPlayerRig>();
            Exclude(rig != null ? rig.gameObject : player.gameObject);
        }
        foreach (var director in Object.FindObjectsByType<StoryCutsceneDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (director.gameObject.scene != scene) continue;
            Undo.RecordObject(director, "Navigasi cutscene");
            director.playerNavigation.useNavigation = true;
            director.playerNavigation.agentTypeId = surface.agentTypeID;
            director.playerNavigation.groundLayers = groundLayers;
            EditorUtility.SetDirty(director);
            PrefabUtility.RecordPrefabInstancePropertyModifications(director);
        }
        EditorUtility.SetDirty(surface);
        PrefabUtility.RecordPrefabInstancePropertyModifications(surface);
        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = surface.gameObject;
        Debug.Log("[Cutscene Navigation] Pengaturan siap. Klik Bake Jalur Berjalan, lalu simpan scene.", surface);
    }

    private static void Exclude(GameObject go)
    {
        var modifier = go.GetComponent<NavMeshModifier>();
        if (modifier == null) modifier = Undo.AddComponent<NavMeshModifier>(go);
        Undo.RecordObject(modifier, "Kecualikan aktor dari bake");
        modifier.ignoreFromBuild = true;
        modifier.applyToChildren = true;
        EditorUtility.SetDirty(modifier);
        PrefabUtility.RecordPrefabInstancePropertyModifications(modifier);
    }

    private void CheckPoints()
    {
        int passed = 0, failed = 0;
        var settings = new CutsceneNavigationSettings { useNavigation = true, groundLayers = groundLayers, agentTypeId = surface != null ? surface.agentTypeID : 0 };
        foreach (var point in Object.FindObjectsByType<CutsceneWaypoint>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (point.gameObject.scene != EditorSceneManager.GetActiveScene()) continue;
            if (CutsceneNavigation.TryPosition(null, point.transform.position, settings, out var grounded))
            {
                passed++;
                if (Mathf.Abs(grounded.y - point.transform.position.y) > 0.5f)
                    Debug.LogWarning($"[Cutscene Navigation] {point.name}: titik terlalu tinggi. Kaki akan ditempatkan pada Y={grounded.y:F2}; periksa apakah lantainya benar.", point);
            }
            else { failed++; Debug.LogWarning($"[Cutscene Navigation] {point.name}: tidak menemukan lantai/NavMesh. Geser titik ke area berjalan pada tingkat yang benar.", point); }
        }
        Debug.Log($"[Cutscene Navigation] {passed} titik pada permukaan, {failed} titik bermasalah. Periksa juga koneksi jalur antar titik di Scene view; pemeriksaan ini hanya menguji posisi setiap titik.");
    }
}

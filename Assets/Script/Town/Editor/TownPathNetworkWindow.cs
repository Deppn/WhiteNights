using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public sealed class TownPathNetworkWindow : EditorWindow
{
    private TownPathNetwork network;
    private TownPathNode lastNode;
    private bool placing;
    private bool connectPrevious = true;
    private StoryNPCActor testActor;
    private Transform testDestination;
    private readonly List<Vector3> previewRoute = new List<Vector3>();
    private string routeReport;
    private bool routeValid;
    [MenuItem("Tools/Town/Jalur Desa")]
    public static void Open() => GetWindow<TownPathNetworkWindow>("Jalur Desa").Show();
    private void OnEnable() { SceneView.duringSceneGui += SceneGUI; }
    private void OnDisable() { SceneView.duringSceneGui -= SceneGUI; }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Buat satu jaringan jalan untuk semua NPC. Klik titik pada lantai di tikungan/tangga, lalu hubungkan ruas yang bisa dilalui. Day Spots menentukan tujuan pulang; Destination Point menentukan tujuan datang saat cutscene. Tidak perlu NavMesh.", MessageType.Info);
        EditorGUI.BeginChangeCheck();
        network = (TownPathNetwork)EditorGUILayout.ObjectField("Jaringan", network, typeof(TownPathNetwork), true);
        if (EditorGUI.EndChangeCheck()) ClearPreview();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
        {
            if (GUILayout.Button("1. Buat / Pilih Jaringan di Scene"))
            {
                foreach (var item in Object.FindObjectsByType<TownPathNetwork>(FindObjectsSortMode.None))
                    if (item.gameObject.scene == EditorSceneManager.GetActiveScene()) { network = item; break; }
                if (network == null)
                {
                    var go = new GameObject("VillagePaths"); Undo.RegisterCreatedObjectUndo(go, "Jaringan desa");
                    network = Undo.AddComponent<TownPathNetwork>(go); Mark();
                }
                Selection.activeGameObject = network.gameObject;
            }
            if (network == null) return;
            if (EditorUtility.IsPersistent(network) || network.gameObject.scene != EditorSceneManager.GetActiveScene())
            { EditorGUILayout.HelpBox("Pilih jaringan dalam scene aktif.", MessageType.Warning); return; }
            connectPrevious = EditorGUILayout.Toggle("Sambung ke titik sebelumnya", connectPrevious);
            lastNode = (TownPathNode)EditorGUILayout.ObjectField("Titik sebelumnya / cabang", lastNode, typeof(TownPathNode), true);
            if (GUILayout.Button(placing ? "Selesai Menaruh Titik" : "2. Klik Lantai untuk Menaruh Titik")) { placing = !placing; SceneView.RepaintAll(); }
            if (GUILayout.Button("Jadikan Objek Terpilih Titik Jalan")) ConvertSelection();
            if (GUILayout.Button("Hubungkan Dua Titik Terpilih")) ConnectSelected();
            if (GUILayout.Button("3. Aktifkan Jalur Datang + Pulang untuk NPC Scene Ini")) EnableNPCs();
            if (GUILayout.Button("Periksa Sambungan")) ValidateLinks();
        }
        if (network == null) return;
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Periksa Rute NPC ke Tujuan", EditorStyles.boldLabel);
        EditorGUI.BeginChangeCheck();
        testActor = (StoryNPCActor)EditorGUILayout.ObjectField("NPC (contoh: Mara)", testActor, typeof(StoryNPCActor), true);
        testDestination = (Transform)EditorGUILayout.ObjectField("Destination Point", testDestination, typeof(Transform), true);
        if (EditorGUI.EndChangeCheck()) ClearPreview();
        using (new EditorGUI.DisabledScope(testActor == null || testDestination == null))
            if (GUILayout.Button("Periksa Rute dan Tampilkan Penyebab")) CheckRoute();
        if (!string.IsNullOrEmpty(routeReport))
        {
            EditorGUILayout.HelpBox(routeReport, routeValid ? MessageType.Info : MessageType.Warning);
            if (GUILayout.Button("Hapus Pratinjau Rute")) ClearPreview();
        }
        EditorGUILayout.HelpBox("Pemeriksaan memakai posisi NPC saat ini, ukuran badan, Ground Layers, dan penghalang yang sama dengan rute cutscene. Bisa dipakai sebelum Play. Garis hijau adalah hasil pemeriksaan terakhir; periksa lagi setelah menggeser titik.", MessageType.None);
        EditorGUILayout.HelpBox("Cabang: pilih titik sebelumnya pada simpang yang diinginkan, lalu lanjut klik. Escape mengakhiri mode klik. Ruas dua arah. Jangan membuat garis menembus rumah atau menghubungkan lantai atas/bawah tanpa tangga.", MessageType.Info);
    }
    private void SceneGUI(SceneView view)
    {
        if (routeValid && testActor != null && network != null && testDestination != null)
        {
            Handles.color = Color.green;
            Vector3 previous = testActor.transform.position - Vector3.up * testActor.navigation.ForActor(testActor.transform).footOffset;
            foreach (var point in previewRoute)
            {
                Handles.DrawAAPolyLine(4f, previous + Vector3.up * 0.05f, point + Vector3.up * 0.05f);
                Handles.DrawWireDisc(point + Vector3.up * 0.05f, Vector3.up, 0.15f);
                previous = point;
            }
        }
        if (!placing || network == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { placing = false; e.Use(); Repaint(); return; }
        if (e.alt) return;
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        var hits = Physics.RaycastAll(ray, 10000f, network.floorLayers, QueryTriggerInteraction.Ignore);
        System.Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        foreach (var hit in hits)
        {
            if (hit.collider.gameObject.scene != network.gameObject.scene || hit.normal.y < 0.55f ||
                hit.collider.GetComponentInParent<TownNPC>() != null || hit.collider.GetComponentInParent<StoryNPCActor>() != null ||
                hit.collider.GetComponentInParent<PlayerWalk>() != null || hit.collider.GetComponentInParent<PersistentPlayerRig>() != null) continue;
            Handles.color = Color.cyan; Handles.DrawWireDisc(hit.point, Vector3.up, 0.2f);
            if (lastNode != null && connectPrevious) Handles.DrawDottedLine(lastNode.transform.position, hit.point, 4f);
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                var go = new GameObject("Path_" + (network.nodes.Count + 1).ToString("00"));
                Undo.RegisterCreatedObjectUndo(go, "Titik jalan");
                go.transform.SetParent(network.transform, true); go.transform.position = hit.point;
                var node = Undo.AddComponent<TownPathNode>(go);
                AddNode(node);
                if (connectPrevious && lastNode != null && network.nodes.Contains(lastNode)) Connect(lastNode, node);
                lastNode = node; e.Use(); Repaint();
            }
            break;
        }
        if (e.type == EventType.MouseMove) view.Repaint();
    }
    private void AddNode(TownPathNode node)
    {
        if (node.gameObject.scene != network.gameObject.scene || network.nodes.Contains(node)) return;
        Undo.RecordObject(network, "Daftar jalan"); network.nodes.Add(node); Mark();
    }
    private void ConvertSelection()
    {
        foreach (var go in Selection.gameObjects)
        {
            if (go == network.gameObject || go.gameObject.scene != network.gameObject.scene ||
                go.GetComponentInParent<TownNPC>() != null || go.GetComponentInParent<PlayerWalk>() != null) continue;
            var node = go.GetComponent<TownPathNode>();
            if (node == null) node = Undo.AddComponent<TownPathNode>(go);
            AddNode(node);
        }
    }
    private void ConnectSelected()
    {
        var chosen = new List<TownPathNode>();
        foreach (var go in Selection.gameObjects)
        { var node = go.GetComponent<TownPathNode>(); if (node != null && network.nodes.Contains(node)) chosen.Add(node); }
        if (chosen.Count != 2) { Debug.LogWarning("Pilih tepat dua titik pada jaringan ini."); return; }
        Connect(chosen[0], chosen[1]);
    }
    private void Connect(TownPathNode a, TownPathNode b)
    {
        if (a == b) return;
        Undo.RecordObjects(new Object[] { a, b }, "Hubungkan jalan");
        if (!a.links.Contains(b)) a.links.Add(b);
        if (!b.links.Contains(a)) b.links.Add(a);
        EditorUtility.SetDirty(a); EditorUtility.SetDirty(b);
        PrefabUtility.RecordPrefabInstancePropertyModifications(a); PrefabUtility.RecordPrefabInstancePropertyModifications(b);
        Mark(); SceneView.RepaintAll();
    }
    private void EnableNPCs()
    {
        int count = 0;
        foreach (var npc in Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc.gameObject.scene != network.gameObject.scene) continue;
            var actor = npc.GetComponent<StoryNPCActor>();
            if (actor == null) actor = Undo.AddComponent<StoryNPCActor>(npc.gameObject);
            Undo.RecordObject(actor, "Jalur datang NPC"); actor.useSharedVillagePaths = true;
            EditorUtility.SetDirty(actor); PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
            var wander = npc.GetComponent<WanderingNPC>();
            if (wander == null) wander = Undo.AddComponent<WanderingNPC>(npc.gameObject);
            Undo.RecordObject(wander, "Pulang otomatis NPC");
            wander.sharedPaths = network; wander.returnAfterCutscene = true;
            EditorUtility.SetDirty(wander); PrefabUtility.RecordPrefabInstancePropertyModifications(wander);
            count++;
        }
        Mark(); Debug.Log($"[Jalur Desa] {count} NPC memakai jaringan ini. Atur Day Spots atau Wandering Home, lalu simpan scene.");
    }
    private void ValidateLinks()
    {
        var nodes = network.ActiveNodes(); var seen = new HashSet<TownPathNode>(); int groups = 0;
        foreach (var node in nodes)
        {
            if (!seen.Add(node)) continue;
            groups++; var queue = new Queue<TownPathNode>(); queue.Enqueue(node);
            while (queue.Count > 0)
            {
                var current = queue.Dequeue();
                foreach (var other in nodes)
                    if ((current.links.Contains(other) || other.links.Contains(current)) && seen.Add(other)) queue.Enqueue(other);
            }
        }
        Debug.Log($"[Jalur Desa] {nodes.Count} titik aktif, {groups} kelompok terpisah. Satu jaringan yang tersambung memiliki 1 kelompok. Pemeriksaan ini hanya koneksi; lantai dan penghalang diperiksa saat NPC mencari rute.", network);
    }
    private void Mark()
    {
        EditorUtility.SetDirty(network); PrefabUtility.RecordPrefabInstancePropertyModifications(network);
        EditorSceneManager.MarkSceneDirty(network.gameObject.scene);
    }
    private void ClearPreview()
    {
        previewRoute.Clear(); routeReport = null; routeValid = false; SceneView.RepaintAll();
    }
    private void CheckRoute()
    {
        ClearPreview();
        if (EditorUtility.IsPersistent(testActor) || EditorUtility.IsPersistent(testDestination) ||
            testActor.gameObject.scene != network.gameObject.scene || testDestination.gameObject.scene != network.gameObject.scene)
        { routeReport = "Pilih NPC dan tujuan di scene yang sama dengan jaringan, bukan file prefab."; return; }
        Physics.SyncTransforms();
        routeValid = network.TryRoute(testActor.transform, testDestination.position, testActor.navigation,
            previewRoute, out var failure);
        routeReport = routeValid ? $"Rute '{testActor.ActorId}' → '{testDestination.name}' tersedia. Lihat garis hijau di Scene. Hasil ini mengikuti posisi sekarang; gerakan NPC lain saat Play masih dapat menghalangi jalan." : failure;
        if (routeValid) Debug.Log("[Jalur Desa] " + routeReport, testActor);
        else Debug.LogWarning("[Jalur Desa] " + routeReport, testActor);
        SceneView.RepaintAll();
    }
}

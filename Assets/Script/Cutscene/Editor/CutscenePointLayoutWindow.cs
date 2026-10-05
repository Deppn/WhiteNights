using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

/// <summary>Preview-first formation layout, pose capture, and ground picking. Editor only.</summary>
public sealed class CutscenePointLayoutWindow : EditorWindow
{
    private enum PickMode { None, Center, Destination, Via, ArrivalTeleport }
    private sealed class Proposal
    {
        public int step;
        public Vector3 position;
        public Transform existing;
        public string title;
        public bool navigable;
    }
    private StoryCutsceneDirector director;
    private Vector3 center;
    private float spacing = 1.5f;
    private float yaw;
    private bool rearrangeExisting;
    private int selectedStep = 1;
    private PickMode pick;
    private Vector2 scroll;
    private readonly List<Proposal> proposals = new List<Proposal>();
    private string summary = "";

    [MenuItem("Tools/Cutscene/Penataan Titik Otomatis")]
    public static void Open() => OpenFor(Selection.activeGameObject != null ? Selection.activeGameObject.GetComponentInParent<StoryCutsceneDirector>() : null);
    public static void OpenFor(StoryCutsceneDirector value)
    {
        var window = GetWindow<CutscenePointLayoutWindow>("Titik Cutscene");
        window.minSize = new Vector2(430f, 480f);
        if (value != null) window.SetDirector(value);
        window.Show();
    }
    private void OnEnable() { SceneView.duringSceneGui += SceneGUI; Undo.undoRedoPerformed += Invalidate; }
    private void OnDisable() { SceneView.duringSceneGui -= SceneGUI; Undo.undoRedoPerformed -= Invalidate; }
    private void SetDirector(StoryCutsceneDirector value)
    {
        director = value; center = value != null ? value.transform.position : Vector3.zero;
        selectedStep = 1; pick = PickMode.None; Invalidate();
    }
    private void Invalidate() { proposals.Clear(); summary = ""; Repaint(); SceneView.RepaintAll(); }
    private SerializedObject Data => new SerializedObject(director);

    private void OnGUI()
    {
        var chosen = (StoryCutsceneDirector)EditorGUILayout.ObjectField("Cutscene", director, typeof(StoryCutsceneDirector), true);
        if (chosen != director) SetDirector(chosen);
        if (director == null) { EditorGUILayout.HelpBox("Pilih root cutscene yang sudah dibangun. Tool mengatur satu cutscene setiap kali.", MessageType.Info); return; }
        if (EditorUtility.IsPersistent(director) || EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorGUILayout.HelpBox("Gunakan objek cutscene di scene, di luar Play Mode.", MessageType.Info); return; }
        if (GUILayout.Button("Pakai NPC di Tempatnya (Tanpa NavMesh)"))
        { SimpleCutsceneSetup.Apply(director); Invalidate(); summary = "Mode sederhana aktif: aktor mulai di tempatnya, tanpa bake. Klik tujuan dan titik lewat jika diperlukan."; }
        EditorGUILayout.HelpBox("Susunan otomatis: aktor tetap mulai di posisinya; tujuan gerak membentuk kelompok di pusat adegan. Ini rancangan awal; tool tidak mengetahui letak pintu atau maksud setiap adegan. Dialog tanpa gerakan tidak ditambah tujuan baru.", MessageType.Info);
        EditorGUI.BeginChangeCheck();
        center = EditorGUILayout.Vector3Field("Pusat adegan", center);
        spacing = EditorGUILayout.Slider("Jarak antaraktor", spacing, 0.5f, 4f);
        yaw = EditorGUILayout.Slider("Putar susunan", yaw, 0f, 360f);
        rearrangeExisting = EditorGUILayout.ToggleLeft("Susun ulang titik yang sudah ada", rearrangeExisting);
        if (EditorGUI.EndChangeCheck()) Invalidate();
        if (GUILayout.Button("Pilih pusat dengan klik lantai")) BeginPick(PickMode.Center);
        if (GUILayout.Button("1. Buat Preview Susunan Otomatis")) Preview();
        using (new EditorGUI.DisabledScope(proposals.Count == 0))
            if (GUILayout.Button("2. Terapkan Preview (bisa Undo)")) ApplyPreview();
        if (!string.IsNullOrEmpty(summary)) EditorGUILayout.HelpBox(summary, MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Atur satu gerakan dengan cepat", EditorStyles.boldLabel);
        var steps = Data.FindProperty("steps");
        selectedStep = Mathf.Clamp(EditorGUILayout.IntField("Nomor step", selectedStep), 1, Mathf.Max(1, steps.arraySize));
        if (steps.arraySize > 0)
        {
            var step = steps.GetArrayElementAtIndex(selectedStep - 1);
            EditorGUILayout.LabelField(step.FindPropertyRelative("stepName").stringValue, EditorStyles.wordWrappedMiniLabel);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Klik tujuan di lantai")) BeginPick(PickMode.Destination);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Klik titik lewat")) BeginPick(PickMode.Via);
                if (GUILayout.Button("Tujuan = posisi aktor")) Capture();
            }
            int slot = step.FindPropertyRelative("actor").enumValueIndex;
            using (new EditorGUI.DisabledScope(slot < 2))
                if (GUILayout.Button("Klik Titik Teleport Kedatangan NPC")) BeginPick(PickMode.ArrivalTeleport);
            EditorGUILayout.HelpBox("Teleport kedatangan opsional: pasang pada step pertama NPC datang. NPC muncul di titik itu, lalu berjalan ke tujuan. Tempat pulang/jadwal hariannya tetap. Kosongkan Arrival Teleport Point pada step untuk menonaktifkannya.", MessageType.None);
        }
        if (pick != PickMode.None)
        {
            EditorGUILayout.HelpBox("Klik kiri pada lantai di Scene view. Alt tetap untuk memutar kamera. Escape membatalkan. Untuk titik lewat, klik beberapa kali lalu Escape.", MessageType.Info);
            if (GUILayout.Button("Selesai / Batal klik")) { pick = PickMode.None; SceneView.RepaintAll(); }
        }
        scroll = EditorGUILayout.BeginScrollView(scroll);
        foreach (var p in proposals)
            EditorGUILayout.LabelField(p.title + (p.navigable ? " [NavMesh]" : " [lantai; cek ruas waypoint]"), EditorStyles.wordWrappedMiniLabel);
        EditorGUILayout.EndScrollView();
    }

    private string Key(SerializedProperty step)
    {
        int slot = step.FindPropertyRelative("actor").enumValueIndex;
        var actor = slot == 4 ? Actor(step) : null;
        return slot + ":" + (slot == 4 ? (actor != null ? actor.GetInstanceID().ToString() : step.FindPropertyRelative("npcId").stringValue) : "");
    }
    private Transform Actor(SerializedProperty step)
    {
        int slot = step.FindPropertyRelative("actor").enumValueIndex;
        if (slot == 1)
        {
            var direct = Data.FindProperty("playerRoot").objectReferenceValue as Transform;
            if (direct != null) return direct;
            foreach (var rig in UnityEngine.Object.FindObjectsByType<PersistentPlayerRig>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (rig.gameObject.scene == director.gameObject.scene && rig.PlayerTransform != null) return rig.PlayerTransform;
            foreach (var player in UnityEngine.Object.FindObjectsByType<PlayerWalk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (player.gameObject.scene == director.gameObject.scene)
                {
                    var controller = player.GetComponentInParent<CharacterController>();
                    return controller != null ? controller.transform : player.transform;
                }
            return null;
        }
        var assigned = step.FindPropertyRelative("actorOverride").objectReferenceValue as StoryNPCActor;
        if (assigned != null) return assigned.transform;
        if (slot == 2 || slot == 3)
        {
            var bound = Data.FindProperty(slot == 2 ? "femaleFriend" : "maleFriend").objectReferenceValue as StoryNPCActor;
            if (bound != null) return bound.transform;
            foreach (var member in UnityEngine.Object.FindObjectsByType<PartyTownActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (member.gameObject.scene == director.gameObject.scene && (int)member.slot == slot) return member.transform;
        }
        if (slot == 4)
        {
            string id = step.FindPropertyRelative("npcId").stringValue;
            foreach (var npc in UnityEngine.Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (npc.gameObject.scene == director.gameObject.scene && npc.npcId == id) return npc.transform;
            foreach (var npc in UnityEngine.Object.FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (npc.gameObject.scene == director.gameObject.scene && npc.ActorId == id) return npc.transform;
        }
        return null;
    }
    private CutsceneNavigationSettings Settings(SerializedProperty step)
    {
        var actor = Actor(step); var npc = actor != null ? actor.GetComponent<StoryNPCActor>() : null;
        return npc != null ? npc.navigation : director.playerNavigation;
    }

    private bool Ground(SerializedProperty step, Vector3 hint, out Vector3 grounded, out bool navigable, bool hintIsActorRoot = false)
    {
        var actor = Actor(step); var settings = Settings(step).ForActor(actor);
        Vector3 rootHint = hintIsActorRoot ? hint : hint + Vector3.up * settings.footOffset;
        grounded = rootHint;
        navigable = settings.useNavigation && CutsceneNavigation.TryPosition(actor, rootHint, settings, out grounded);
        bool found = navigable || CutsceneNavigation.TryGround(actor, rootHint, settings, out grounded);
        // Waypoints describe the floor; runtime derives the root height from the controller.
        if (found) grounded -= Vector3.up * settings.footOffset;
        return found;
    }
    private CutsceneScriptEntry Source()
    {
        var json = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Story/NoctisAlba_Cutscenes.json");
        if (json == null) return null;
        try { foreach (var entry in JsonUtility.FromJson<CutsceneScriptCatalog>(json.text).cutscenes) if (entry.id == director.CutsceneId) return entry; }
        catch (Exception e) { Debug.LogWarning("Naskah tidak terbaca: " + e.Message); }
        return null;
    }
    private void Preview()
    {
        proposals.Clear(); pick = PickMode.None;
        var so = Data; var steps = so.FindProperty("steps"); var source = Source();
        var actorSlots = new Dictionary<string, int>(); var visited = new HashSet<Transform>(); int skipped = 0;
        for (int i = 0; i < steps.arraySize; i++)
        {
            var step = steps.GetArrayElementAtIndex(i); int slot = step.FindPropertyRelative("actor").enumValueIndex;
            if (slot == 0) continue;
            string key = Key(step);
            if (!actorSlots.ContainsKey(key))
            {
                actorSlots.Add(key, actorSlots.Count);

            }
            var dest = step.FindPropertyRelative("destinationPoint").objectReferenceValue as Transform;
            bool sourceMoves = source != null && source.steps != null && i < source.steps.Length && source.steps[i] != null && !string.IsNullOrWhiteSpace(source.steps[i].point);
            if ((dest != null || sourceMoves) && (dest == null || rearrangeExisting))
            {
                int n = actorSlots[key];
                // The first actor anchors the formation; the others stand around it.
                Vector3 offset = n == 0 ? Vector3.zero : Quaternion.Euler(0f, yaw + (n - 1) * 137.5f, 0f) * Vector3.right * spacing * (1f + (n - 1) / 5);
                AddProposal(step, i, dest, center + offset, visited, ref skipped);
            }
        }
        summary = $"{proposals.Count} titik diusulkan; {skipped} dilewati karena aktor/lantai tidak ditemukan atau titik dipakai bersama. Preview belum mengubah scene. Titik lama hanya disusun ulang jika opsi di atas aktif; kamera, dialog, event, dan titik lewat tetap.";
        SceneView.RepaintAll();
    }
    private void AddProposal(SerializedProperty step, int index, Transform existing, Vector3 hint, HashSet<Transform> visited, ref int skipped)
    {
        if ((existing != null && !visited.Add(existing)) || !Ground(step, hint, out var position, out bool navigable)) { skipped++; return; }
        proposals.Add(new Proposal { step = index, existing = existing, position = position, navigable = navigable, title = "Tujuan " + "step " + (index + 1) });
    }
    private void ApplyPreview()
    {
        if (director == null || proposals.Count == 0) return;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup(); Undo.SetCurrentGroupName("Susun titik cutscene otomatis");
        foreach (var p in proposals) WritePoint(p.step, PickMode.Destination, p.position);
        Undo.CollapseUndoOperations(group);
        Invalidate(); summary = "Susunan diterapkan. Ctrl+Z membatalkan. Periksa jalur, lalu simpan scene.";
    }
    private void Capture()
    {
        var steps = Data.FindProperty("steps"); if (steps.arraySize < selectedStep) return;
        var step = steps.GetArrayElementAtIndex(selectedStep - 1); var actor = Actor(step);
        if (actor == null) { summary = "Aktor belum ditemukan. Isi referensi aktor pada director atau klik lantai."; return; }
        if (!Ground(step, actor.position, out var position, out _, true)) { summary = "Lantai di bawah aktor tidak ditemukan. Periksa collider/layer lantai."; return; }
        WritePoint(selectedStep - 1, PickMode.Destination, position); Invalidate();
    }
    private void WritePoint(int index, PickMode mode, Vector3 position)
    {
        var so = Data; var steps = so.FindProperty("steps"); if (index < 0 || index >= steps.arraySize) return;
        var step = steps.GetArrayElementAtIndex(index); int slot = step.FindPropertyRelative("actor").enumValueIndex;
        if (slot == 0) return;
        if (mode == PickMode.ArrivalTeleport && slot < 2) return;
        SerializedProperty reference;
        if (mode == PickMode.Via)
        {
            var route = step.FindPropertyRelative("routePoints"); int size = route.arraySize++; reference = route.GetArrayElementAtIndex(size); reference.objectReferenceValue = null;
        }
        else reference = step.FindPropertyRelative(mode == PickMode.ArrivalTeleport ? "arrivalTeleportPoint" : "destinationPoint");
        var point = reference.objectReferenceValue as Transform;
        if (point == null || !point.IsChildOf(director.transform))
        {
            string group = mode == PickMode.Via ? "Routes" : mode == PickMode.ArrivalTeleport ? "ArrivalTeleports" : "Points";
            var parent = director.transform.Find(group);
            if (parent == null) { var container = new GameObject(group); Undo.RegisterCreatedObjectUndo(container, "Kelompok titik cutscene"); container.transform.SetParent(director.transform, false); parent = container.transform; }
            var go = new GameObject($"{mode}_Step_{index + 1:00}"); Undo.RegisterCreatedObjectUndo(go, "Titik cutscene"); go.transform.SetParent(parent, false); point = go.transform;
            var marker = Undo.AddComponent<CutsceneWaypoint>(go);
            marker.pointRole = mode == PickMode.Via ? CutscenePointRole.Via : mode == PickMode.ArrivalTeleport ? CutscenePointRole.ArrivalTeleport : CutscenePointRole.Destination;
            marker.cutsceneId = director.CutsceneId; marker.stepNumber = index + 1;
            marker.actor = (StoryCutsceneActorSlot)slot; marker.label = mode + " " + step.FindPropertyRelative("speaker").stringValue;
            marker.facing = (StoryCutsceneLookDirection)step.FindPropertyRelative("lookDirection").enumValueIndex;
            marker.run = step.FindPropertyRelative("run").boolValue;
            reference.objectReferenceValue = point;
        }
        Undo.RecordObject(point, "Posisi titik cutscene"); point.position = position;
        so.ApplyModifiedProperties();
        PrefabUtility.RecordPrefabInstancePropertyModifications(point);
        PrefabUtility.RecordPrefabInstancePropertyModifications(director);
        EditorUtility.SetDirty(point); EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        SceneView.RepaintAll();
    }
    private void BeginPick(PickMode mode) { proposals.Clear(); pick = mode; summary = ""; SceneView.RepaintAll(); }
    private void SceneGUI(SceneView view)
    {
        if (director == null || EditorApplication.isPlayingOrWillChangePlaymode) return;
        foreach (var p in proposals)
        {
            Handles.color = p.navigable ? Color.green : Color.yellow;
            Handles.DrawWireDisc(p.position, Vector3.up, 0.25f);
            Handles.Label(p.position + Vector3.up * 0.35f, p.title);
            if (p.existing != null) Handles.DrawDottedLine(p.existing.position, p.position, 4f);
        }
        if (pick == PickMode.None) return;
        var e = Event.current;
        if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape) { pick = PickMode.None; e.Use(); Repaint(); view.Repaint(); return; }
        if (e.alt) return;
        if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(GUIUtility.GetControlID(FocusType.Passive));
        Ray ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
        var steps = Data.FindProperty("steps");
        if (steps.arraySize == 0) return;
        var step = steps.GetArrayElementAtIndex(Mathf.Clamp(selectedStep - 1, 0, steps.arraySize - 1));
        var settings = Settings(step);
        var hits = Physics.RaycastAll(ray, 10000f, settings.groundLayers, QueryTriggerInteraction.Ignore);
        Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
        bool found = false; Vector3 position = Vector3.zero;
        foreach (var hit in hits)
        {
            if (hit.collider.gameObject.scene != director.gameObject.scene || hit.normal.y < 0.55f ||
                hit.collider.GetComponentInParent<TownNPC>() != null || hit.collider.GetComponentInParent<StoryNPCActor>() != null ||
                hit.collider.GetComponentInParent<PersistentPlayerRig>() != null || hit.collider.GetComponentInParent<PlayerWalk>() != null) continue;
            position = hit.point; found = true; break;
        }
        if (found)
        {
            Handles.color = Color.cyan; Handles.DrawWireDisc(position, Vector3.up, 0.25f);
            Handles.Label(position + Vector3.up * 0.25f, "Klik: " + pick);
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (pick == PickMode.Center) { center = position; pick = PickMode.None; }
                else { WritePoint(selectedStep - 1, pick, position); if (pick != PickMode.Via) pick = PickMode.None; }
                e.Use(); Repaint();
            }
        }
        if (e.type == EventType.MouseMove) view.Repaint();
    }
}

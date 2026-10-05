using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;



[CustomEditor(typeof(StoryCutsceneDirector))]
public sealed class StoryCutsceneDirectorEditor : Editor
{
    private int stepNumber = 1;
    private string notesJson;
    private CutsceneScriptCatalog notesCatalog;
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Aktor mulai dari posisi sekarang. Opsional: Arrival Teleport Point memindahkan NPC saat step dimulai, tanpa mengubah tempat pulangnya. Route Points = titik lewat. Destination = tempat berhenti. Wren/Corin otomatis memakai anggota party setelah konfirmasi berangkat.", MessageType.Info);
        DrawTriggerNotes();
        if (GUILayout.Button("Atur Titik Otomatis / Klik Lantai")) CutscenePointLayoutWindow.OpenFor((StoryCutsceneDirector)target);
        if (GUILayout.Button("Pakai NPC di Tempatnya (Tanpa NavMesh)")) SimpleCutsceneSetup.Apply((StoryCutsceneDirector)target);
        if (GUILayout.Button("Siapkan / Bake Navigasi Cutscene")) CutsceneNavigationWindow.Open();
        stepNumber = EditorGUILayout.IntField("Nomor step rute", stepNumber);
        if (GUILayout.Button("Tambah Titik Lewat untuk Step Ini")) AddVia();
        if (GUILayout.Button("Buat Trigger Area untuk Cutscene Ini")) CreateArea();
        DrawDefaultInspector();
    }
    private void DrawTriggerNotes()
    {
        var asset = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Story/NoctisAlba_Cutscenes.json");
        if (asset == null) return;
        if (notesJson != asset.text)
        {
            notesJson = asset.text;
            try { notesCatalog = JsonUtility.FromJson<CutsceneScriptCatalog>(notesJson); }
            catch (System.Exception) { notesCatalog = null; }
        }
        if (notesCatalog == null || notesCatalog.cutscenes == null) return;
        string id = ((StoryCutsceneDirector)target).CutsceneId;
        foreach (var entry in notesCatalog.cutscenes)
        {
            if (entry == null || entry.id != id || string.IsNullOrWhiteSpace(entry.triggerNotes)) continue;
            EditorGUILayout.LabelField("Catatan Pemasangan Trigger", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(entry.triggerNotes, MessageType.Info);
            EditorGUILayout.LabelField("Panduan ini tidak otomatis memasang event atau mengubah pengaturan director.", EditorStyles.wordWrappedMiniLabel);
            break;
        }
    }
    private void CreateArea()
    {
        var director = (StoryCutsceneDirector)target;
        var go = new GameObject("Trigger_" + director.CutsceneId);
        Undo.RegisterCreatedObjectUndo(go, "Trigger cutscene");
        go.transform.SetParent(director.transform, false);
        var trigger = Undo.AddComponent<CutsceneAreaTrigger>(go);
        trigger.director = director;
        go.GetComponent<BoxCollider>().size = new Vector3(3f, 2f, 3f);
        go.GetComponent<BoxCollider>().center = Vector3.up;
        EditorSceneManager.MarkSceneDirty(go.scene);
        Selection.activeGameObject = go;
    }
    private void AddVia()
    {
        serializedObject.Update(); var steps = serializedObject.FindProperty("steps");
        if (stepNumber < 1 || stepNumber > steps.arraySize) { Debug.LogWarning("Nomor step tidak tersedia.", target); return; }
        var step = steps.GetArrayElementAtIndex(stepNumber - 1); var points = step.FindPropertyRelative("routePoints");
        var director = (StoryCutsceneDirector)target; Transform root = director.transform.Find("Routes");
        if (root == null) { var go = new GameObject("Routes"); Undo.RegisterCreatedObjectUndo(go, "Rute cutscene"); go.transform.SetParent(director.transform, false); root = go.transform; }
        var point = new GameObject("Step_" + stepNumber.ToString("00") + "_Via_" + (points.arraySize + 1).ToString("00"));
        Undo.RegisterCreatedObjectUndo(point, "Rute cutscene"); point.transform.SetParent(root, false);
        point.transform.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : root.position;
        var marker = Undo.AddComponent<CutsceneWaypoint>(point); marker.pointRole = CutscenePointRole.Via; marker.actor = (StoryCutsceneActorSlot)step.FindPropertyRelative("actor").enumValueIndex; marker.stepNumber = stepNumber; marker.cutsceneId = director.CutsceneId; marker.label = "Lewat " + (points.arraySize + 1);
        points.arraySize++; points.GetArrayElementAtIndex(points.arraySize - 1).objectReferenceValue = point.transform;
        serializedObject.ApplyModifiedProperties(); EditorSceneManager.MarkSceneDirty(director.gameObject.scene); Selection.activeGameObject = point;
    }
    private void OnSceneGUI()
    {
        serializedObject.Update(); var steps = serializedObject.FindProperty("steps");
        for (int i = 0; i < steps.arraySize; i++)
        {
            var step = steps.GetArrayElementAtIndex(i); var via = step.FindPropertyRelative("routePoints");
            Transform previous = step.FindPropertyRelative("arrivalTeleportPoint").objectReferenceValue as Transform;
            if (previous != null)
            {
                Handles.color = Color.magenta;
                Handles.DrawWireDisc(previous.position, Vector3.up, 0.3f);
                Handles.Label(previous.position + Vector3.up * .5f, "Step " + (i + 1) + " / Teleport Kedatangan");
            }
            Handles.color = Color.cyan;
            for (int j = 0; j <= via.arraySize; j++)
            {
                var point = (j == via.arraySize ? step.FindPropertyRelative("destinationPoint") : via.GetArrayElementAtIndex(j)).objectReferenceValue as Transform;
                if (point == null) continue;
                if (previous != null) Handles.DrawDottedLine(previous.position, point.position, 4f);
                Handles.Label(point.position + Vector3.up * .5f, "Step " + (i + 1) + " / " + (j == via.arraySize ? "Tujuan" : "Lewat " + (j + 1)));
                previous = point;
            }
        }
    }
}

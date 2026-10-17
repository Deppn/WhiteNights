using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Pemasang alur Village Day -> Forest -> Dungeon -> pulang -> tidur.
/// Objek dibuat di titik yang dipilih (atau tengah Scene view); geser
/// sendiri ke tempat yang tepat setelahnya.
/// </summary>
public sealed class ExpeditionSetupWindow : EditorWindow
{
    private const string VillageScene = "Village Day";
    private const string ForestScene = "Forest";

    private string dungeonScene = "Dungeon 1.1";
    private Vector2 scroll;

    [MenuItem("Tools/Expedition/Setup")]
    private static void Open()
    {
        GetWindow<ExpeditionSetupWindow>("Expedition Setup");
    }

    private void OnGUI()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        EditorGUILayout.HelpBox(
            "Alur harian: bicara dengan Wren -> Prepare to leave -> Confirm -> Forest " +
            "(api unggun: save + atur item) -> Dungeon (sentuh objek tujuan) -> " +
            "kembali lewat Forest -> Village Day mode terbatas -> tidur di kasur -> hari berikutnya.\n\n" +
            "Objek dibuat di objek yang sedang dipilih, atau di tengah Scene view bila tidak ada yang dipilih.",
            MessageType.Info
        );

        dungeonScene = EditorGUILayout.TextField("Nama scene Dungeon", dungeonScene);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Build Settings", EditorStyles.boldLabel);

        if (GUILayout.Button("Masukkan Village Day, Forest, dan Dungeon ke Build Settings"))
        {
            AddScenesToBuild(VillageScene, ForestScene, dungeonScene);
        }

        string active = EditorSceneManager.GetActiveScene().name;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Scene aktif: " + active, EditorStyles.boldLabel);

        DrawVillage(active == VillageScene);
        DrawForest(active == ForestScene);
        DrawDungeon(active == dungeonScene);

        EditorGUILayout.EndScrollView();
    }

    private void DrawVillage(bool isActive)
    {
        using (new EditorGUI.DisabledScope(!isActive))
        {
            EditorGUILayout.LabelField(VillageScene, EditorStyles.miniBoldLabel);

            if (GUILayout.Button("Arahkan Prepare to leave ke Forest"))
            {
                PointDepartureToForest();
            }

            if (GUILayout.Button("Spawn: Village_FromForest (tiba dari Forest)"))
            {
                CreateSpawn("Village_FromForest");
            }

            if (GUILayout.Button("Kasur (SleepInteraction)"))
            {
                AttachOrCreate<SleepInteraction>("Bed_Sleep");
            }

            if (GUILayout.Button("Spawn: Home_Morning (bangun pagi)"))
            {
                CreateSpawn("Home_Morning");
            }
        }
    }

    private void DrawForest(bool isActive)
    {
        using (new EditorGUI.DisabledScope(!isActive))
        {
            EditorGUILayout.LabelField(ForestScene, EditorStyles.miniBoldLabel);

            if (GUILayout.Button("Spawn: Forest_FromVillage (tiba dari desa)"))
            {
                CreateSpawn("Forest_FromVillage");
            }

            if (GUILayout.Button("Spawn: Forest_FromDungeon (keluar dari dungeon)"))
            {
                CreateSpawn("Forest_FromDungeon");
            }

            if (GUILayout.Button("Api unggun (CampfireRestPoint)"))
            {
                AttachOrCreate<CampfireRestPoint>("Campfire_Rest");
            }

            if (GUILayout.Button("Portal ke Dungeon"))
            {
                CreatePortal("Portal_ToDungeon", dungeonScene, "Dungeon_FromForest", false, false);
            }

            if (GUILayout.Button("Portal pulang ke desa (terkunci sampai tujuan dungeon)"))
            {
                CreatePortal("Portal_ToVillage", VillageScene, "Village_FromForest", true, true);
            }
        }
    }

    private void DrawDungeon(bool isActive)
    {
        using (new EditorGUI.DisabledScope(!isActive))
        {
            EditorGUILayout.LabelField(dungeonScene + " (buat scene-nya dulu)", EditorStyles.miniBoldLabel);

            if (GUILayout.Button("Spawn: Dungeon_FromForest (pintu masuk)"))
            {
                CreateSpawn("Dungeon_FromForest");
            }

            if (GUILayout.Button("Objek tujuan (ExpeditionGoal)"))
            {
                AttachOrCreate<ExpeditionGoal>("Expedition_Goal");
            }

            if (GUILayout.Button("Portal kembali ke Forest"))
            {
                CreatePortal("Portal_ToForest", ForestScene, "Forest_FromDungeon", false, false);
            }
        }
    }

    private static void AddScenesToBuild(params string[] names)
    {
        var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        var added = new List<string>();
        var missing = new List<string>();

        foreach (string name in names)
        {
            string path = FindScenePath(name);

            if (path == null)
            {
                missing.Add(name);
                continue;
            }

            int index = scenes.FindIndex(s => s.path == path);

            if (index >= 0)
            {
                if (!scenes[index].enabled)
                {
                    scenes[index] = new EditorBuildSettingsScene(path, true);
                    added.Add(name);
                }

                continue;
            }

            scenes.Add(new EditorBuildSettingsScene(path, true));
            added.Add(name);
        }

        EditorBuildSettings.scenes = scenes.ToArray();

        Debug.Log(
            "[Expedition Setup] Ditambahkan ke Build Settings: " +
            (added.Count > 0 ? string.Join(", ", added) : "(tidak ada, sudah lengkap)") +
            (missing.Count > 0 ? ". Belum ada scene bernama: " + string.Join(", ", missing) : ".")
        );
    }

    private static string FindScenePath(string sceneName)
    {
        foreach (string guid in AssetDatabase.FindAssets("t:Scene " + sceneName))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (Path.GetFileNameWithoutExtension(path) == sceneName)
            {
                return path;
            }
        }

        return null;
    }

    private static void PointDepartureToForest()
    {
        var departures = Object.FindObjectsByType<PartyDepartureInteraction>(FindObjectsInactive.Include);

        if (departures.Length == 0)
        {
            Debug.LogWarning(
                "[Expedition Setup] PartyDepartureInteraction belum ada di scene ini. " +
                "Bangun dulu lewat Tools/Party/Party Builder."
            );
            return;
        }

        foreach (var departure in departures)
        {
            Undo.RecordObject(departure, "Arahkan keberangkatan ke Forest");
            departure.destinationScene = ForestScene;
            departure.destinationSpawnId = "Forest_FromVillage";
            EditorUtility.SetDirty(departure);
        }

        MarkDirty();
        Debug.Log(
            "[Expedition Setup] Prepare to leave sekarang langsung ke Forest. " +
            "Pastikan On Confirmed tidak juga memanggil ScenePortal, supaya tidak pindah dua kali."
        );
    }

    private static void CreateSpawn(string spawnId)
    {
        var go = new GameObject("Spawn_" + spawnId);
        Undo.RegisterCreatedObjectUndo(go, "Buat spawn point");
        go.transform.position = PlacementPoint();

        var spawn = go.AddComponent<SceneSpawnPoint>();
        var serialized = new SerializedObject(spawn);
        serialized.FindProperty("spawnId").stringValue = spawnId;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Finish(go);
    }

    private static void CreatePortal(
        string name,
        string targetScene,
        string targetSpawn,
        bool requireGoal,
        bool returnHome
    )
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Buat portal");
        go.transform.position = PlacementPoint() + Vector3.up;

        var portal = go.AddComponent<ScenePortal>();
        go.GetComponent<BoxCollider>().size = new Vector3(3f, 2f, 1f);

        var serialized = new SerializedObject(portal);
        serialized.FindProperty("targetSceneName").stringValue = targetScene;
        serialized.FindProperty("targetSpawnId").stringValue = targetSpawn;
        serialized.FindProperty("requireExpeditionGoal").boolValue = requireGoal;
        serialized.FindProperty("returnHomeOnUse").boolValue = returnHome;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        Finish(go);
    }

    /// <summary>
    /// Bila ada objek terpilih (mis. campfire_lit atau model kasur), komponen
    /// ditambahkan ke objek itu. Bila tidak, dibuat objek kosong baru.
    /// </summary>
    private static void AttachOrCreate<T>(string name) where T : Component
    {
        GameObject selected = Selection.activeGameObject;

        if (selected != null && selected.scene.IsValid())
        {
            if (selected.GetComponent<T>() == null)
            {
                Undo.AddComponent<T>(selected);
            }

            Finish(selected);
            return;
        }

        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Buat " + name);
        go.transform.position = PlacementPoint();
        go.AddComponent<T>();
        Finish(go);
    }

    private static Vector3 PlacementPoint()
    {
        if (Selection.activeTransform != null && Selection.activeGameObject.scene.IsValid())
        {
            return Selection.activeTransform.position;
        }

        SceneView view = SceneView.lastActiveSceneView;
        Vector3 point = view != null ? view.pivot : Vector3.zero;

        // Drop onto the ground under the Scene view centre.
        if (Physics.Raycast(point + Vector3.up * 50f, Vector3.down, out RaycastHit hit, 200f, ~0, QueryTriggerInteraction.Ignore))
        {
            point = hit.point;
        }

        return point;
    }

    private static void Finish(GameObject go)
    {
        Selection.activeGameObject = go;
        EditorGUIUtility.PingObject(go);
        MarkDirty();
    }

    private static void MarkDirty()
    {
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }
}

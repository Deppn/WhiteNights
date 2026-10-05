using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Jendela untuk membangun satu cutscene sekaligus di scene yang sedang
/// terbuka. Naskah dibaca dari file JSON, lalu tool membuat root cutscene,
/// StoryCutsceneDirector yang sudah terisi dialog, dan titik-titik waypoint
/// yang tinggal digeser di Scene view.
/// </summary>
public sealed class CutsceneBuilderWindow : EditorWindow
{
    private const string DefaultCatalogPath =
        "Assets/Story/NoctisAlba_Cutscenes.json";

    private const string CatalogPrefKey =
        "NoctisAlba.CutsceneBuilder.CatalogPath";

    private TextAsset catalogAsset;
    private CutsceneScriptCatalog catalog;
    private string loadError;

    private string search = string.Empty;
    private Vector2 scroll;
    private readonly HashSet<string> expandedNights =
        new HashSet<string>();

    private float pointSpacing = 1.5f;
    private bool placePointsAtSceneViewPivot = true;
    private bool selectRootAfterBuild = true;

    [MenuItem("Tools/Cutscene/Cutscene Builder")]
    public static void Open()
    {
        CutsceneBuilderWindow window =
            GetWindow<CutsceneBuilderWindow>("Cutscene Builder");

        window.minSize = new Vector2(420f, 480f);
        window.Show();
    }

    private void OnEnable()
    {
        string path = EditorPrefs.GetString(
            CatalogPrefKey,
            DefaultCatalogPath
        );

        catalogAsset =
            AssetDatabase.LoadAssetAtPath<TextAsset>(path);

        if (catalogAsset == null)
        {
            catalogAsset =
                AssetDatabase.LoadAssetAtPath<TextAsset>(
                    DefaultCatalogPath
                );
        }

        LoadCatalog();
    }

    private void OnGUI()
    {
        DrawHeader();

        if (catalog == null || catalog.cutscenes == null)
        {
            EditorGUILayout.HelpBox(
                string.IsNullOrEmpty(loadError)
                    ? "Naskah JSON belum dimuat."
                    : loadError,
                MessageType.Warning
            );

            return;
        }

        DrawSettings();
        DrawList();
    }

    private void DrawHeader()
    {
        EditorGUILayout.Space(4f);

        EditorGUI.BeginChangeCheck();

        catalogAsset = (TextAsset)EditorGUILayout.ObjectField(
            "Naskah (JSON)",
            catalogAsset,
            typeof(TextAsset),
            false
        );

        if (EditorGUI.EndChangeCheck())
        {
            if (catalogAsset != null)
            {
                EditorPrefs.SetString(
                    CatalogPrefKey,
                    AssetDatabase.GetAssetPath(catalogAsset)
                );
            }

            LoadCatalog();
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Muat Ulang", GUILayout.Width(100f)))
            {
                LoadCatalog();
            }

            if (GUILayout.Button("Buka File JSON", GUILayout.Width(120f)))
            {
                if (catalogAsset != null)
                {
                    AssetDatabase.OpenAsset(catalogAsset);
                }
            }

            GUILayout.FlexibleSpace();

            EditorGUILayout.LabelField(
                "Scene: " +
                EditorSceneManager.GetActiveScene().name,
                EditorStyles.miniLabel
            );
        }

        EditorGUILayout.Space(2f);
    }

    private void DrawSettings()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            search = EditorGUILayout.TextField("Cari", search);

            placePointsAtSceneViewPivot = EditorGUILayout.Toggle(
                new GUIContent(
                    "Titik di Tengah View",
                    "ON: titik dibuat di tengah Scene view supaya " +
                    "langsung terlihat. OFF: titik dibuat di posisi 0,0,0."
                ),
                placePointsAtSceneViewPivot
            );

            pointSpacing = EditorGUILayout.Slider(
                "Jarak Antar Titik",
                pointSpacing,
                0.5f,
                5f
            );

            selectRootAfterBuild = EditorGUILayout.Toggle(
                "Pilih Root Setelah Dibuat",
                selectRootAfterBuild
            );
        }

        EditorGUILayout.Space(2f);
    }

    private void DrawList()
    {
        scroll = EditorGUILayout.BeginScrollView(scroll);

        string currentNight = null;
        bool nightVisible = true;

        for (int i = 0; i < catalog.cutscenes.Length; i++)
        {
            CutsceneScriptEntry entry = catalog.cutscenes[i];

            if (entry == null || string.IsNullOrEmpty(entry.id))
            {
                continue;
            }

            if (!MatchesSearch(entry))
            {
                continue;
            }

            string night = string.IsNullOrEmpty(entry.night)
                ? "Lainnya"
                : entry.night;

            if (night != currentNight)
            {
                currentNight = night;

                bool expanded = expandedNights.Contains(night);

                bool nowExpanded = EditorGUILayout.Foldout(
                    expanded,
                    night,
                    true,
                    EditorStyles.foldoutHeader
                );

                if (nowExpanded != expanded)
                {
                    if (nowExpanded)
                    {
                        expandedNights.Add(night);
                    }
                    else
                    {
                        expandedNights.Remove(night);
                    }
                }

                nightVisible = nowExpanded;
            }

            if (!nightVisible)
            {
                continue;
            }

            DrawEntry(entry);
        }

        EditorGUILayout.EndScrollView();
    }

    private void DrawEntry(CutsceneScriptEntry entry)
    {
        GameObject existing = FindRoot(entry.id);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(
                    entry.id,
                    EditorStyles.boldLabel,
                    GUILayout.Width(170f)
                );

                EditorGUILayout.LabelField(
                    entry.title,
                    EditorStyles.label
                );
            }

            int stepCount =
                entry.steps != null ? entry.steps.Length : 0;

            EditorGUILayout.LabelField(
                "Scene " + entry.scene +
                "  |  " + stepCount + " step" +
                "  |  " + entry.trigger,
                EditorStyles.miniLabel
            );

            if (!string.IsNullOrEmpty(entry.summary))
            {
                EditorGUILayout.LabelField(
                    entry.summary,
                    EditorStyles.wordWrappedMiniLabel
                );
            }

            if (!string.IsNullOrWhiteSpace(entry.triggerNotes))
                EditorGUILayout.HelpBox(entry.triggerNotes, MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (existing == null)
                {
                    if (GUILayout.Button("Bangun di Scene Ini"))
                    {
                        Build(entry);
                    }
                }
                else
                {
                    if (GUILayout.Button("Pilih"))
                    {
                        Selection.activeGameObject = existing;
                        EditorGUIUtility.PingObject(existing);
                    }

                    if (GUILayout.Button("Perbarui Dialog"))
                    {
                        RefreshDialogue(entry, existing);
                    }

                    if (GUILayout.Button("Atur Rute"))
                    {
                        CutscenePointLayoutWindow.OpenFor(existing.GetComponent<StoryCutsceneDirector>());
                        Selection.activeGameObject = existing;
                    }
                    if (GUILayout.Button("Sinkronkan Waypoint"))
                    {
                        SyncWaypoints(existing);
                    }
                }
            }

            if (existing != null)
            {
                if (GUILayout.Button("Atur Titik Otomatis / Klik Lantai"))
                    CutscenePointLayoutWindow.OpenFor(existing.GetComponent<StoryCutsceneDirector>());
                EditorGUILayout.LabelField(
                    "Sudah ada di scene ini.",
                    EditorStyles.miniLabel
                );
            }
        }
    }

    private bool MatchesSearch(CutsceneScriptEntry entry)
    {
        if (string.IsNullOrWhiteSpace(search))
        {
            return true;
        }

        string needle = search.ToLowerInvariant();

        return
            (entry.id != null &&
                entry.id.ToLowerInvariant().Contains(needle)) ||
            (entry.title != null &&
                entry.title.ToLowerInvariant().Contains(needle)) ||
            (entry.scene != null &&
                entry.scene.ToLowerInvariant().Contains(needle)) ||
            (entry.night != null &&
                entry.night.ToLowerInvariant().Contains(needle));
    }

    private void LoadCatalog()
    {
        catalog = null;
        loadError = null;

        if (catalogAsset == null)
        {
            loadError =
                "File naskah belum dipilih. Default: " +
                DefaultCatalogPath;

            return;
        }

        try
        {
            catalog = JsonUtility.FromJson<CutsceneScriptCatalog>(
                catalogAsset.text
            );
        }
        catch (System.Exception exception)
        {
            loadError = "JSON gagal dibaca: " + exception.Message;
            return;
        }

        if (catalog == null || catalog.cutscenes == null)
        {
            loadError =
                "JSON terbaca tetapi tidak berisi daftar cutscenes.";

            return;
        }

        for (int i = 0; i < catalog.cutscenes.Length; i++)
        {
            CutsceneScriptEntry entry = catalog.cutscenes[i];

            if (entry == null || string.IsNullOrEmpty(entry.night))
            {
                continue;
            }

            expandedNights.Add(entry.night);
        }
    }

    private static string RootName(string cutsceneId)
    {
        return "Cutscene_" + cutsceneId;
    }

    private static GameObject FindRoot(string cutsceneId)
    {
        string wanted = RootName(cutsceneId);

        StoryCutsceneDirector[] directors =
            Object.FindObjectsByType<StoryCutsceneDirector>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < directors.Length; i++)
        {
            if (directors[i].gameObject.name == wanted)
            {
                return directors[i].gameObject;
            }
        }

        return null;
    }

    private Vector3 BasePosition()
    {
        if (!placePointsAtSceneViewPivot)
        {
            return Vector3.zero;
        }

        SceneView view = SceneView.lastActiveSceneView;

        return view != null ? view.pivot : Vector3.zero;
    }

    private void Build(CutsceneScriptEntry entry)
    {
        GameObject root = new GameObject(RootName(entry.id));

        Undo.RegisterCreatedObjectUndo(root, "Bangun Cutscene");

        root.transform.position = BasePosition();

        GameObject pointsRoot = new GameObject("Points");
        Undo.RegisterCreatedObjectUndo(pointsRoot, "Bangun Cutscene");
        pointsRoot.transform.SetParent(root.transform, false);

        GameObject cameraRoot = new GameObject("CameraFocus");
        Undo.RegisterCreatedObjectUndo(cameraRoot, "Bangun Cutscene");
        cameraRoot.transform.SetParent(root.transform, false);

        StoryCutsceneDirector director =
            Undo.AddComponent<StoryCutsceneDirector>(root);

        SerializedObject serialized = new SerializedObject(director);

        serialized.FindProperty("cutsceneId").stringValue = entry.id;
        var requirements = serialized.FindProperty("requiredCutsceneIds");
        requirements.arraySize = entry.requiredCutsceneIds != null ? entry.requiredCutsceneIds.Length : 0;
        for (int i = 0; i < requirements.arraySize; i++) requirements.GetArrayElementAtIndex(i).stringValue = entry.requiredCutsceneIds[i];
        if (entry.id.StartsWith("N1_"))
        {
            serialized.FindProperty("playAtOrAfterStoryStage").intValue = 0;
            serialized.FindProperty("doNotPlayAtOrAfterStoryStage").intValue = 1;
        }


        serialized
            .FindProperty("playAutomaticallyOnSceneStart")
            .boolValue = entry.autoPlay;

        if (entry.storyStageAfter >= 0)
        {
            serialized
                .FindProperty("setStoryStageWhenFinished")
                .boolValue = true;

            serialized
                .FindProperty("storyStageAfterCutscene")
                .intValue = entry.storyStageAfter;
        }

        AutoAssignSceneReferences(serialized);

        SerializedProperty stepsProperty =
            serialized.FindProperty("steps");

        stepsProperty.arraySize = 0;

        int stepCount =
            entry.steps != null ? entry.steps.Length : 0;

        int pointIndex = 0;
        int cameraIndex = 0;

        for (int i = 0; i < stepCount; i++)
        {
            CutsceneScriptStep source = entry.steps[i];

            if (source == null)
            {
                continue;
            }

            stepsProperty.arraySize++;

            SerializedProperty step =
                stepsProperty.GetArrayElementAtIndex(
                    stepsProperty.arraySize - 1
                );

            Transform point = null;

            if (!string.IsNullOrWhiteSpace(source.point))
            {
                point = CreateWaypoint(
                    pointsRoot.transform,
                    entry.id,
                    i + 1,
                    source,
                    pointIndex
                );

                pointIndex++;
            }

            Transform cameraPoint = null;

            if (!string.IsNullOrWhiteSpace(source.camera))
            {
                cameraPoint = CreateCameraFocus(
                    cameraRoot.transform,
                    i + 1,
                    source,
                    cameraIndex
                );

                cameraIndex++;
            }

            FillStep(step, source, i + 1, point, cameraPoint);
        }

        serialized.ApplyModifiedPropertiesWithoutUndo();


        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene()
        );

        if (selectRootAfterBuild)
        {
            Selection.activeGameObject = root;
            EditorGUIUtility.PingObject(root);
        }

        Debug.Log(
            "[Cutscene Builder] " + entry.id + " dibuat dengan " +
            stepCount + " step dan " + pointIndex + " titik.",
            root
        );
    }

    /// <summary>
    /// Mengisi referensi yang biasanya sama untuk semua cutscene di satu
    /// scene, yaitu kotak dialog dan kedua NPC teman, supaya tidak perlu
    /// diseret satu per satu.
    /// </summary>
    private static void AutoAssignSceneReferences(
        SerializedObject serialized
    )
    {
        CutsceneSubtitlePresenter presenter =
            Object.FindAnyObjectByType<CutsceneSubtitlePresenter>(
                FindObjectsInactive.Include
            );

        if (presenter != null)
        {
            serialized
                .FindProperty("dialoguePresenter")
                .objectReferenceValue = presenter;
        }

        StoryNPCActor[] actors =
            Object.FindObjectsByType<StoryNPCActor>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        StoryNPCActor female = null;
        StoryNPCActor male = null;

        for (int i = 0; i < actors.Length; i++)
        {
            string name = actors[i].name.ToLowerInvariant();

            if (
                female == null &&
                (name.Contains("wren") || name.Contains("female"))
            )
            {
                female = actors[i];
                continue;
            }

            if (
                male == null &&
                !name.Contains("female") &&
                (name.Contains("corin") || name.Contains("male"))
            )
            {
                male = actors[i];
            }
        }

        if (female != null)
        {
            serialized
                .FindProperty("femaleFriend")
                .objectReferenceValue = female;
        }

        if (male != null)
        {
            serialized
                .FindProperty("maleFriend")
                .objectReferenceValue = male;
        }
    }

    private Transform CreateWaypoint(
        Transform parent,
        string cutsceneId,
        int stepNumber,
        CutsceneScriptStep source,
        int pointIndex
    )
    {
        string safeName =
            stepNumber.ToString("00") + "_" + source.point;

        GameObject point = new GameObject(safeName);

        Undo.RegisterCreatedObjectUndo(point, "Bangun Cutscene");

        point.transform.SetParent(parent, false);

        point.transform.localPosition = new Vector3(
            pointIndex * pointSpacing,
            0f,
            0f
        );

        CutsceneWaypoint waypoint =
            point.AddComponent<CutsceneWaypoint>();

        waypoint.cutsceneId = cutsceneId;
        waypoint.stepNumber = stepNumber;
        waypoint.label = source.point;
        waypoint.actor = ParseActor(source.actor);
        waypoint.facing = ParseLook(source.look);
        waypoint.run = source.run;

        return point.transform;
    }

    private Transform CreateCameraFocus(
        Transform parent,
        int stepNumber,
        CutsceneScriptStep source,
        int cameraIndex
    )
    {
        GameObject focus = new GameObject(
            "Cam" + stepNumber.ToString("00") + "_" + source.camera
        );

        Undo.RegisterCreatedObjectUndo(focus, "Bangun Cutscene");

        focus.transform.SetParent(parent, false);

        focus.transform.localPosition = new Vector3(
            cameraIndex * pointSpacing,
            0f,
            pointSpacing
        );

        return focus.transform;
    }

    private static void FillStep(
        SerializedProperty step,
        CutsceneScriptStep source,
        int stepNumber,
        Transform point,
        Transform cameraPoint
    )
    {
        step.FindPropertyRelative("stepName").stringValue =
            BuildStepName(source, stepNumber);

        step.FindPropertyRelative("actor").enumValueIndex =
            (int)ParseActor(source.actor);

        step.FindPropertyRelative("actorOverride").objectReferenceValue = null;
        step.FindPropertyRelative("arrivalTeleportPoint").objectReferenceValue = null;
        step.FindPropertyRelative("lookAtTarget").objectReferenceValue = null;
        step.FindPropertyRelative("routePoints").arraySize = 0;
        step.FindPropertyRelative("onStepReached").FindPropertyRelative("m_PersistentCalls.m_Calls").arraySize = 0;
        step.FindPropertyRelative("npcId").stringValue = ParseActor(source.actor) == StoryCutsceneActorSlot.SceneNPC
            ? ResolveNpcId(source.speaker) : string.Empty;
        step.FindPropertyRelative("visibility").enumValueIndex =
            (int)source.visibility;

        step.FindPropertyRelative("destinationPoint")
            .objectReferenceValue = point;

        step.FindPropertyRelative("run").boolValue = source.run;

        step.FindPropertyRelative("lookDirection").enumValueIndex =
            (int)ParseLook(source.look);

        step.FindPropertyRelative("animationTriggerOnArrival")
            .stringValue = source.anim ?? string.Empty;

        step.FindPropertyRelative("cameraFocus")
            .objectReferenceValue = cameraPoint;

        step.FindPropertyRelative("returnCameraToPlayer")
            .boolValue = source.cameraBack;

        step.FindPropertyRelative("cameraSide").enumValueIndex =
            (int)ParseCameraSide(source.side);

        step.FindPropertyRelative("cameraInstant").boolValue = false;

        step.FindPropertyRelative("waitForCameraSeconds")
            .floatValue = source.cameraWait;

        step.FindPropertyRelative("sfxOnStep")
            .objectReferenceValue = null;

        step.FindPropertyRelative("sfxVolume").floatValue = 1f;

        step.FindPropertyRelative("sfxAtActorPosition")
            .boolValue = false;

        step.FindPropertyRelative("waitBeforeStep").floatValue = 0f;

        step.FindPropertyRelative("speaker").stringValue =
            source.speaker ?? string.Empty;

        step.FindPropertyRelative("dialogue").stringValue =
            source.dialogue ?? string.Empty;

        step.FindPropertyRelative("waitAfterStep").floatValue =
            source.wait > 0f ? source.wait : 0.15f;
    }

    private static string BuildStepName(
        CutsceneScriptStep source,
        int stepNumber
    )
    {
        string label = !string.IsNullOrWhiteSpace(source.note)
            ? source.note
            : !string.IsNullOrWhiteSpace(source.speaker)
                ? source.speaker
                : "Step";

        string name = stepNumber.ToString("00") + ". " + label;

        if (!string.IsNullOrWhiteSpace(source.sfx))
        {
            name += "  [SFX: " + source.sfx + "]";
        }

        if (!string.IsNullOrWhiteSpace(source.evt))
        {
            name += "  [EVENT: " + source.evt + "]";
        }

        if (!string.IsNullOrWhiteSpace(source.camera))
        {
            name += "  [KAMERA: " + source.camera + "]";
        }

        if (!string.IsNullOrWhiteSpace(source.side))
        {
            name += "  [SISI: " + source.side + "]";
        }

        return name;
    }

    private void RefreshDialogue(
        CutsceneScriptEntry entry,
        GameObject root
    )
    {
        StoryCutsceneDirector director =
            root.GetComponent<StoryCutsceneDirector>();

        if (director == null)
        {
            Debug.LogError(
                "[Cutscene Builder] Root " + root.name +
                " tidak punya StoryCutsceneDirector.",
                root
            );

            return;
        }

        SerializedObject serialized = new SerializedObject(director);

        SerializedProperty stepsProperty =
            serialized.FindProperty("steps");

        int stepCount =
            entry.steps != null ? entry.steps.Length : 0;

        if (stepsProperty.arraySize != stepCount)
        {
            bool proceed = EditorUtility.DisplayDialog(
                "Jumlah step berbeda",
                "Director punya " + stepsProperty.arraySize +
                " step, naskah punya " + stepCount + " step. " +
                "Lanjutkan dan samakan dengan naskah? Titik yang " +
                "sudah dipasang pada step lama tetap dipertahankan " +
                "selama nomor stepnya sama.",
                "Lanjutkan",
                "Batal"
            );

            if (!proceed)
            {
                return;
            }
        }

        Undo.RecordObject(director, "Perbarui Dialog Cutscene");

        int oldCount = stepsProperty.arraySize;
        stepsProperty.arraySize = stepCount;
        for (int i = 0; i < stepCount; i++)
        {
            var source = entry.steps[i];
            if (source == null) continue;
            var step = stepsProperty.GetArrayElementAtIndex(i);
            if (i >= oldCount) FillStep(step, source, i + 1, null, null);
            // Refresh text only. Existing movement, events, sounds and camera setup are authored in the scene.
            step.FindPropertyRelative("stepName").stringValue = BuildStepName(source, i + 1);
            step.FindPropertyRelative("speaker").stringValue = source.speaker ?? string.Empty;
            step.FindPropertyRelative("dialogue").stringValue = source.dialogue ?? string.Empty;
        }

        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene()
        );

        Debug.Log(
            "[Cutscene Builder] Dialog " + entry.id +
            " diperbarui. Titik dan SFX yang sudah dipasang tetap.",
            root
        );
    }

    private void SyncWaypoints(GameObject root)
    {
        StoryCutsceneDirector director =
            root.GetComponent<StoryCutsceneDirector>();

        if (director == null)
        {
            return;
        }

        SerializedObject serialized = new SerializedObject(director);

        SerializedProperty stepsProperty =
            serialized.FindProperty("steps");

        int changed = 0;

        for (int i = 0; i < stepsProperty.arraySize; i++)
        {
            SerializedProperty step =
                stepsProperty.GetArrayElementAtIndex(i);

            Transform point =
                step.FindPropertyRelative("destinationPoint")
                    .objectReferenceValue as Transform;

            if (point == null)
            {
                continue;
            }

            CutsceneWaypoint waypoint =
                point.GetComponent<CutsceneWaypoint>();

            if (waypoint == null)
            {
                continue;
            }

            step.FindPropertyRelative("lookDirection")
                .enumValueIndex = (int)waypoint.facing;

            step.FindPropertyRelative("run").boolValue =
                waypoint.run;

            step.FindPropertyRelative("actor").enumValueIndex =
                (int)waypoint.actor;

            changed++;
        }

        serialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene()
        );

        Debug.Log(
            "[Cutscene Builder] " + changed +
            " step disamakan dengan waypointnya.",
            root
        );
    }

    private static string ResolveNpcId(string speaker)
    {
        foreach (var npc in QuestManager.Catalog.npcs ?? new TownNPCEntry[0])
            if (npc != null && (string.Equals(npc.name, speaker, System.StringComparison.OrdinalIgnoreCase) || string.Equals(npc.id, speaker, System.StringComparison.OrdinalIgnoreCase))) return npc.id;
        return string.Empty;
    }

    private static StoryCutsceneActorSlot ParseActor(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return StoryCutsceneActorSlot.None;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "mc":
            case "ivo":
                return StoryCutsceneActorSlot.MC;

            case "female":
            case "femalefriend":
            case "wren":
                return StoryCutsceneActorSlot.FemaleFriend;

            case "male":
            case "malefriend":
            case "corin":
                return StoryCutsceneActorSlot.MaleFriend;

            case "npc": return StoryCutsceneActorSlot.SceneNPC;
            default:
                return StoryCutsceneActorSlot.None;
        }
    }

    private static CutsceneCameraSide ParseCameraSide(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return CutsceneCameraSide.Keep;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "front":
                return CutsceneCameraSide.Front;

            case "right":
                return CutsceneCameraSide.Right;

            case "back":
                return CutsceneCameraSide.Back;

            case "left":
                return CutsceneCameraSide.Left;

            default:
                return CutsceneCameraSide.Keep;
        }
    }

    private static StoryCutsceneLookDirection ParseLook(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return StoryCutsceneLookDirection.None;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "up":
                return StoryCutsceneLookDirection.Up;

            case "down":
                return StoryCutsceneLookDirection.Down;

            case "left":
                return StoryCutsceneLookDirection.Left;

            case "right":
                return StoryCutsceneLookDirection.Right;

            default:
                return StoryCutsceneLookDirection.None;
        }
    }

    [MenuItem("Tools/Cutscene/Buat Naskah JSON Contoh")]
    private static void CreateSampleCatalog()
    {
        if (File.Exists(DefaultCatalogPath))
        {
            EditorUtility.DisplayDialog(
                "File sudah ada",
                DefaultCatalogPath + " sudah ada, jadi tidak ditimpa.",
                "OK"
            );

            return;
        }

        Directory.CreateDirectory(
            Path.GetDirectoryName(DefaultCatalogPath)
        );

        CutsceneScriptCatalog sample = new CutsceneScriptCatalog
        {
            cutscenes = new[]
            {
                new CutsceneScriptEntry
                {
                    id = "Contoh_01",
                    title = "Contoh cutscene",
                    night = "Contoh",
                    scene = "Village Day",
                    trigger = "Otomatis saat scene dimulai",
                    storyStageAfter = -1,
                    autoPlay = true,
                    summary = "Ganti isi file ini dengan naskah sendiri.",
                    steps = new[]
                    {
                        new CutsceneScriptStep
                        {
                            actor = "MC",
                            point = "Titik pertama",
                            look = "Down",
                            speaker = "Ivo",
                            dialogue = "Contoh dialog.",
                            note = "Ivo jalan ke titik pertama"
                        }
                    }
                }
            }
        };

        File.WriteAllText(
            DefaultCatalogPath,
            JsonUtility.ToJson(sample, true)
        );

        AssetDatabase.Refresh();

        Debug.Log(
            "[Cutscene Builder] Naskah contoh dibuat di " +
            DefaultCatalogPath
        );
    }
}

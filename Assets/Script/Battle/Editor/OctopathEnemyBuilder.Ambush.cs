using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

// Musuh cutscene "jalan ke MC lalu memukul" dan menu untuk menaruh musuh di scene.
public static partial class OctopathEnemyBuilder
{
    const string AmbushPrefab = Root + "/prefabs/Ambush Monster.prefab";
    const string AmbushCutsceneId = "Serang_MC";

    // Ambush Monster
    //   Monster      Roaming Monster (diam, battle saat disentuh)
    //   Cutscene     StoryCutsceneDirector + area pemicu
    //     MC Spot      PlayerMarker di posisi MC (Look At)
    //     MC Approach  PlayerMarker 1,1 m di depan MC (tujuan monster)
    // Cutscene: monster melihat MC ("!") -> lari ke MC -> menerjang -> battle.
    // Prefab dibuat sekali; perubahan isi cutscene di prefab tidak ditimpa.
    static void BuildAmbush(List<string> report)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(AmbushPrefab) != null)
        {
            report.Add("Ambush Monster: sudah ada, tidak diubah");
            return;
        }

        Scene temporary = EditorSceneManager.NewPreviewScene();
        try
        {
            var shell = new GameObject("Ambush Monster");
            SceneManager.MoveGameObjectToScene(shell, temporary);
            PrefabUtility.SaveAsPrefabAsset(shell, AmbushPrefab);
        }
        finally { EditorSceneManager.ClosePreviewScene(temporary); }

        GameObject root = PrefabUtility.LoadPrefabContents(AmbushPrefab);
        try
        {
            var monster = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(RoamingPrefab), root.transform);
            monster.name = "Monster";
            var roaming = monster.GetComponent<RoamingEnemy>();
            roaming.roam = false;
            roaming.battleOnTouch = true;
            StoryNPCActor actor = monster.GetComponent<StoryNPCActor>();

            var cutscene = new GameObject("Cutscene");
            cutscene.transform.SetParent(root.transform, false);
            var area = cutscene.AddComponent<BoxCollider>();
            area.isTrigger = true;
            area.size = new Vector3(9f, 3f, 9f);
            area.center = new Vector3(0f, 1.5f, 0f);
            var body = cutscene.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            var director = cutscene.AddComponent<StoryCutsceneDirector>();
            cutscene.AddComponent<CutsceneAreaTrigger>().director = director;
            roaming.disableWhenCleared = cutscene;

            Transform spot = Marker(cutscene.transform, "MC Spot", null, new Vector3(0f, 0f, -3f));
            Transform approach = Marker(cutscene.transform, "MC Approach", monster.transform, new Vector3(0f, 0f, -1.9f));

            var see = new StoryCutsceneStep
            {
                stepName = "Monster melihat MC",
                actor = StoryCutsceneActorSlot.SceneNPC,
                actorOverride = actor,
                lookAtTarget = spot,
                cameraFocus = monster.transform,
                waitForCameraSeconds = 0.35f,
                onStepReached = new UnityEvent(),
                waitAfterStep = 0.7f,
            };
            UnityEventTools.AddVoidPersistentListener(see.onStepReached, roaming.ShowAlert);

            var strike = new StoryCutsceneStep
            {
                stepName = "Monster menyerang MC",
                actor = StoryCutsceneActorSlot.SceneNPC,
                actorOverride = actor,
                destinationPoint = approach,
                run = true,
                lookAtTarget = spot,
                onStepReached = new UnityEvent(),
                waitAfterStep = 0.6f,
            };
            UnityEventTools.AddVoidPersistentListener(strike.onStepReached, roaming.StrikePlayer);

            var data = new SerializedObject(director);
            data.FindProperty("cutsceneId").stringValue = AmbushCutsceneId;
            data.FindProperty("playAutomaticallyOnSceneStart").boolValue = false;
            data.FindProperty("playOnlyOncePerNewGame").boolValue = true;
            data.ApplyModifiedPropertiesWithoutUndo();

            FieldInfo stepsField = typeof(StoryCutsceneDirector).GetField("steps", BindingFlags.Instance | BindingFlags.NonPublic);
            stepsField.SetValue(director, new List<StoryCutsceneStep> { see, strike });
            FieldInfo finishedField = typeof(StoryCutsceneDirector).GetField("onCutsceneFinished", BindingFlags.Instance | BindingFlags.NonPublic);
            var finished = (UnityEvent)finishedField.GetValue(director);
            if (finished == null)
            {
                finished = new UnityEvent();
                finishedField.SetValue(director, finished);
            }
            UnityEventTools.AddVoidPersistentListener(finished, roaming.StartBattleNow);
            EditorUtility.SetDirty(director);

            PrefabUtility.SaveAsPrefabAsset(root, AmbushPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AmbushPrefab);
        var check = prefab.GetComponentInChildren<StoryCutsceneDirector>();
        var steps = (List<StoryCutsceneStep>)typeof(StoryCutsceneDirector)
            .GetField("steps", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(check);
        if (steps.Count != 2 || steps.Any(s => s.actorOverride == null || s.onStepReached.GetPersistentEventCount() != 1))
            throw new Exception("Cutscene Ambush Monster tidak lengkap");
        report.Add("Ambush Monster: 2 step cutscene (melihat -> menyerang), lalu battle; encounter ikut Roaming Monster");
    }

    static Transform Marker(Transform parent, string name, Transform approacher, Vector3 localPosition)
    {
        var marker = new GameObject(name).AddComponent<PlayerMarker>();
        marker.transform.SetParent(parent, false);
        marker.transform.localPosition = localPosition;
        marker.approacher = approacher;
        return marker.transform;
    }

    // ---------------------------------------------------------------- menu penempatan

    [MenuItem("Tools/Battle/Taruh Musuh Roaming di Scene")]
    static void PlaceRoaming() => PlaceInScene(RoamingPrefab, false);

    [MenuItem("Tools/Battle/Taruh Musuh Cutscene (Serang MC) di Scene")]
    static void PlaceAmbush() => PlaceInScene(AmbushPrefab, true);

    // Ditaruh di tengah Scene view (menapak lantai bila ada collider di bawahnya).
    static void PlaceInScene(string path, bool ambush)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            EditorUtility.DisplayDialog("Prefab belum ada",
                "Jalankan Tools > Battle > Bangun Enemy Octopath (Referensi Video) dulu.", "OK");
            return;
        }

        Scene scene = SceneManager.GetActiveScene();
        SceneView view = SceneView.lastActiveSceneView;
        Vector3 position = view != null ? view.pivot : Vector3.zero;
        if (Physics.Raycast(position + Vector3.up * 20f, Vector3.down, out RaycastHit hit, 60f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            position = hit.point;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.transform.position = position;
        Undo.RegisterCreatedObjectUndo(instance, "Taruh musuh");

        if (ambush)
        {
            // Tiap cutscene butuh ID sendiri karena status "sudah dimainkan" disimpan per ID.
            var data = new SerializedObject(instance.GetComponentInChildren<StoryCutsceneDirector>());
            data.FindProperty("cutsceneId").stringValue =
                scene.name + "_" + AmbushCutsceneId + "_" + Guid.NewGuid().ToString("N").Substring(0, 6);
            data.ApplyModifiedProperties();
        }

        Selection.activeGameObject = instance;
        EditorSceneManager.MarkSceneDirty(scene);
    }
}

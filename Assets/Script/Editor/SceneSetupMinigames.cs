using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = SceneSetupKit;

/// <summary>
/// Pemasangan minigame: salin contoh yang sudah jalan dari scene prototipe
/// (beserta Canvas-nya), buat Lock Picking dari prefab CanvasLockPick, lalu
/// sambungkan gate (terbuka setelah cutscene pengantar) dan event selesai.
/// </summary>
public static class SceneSetupMinigames
{
    public static T CopyMinigame<T>(string sourceSceneName, Scene target, Transform parent, string name, Vector3 approx) where T : MonoBehaviour
    {
        Transform existing = parent.Find(name);
        if (existing != null && existing.GetComponent<T>() != null)
        {
            existing.position = K.Ground(target, approx.x, approx.y, approx.z);
            K.Log.AppendLine(name + ": sudah ada, dipindah ke " + existing.position);
            return existing.GetComponent<T>();
        }

        string path = "Assets/Scenes/" + sourceSceneName + ".unity";
        Scene source = SceneManager.GetSceneByPath(path);
        bool opened = !(source.IsValid() && source.isLoaded);
        if (opened) source = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

        try
        {
            T original = K.All<T>(source).FirstOrDefault();
            if (original == null)
            {
                K.Log.AppendLine(name + ": " + typeof(T).Name + " tidak ada di scene " + sourceSceneName);
                return null;
            }

            var canvasGroup = new SerializedObject(original).FindProperty("minigameCanvasGroup")?.objectReferenceValue as Component;
            // Salin hanya Canvas teratas milik panel ini. Root scene bisa berisi
            // canvas minigame lain (mis. Easter: QTE, Taiko, Touhou, Invader
            // dalam satu root) yang tidak punya pengendali di scene tujuan.
            Canvas ownCanvas = canvasGroup != null ? canvasGroup.GetComponentInParent<Canvas>(true) : null;
            GameObject canvasRoot = ownCanvas != null ? ownCanvas.rootCanvas.gameObject : null;
            GameObject[] sources = canvasRoot != null && !original.transform.IsChildOf(canvasRoot.transform)
                ? new[] { original.gameObject, canvasRoot }
                : new[] { original.gameObject };

            GameObject[] pasted = K.CopyObjects(target, sources);
            T copy = pasted.SelectMany(p => p.GetComponentsInChildren<T>(true)).FirstOrDefault();
            if (copy == null)
            {
                K.Log.AppendLine(name + ": salin gagal");
                return null;
            }

            GameObject canvasCopy = pasted.FirstOrDefault(p => p != copy.gameObject && p.GetComponentInChildren<Canvas>(true) != null);
            if (canvasCopy != null) canvasCopy.name = "Canvas " + name;

            copy.gameObject.name = name;
            copy.transform.SetParent(parent, true);
            copy.transform.position = K.Ground(target, approx.x, approx.y, approx.z);

            var check = new SerializedObject(copy).FindProperty("minigameCanvasGroup")?.objectReferenceValue as Component;
            K.Log.AppendLine($"{name}: disalin dari {sourceSceneName}, panel {(check != null && check.gameObject.scene == target ? "OK" : "PERLU DICEK")}");
            return copy;
        }
        finally
        {
            if (opened) EditorSceneManager.CloseScene(source, true);
        }
    }

    public static LockPickingMinigame CreateLockPick(Scene scene, Transform parent, string name, Vector3 approx)
    {
        GameObject go = K.Child(parent, name);
        go.transform.position = K.Ground(scene, approx.x, approx.y, approx.z);
        var trigger = K.Get<BoxCollider>(go);
        trigger.isTrigger = true;
        trigger.center = new Vector3(0f, 1f, 0f);
        trigger.size = new Vector3(2.5f, 2f, 2.5f);
        var minigame = K.Get<LockPickingMinigame>(go);

        string canvasName = "Canvas " + name;
        GameObject canvas = scene.GetRootGameObjects().FirstOrDefault(r => r.name == canvasName);
        if (canvas == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/Canvas/CanvasLockPick.prefab");
            canvas = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            canvas.name = canvasName;
        }

        var refs = canvas.GetComponent<LockPickCanvasRefs>();
        K.SetField(minigame, "minigameCanvasGroup", refs.group);
        K.SetField(minigame, "wheelCenter", refs.wheel);
        K.SetField(minigame, "needleRect", refs.needle);
        K.SetField(minigame, "pinMarkerPrefab", refs.pin);
        K.SetField(minigame, "countdownText", refs.countdown);
        K.SetField(minigame, "timeText", refs.time);
        K.SetField(minigame, "scoreText", refs.score);
        K.SetField(minigame, "feedbackText", refs.feedback);
        K.SetField(minigame, "pickButton", refs.pickButton);
        K.SetField(minigame, "interactionTrigger", trigger);
        K.SetField(minigame, "minigameDisplayName", "Lock Picking");
        K.Log.AppendLine(name + ": Lock Picking dibuat dengan CanvasLockPick");
        return minigame;
    }

    // Gate terbuka setelah cutscene pengantar; selesai -> QuestObjectiveTrigger.Fire.
    public static void WireQuest(Scene scene, MonoBehaviour minigame, string minigameId, string questId, StoryCutsceneDirector intro)
    {
        Common(minigame, minigameId, null, null);

        QuestObjectiveTrigger trigger = K.All<QuestObjectiveTrigger>(scene).FirstOrDefault(t => t.questId == questId);
        if (trigger != null)
        {
            trigger.mode = QuestTriggerMode.Manual;
            K.Listen(minigame, "onMinigameCompleted", trigger, "Fire");
        }
        else
        {
            K.Log.AppendLine(minigameId + ": trigger quest " + questId + " tidak ada");
        }

        if (intro != null) Gate(minigame, minigameId, intro);
    }

    public static MinigameUnlockGate Gate(MonoBehaviour minigame, string minigameId, StoryCutsceneDirector intro)
    {
        var gate = K.Get<MinigameUnlockGate>(minigame.gameObject);
        K.SetField(gate, "gateId", minigameId + "_Gate");
        K.SetField(gate, "unlockMode", (int)MinigameUnlockMode.ManualEvent);
        var collider = new SerializedObject(minigame).FindProperty("interactionTrigger")?.objectReferenceValue as Collider;
        if (collider == null) collider = minigame.GetComponentInChildren<Collider>(true);
        K.SetField(gate, "interactionTrigger", collider);
        K.Listen(intro, "onCutsceneFinished", gate, "UnlockFromEvent");
        K.Log.AppendLine($"{minigameId}: terbuka setelah {intro.name}");
        return gate;
    }

    public static void Common(MonoBehaviour minigame, string minigameId, InventoryItemData startItem, InventoryItemData reward)
    {
        K.SetField(minigame, "minigameId", minigameId);
        K.SetField(minigame, "requiredStartItem", startItem);
        K.SetField(minigame, "rewardItem", reward);
        var so = new SerializedObject(minigame);
        SerializedProperty disable = so.FindProperty("disableWhilePlaying");
        if (disable != null)
        {
            disable.arraySize = 0;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}

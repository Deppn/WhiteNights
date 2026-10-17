using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

/// <summary>
/// Alat bantu pemasangan isi scene lewat kode: buka/simpan scene, cari objek,
/// bangun dan atur director cutscene, titik, trigger area, event UnityEvent,
/// simbol battle, item, goal, dan salin objek dari scene lain.
/// </summary>
public static class SceneSetupKit
{
    public static StringBuilder Log = new StringBuilder();

    // -------------------
    // Scene
    // -------------------
    public static Scene Open(string name)
    {
        string path = "Assets/Scenes/" + name + ".unity";
        Scene scene = SceneManager.GetSceneByPath(path);
        if (scene.IsValid() && scene.isLoaded) return scene;
        return EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
    }

    public static void Save(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Log.AppendLine("Disimpan: " + scene.path);
    }

    // Tutup scene yang dibuka additive (scene aktif dibiarkan).
    public static void CloseIfNotActive(Scene scene)
    {
        if (scene.IsValid() && scene != SceneManager.GetActiveScene() && SceneManager.sceneCount > 1)
        {
            EditorSceneManager.CloseScene(scene, true);
        }
    }

    public static IEnumerable<T> All<T>(Scene scene) where T : Component =>
        scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<T>(true));

    public static Transform Find(Scene scene, string path)
    {
        string[] parts = path.Split('/');
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == parts[0]);
        if (root == null) return null;
        Transform current = root.transform;
        for (int i = 1; i < parts.Length && current != null; i++) current = current.Find(parts[i]);
        return current;
    }

    public static GameObject Root(Scene scene, string name)
    {
        GameObject root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == name);
        if (root != null) return root;
        root = new GameObject(name);
        SceneManager.MoveGameObjectToScene(root, scene);
        return root;
    }

    public static GameObject Child(Transform parent, string name)
    {
        Transform existing = parent.Find(name);
        if (existing != null) return existing.gameObject;
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go;
    }

    // Titik lantai di bawah (x, z), dicari dari sedikit di atas perkiraan tinggi.
    public static Vector3 Ground(Scene scene, float x, float yHint, float z)
    {
        var origin = new Vector3(x, yHint + 2.5f, z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 8f, ~0, QueryTriggerInteraction.Ignore)
            .Where(h => h.collider.gameObject.scene == scene &&
                        h.collider.GetComponentInParent<TownNPC>() == null &&
                        h.collider.GetComponentInParent<PersistentPlayerRig>() == null &&
                        h.collider.GetComponentInParent<RoamingEnemy>() == null)
            .OrderBy(h => h.distance)
            .ToArray();
        return hits.Length > 0 ? hits[0].point : new Vector3(x, yHint, z);
    }

    // -------------------
    // Director cutscene
    // -------------------
    public static StoryCutsceneDirector FindDirector(string id)
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            if (!scene.isLoaded) continue;
            foreach (StoryCutsceneDirector director in All<StoryCutsceneDirector>(scene))
            {
                if (new SerializedObject(director).FindProperty("cutsceneId").stringValue == id) return director;
            }
        }

        return null;
    }

    public static StoryCutsceneDirector FindDirector(Scene scene, string id) =>
        All<StoryCutsceneDirector>(scene).FirstOrDefault(d => new SerializedObject(d).FindProperty("cutsceneId").stringValue == id);

    // Bangun lewat Cutscene Builder (JSON) di scene tertentu bila belum ada.
    public static StoryCutsceneDirector EnsureDirector(Scene scene, string id)
    {
        StoryCutsceneDirector existing = FindDirector(scene, id);
        if (existing != null) return existing;

        Scene previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        try
        {
            Type type = Type.GetType("CutsceneBuilderWindow, Assembly-CSharp-Editor");
            var window = (EditorWindow)ScriptableObject.CreateInstance(type);
            try
            {
                type.GetField("selectRootAfterBuild", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(window, false);
                type.GetField("placePointsAtSceneViewPivot", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(window, false);
                type.GetMethod("LoadCatalog", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, null);
                object catalog = type.GetField("catalog", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(window);
                var entries = (Array)catalog.GetType().GetField("cutscenes").GetValue(catalog);
                object entry = entries.Cast<object>().First(e => (string)e.GetType().GetField("id").GetValue(e) == id);
                type.GetMethod("Build", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new[] { entry });
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(window);
            }
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
        }

        StoryCutsceneDirector built = FindDirector(scene, id);
        Log.AppendLine("Director dibangun: " + id + " di " + scene.name);
        return built;
    }

    public static void Configure(StoryCutsceneDirector director, int fromStage, int untilStage, bool auto, string[] required, int setStage = -1, bool afterReturn = false)
    {
        var so = new SerializedObject(director);
        so.FindProperty("playAtOrAfterStoryStage").intValue = fromStage;
        so.FindProperty("doNotPlayAtOrAfterStoryStage").intValue = untilStage;
        so.FindProperty("playAutomaticallyOnSceneStart").boolValue = auto;
        so.FindProperty("playOnlyOncePerNewGame").boolValue = true;
        so.FindProperty("playAfterExpeditionReturn").boolValue = afterReturn;
        so.FindProperty("setStoryStageWhenFinished").boolValue = setStage >= 0;
        so.FindProperty("storyStageAfterCutscene").intValue = Mathf.Max(0, setStage);
        SerializedProperty req = so.FindProperty("requiredCutsceneIds");
        req.arraySize = required.Length;
        for (int i = 0; i < required.Length; i++) req.GetArrayElementAtIndex(i).stringValue = required[i];
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(director);
    }

    // Titik tujuan step (nomor 1-based). Dibuat kalau belum ada.
    public static Transform SetPoint(Scene scene, StoryCutsceneDirector director, int stepNumber, Vector3 approx)
    {
        var so = new SerializedObject(director);
        SerializedProperty step = so.FindProperty("steps").GetArrayElementAtIndex(stepNumber - 1);
        SerializedProperty dest = step.FindPropertyRelative("destinationPoint");
        var point = dest.objectReferenceValue as Transform;
        if (point == null || !point.IsChildOf(director.transform))
        {
            Transform points = Child(director.transform, "Points").transform;
            point = Child(points, $"{stepNumber:00}_Tujuan").transform;
            dest.objectReferenceValue = point;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        point.position = Ground(scene, approx.x, approx.y, approx.z);
        EditorUtility.SetDirty(point);
        return point;
    }

    // NPC muncul (teleport) di titik lain lalu berjalan ke tujuan pada step ini.
    public static void SetArrival(Scene scene, StoryCutsceneDirector director, int stepNumber, Vector3 destination, Vector3? teleport)
    {
        SetPoint(scene, director, stepNumber, destination);
        var so = new SerializedObject(director);
        SerializedProperty step = so.FindProperty("steps").GetArrayElementAtIndex(stepNumber - 1);
        if (teleport.HasValue)
        {
            Transform points = Child(director.transform, "Points").transform;
            Transform point = Child(points, $"{stepNumber:00}_Teleport").transform;
            point.position = Ground(scene, teleport.Value.x, teleport.Value.y, teleport.Value.z);
            step.FindPropertyRelative("arrivalTeleportPoint").objectReferenceValue = point;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    public static CutsceneAreaTrigger EnsureArea(Scene scene, StoryCutsceneDirector director, Vector3 center, Vector3 size)
    {
        CutsceneAreaTrigger area = All<CutsceneAreaTrigger>(scene).FirstOrDefault(a => a.director == director);
        if (area == null)
        {
            var go = new GameObject("Trigger_" + new SerializedObject(director).FindProperty("cutsceneId").stringValue);
            go.transform.SetParent(director.transform, false);
            go.AddComponent<BoxCollider>();
            go.AddComponent<Rigidbody>();
            area = go.AddComponent<CutsceneAreaTrigger>();
            area.director = director;
        }

        var box = area.GetComponent<BoxCollider>();
        box.isTrigger = true;
        var body = area.GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        Vector3 ground = Ground(scene, center.x, center.y, center.z);
        area.transform.position = ground;
        area.transform.rotation = Quaternion.identity;
        area.transform.localScale = Vector3.one;
        box.center = new Vector3(0f, size.y / 2f, 0f);
        box.size = size;
        EditorUtility.SetDirty(area);
        return area;
    }

    public static void RemoveArea(Scene scene, StoryCutsceneDirector director)
    {
        foreach (CutsceneAreaTrigger area in All<CutsceneAreaTrigger>(scene).Where(a => a.director == director).ToList())
            UnityEngine.Object.DestroyImmediate(area.gameObject);
    }

    // -------------------
    // UnityEvent persisten
    // -------------------
    public static UnityEvent EventOf(Component owner, string field)
    {
        for (Type t = owner.GetType(); t != null; t = t.BaseType)
        {
            FieldInfo info = t.GetField(field, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            if (info == null) continue;
            var evt = (UnityEvent)info.GetValue(owner);
            if (evt == null)
            {
                evt = new UnityEvent();
                info.SetValue(owner, evt);
            }
            return evt;
        }

        throw new MissingFieldException(owner.GetType().Name, field);
    }

    public static void Listen(Component owner, string field, UnityEngine.Object target, string method)
    {
        UnityEvent evt = EventOf(owner, field);
        for (int i = 0; i < evt.GetPersistentEventCount(); i++)
        {
            if (evt.GetPersistentTarget(i) == target && evt.GetPersistentMethodName(i) == method) return;
        }

        var action = (UnityAction)Delegate.CreateDelegate(typeof(UnityAction), target, method);
        UnityEventTools.AddVoidPersistentListener(evt, action);
        EditorUtility.SetDirty(owner);
    }

    public static void ClearListeners(Component owner, string field, string method = null)
    {
        UnityEvent evt = EventOf(owner, field);
        for (int i = evt.GetPersistentEventCount() - 1; i >= 0; i--)
        {
            if (method == null || evt.GetPersistentMethodName(i) == method) UnityEventTools.RemovePersistentListener(evt, i);
        }
        EditorUtility.SetDirty(owner);
    }

    // -------------------
    // Komponen umum
    // -------------------
    public static void SetField(UnityEngine.Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        SerializedProperty property = so.FindProperty(field);
        if (property == null) throw new MissingFieldException(target.GetType().Name, field);
        switch (value)
        {
            case string s: property.stringValue = s; break;
            case bool b: property.boolValue = b; break;
            case int i: if (property.propertyType == SerializedPropertyType.Enum) property.enumValueIndex = i; else property.intValue = i; break;
            case float f: property.floatValue = f; break;
            case UnityEngine.Object o: property.objectReferenceValue = o; break;
            case null: property.objectReferenceValue = null; break;
            default: throw new ArgumentException("Tipe tidak didukung: " + value.GetType());
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(target);
    }

    public static RoamingEnemy PlaceBattle(Scene scene, Transform parent, string name, Vector3 approx, BattleEncounterData encounter)
    {
        Transform existing = parent.Find(name);
        RoamingEnemy enemy = existing != null ? existing.GetComponent<RoamingEnemy>() : null;
        if (enemy == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Battle/Monster/prefabs/Roaming Monster.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.name = name;
            go.transform.SetParent(parent, true);
            enemy = go.GetComponent<RoamingEnemy>();
        }

        enemy.transform.position = Ground(scene, approx.x, approx.y, approx.z);
        enemy.encounter = encounter;
        enemy.battleSceneName = "Battle";
        EditorUtility.SetDirty(enemy);
        Log.AppendLine($"Battle {name} -> {encounter.name} @ {enemy.transform.position}");
        return enemy;
    }

    public static WorldItemPickup PlacePickup(Scene scene, Transform parent, string name, string pickupId, InventoryItemData item, Vector3 approx, Color color)
    {
        GameObject go = Child(parent, name);
        go.transform.position = Ground(scene, approx.x, approx.y, approx.z);
        var collider = Get<BoxCollider>(go);
        collider.isTrigger = true;
        collider.center = new Vector3(0f, 0.6f, 0f);
        collider.size = new Vector3(2.2f, 1.6f, 2.2f);
        var pickup = Get<WorldItemPickup>(go);

        // Visual sederhana: alas kecil + benda bercahaya.
        Transform visual = go.transform.Find("Visual");
        if (visual == null)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            body.name = "Visual";
            UnityEngine.Object.DestroyImmediate(body.GetComponent<Collider>());
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            body.transform.localRotation = Quaternion.Euler(0f, 35f, 0f);
            body.transform.localScale = new Vector3(0.45f, 0.3f, 0.45f);
            body.GetComponent<Renderer>().sharedMaterial = GlowMaterial(color);
            GameObject light = new GameObject("Glow");
            light.transform.SetParent(go.transform, false);
            light.transform.localPosition = new Vector3(0f, 1f, 0f);
            var l = light.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = 3f;
            l.intensity = 1.5f;
        }

        SetField(pickup, "pickupId", pickupId);
        SetField(pickup, "itemData", item);
        SetField(pickup, "amount", 1);
        SetField(pickup, "requireInteractButton", true);
        SetField(pickup, "pickupAutomatically", false);
        SetField(pickup, "destroyAfterPickup", true);
        Log.AppendLine($"Item {name} ({item.itemName}) @ {go.transform.position}");
        return pickup;
    }

    private static readonly Dictionary<Color, Material> materials = new Dictionary<Color, Material>();

    public static Material GlowMaterial(Color color)
    {
        string path = $"Assets/UI/WhiteNights/Materials/Glow_{ColorUtility.ToHtmlStringRGB(color)}.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) return existing;
        System.IO.Directory.CreateDirectory("Assets/UI/WhiteNights/Materials");
        Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var material = new Material(shader) { color = color };
        material.EnableKeyword("_EMISSION");
        material.SetColor("_EmissionColor", color * 1.5f);
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static ExpeditionGoal EnsureGoal(Scene scene, Transform parent, string name, Vector3 approx, string objective, int fromStage, int untilStage)
    {
        // Induk selalu aktif (StoryStageActive), goal aktif hanya di malamnya.
        GameObject holder = Child(parent, name + "_Malam");
        holder.transform.position = Ground(scene, approx.x, approx.y, approx.z);
        GameObject goalObject = Child(holder.transform, name);
        goalObject.transform.localPosition = Vector3.zero;
        var goal = Get<ExpeditionGoal>(goalObject);
        goal.mode = ExpeditionGoalMode.Manual;
        goal.objectiveText = objective;
        EditorUtility.SetDirty(goal);
        var gate = Get<StoryStageActive>(holder);
        gate.fromStage = fromStage;
        gate.untilStage = untilStage;
        gate.targets = new[] { goalObject };
        EditorUtility.SetDirty(gate);
        return goal;
    }

    // Salin objek (beserta referensi antar-objek yang ikut disalin) ke scene
    // lain, sama seperti Ctrl+C / Ctrl+V di Hierarchy.
    public static GameObject[] CopyObjects(Scene target, params GameObject[] sources)
    {
        Scene previous = SceneManager.GetActiveScene();
        UnityEngine.Object[] previousSelection = Selection.objects;
        try
        {
            Selection.objects = sources;
            Unsupported.CopyGameObjectsToPasteboard();
            SceneManager.SetActiveScene(target);
            Selection.objects = new UnityEngine.Object[0];
            Unsupported.PasteGameObjectsFromPasteboard();
            GameObject[] pasted = Selection.gameObjects.Where(g => g.scene == target).ToArray();
            Log.AppendLine("Disalin ke " + target.name + ": " + string.Join(", ", pasted.Select(p => p.name)));
            return pasted;
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            Selection.objects = previousSelection;
        }
    }

    public static T Get<T>(GameObject go) where T : Component
    {
        T component = go.GetComponent<T>();
        if (component == null) component = go.AddComponent<T>();
        return component;
    }

    public static InventoryItemData Item(string id) =>
        AssetDatabase.FindAssets("t:InventoryItemData")
            .Select(AssetDatabase.GUIDToAssetPath)
            .Select(AssetDatabase.LoadAssetAtPath<InventoryItemData>)
            .FirstOrDefault(i => i != null && i.itemId == id);

    public static BattleEncounterData Encounter(string name) =>
        AssetDatabase.LoadAssetAtPath<BattleEncounterData>("Assets/Battle/Encounters/" + name + ".asset");
}

using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TownNPCPhysicsTools
{
    [MenuItem("Tools/Town/Perbarui Rigidbody dan Area Ngobrol di Scene")]
    public static void UpgradeScene()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        Undo.IncrementCurrentGroup(); int group = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Perbarui fisika NPC");
        int count = 0;
        foreach (var npc in Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc.gameObject.scene != EditorSceneManager.GetActiveScene()) continue;
            Configure(npc.gameObject); count++;
        }
        Undo.CollapseUndoOperations(group);
        if (count > 0) EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Debug.Log($"[NPC Builder] {count} NPC diperbarui: Rigidbody, collider badan, area ngobrol, dan penempelan lantai.");
    }

    public static void Configure(GameObject root, bool undo = true)
    {
        if (root == null) return;
        var npc = root.GetComponent<TownNPC>();
        if (npc == null) return;
        var body = GetOrAdd<Rigidbody>(root, undo);
        Record(body, undo);
        body.isKinematic = true; body.useGravity = false;
        body.constraints = RigidbodyConstraints.FreezeRotation;
        // Legacy sprite prefabs may carry child rigidbodies with gravity enabled.
        foreach (var child in root.GetComponentsInChildren<Rigidbody>(true))
        {
            Record(child, undo); child.isKinematic = true; child.useGravity = false;
            Dirty(child);
        }
        var grounding = GetOrAdd<NPCGrounding>(root, undo);
        Record(grounding, undo);
        var wander = root.GetComponent<WanderingNPC>();
        var actor = root.GetComponent<StoryNPCActor>();
        grounding.ground.groundLayers = wander != null ? wander.groundLayers : actor != null ? actor.navigation.groundLayers : (LayerMask)~0;
        float feetOffset = CutsceneNavigation.RootToFeetOffset(root.transform);
        Vector3 feet = root.transform.position - Vector3.up * feetOffset;
        Vector3 scale = root.transform.lossyScale;
        float maxScale = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z), 0.001f);

        if (root.GetComponent<CharacterController>() == null && grounding.bodyCollider == null)
        {
            // Preserve an existing solid body collider and its authored dimensions.
            foreach (var candidate in root.GetComponents<Collider>())
                if (!candidate.isTrigger) { grounding.bodyCollider = candidate; break; }
            if (grounding.bodyCollider == null)
            {
                var solid = GetOrAdd<CapsuleCollider>(Child(root, "NPCBody", undo), undo);
                Record(solid, undo);
                solid.isTrigger = false; solid.direction = 1;
                solid.radius = 0.22f / Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z), 0.001f);
                solid.height = 0.9f / Mathf.Max(Mathf.Abs(scale.y), 0.001f);
                solid.center = solid.transform.InverseTransformPoint(feet + Vector3.up * 0.45f);
                grounding.bodyCollider = solid; Dirty(solid);
            }
        }
        Record(npc, undo);
        if (npc.talkCollider == null)
        {
            var area = GetOrAdd<SphereCollider>(Child(root, "TalkArea", undo), undo);
            Record(area, undo);
            area.isTrigger = true;
            // Collider coordinates are local; scale down for enlarged prefab instances.
            area.radius = Mathf.Max(3f, npc.talkRadius) / maxScale;
            area.center = area.transform.InverseTransformPoint(feet + Vector3.up * 0.6f);
            npc.talkCollider = area; Dirty(area);
        }
        else { Record(npc.talkCollider, undo); npc.talkCollider.isTrigger = true; Dirty(npc.talkCollider); }
        if (actor != null)
        {
            var data = new SerializedObject(actor);
            var colliders = data.FindProperty("npcColliders");
            foreach (var collider in new[] { grounding.bodyCollider, npc.talkCollider })
            {
                if (collider == null) continue;
                bool exists = false;
                for (int i = 0; i < colliders.arraySize; i++)
                    if (colliders.GetArrayElementAtIndex(i).objectReferenceValue == collider) { exists = true; break; }
                if (!exists) { int index = colliders.arraySize++; colliders.GetArrayElementAtIndex(index).objectReferenceValue = collider; }
            }
            if (undo) data.ApplyModifiedProperties(); else data.ApplyModifiedPropertiesWithoutUndo();
            Dirty(actor);
        }
        Dirty(body); Dirty(grounding); Dirty(npc);
    }

    private static GameObject Child(GameObject parent, string name, bool undo)
    {
        var child = parent.transform.Find(name);
        if (child != null) return child.gameObject;
        var go = new GameObject(name); go.layer = parent.layer;
        if (undo) Undo.RegisterCreatedObjectUndo(go, "Collider NPC");
        go.transform.SetParent(parent.transform, false);
        return go;
    }
    private static T GetOrAdd<T>(GameObject go, bool undo) where T : Component
    {
        if (go == null) throw new System.ArgumentNullException(nameof(go));
        // Unity's missing-component wrappers compare equal to null but are not
        // necessarily CLR null. Do not use ?? here: it can skip AddComponent.
        T component = go.GetComponent<T>();
        if (component == null)
            component = undo ? Undo.AddComponent<T>(go) : go.AddComponent<T>();
        if (component == null)
            throw new System.InvalidOperationException(
                "[NPC Builder] Gagal menambahkan " + typeof(T).Name + " pada " + go.name + ".");
        return component;
    }
    private static void Record(Object obj, bool undo)
    {
        if (undo && obj != null) Undo.RecordObject(obj, "Fisika NPC");
    }
    private static void Dirty(Object obj)
    {
        if (obj == null) return;
        EditorUtility.SetDirty(obj);
        if (PrefabUtility.IsPartOfPrefabInstance(obj)) PrefabUtility.RecordPrefabInstancePropertyModifications(obj);
    }
}

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class SimpleCutsceneSetup
{
    public static void Apply(StoryCutsceneDirector director)
    {
        if (director == null || EditorApplication.isPlayingOrWillChangePlaymode || EditorUtility.IsPersistent(director)) return;
        Undo.IncrementCurrentGroup(); int undoGroup = Undo.GetCurrentGroup();
        Undo.SetCurrentGroupName("Cutscene sederhana dari posisi NPC");
        Undo.RecordObject(director, "Mode cutscene tanpa NavMesh");
        director.playerNavigation.useNavigation = false;
        var so = new SerializedObject(director);
        var actors = new HashSet<StoryNPCActor>();
        var town = Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        var members = Object.FindObjectsByType<PartyTownActor>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (string property in new[] { "femaleFriend", "maleFriend" })
        {
            var reference = so.FindProperty(property);
            var actor = reference.objectReferenceValue as StoryNPCActor;
            if (actor == null)
            {
                string id = property == "femaleFriend" ? "wren" : "corin";
                foreach (var npc in town)
                    if (npc.gameObject.scene == director.gameObject.scene && npc.npcId == id) { actor = EnsureActor(npc); break; }
                if (actor == null)
                    foreach (var member in members)
                        if (member.gameObject.scene == director.gameObject.scene && member.slot == (property == "femaleFriend" ? StoryCutsceneActorSlot.FemaleFriend : StoryCutsceneActorSlot.MaleFriend))
                        { actor = member.GetComponent<StoryNPCActor>(); break; }
                reference.objectReferenceValue = actor;
            }
            if (actor != null) actors.Add(actor);
        }
        var steps = so.FindProperty("steps"); int missing = 0;
        for (int i = 0; i < steps.arraySize; i++)
        {
            var step = steps.GetArrayElementAtIndex(i);
            var reference = step.FindPropertyRelative("actorOverride");
            var actor = reference.objectReferenceValue as StoryNPCActor;
            if (step.FindPropertyRelative("actor").enumValueIndex == (int)StoryCutsceneActorSlot.SceneNPC && actor == null)
            {
                string id = step.FindPropertyRelative("npcId").stringValue;
                foreach (var npc in town)
                    if (npc.gameObject.scene == director.gameObject.scene && npc.npcId == id) { actor = EnsureActor(npc); break; }
                if (actor == null)
                    foreach (var candidate in Object.FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                        if (candidate.gameObject.scene == director.gameObject.scene && candidate.ActorId == id) { actor = candidate; break; }
                if (actor != null) reference.objectReferenceValue = actor;
                else { missing++; Debug.LogWarning($"[Cutscene] Step {i+1}: NPC '{id}' belum ditemukan. Pasang NPC atau isi Actor Override.", director); }
            }
            if (actor != null) actors.Add(actor);
        }
        so.ApplyModifiedProperties();
        foreach (var actor in actors)
        {
            Undo.RecordObject(actor, "Gerak NPC tanpa NavMesh");
            actor.navigation.useNavigation = false;
            EditorUtility.SetDirty(actor); PrefabUtility.RecordPrefabInstancePropertyModifications(actor);
        }
        EditorUtility.SetDirty(director); PrefabUtility.RecordPrefabInstancePropertyModifications(director);
        EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
        Undo.CollapseUndoOperations(undoGroup);
        Debug.Log($"[Cutscene] {director.CutsceneId}: mode tanpa NavMesh, {actors.Count} aktor terhubung, {missing} referensi belum ditemukan. Aktor mulai di posisi saat adegan berjalan. Tujuan/rute, dialog, event, dan jadwal NPC dipertahankan.", director);
    }

    private static StoryNPCActor EnsureActor(TownNPC npc)
    {
        var actor = npc.GetComponent<StoryNPCActor>();
        if (actor == null) actor = Undo.AddComponent<StoryNPCActor>(npc.gameObject);
        return actor;
    }
}

using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using Object = UnityEngine.Object;

/// <summary>
/// Menyambungkan battle tutorial Malam I di scene yang terbuka:
/// N1_11_Station -> Ambush Monster menyergap -> battle "N1_11 Tutorial" ->
/// menang -> N1_12_AfterTutorial -> Goal_Day1_RuangTerima.ReachGoal.
/// Semua perubahan scene bisa di-Undo; scene tidak disimpan otomatis.
/// </summary>
public static class StoryBattleLinker
{
    const string EncounterPath = "Assets/Battle/N1_11 Tutorial.asset";
    const string TutorialEnemy = "Assets/Battle/Keroco.prefab";

    [MenuItem("Tools/Battle/Sambungkan Battle Tutorial N1_11 -> N1_12")]
    public static void LinkFromMenu() => Debug.Log("[Story] " + LinkTutorialAmbush());

    public static string LinkTutorialAmbush()
    {
        var log = new StringBuilder();

        // 1. Encounter khusus tutorial, supaya encounter Forest Moth bawaan tidak ikut memicu N1_12.
        var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(EncounterPath);
        if (encounter == null)
        {
            encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
            encounter.encounterName = "N1_11 Tutorial (2 anjing liar)";
            var dog = AssetDatabase.LoadAssetAtPath<GameObject>(TutorialEnemy);
            encounter.enemyPrefabs.Add(dog);
            encounter.enemyPrefabs.Add(dog);
            AssetDatabase.CreateAsset(encounter, EncounterPath);
            log.AppendLine("Encounter dibuat: " + EncounterPath + " (2x Keroco)");
        }
        encounter.cutsceneAfterVictory = "N1_12_AfterTutorial";
        // Charm Vault pertama: Oil Flask (lentera menipis di N1_12).
        if (string.IsNullOrEmpty(encounter.rewardCharmId)) encounter.rewardCharmId = "OilFlask";
        EditorUtility.SetDirty(encounter);
        AssetDatabase.SaveAssets();

        // 2. Ambush Monster di scene aktif (RoamingEnemy yang punya cutscene sendiri).
        RoamingEnemy[] ambushes = Object.FindObjectsByType<RoamingEnemy>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(r => r.disableWhenCleared != null && r.disableWhenCleared.GetComponent<StoryCutsceneDirector>() != null)
            .ToArray();
        if (ambushes.Length == 0)
            return log.Append("Ambush Monster tidak ditemukan di scene aktif. Taruh dulu lewat Tools > Battle > Taruh Musuh Cutscene (Serang MC).").ToString();

        Transform room = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(t => t.name == "05_Tengah ruang peti");
        RoamingEnemy ambush = room == null ? ambushes[0]
            : ambushes.OrderBy(r => Vector3.Distance(r.transform.position, room.position)).First();
        if (ambushes.Length > 1)
            log.AppendLine("Ada " + ambushes.Length + " Ambush Monster; dipakai yang terdekat dengan ruang peti: " + Path(ambush.transform));

        Undo.RecordObject(ambush, "Sambungkan battle tutorial");
        ambush.encounter = encounter;
        PrefabUtility.RecordPrefabInstancePropertyModifications(ambush);

        var ambushDirector = ambush.disableWhenCleared.GetComponent<StoryCutsceneDirector>();
        Undo.RecordObject(ambushDirector, "Sambungkan battle tutorial");
        if (ambushDirector.requiredCutsceneIds == null || !ambushDirector.requiredCutsceneIds.Contains("N1_11_Station"))
            ambushDirector.requiredCutsceneIds = (ambushDirector.requiredCutsceneIds ?? new string[0]).Concat(new[] { "N1_11_Station" }).ToArray();
        PrefabUtility.RecordPrefabInstancePropertyModifications(ambushDirector);
        log.AppendLine("Ambush " + Path(ambush.transform) + ": encounter = N1_11 Tutorial, baru bisa main setelah N1_11_Station");

        // 3. Akhir N1_12 menyelesaikan tujuan hari 1 (objective jadi kembali ke desa).
        StoryCutsceneDirector afterTutorial = Object.FindObjectsByType<StoryCutsceneDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => new SerializedObject(d).FindProperty("cutsceneId").stringValue == "N1_12_AfterTutorial");
        ExpeditionGoal goal = Object.FindObjectsByType<ExpeditionGoal>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(g => g.name == "Goal_Day1_RuangTerima");
        if (afterTutorial == null) log.AppendLine("PERINGATAN: director N1_12_AfterTutorial tidak ada di scene ini.");
        else if (goal == null) log.AppendLine("PERINGATAN: Goal_Day1_RuangTerima tidak ada; On Cutscene Finished N1_12 tidak diubah.");
        else
        {
            FieldInfo field = typeof(StoryCutsceneDirector).GetField("onCutsceneFinished", BindingFlags.Instance | BindingFlags.NonPublic);
            Undo.RecordObject(afterTutorial, "Sambungkan battle tutorial");
            var finished = (UnityEvent)field.GetValue(afterTutorial);
            if (finished == null)
            {
                finished = new UnityEvent();
                field.SetValue(afterTutorial, finished);
            }
            bool wired = Enumerable.Range(0, finished.GetPersistentEventCount())
                .Any(i => finished.GetPersistentTarget(i) == goal && finished.GetPersistentMethodName(i) == "ReachGoal");
            if (!wired) UnityEventTools.AddVoidPersistentListener(finished, goal.ReachGoal);
            EditorUtility.SetDirty(afterTutorial);
            PrefabUtility.RecordPrefabInstancePropertyModifications(afterTutorial);
            log.AppendLine("N1_12 On Cutscene Finished -> Goal_Day1_RuangTerima.ReachGoal" + (wired ? " (sudah ada)" : ""));
        }

        EditorSceneManager.MarkSceneDirty(ambush.gameObject.scene);
        return log.Append("Selesai. Simpan scene (Ctrl+S).").ToString();
    }

    static string Path(Transform transform)
    {
        string path = transform.name;
        for (Transform parent = transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
        return path;
    }
}

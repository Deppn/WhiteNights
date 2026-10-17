using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>Entry point batch mode (-executeMethod) untuk perbaikan rute cutscene saat editor tertutup.</summary>
internal static class CutsceneRouteBatch
{
    public static void FixN1_11()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Dungeon 1.1.unity", OpenSceneMode.Single);
        Physics.SyncTransforms();
        Debug.Log("[Route] " + CutsceneRouteCheck.AddDetour("N1_11_Station", "02_Belakang stasiun",
            "02a_Lewat samping Ivo", new Vector3(-22.8f, 0f, -2.6f)));
        Debug.Log("[Route] " + CutsceneRouteCheck.Report("N1_11_Station"));
        EditorSceneManager.SaveScene(scene);
    }
}

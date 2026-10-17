using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

/// <summary>
/// Render scene Battle dari kamera battle-nya dengan musuh dipasang di Enemy Spawns,
/// persis seperti BattleSetup, untuk mengecek tinggi/ukuran musuh tanpa Play mode.
/// Scene dibuka sebagai preview scene, jadi scene yang sedang dibuka tidak berubah.
/// </summary>
public static class BattleLineupPreview
{
    const string BattleScene = "Assets/Scenes/Battle.unity";

    public static void Capture(string folder, params string[][] lineups)
    {
        Directory.CreateDirectory(folder);

        for (int index = 0; index < lineups.Length; index++)
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
            try
            {
                BattleSetup setup = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleSetup>(true))
                    .First();

                for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
                    Place(setup.playerPrefabs[i], setup.playerSpawns[i], scene);

                for (int i = 0; i < lineups[index].Length && i < setup.enemySpawns.Length; i++)
                    Place(AssetDatabase.LoadAssetAtPath<GameObject>(lineups[index][i]), setup.enemySpawns[i], scene);

                if (index == 0)
                {
                    PhysicsScene physics = scene.GetPhysicsScene();
                    foreach (Transform spawn in setup.enemySpawns.Concat(setup.playerSpawns))
                    {
                        bool hit = physics.Raycast(spawn.position + Vector3.up * 5f, Vector3.down, out RaycastHit info, 50f,
                            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                        Debug.Log("[Monster] spawn " + spawn.name + " " + spawn.position.ToString("F2") + " lantai " +
                            (hit ? info.point.y.ToString("F2") + " (" + info.collider.name + ")" : "tidak ada collider"));
                    }
                }

                Camera camera = setup.battleCamera;
                camera.scene = scene;
                var rt = new RenderTexture(960, 540, 24);
                var texture = new Texture2D(960, 540, TextureFormat.RGB24, false);
                RenderTexture previous = RenderTexture.active;
                camera.targetTexture = rt;
                try
                {
                    var request = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
                    else camera.Render();
                    RenderTexture.active = rt;
                    texture.ReadPixels(new Rect(0, 0, 960, 540), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes(Path.Combine(folder, "lineup_" + index + ".png"), texture.EncodeToPNG());
                }
                finally
                {
                    RenderTexture.active = previous;
                    camera.targetTexture = null;
                    rt.Release();
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(texture);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }

    static void Place(GameObject prefab, Transform spawn, Scene scene)
    {
        if (prefab == null || spawn == null) return;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(spawn.position, Quaternion.identity);
    }
}

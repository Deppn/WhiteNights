using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Alat bantu pemasangan kamera empat sisi.
/// </summary>
public static class CameraSetupTools
{
    [MenuItem("Tools/Camera/Pasang Billboard ke Sprite di Scene Ini")]
    private static void AddBillboards()
    {
        SpriteRenderer[] renderers =
            Object.FindObjectsByType<SpriteRenderer>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        int added = 0;
        int skipped = 0;

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (renderer == null)
            {
                continue;
            }

            if (
                renderer.GetComponentInParent<Canvas>() != null ||
                renderer.GetComponent<CameraFacingBillboard>() != null
            )
            {
                skipped++;
                continue;
            }

            Undo.AddComponent<CameraFacingBillboard>(
                renderer.gameObject
            );

            added++;
        }

        if (added > 0)
        {
            EditorSceneManager.MarkSceneDirty(
                EditorSceneManager.GetActiveScene()
            );
        }

        Debug.Log(
            "[Camera Setup] Billboard dipasang pada " + added +
            " sprite. " + skipped + " dilewati karena UI atau " +
            "sudah punya komponennya."
        );
    }

    [MenuItem("Tools/Camera/Uji Putar Sisi Kamera")]
    private static void RotateSideOnce()
    {
        OctopathCamera camera = OctopathCamera.Instance;

        if (camera == null)
        {
            Debug.LogWarning(
                "[Camera Setup] OctopathCamera tidak ditemukan di scene."
            );

            return;
        }

        camera.RotateSide(1);

        Debug.Log(
            "[Camera Setup] Sisi kamera sekarang: " + camera.Side
        );
    }
}

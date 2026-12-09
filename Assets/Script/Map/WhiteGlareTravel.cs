using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Pindah scene dengan cahaya putih menyilaukan (bukan fade hitam biasa):
/// layar memutih cepat, scene baru dimuat di balik layar putih, lalu cahaya
/// memudar. Dipakai jalan masuk dan keluar ruang Darius (scene Easter).
/// Tidak menyimpan titik lanjut, jadi Continue tidak membawa pemain ke ruang rahasia.
/// </summary>
public sealed class WhiteGlareTravel : MonoBehaviour
{
    public static bool IsTraveling { get; private set; }

    private static WhiteGlareTravel instance;
    private CanvasGroup group;

    public static bool Go(string sceneName, string spawnId, float glareIn = 0.5f, float hold = 0.4f, float glareOut = 1.4f)
    {
        if (IsTraveling || ScenePortal.IsAnyTravelInProgress || string.IsNullOrWhiteSpace(sceneName)) return false;
        if (PersistentPlayerRig.Instance == null) return false;

        Ensure();
        instance.StartCoroutine(instance.Run(sceneName.Trim(), spawnId != null ? spawnId.Trim() : string.Empty, glareIn, hold, glareOut));
        return true;
    }

    /// <summary>Menyalakan atau mematikan gerak pemain (dan anggota party yang ikut berjalan).</summary>
    public static void SetPlayerControl(bool enabled)
    {
        foreach (PlayerWalk walk in FindObjectsByType<PlayerWalk>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (walk != null) walk.enabled = enabled;
        }
    }

    private static void Ensure()
    {
        if (instance != null) return;

        var root = new GameObject("WhiteGlareTravel", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        DontDestroyOnLoad(root);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1200;
        instance = root.AddComponent<WhiteGlareTravel>();
        instance.group = root.GetComponent<CanvasGroup>();
        instance.group.alpha = 0f;
        instance.group.blocksRaycasts = false;

        var glare = new GameObject("Glare", typeof(RectTransform), typeof(Image));
        glare.transform.SetParent(root.transform, false);
        var rect = (RectTransform)glare.transform;
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var image = glare.GetComponent<Image>();
        image.color = new Color(1f, 0.98f, 0.92f, 1f);
        image.raycastTarget = false;
    }

    private IEnumerator Run(string sceneName, string spawnId, float glareIn, float hold, float glareOut)
    {
        IsTraveling = true;
        group.blocksRaycasts = true;
        SetPlayerControl(false);

        // Silau: makin cepat memutih menjelang penuh.
        for (float t = 0f; t < glareIn; t += Time.unscaledDeltaTime)
        {
            float k = t / glareIn;
            group.alpha = k * k;
            yield return null;
        }

        group.alpha = 1f;
        yield return new WaitForSecondsRealtime(hold);

        if (!string.IsNullOrEmpty(spawnId)) PersistentPlayerRig.Instance.QueueSpawn(spawnId);
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        while (load != null && !load.isDone) yield return null;

        // Rig memindahkan pemain ke titik spawn setelah Start scene baru.
        yield return new WaitForSecondsRealtime(0.35f);

        for (float t = 0f; t < glareOut; t += Time.unscaledDeltaTime)
        {
            group.alpha = 1f - t / glareOut;
            yield return null;
        }

        group.alpha = 0f;
        group.blocksRaycasts = false;
        IsTraveling = false;

        // Scene tujuan boleh mengunci gerak sendiri (mis. dialog Darius).
        if (!DariusEncounter.HoldsPlayer) SetPlayerControl(true);
    }
}

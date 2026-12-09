using UnityEngine;

/// <summary>
/// Membatasi frame rate (Pause > Settings > Frame Limit, default 60 FPS).
/// Tanpa batas dan tanpa VSync, GPU merender sebanyak mungkin dan selalu
/// terpakai ~99% walau gambarnya sederhana. Di build VSync dimatikan supaya batas ini dipatuhi.
/// </summary>
public static class FrameRateLimiter
{
    public static readonly int[] Options = { 30, 60, 120, 0 };

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Init() => Apply();

    public static void Apply()
    {
        int limit = GameSettings.FrameRateLimit;
        Application.targetFrameRate = limit > 0 ? limit : -1;
#if !UNITY_EDITOR
        // VSync harus mati: selama vSyncCount > 0 Unity mengabaikan targetFrameRate dan FPS
        // mengikuti refresh rate monitor (bug lama: pilihan 30/60 terkunci ke Hz monitor).
        // Di editor VSync diatur dari Game view; mengubah QualitySettings di Play mode ikut tersimpan.
        QualitySettings.vSyncCount = 0;
#endif
    }

    public static string Label(int limit) => limit > 0 ? limit + " FPS" : "Unlimited";

    public static int Next(int limit)
    {
        for (int i = 0; i < Options.Length; i++)
            if (Options[i] == limit) return Options[(i + 1) % Options.Length];
        return 60;
    }
}

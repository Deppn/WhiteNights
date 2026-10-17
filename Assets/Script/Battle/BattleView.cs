using UnityEngine;

/// <summary>
/// Kamera yang sedang menampilkan battle. Kamera battle di scene tidak bertag
/// MainCamera (kamera persistent milik overworld dimatikan BattleSetup), jadi
/// Camera.main bisa kosong di sini.
/// </summary>
public static class BattleView
{
    private static Camera cached;

    public static Camera Camera
    {
        get
        {
            if (cached != null && cached.isActiveAndEnabled) return cached;

            BattleSetup setup = Object.FindAnyObjectByType<BattleSetup>();
            cached = setup != null && setup.battleCamera != null && setup.battleCamera.isActiveAndEnabled
                ? setup.battleCamera
                : Camera.main;

            if (cached == null)
            {
                foreach (Camera candidate in Camera.allCameras)
                {
                    if (candidate.isActiveAndEnabled && candidate.targetTexture == null) { cached = candidate; break; }
                }
            }

            return cached;
        }
    }
}

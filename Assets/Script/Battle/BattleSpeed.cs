using UnityEngine;

/// <summary>
/// Kecepatan battle x1 / x2 (Time.timeScale), dipilih lewat tombol Speed di
/// kiri atas atau tombol Tab. Hanya berlaku selama scene battle terbuka;
/// begitu scene battle ditutup kecepatan kembali normal. QTE bertahan dan
/// Falling Shelves memakai waktu nyata, jadi tingkat kesulitannya tidak
/// berubah.
/// </summary>
public sealed class BattleSpeed : MonoBehaviour
{
    private static BattleSpeed instance;

    public static bool InBattle => instance != null;

    // Skala waktu yang seharusnya berlaku sekarang (1 di luar battle).
    public static float Active => instance != null ? GameSettings.BattleSpeed : 1f;

    public static bool IsFast => GameSettings.BattleSpeed > 1.5f;

    public static void Toggle()
    {
        GameSettings.BattleSpeed = IsFast ? 1f : 2f;
        Apply();
    }

    public static void Apply()
    {
        if (instance != null && !PauseMenu.IsOpen && Time.timeScale > 0.06f)
        {
            Time.timeScale = Active;
        }
    }

    public static void Ensure(GameObject host)
    {
        if (host != null && host.GetComponent<BattleSpeed>() == null) host.AddComponent<BattleSpeed>();
    }

    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        instance = this;
        Apply();
    }

    private void OnDestroy()
    {
        if (instance != this) return;
        instance = null;
        if (!PauseMenu.IsOpen) Time.timeScale = 1f;
    }
}

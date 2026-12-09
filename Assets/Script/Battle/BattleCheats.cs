using UnityEngine;

/// <summary>
/// Cheat untuk pengujian dan demo. One Hit diatur dari menu Select Day; semua cheat
/// juga bisa dinyalakan dari komponen Tester Controls (PersistentGameSystems).
/// One Hit: setiap serangan ke musuh langsung mengalahkannya (EnemyBattle.TakeDamage).
/// Invincible: party tidak menerima damage. Infinite Glow: Glow selalu penuh di battle.
/// New Game memanggil PlayerPrefs.DeleteAll, jadi MainMenuController menyimpan
/// ulang One Hit setelah reset.
/// </summary>
public static class BattleCheats
{
    private const string OneHitKey = "Cheat_OneHit";
    private const string InvincibleKey = "Cheat_Invincible";
    private const string InfiniteGlowKey = "Cheat_InfiniteGlow";

    public static bool OneHit
    {
        get => PlayerPrefs.GetInt(OneHitKey, 0) == 1;
        set => Set(OneHitKey, value);
    }

    public static bool Invincible
    {
        get => PlayerPrefs.GetInt(InvincibleKey, 0) == 1;
        set => Set(InvincibleKey, value);
    }

    public static bool InfiniteGlow
    {
        get => PlayerPrefs.GetInt(InfiniteGlowKey, 0) == 1;
        set => Set(InfiniteGlowKey, value);
    }

    private static void Set(string key, bool value)
    {
        PlayerPrefs.SetInt(key, value ? 1 : 0);
        PlayerPrefs.Save();
    }
}

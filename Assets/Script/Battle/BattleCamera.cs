using UnityEngine;

/// <summary>
/// Pintu panggilan ke BattleCameraDirector (aman dipanggil walau kamera director
/// tidak ada, mis. di scene lain).
/// </summary>
public static class BattleCamera
{
    public static void Home() => BattleCameraDirector.Instance?.Home();

    public static void Command(Component member) => BattleCameraDirector.Instance?.Command(member);

    public static void Action(Component actor, bool special) => BattleCameraDirector.Instance?.Action(actor, special);

    /// <summary>strength: 0 = hanya pindah fokus (heal/buff), 0,5 = hit biasa, 1 = berat (hit-stop).</summary>
    public static void Impact(Component target, float strength) => BattleCameraDirector.Instance?.Impact(target, strength);

    public static void Shake(float amount) => BattleCameraDirector.Instance?.Shake(amount);

    public static void Victory(Vector3 center) => BattleCameraDirector.Instance?.Victory(center);
}

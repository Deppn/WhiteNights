using UnityEngine;

/// <summary>
/// Statistik party yang bisa diubah di Inspector (Resources/PartyStats).
/// Nilai "Level 1" adalah statistik awal; "Tambahan sampai Lv 20" ditambahkan
/// merata dari level 1 sampai level 20. Contoh Ivo: HP 100 + 108 = 208 di level 20.
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Party Stats")]
public sealed class PartyStatsSettings : ScriptableObject
{
    [System.Serializable]
    public sealed class Member
    {
        [Header("Level 1")]
        [Min(1)] public int hp;
        [Min(0)] public int atk;
        [Min(0)] public int def;

        [Header("Tambahan sampai Lv 20")]
        [Min(0)] public int hpGrowth;
        [Min(0)] public int atkGrowth;
        [Min(0)] public int defGrowth;

        public Member(int hp, int atk, int def, int hpGrowth, int atkGrowth, int defGrowth)
        {
            this.hp = hp; this.atk = atk; this.def = def;
            this.hpGrowth = hpGrowth; this.atkGrowth = atkGrowth; this.defGrowth = defGrowth;
        }
    }

    public Member ivo = new Member(100, 20, 8, 108, 18, 9);
    public Member wren = new Member(110, 24, 9, 126, 30, 9);
    public Member corin = new Member(130, 16, 14, 160, 14, 20);

    public Member For(PartyMemberId id) => id == PartyMemberId.Ivo ? ivo : id == PartyMemberId.Wren ? wren : corin;

    private static PartyStatsSettings current;
    private static PartyStatsSettings fallback;

    public static PartyStatsSettings Current
    {
        get
        {
            if (current == null) current = Resources.Load<PartyStatsSettings>("PartyStats");
            if (current != null) return current;
            if (fallback == null) fallback = CreateInstance<PartyStatsSettings>();
            return fallback;
        }
    }
}

using UnityEngine;

// Musuh makin kuat seiring malam berjalan. Statistik di prefab musuh dianggap
// level 1 (Malam I); di battle, HP/ATK/DEF dinaikkan ke level encounter:
// level saran malam itu (Tabel 3.21: 1, 3, 6, 8, 11, 14, 15), ditambah Level
// Bonus encounter dan bonus elite dari simbol di field.
//
// Encounter yang Recommended Level-nya diisi (mis. Dream Dragon, Lv 15)
// statistik prefabnya sudah disetel untuk level itu, jadi yang menaikkannya
// hanya Level Bonus.
//
// ATK naik jauh lebih cepat daripada DEF party (damage = ATK x pengali - DEF),
// jadi serangan musuh di malam akhir memakan porsi HP yang jauh lebih besar.
public static class EnemyScaling
{
    public const float HpPerLevel = 0.08f;
    public const float AtkPerLevel = 0.12f;
    public const float DefPerLevel = 0.06f;

    // Simbol elite di field (EnemySpawnZone): +2 level dan sedikit lebih besar.
    public const int EliteLevelBonus = 2;

    public static int LevelFor(BattleEncounterData encounter, int extraBonus)
    {
        int bonus = (encounter != null ? encounter.levelBonus : 0) + extraBonus;
        return Mathf.Clamp(PartyProgress.RecommendedLevel(encounter) + bonus, 1, PartyProgress.MaxLevel + 5);
    }

    // Level yang sudah tercermin di statistik prefab encounter ini.
    public static int BaseLevelFor(BattleEncounterData encounter) =>
        encounter != null && encounter.recommendedLevel > 0 ? encounter.recommendedLevel : 1;

    public static int Scale(int baseValue, float perLevel, int level, int baseLevel = 1)
    {
        float factor = (1f + perLevel * (Mathf.Max(1, level) - 1)) / (1f + perLevel * (Mathf.Max(1, baseLevel) - 1));
        return Mathf.Max(baseValue > 0 ? 1 : 0, Mathf.RoundToInt(baseValue * factor));
    }

    /// <summary>
    /// Pengali kemudahan awal: scaleAtLevel1 di level 1, naik lurus sampai 1 di easeUntilLevel,
    /// dan 1 untuk level itu ke atas (malam akhir dan bos tidak berubah).
    /// </summary>
    public static float EarlyFactor(float scaleAtLevel1, int level, int easeUntilLevel)
    {
        if (easeUntilLevel <= 1 || level >= easeUntilLevel) return 1f;
        float t = (Mathf.Max(1, level) - 1f) / (easeUntilLevel - 1f);
        return Mathf.Lerp(Mathf.Clamp01(scaleAtLevel1), 1f, t);
    }

    private static int Ease(int value, float scaleAtLevel1, int level, int easeUntilLevel)
    {
        if (value <= 0) return value;
        return Mathf.Max(1, Mathf.RoundToInt(value * EarlyFactor(scaleAtLevel1, level, easeUntilLevel)));
    }

    // Dipanggil BattleSetup tepat setelah musuh di-spawn (sebelum Start
    // mengisi HP). Musuh yang sudah diberi level tidak diskalakan dua kali.
    public static void Apply(EnemyBattle enemy, int level, int baseLevel = 1)
    {
        if (enemy == null || enemy.Level > 0)
        {
            return;
        }

        enemy.maxHP = Scale(enemy.maxHP, HpPerLevel, level, baseLevel);
        enemy.baseAtk = Scale(enemy.baseAtk, AtkPerLevel, level, baseLevel);
        enemy.baseDef = Scale(enemy.baseDef, DefPerLevel, level, baseLevel);

        // Malam-malam awal lebih ringan; mulai earlyEaseUntilLevel statistiknya tidak berubah.
        BattleRules rules = BattleRules.Current;
        enemy.maxHP = Ease(enemy.maxHP, rules.earlyHpScale, level, rules.earlyEaseUntilLevel);
        enemy.baseAtk = Ease(enemy.baseAtk, rules.earlyAtkScale, level, rules.earlyEaseUntilLevel);
        enemy.baseDef = Ease(enemy.baseDef, rules.earlyDefScale, level, rules.earlyEaseUntilLevel);
        enemy.Level = Mathf.Max(1, level);

        // Prefab lama masih bernama "Enemy"; tampilkan nama proposal-nya.
        if ((string.IsNullOrWhiteSpace(enemy.characterName) || enemy.characterName.Trim() == "Enemy") &&
            EnemyBattle.TryGetRoleStats(enemy.role, out string displayName, out _, out _, out _))
        {
            enemy.characterName = displayName;
        }
    }
}

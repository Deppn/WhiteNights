using System;
using System.Collections.Generic;
using UnityEngine;

public enum PartyMemberId
{
    Ivo = 0,
    Wren = 1,
    Corin = 2
}

public struct MemberStats
{
    public int maxHp;
    public int atk;
    public int def;
}

// Hasil EXP satu karakter dari satu kemenangan atau quest.
public sealed class ExpAward
{
    public PartyMemberId member;
    public string name;
    public bool standing = true;
    public int glowSpentHalves;
    public float evenPart;
    public float glowPart;
    public float dampening = 1f;
    public int gained;
    public int oldExp;
    public int newExp;
    public int oldLevel;
    public int newLevel;
    public MemberStats oldStats;
    public MemberStats newStats;

    public bool LeveledUp => newLevel > oldLevel;
}

public sealed class BattleExpResult
{
    public int pool;
    public int recommendedLevel;
    public readonly List<ExpAward> awards = new List<ExpAward>();
}

// Masukan Glow Share untuk satu karakter yang ikut bertarung.
public struct ExpShareInput
{
    public PartyMemberId member;
    public bool standing;
    public int glowSpentHalves;
}

// Level, EXP, dan HP tetap tiap karakter (proposal subbab 3.1.2.2.1,
// 3.1.2.2.4, Tabel 3.7 sampai 3.10). Disimpan di PlayerPrefs seperti quest
// dan story stage, jadi ikut terhapus saat New Game memanggil DeleteAll.
//
// - EXP total per karakter; level dibaca dari ambang Tabel 3.7 (maks. 20).
// - Statistik level L: nilai awal + pertumbuhan x (L-1)/19, dibulatkan.
// - HP saat ini tetap antar pertarungan; hanya Rest di rumah Ivo yang
//   memulihkannya. Naik level menaikkan HP maksimum saja.
// - EXP pertarungan: pool semua musuh, 30% rata untuk yang berdiri, 70%
//   menurut Glow yang dipakai, lalu dikurangi 10% per level di atas level
//   saran area (minimal 40%).
public static class PartyProgress
{
    public const int MaxLevel = 20;
    public const int MemberCount = 3;
    public const float EvenShare = 0.3f;
    public const float GlowShare = 0.7f;
    public const float DampeningPerLevel = 0.1f;
    public const float MinDampening = 0.4f;
    public const string SaveKey = "PartyProgress";

    private static readonly string[] Names = { "Ivo", "Wren", "Corin" };

    // Tabel 3.7: EXP total untuk mencapai level (indeks 0 = level 1).
    private static readonly int[][] ExpTable =
    {
        // Ivo (Steady)
        new[] { 0, 29, 57, 98, 141, 195, 252, 318, 389, 468, 553, 645, 744, 848, 962, 1079, 1207, 1336, 1478, 1620 },
        // Wren (Late Bloomer)
        new[] { 0, 38, 76, 131, 188, 256, 327, 406, 489, 577, 669, 765, 864, 965, 1069, 1175, 1284, 1393, 1507, 1620 },
        // Corin (Early Bloomer)
        new[] { 0, 22, 43, 73, 104, 144, 186, 238, 295, 361, 435, 515, 605, 702, 811, 925, 1060, 1204, 1412, 1620 }
    };

    // Statistik level 1 dan pertumbuhan sampai level 20: HP, ATK, DEF.
    private static readonly int[][] BaseStats =
    {
        new[] { 100, 20, 8 },
        new[] { 110, 22, 9 },
        new[] { 120, 20, 12 }
    };

    private static readonly int[][] Growth =
    {
        new[] { 108, 18, 9 },
        new[] { 126, 27, 9 },
        new[] { 144, 18, 18 }
    };

    // Level saran per malam (Tabel 3.21): Night I sampai Night VII.
    private static readonly int[] NightLevels = { 1, 3, 6, 8, 11, 14, 15 };

    [Serializable]
    public sealed class MemberSave
    {
        public int exp;

        // -1 = penuh (belum pernah terluka atau baru Rest).
        public int hp = -1;
    }

    [Serializable]
    public sealed class SaveData
    {
        public MemberSave[] members;
    }

    private static SaveData cached;
    private static string cachedJson;

    public static event Action Changed;

    private static SaveData Data
    {
        get
        {
            string json = PlayerPrefs.GetString(SaveKey, string.Empty);

            // Dibaca ulang kalau isi PlayerPrefs berubah dari luar
            // (New Game memanggil DeleteAll, tes mengembalikan simpanan).
            if (cached == null || json != cachedJson)
            {
                cachedJson = json;
                cached = string.IsNullOrEmpty(json) ? null : JsonUtility.FromJson<SaveData>(json);
                cached ??= new SaveData();
            }

            if (cached.members == null || cached.members.Length != MemberCount)
            {
                var members = new MemberSave[MemberCount];
                for (int i = 0; i < MemberCount; i++)
                {
                    members[i] = cached.members != null && i < cached.members.Length && cached.members[i] != null
                        ? cached.members[i]
                        : new MemberSave();
                }

                cached.members = members;
            }

            return cached;
        }
    }

    private static MemberSave Entry(PartyMemberId id) => Data.members[(int)id];

    private static void Save()
    {
        cachedJson = JsonUtility.ToJson(Data);
        PlayerPrefs.SetString(SaveKey, cachedJson);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // -------------------
    // Tabel
    // -------------------
    public static bool TryGetMember(PartyRole role, out PartyMemberId id)
    {
        switch (role)
        {
            case PartyRole.MC:
                id = PartyMemberId.Ivo;
                return true;

            case PartyRole.FemaleFriend:
                id = PartyMemberId.Wren;
                return true;

            case PartyRole.MaleFriend:
                id = PartyMemberId.Corin;
                return true;

            default:
                id = PartyMemberId.Ivo;
                return false;
        }
    }

    public static string NameOf(PartyMemberId id) => Names[(int)id];

    public static bool TryParse(string name, out PartyMemberId id)
    {
        for (int i = 0; i < Names.Length; i++)
        {
            if (string.Equals(Names[i], name?.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                id = (PartyMemberId)i;
                return true;
            }
        }

        id = PartyMemberId.Ivo;
        return false;
    }

    public static int ExpForLevel(PartyMemberId id, int level) =>
        ExpTable[(int)id][Mathf.Clamp(level, 1, MaxLevel) - 1];

    public static int LevelForExp(PartyMemberId id, int exp)
    {
        int[] table = ExpTable[(int)id];
        int level = 1;

        while (level < MaxLevel && exp >= table[level])
        {
            level++;
        }

        return level;
    }

    public static MemberStats StatsAt(PartyMemberId id, int level)
    {
        int[] start = BaseStats[(int)id];
        int[] gain = Growth[(int)id];
        double progress = (Mathf.Clamp(level, 1, MaxLevel) - 1) / 19.0;

        return new MemberStats
        {
            maxHp = RoundHalfUp(start[0] + gain[0] * progress),
            atk = RoundHalfUp(start[1] + gain[1] * progress),
            def = RoundHalfUp(start[2] + gain[2] * progress)
        };
    }

    // Bagian bar EXP menuju level berikutnya (1 = penuh/level maksimum).
    public static float LevelProgress(PartyMemberId id, int exp)
    {
        int level = LevelForExp(id, exp);
        if (level >= MaxLevel)
        {
            return 1f;
        }

        int from = ExpForLevel(id, level);
        int to = ExpForLevel(id, level + 1);
        return Mathf.Clamp01((exp - from) / (float)(to - from));
    }

    private static int RoundHalfUp(double value) => (int)Math.Floor(value + 0.5);

    // -------------------
    // Keadaan tersimpan
    // -------------------
    public static int Exp(PartyMemberId id) => Entry(id).exp;

    public static int Level(PartyMemberId id) => LevelForExp(id, Exp(id));

    public static MemberStats Stats(PartyMemberId id) => StatsAt(id, Level(id));

    public static int CurrentHp(PartyMemberId id)
    {
        int max = Stats(id).maxHp;
        int hp = Entry(id).hp;
        return hp < 0 ? max : Mathf.Clamp(hp, 0, max);
    }

    public static bool IsHurt
    {
        get
        {
            for (int i = 0; i < MemberCount; i++)
            {
                var id = (PartyMemberId)i;
                if (CurrentHp(id) < Stats(id).maxHp)
                {
                    return true;
                }
            }

            return false;
        }
    }

    public static void SetHp(PartyMemberId id, int hp)
    {
        Entry(id).hp = Mathf.Max(0, hp);
        Save();
    }

    // Rest di Ivo's House: HP ketiga karakter penuh, tanpa EXP.
    public static void RestAll()
    {
        foreach (MemberSave member in Data.members)
        {
            member.hp = -1;
        }

        Save();
    }

    // -------------------
    // Pertarungan
    // -------------------

    // Dipanggil BattleManager setelah party di-spawn: statistik level dan
    // HP tersimpan diterapkan ke tiap anggota.
    public static void PrepareBattle(IList<PlayerBattle> party)
    {
        bool anyMapped = false;
        bool anyStanding = false;

        foreach (PlayerBattle member in party)
        {
            if (member != null && TryGetMember(member.role, out PartyMemberId id))
            {
                anyMapped = true;
                anyStanding |= CurrentHp(id) > 0;
            }
        }

        // Proposal: seluruh tim ber-HP 0 harus Rest dulu. Jalur itu belum
        // ada di luar battle, jadi jaga-jaga agar battle tidak langsung kalah.
        if (anyMapped && !anyStanding)
        {
            Debug.LogWarning("[PartyProgress] Seluruh tim ber-HP 0 sebelum battle; HP dipulihkan seperti Rest.");
            RestAll();
        }

        foreach (PlayerBattle member in party)
        {
            ApplyTo(member);
        }
    }

    public static void ApplyTo(PlayerBattle member)
    {
        if (member == null || !TryGetMember(member.role, out PartyMemberId id))
        {
            return;
        }

        if (IsPlaceholderName(member.characterName))
        {
            member.characterName = NameOf(id);
        }

        int level = Level(id);
        MemberStats stats = StatsAt(id, level);
        member.ApplyProgress(level, stats.maxHp, stats.atk, stats.def, CurrentHp(id));
    }

    // Nama bawaan prefab lama diganti nama karakter proposal di layar.
    private static bool IsPlaceholderName(string name) =>
        string.IsNullOrWhiteSpace(name) || name == "MC" || name == "Female Friend" || name == "Male Friend";

    public static void SaveHp(IList<PlayerBattle> party)
    {
        foreach (PlayerBattle member in party)
        {
            if (member != null && member.HasOwnHp && TryGetMember(member.role, out PartyMemberId id))
            {
                Entry(id).hp = Mathf.Max(0, member.CurrentHP);
            }
        }

        Save();
    }

    public static int RecommendedLevel(BattleEncounterData encounter)
    {
        if (encounter != null && encounter.recommendedLevel > 0)
        {
            return encounter.recommendedLevel;
        }

        int night = Mathf.Clamp(QuestManager.CurrentDay, 1, NightLevels.Length);
        return NightLevels[night - 1];
    }

    // 10% lebih sedikit EXP untuk setiap level di atas level saran, minimal 40%.
    public static float Dampening(int level, int recommendedLevel)
    {
        if (recommendedLevel <= 0 || level <= recommendedLevel)
        {
            return 1f;
        }

        return Mathf.Max(MinDampening, 1f - DampeningPerLevel * (level - recommendedLevel));
    }

    // Glow Share tanpa menyimpan apa pun (dipakai tes dan AwardBattle).
    public static BattleExpResult ComputeBattle(int pool, IList<ExpShareInput> inputs, int recommendedLevel)
    {
        var result = new BattleExpResult { pool = Mathf.Max(0, pool), recommendedLevel = recommendedLevel };

        int standingCount = 0;
        int totalGlow = 0;
        foreach (ExpShareInput input in inputs)
        {
            if (input.standing) standingCount++;
            totalGlow += Mathf.Max(0, input.glowSpentHalves);
        }

        foreach (ExpShareInput input in inputs)
        {
            float even = input.standing && standingCount > 0 ? result.pool * EvenShare / standingCount : 0f;

            // Tanpa Glow yang terpakai sama sekali, bagian Glow ikut dibagi rata.
            float glow = totalGlow > 0
                ? result.pool * GlowShare * Mathf.Max(0, input.glowSpentHalves) / totalGlow
                : input.standing && standingCount > 0 ? result.pool * GlowShare / standingCount : 0f;

            int oldExp = Exp(input.member);
            int oldLevel = LevelForExp(input.member, oldExp);
            float damp = Dampening(oldLevel, recommendedLevel);
            int gained = RoundHalfUp((even + glow) * damp);

            ExpAward award = MakeAward(input.member, oldExp, gained);
            award.standing = input.standing;
            award.glowSpentHalves = input.glowSpentHalves;
            award.evenPart = even;
            award.glowPart = glow;
            award.dampening = damp;
            result.awards.Add(award);
        }

        return result;
    }

    public static BattleExpResult AwardBattle(int pool, IList<ExpShareInput> inputs, int recommendedLevel)
    {
        BattleExpResult result = ComputeBattle(pool, inputs, recommendedLevel);

        foreach (ExpAward award in result.awards)
        {
            Entry(award.member).exp = award.newExp;
        }

        Save();
        return result;
    }

    // -------------------
    // Quest dan debug
    // -------------------
    public static ExpAward GiveExp(PartyMemberId id, int amount)
    {
        ExpAward award = MakeAward(id, Exp(id), Mathf.Max(0, amount));
        Entry(id).exp = award.newExp;
        Save();
        return award;
    }

    // EXP quest diberikan ke satu karakter (Tabel 3.72), atau "All" untuk
    // ketiganya (Hang the Lanterns).
    public static List<ExpAward> GiveQuestExp(string target, int amount)
    {
        var awards = new List<ExpAward>();

        if (amount <= 0)
        {
            return awards;
        }

        if (string.Equals(target?.Trim(), "All", StringComparison.OrdinalIgnoreCase))
        {
            for (int i = 0; i < MemberCount; i++)
            {
                awards.Add(GiveExp((PartyMemberId)i, amount));
            }

            return awards;
        }

        if (!TryParse(target, out PartyMemberId id))
        {
            Debug.LogWarning("[PartyProgress] Penerima EXP quest '" + target + "' tidak dikenal; diberikan ke Ivo.");
        }

        awards.Add(GiveExp(id, amount));
        return awards;
    }

    private static ExpAward MakeAward(PartyMemberId id, int oldExp, int gained)
    {
        int cap = ExpForLevel(id, MaxLevel);
        int newExp = Mathf.Min(cap, oldExp + gained);
        int oldLevel = LevelForExp(id, oldExp);
        int newLevel = LevelForExp(id, newExp);

        return new ExpAward
        {
            member = id,
            name = NameOf(id),
            gained = newExp - oldExp,
            oldExp = oldExp,
            newExp = newExp,
            oldLevel = oldLevel,
            newLevel = newLevel,
            oldStats = StatsAt(id, oldLevel),
            newStats = StatsAt(id, newLevel)
        };
    }

    public static void DebugSetExp(PartyMemberId id, int exp)
    {
        Entry(id).exp = Mathf.Clamp(exp, 0, ExpForLevel(id, MaxLevel));
        Save();
    }

    public static void ResetForTesting()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        cached = null;
        cachedJson = null;
        Changed?.Invoke();
    }

    public static string Describe()
    {
        var parts = new List<string>();
        for (int i = 0; i < MemberCount; i++)
        {
            var id = (PartyMemberId)i;
            MemberStats stats = Stats(id);
            parts.Add($"{NameOf(id)} Lv {Level(id)} ({Exp(id)} EXP) HP {CurrentHp(id)}/{stats.maxHp} ATK {stats.atk} DEF {stats.def}");
        }

        return string.Join("\n", parts);
    }
}

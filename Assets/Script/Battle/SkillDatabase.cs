using System.Collections.Generic;
using UnityEngine;

// Definisi seluruh skill karakter dan jurus musuh langsung di kode
// (bukan asset .asset manual). Dipakai oleh PlayerBattle/EnemyBattle
// lewat field Role -- kalau List Skills/Moves dikosongkan di Inspector,
// otomatis diisi dari sini saat karakter itu Start(). Isi manual di
// Inspector tetap didahulukan kalau kamu ingin satu prefab punya
// kombinasi skill yang beda.
//
// Seluruh angka di bawah mengikuti Tabel 3.3 (skill MC), Tabel 3.4
// (skill teman perempuan), Tabel 3.5 (skill teman laki-laki), dan
// Tabel 3.7 (statistik + jurus musuh) pada buku proposal.
public static class SkillDatabase
{
    // Item Id relik Coreflame sesuai asset di Assets/Item. JANGAN pakai
    // "CoreFlame1"/"CoreFlame4" dsb -- InventoryManager.HasItemById
    // membandingkan string persis, jadi id yang salah membuat skill
    // tidak pernah terbuka.
    public const string RelicSky = "CoreFlame_Sky";
    public const string RelicWisdom = "CoreFlame_Wisdom";
    public const string RelicDeath = "CoreFlame_Death";
    public const string RelicTime = "CoreFlame_Time";
    public const string RelicWorld = "CoreFlame_World";

    private static List<SkillData> maleFriendSkills;
    private static List<SkillData> femaleFriendSkills;
    private static List<SkillData> mcSkills;
    private static List<SkillData> shadowWardenMoves;
    private static List<SkillData> monarchMoves;
    private static List<SkillData> snowolfMoves;
    private static List<SkillData> dreamDragonMoves;

    public static List<SkillData> GetMaleFriendSkills()
    {
        if (maleFriendSkills == null)
        {
            maleFriendSkills = BuildMaleFriendSkills();
        }

        return maleFriendSkills;
    }

    public static List<SkillData> GetFemaleFriendSkills()
    {
        if (femaleFriendSkills == null)
        {
            femaleFriendSkills = BuildFemaleFriendSkills();
        }

        return femaleFriendSkills;
    }

    public static List<SkillData> GetMcSkills()
    {
        if (mcSkills == null)
        {
            mcSkills = BuildMcSkills();
        }

        return mcSkills;
    }

    public static List<SkillData> GetShadowWardenMoves()
    {
        if (shadowWardenMoves == null)
        {
            shadowWardenMoves = BuildShadowWardenMoves();
        }

        return shadowWardenMoves;
    }

    public static List<SkillData> GetMonarchMoves()
    {
        if (monarchMoves == null)
        {
            monarchMoves = BuildMonarchMoves();
        }

        return monarchMoves;
    }

    public static List<SkillData> GetSnowolfMoves()
    {
        if (snowolfMoves == null)
        {
            snowolfMoves = BuildSnowolfMoves();
        }

        return snowolfMoves;
    }

    public static List<SkillData> GetDreamDragonMoves()
    {
        if (dreamDragonMoves == null)
        {
            dreamDragonMoves = BuildDreamDragonMoves();
        }

        return dreamDragonMoves;
    }

    // Nama lama, dipertahankan supaya prefab/script yang masih memakai
    // EnemyRole lama tetap kompilasi dan tetap dapat jurus yang masuk akal.
    public static List<SkillData> GetShadowGuardianMoves() =>
        GetShadowWardenMoves();

    public static List<SkillData> GetThreeFacedShadowMoves() =>
        GetDreamDragonMoves();

    // -------------------
    // Teman Laki-laki (Tabel 3.5)
    // -------------------
    private static List<SkillData> BuildMaleFriendSkills()
    {
        return new List<SkillData>
        {
            // 3 skill dasar sejak bergabung di Room 4. Sengaja tanpa QTE
            // supaya pemain selalu punya aksi yang pasti tiap giliran.
            Create(
                "Slash", "Slash",
                "Damage x1,0 ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f,
                animationTrigger: "Attack"
            ),
            Create(
                "HeavyStrike", "Heavy Strike",
                "Damage x1,8 ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.8f
            ),
            Create(
                "DoubleEdge", "Double Edge",
                "Damage x0,6 sebanyak 2x hit ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.6f, hitCount: 2,
                animationTrigger: "Attack2"
            ),
            // Skill ke-4: terbuka setelah relik ketiga (Coreflame - Death).
            Create(
                "BreakGuard", "Break Guard",
                "Damage x1,1 ke satu musuh, DEF musuh -40% selama 3 giliran.",
                SkillTargetType.SingleEnemy, SkillEffectType.DebuffDef,
                damageMultiplier: 1.1f,
                statModifierPercent: 40f, statModifierDuration: 3,
                qteTemplate: QteTemplate.Sequence, qteLength: 4,
                requiredItemId: RelicDeath
            ),
            // Skill ke-5: terbuka setelah relik disatukan (Coreflame - World).
            // Execute Damage Multiplier dikali di ATAS damage normal, jadi
            // x2,0 -> x4,0 berarti pengalinya 2, bukan 4.
            Create(
                "FinishingBlow", "Finishing Blow",
                "Damage x2,0 ke satu musuh, x4,0 bila HP musuh <= 30%.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 2.0f,
                executeHpThresholdPercent: 30f, executeDamageMultiplier: 2f,
                qteTemplate: QteTemplate.Sequence, qteLength: 5,
                requiredItemId: RelicWorld
            )
        };
    }

    // -------------------
    // Teman Perempuan (Tabel 3.4)
    // -------------------
    private static List<SkillData> BuildFemaleFriendSkills()
    {
        return new List<SkillData>
        {
            Create(
                "Firebolt", "Firebolt",
                "Damage x1,0 ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f,
                animationTrigger: "Attack"
            ),
            Create(
                "FrostLance", "Frost Lance",
                "Damage x1,8 ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.8f
            ),
            Create(
                "TwinBolt", "Twin Bolt",
                "Damage x0,6 sebanyak 2x hit ke satu musuh.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.6f, hitCount: 2,
                animationTrigger: "Attack2"
            ),
            Create(
                "ChainLightning", "Chain Lightning",
                "Damage x0,8 ke seluruh musuh.",
                SkillTargetType.AllEnemies, SkillEffectType.Damage,
                damageMultiplier: 0.8f,
                qteTemplate: QteTemplate.Sequence, qteLength: 4,
                requiredItemId: RelicDeath
            ),
            // x1,8 -> x3,0 saat HP musuh <= 25%, jadi pengalinya 3,0/1,8.
            Create(
                "Meteor", "Meteor",
                "Damage x1,8 ke seluruh musuh, x3,0 bila HP musuh <= 25%.",
                SkillTargetType.AllEnemies, SkillEffectType.Damage,
                damageMultiplier: 1.8f,
                executeHpThresholdPercent: 25f,
                executeDamageMultiplier: 1.6667f,
                qteTemplate: QteTemplate.Sequence, qteLength: 5,
                requiredItemId: RelicWorld
            )
        };
    }

    // -------------------
    // Karakter Utama / MC (Tabel 3.3)
    // Peran support penuh: buff, heal, dan satu skill serang pamungkas.
    // Nilai heal memakai angka tetap (bukan persentase maxHP) karena MC
    // tidak punya HP sendiri -- lihat PlayerBattle.HasOwnHp.
    // -------------------
    private static List<SkillData> BuildMcSkills()
    {
        return new List<SkillData>
        {
            Create(
                "Heal", "Heal",
                "Heal 40 HP untuk satu anggota party ber-HP terendah. " +
                "Cooldown 3 giliran.",
                SkillTargetType.LowestHpAlly, SkillEffectType.Heal,
                healFlatAmount: 40,
                cooldownTurns: 3
            ),
            Create(
                "TacticalOrder", "Tactical Order",
                "ATK +40% selama 1 giliran untuk satu anggota party. " +
                "Cooldown 2 giliran.",
                SkillTargetType.SingleAlly, SkillEffectType.BuffAtk,
                statModifierPercent: 40f, statModifierDuration: 1,
                cooldownTurns: 2
            ),
            Create(
                "GuardOrder", "Guard Order",
                "Damage yang diterima -25% selama 2 giliran untuk " +
                "seluruh anggota party. Cooldown 3 giliran.",
                SkillTargetType.AllAllies, SkillEffectType.DamageReduction,
                statModifierPercent: 25f, statModifierDuration: 2,
                cooldownTurns: 3
            ),
            Create(
                "EmergencySupport", "Emergency Support",
                "Heal 15 HP untuk seluruh anggota party. Cooldown 4 giliran.",
                SkillTargetType.AllAllies, SkillEffectType.Heal,
                healFlatAmount: 15,
                cooldownTurns: 4
            ),
            // Satu-satunya skill MC yang menyerang. Terbuka setelah relik
            // disatukan menjadi Coreflame - World, hanya sekali per battle.
            Create(
                "CoreflameResonance", "Coreflame Resonance",
                "Damage area x1,5 ATK ke seluruh musuh sekaligus " +
                "memulihkan 30% HP maksimal seluruh party. Hanya dapat " +
                "dipakai satu kali per pertarungan.",
                SkillTargetType.AllEnemies, SkillEffectType.CoreflameResonance,
                damageMultiplier: 1.5f,
                qteTemplate: QteTemplate.Sequence, qteLength: 5,
                oncePerBattle: true,
                requiredItemId: RelicWorld
            )
        };
    }

    // -------------------
    // Jurus musuh (Tabel 3.7)
    // -------------------
    private static List<SkillData> BuildShadowWardenMoves()
    {
        return new List<SkillData>
        {
            Create(
                "ShadowClaw", "Shadow Claw",
                "Serangan dasar.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f
            ),
            Create(
                "HeavySlam", "Heavy Slam",
                "Hantaman berat.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.7f
            ),
            Create(
                "TwinSlash", "Twin Slash",
                "Dua kali tebasan.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.55f, hitCount: 2
            )
        };
    }

    private static List<SkillData> BuildMonarchMoves()
    {
        return new List<SkillData>
        {
            Create(
                "RegalSlash", "Regal Slash",
                "Serangan dasar.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f
            ),
            Create(
                "RoyalSmash", "Royal Smash",
                "Hantaman terkuatnya.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.8f
            ),
            Create(
                "ShadowDecree", "Shadow Decree",
                "Dua kali pukulan.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.6f, hitCount: 2
            )
        };
    }

    private static List<SkillData> BuildSnowolfMoves()
    {
        return new List<SkillData>
        {
            Create(
                "FrozenPounce", "Frozen Pounce",
                "Serangan dasar.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f
            ),
            Create(
                "TwinSnowClaw", "Twin Snow Claw",
                "Dua kali cakaran.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.5f, hitCount: 2
            ),
            Create(
                "FreezingHowl", "Freezing Howl",
                "Lolongan yang menusuk.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.6f
            )
        };
    }

    private static List<SkillData> BuildDreamDragonMoves()
    {
        return new List<SkillData>
        {
            Create(
                "ResonantEcho", "Resonant Echo",
                "Serangan dasar.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.1f
            ),
            Create(
                "InvertedChant", "Inverted Chant",
                "Mantra terbalik.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.9f
            ),
            Create(
                "RelentlessStrikes", "Relentless Strikes",
                "Tiga kali serang beruntun.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 0.5f, hitCount: 3
            )
        };
    }

    private static SkillData Create(
        string id,
        string name,
        string description,
        SkillTargetType targetType,
        SkillEffectType effectType,
        float damageMultiplier = 1f,
        int hitCount = 1,
        int accuracy = 100,
        float executeHpThresholdPercent = 0f,
        float executeDamageMultiplier = 1f,
        int healFlatAmount = 0,
        float healMultiplier = 0f,
        float reviveHpPercent = 30f,
        float statModifierPercent = 0f,
        int statModifierDuration = 3,
        string animationTrigger = "Skill",
        QteTemplate qteTemplate = QteTemplate.None,
        int qteLength = 4,
        int cooldownTurns = 0,
        bool oncePerBattle = false,
        int requiredStoryStage = 0,
        string requiredItemId = null
    )
    {
        SkillData skill = ScriptableObject.CreateInstance<SkillData>();

        skill.skillId = id;
        skill.skillName = name;
        skill.description = description;
        skill.targetType = targetType;
        skill.effectType = effectType;
        skill.animationTrigger = animationTrigger;
        skill.damageMultiplier = damageMultiplier;
        skill.hitCount = hitCount;
        skill.accuracy = accuracy;
        skill.executeHpThresholdPercent = executeHpThresholdPercent;
        skill.executeDamageMultiplier = executeDamageMultiplier;
        skill.healFlatAmount = healFlatAmount;
        skill.healMultiplier = healMultiplier;
        skill.reviveHpPercent = reviveHpPercent;
        skill.statModifierPercent = statModifierPercent;
        skill.statModifierDuration = statModifierDuration;
        skill.qteTemplate = qteTemplate;
        skill.qteLength = qteLength;
        skill.cooldownTurns = cooldownTurns;
        skill.oncePerBattle = oncePerBattle;
        skill.requiredStoryStage = requiredStoryStage;
        skill.requiredItemId = requiredItemId;

        return skill;
    }
}

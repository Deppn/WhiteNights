using System.Collections.Generic;
using UnityEngine;

// Definisi seluruh skill karakter dan jurus musuh langsung di kode
// (bukan asset .asset manual). Dipakai oleh PlayerBattle/EnemyBattle
// lewat field Role -- kalau List Skills/Moves dikosongkan di Inspector,
// otomatis diisi dari sini saat karakter itu Start(). Isi manual di
// Inspector tetap didahulukan kalau kamu ingin satu prefab punya
// kombinasi skill yang beda.
//
// Angka skill party mengikuti Tabel 3.3-3.5 proposal versi Lanternworks
// (harga Glow, tanpa QTE), ditambah cooldown per skill sesuai kekuatannya.
// 22 Okt: damage, heal, dan buff party diturunkan ~20-30% (battle terlalu
// mudah); Wren mendapat skill debuff (Frost Lance, Cinder Mark, Ashen Veil).
// Jurus musuh mengikuti Tabel 3.15 (tanpa cooldown).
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
    private static List<SkillData> cateractaMoves;
    private static List<SkillData> heavenwingMoves;
    private static List<SkillData> tyrannodrakeMoves;
    private static List<SkillData> dreamDragonPhase2Moves;
    private static List<SkillData> dreamDragonPhase3Moves;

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
    public static List<SkillData> GetCateractaMoves() =>
        cateractaMoves ??= BuildCateractaMoves();

    public static List<SkillData> GetHeavenwingMoves() =>
        heavenwingMoves ??= BuildHeavenwingMoves();

    public static List<SkillData> GetTyrannodrakeMoves() =>
        tyrannodrakeMoves ??= BuildTyrannodrakeMoves();

    // Pola Dream Dragon per fase (FSM Gambar 3.18). Fase 2 (Enrage, HP <= 50%)
    // dan fase 3 (HP <= 35%) memakai Inverted Chant (QTE) jauh lebih sering.
    public static List<SkillData> GetDreamDragonPhaseMoves(int phase)
    {
        List<SkillData> moves = GetDreamDragonMoves();
        SkillData echo = moves[0], chant = moves[1], strikes = moves[2];

        switch (phase)
        {
            case 2:
                return dreamDragonPhase2Moves ??= new List<SkillData> { chant, strikes, chant, echo };
            case 3:
                return dreamDragonPhase3Moves ??= new List<SkillData> { strikes, chant };
            default:
                return moves;
        }
    }

    public static List<SkillData> GetShadowGuardianMoves() =>
        GetShadowWardenMoves();

    public static List<SkillData> GetThreeFacedShadowMoves() =>
        GetDreamDragonMoves();

    // -------------------
    // Skill party (Tabel 3.3-3.5 proposal, sistem Glow)
    // Harga Glow: 1 Glow ~ 2,2x ATK ke satu musuh; beberapa hit 2,4x per
    // Glow; area 1,25x per Glow per musuh. Skill tidak memakai QTE (QTE hanya
    // untuk bertahan dari serangan musuh).
    //
    // Cooldown (cooldownTurns) dihitung dalam ronde dan berkurang 1 di akhir
    // tiap ronde, jadi skill tidak bisa di-spam dalam satu giliran meski Glow
    // masih ada. Makin kuat skill-nya, makin lama jedanya:
    //   1 = sekali per ronde (skill 1 Glow biasa, Analyze)
    //   2 = lewati 1 ronde (2 hit, buff/heal ringan, Stoke the Bellows)
    //   3 = lewati 2 ronde (serangan area, Guard Order, Hold the Line,
    //       Break Guard, Quench, Double Wick)
    //   4 = lewati 3 ronde (Rekindle, Last Patrol, Spark Shower)
    //   5 = lewati 4 ronde (Finishing Blow, Meteor)
    // Attack dasar tanpa cooldown; Coreflame Resonance sekali per battle.
    // -------------------
    private static SkillData basicAttack;

    // Attack untuk anggota yang tidak punya skill serangan dasar (Ivo).
    public static SkillData GetBasicAttack()
    {
        if (basicAttack == null)
        {
            basicAttack = Create(
                "Attack", "Attack",
                "1.0x ATK to one enemy.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f,
                animationTrigger: "Attack",
                glowCost: 0.5f, isBasicAttack: true
            );
        }

        return basicAttack;
    }

    // Quest kota yang membuka skill (Tabel 3.6).
    public const string QuestWellStreet = "Q_D4_WellStreetLetter";
    public const string QuestOilForCommittee = "Q_D5_GretaOil";
    public const string QuestFourYearsLate = "Q_D6_FennLetter";

    // Corin (teman laki-laki), Tabel 3.5. Urutan daftar = urutan di panel skill.
    private static List<SkillData> BuildMaleFriendSkills()
    {
        return new List<SkillData>
        {
            Create(
                "Slash", "Slash",
                "Attack: 1.0x ATK to one enemy.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f,
                animationTrigger: "Attack",
                glowCost: 0.5f, isBasicAttack: true
            ),
            Create(
                "HeavyStrike", "Heavy Strike",
                "1.3x ATK to one enemy.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.3f,
                glowCost: 1f, cooldownTurns: 1
            ),
            Create(
                "DoubleEdge", "Double Edge",
                "2 hits to one enemy, 1.1x ATK each.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.1f, hitCount: 2,
                animationTrigger: "Attack2",
                glowCost: 2f, cooldownTurns: 2
            ),
            Create(
                "NightWatch", "Night Watch",
                "Draws single-target attacks to Corin until his next turn. Corin takes 30% less damage.",
                SkillTargetType.Self, SkillEffectType.NightWatch,
                statModifierPercent: 30f,
                glowCost: 1f, cooldownTurns: 2
            ),
            Create(
                "HoldTheLine", "Hold the Line",
                "Corin and the lowest-HP ally take 20% less damage until Corin's next turn.",
                SkillTargetType.Self, SkillEffectType.HoldTheLine,
                statModifierPercent: 20f,
                glowCost: 2f, requiredLevel: 9, cooldownTurns: 3
            ),
            Create(
                "WatchmansCounter", "Watchman's Counter",
                "If Corin is attacked before his next turn, he strikes back once for 1.2x ATK.",
                SkillTargetType.Self, SkillEffectType.WatchmansCounter,
                damageMultiplier: 1.2f,
                glowCost: 1f, requiredLevel: 14, cooldownTurns: 2
            ),
            Create(
                "BreakGuard", "Break Guard",
                "1.2x ATK to one enemy and its DEF -25% for 2 rounds.",
                SkillTargetType.SingleEnemy, SkillEffectType.DebuffDef,
                damageMultiplier: 1.2f,
                statModifierPercent: 25f, statModifierDuration: 2,
                glowCost: 2f,
                requiredItemId: RelicDeath, cooldownTurns: 3
            ),
            Create(
                "SweepingStaff", "Sweeping Staff",
                "1.6x ATK to every enemy.",
                SkillTargetType.AllEnemies, SkillEffectType.Damage,
                damageMultiplier: 1.6f,
                glowCost: 3f, requiredLevel: 18, cooldownTurns: 3
            ),
            Create(
                "LastPatrol", "Last Patrol",
                "Corin's HP cannot drop below 1 until his next turn.",
                SkillTargetType.Self, SkillEffectType.LastPatrol,
                glowCost: 2f, requiredQuestId: QuestFourYearsLate, cooldownTurns: 4
            ),
            // Execute Damage Multiplier dikali di atas damage normal: 4,0x -> 8,0x.
            Create(
                "FinishingBlow", "Finishing Blow",
                "4.0x ATK to one enemy, 8.0x if its HP is at or below 30%.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 4.0f,
                executeHpThresholdPercent: 30f, executeDamageMultiplier: 2f,
                glowCost: 4f,
                requiredItemId: RelicWorld, cooldownTurns: 5
            )
        };
    }

    // Wren (teman perempuan), Tabel 3.4.
    private static List<SkillData> BuildFemaleFriendSkills()
    {
        return new List<SkillData>
        {
            Create(
                "Firebolt", "Firebolt",
                "Attack: 1.0x ATK to one enemy.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.0f,
                animationTrigger: "Attack",
                glowCost: 0.5f, isBasicAttack: true
            ),
            Create(
                "FrostLance", "Frost Lance",
                "1.8x ATK to one enemy and its ATK -20% for 2 rounds.",
                SkillTargetType.SingleEnemy, SkillEffectType.DebuffAtk,
                damageMultiplier: 1.8f,
                statModifierPercent: 20f, statModifierDuration: 2,
                glowCost: 1f, cooldownTurns: 2
            ),
            Create(
                "TwinBolt", "Twin Bolt",
                "2 hits to one enemy, 2.0x ATK each.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 2.0f, hitCount: 2,
                animationTrigger: "Attack2",
                glowCost: 2f, cooldownTurns: 2
            ),
            Create(
                "CinderMark", "Cinder Mark",
                "1.0x ATK to one enemy and its DEF -20% for 2 rounds.",
                SkillTargetType.SingleEnemy, SkillEffectType.DebuffDef,
                damageMultiplier: 1.0f,
                statModifierPercent: 20f, statModifierDuration: 2,
                glowCost: 1f, requiredLevel: 3, cooldownTurns: 2
            ),
            Create(
                "StokeTheBellows", "Stoke the Bellows",
                "Wren loses 10% of her max HP and the party gains 2 Glow. Once per turn.",
                SkillTargetType.Self, SkillEffectType.StokeTheBellows,
                statModifierPercent: 10f,
                glowCost: 0f, oncePerTurn: true, requiredLevel: 5, cooldownTurns: 2
            ),
            Create(
                "Temper", "Temper",
                "Wren's next damaging skill deals 40% more damage.",
                SkillTargetType.Self, SkillEffectType.Temper,
                statModifierPercent: 40f,
                glowCost: 1f, requiredLevel: 9, cooldownTurns: 2
            ),
            Create(
                "Quench", "Quench",
                "1.3x ATK to one enemy and cancels its next action.",
                SkillTargetType.SingleEnemy, SkillEffectType.Damage,
                damageMultiplier: 1.3f,
                glowCost: 3f, requiredLevel: 14, cancelsNextAction: true, cooldownTurns: 3
            ),
            Create(
                "AshenVeil", "Ashen Veil",
                "Every enemy's ATK -15% for 2 rounds.",
                SkillTargetType.AllEnemies, SkillEffectType.DebuffAtk,
                damageMultiplier: 0f,
                statModifierPercent: 15f, statModifierDuration: 2,
                glowCost: 2f, requiredLevel: 12, cooldownTurns: 3
            ),
            Create(
                "ChainLightning", "Chain Lightning",
                "2.6x ATK to every enemy.",
                SkillTargetType.AllEnemies, SkillEffectType.Damage,
                damageMultiplier: 2.6f,
                glowCost: 3f,
                requiredItemId: RelicDeath, cooldownTurns: 3
            ),
            Create(
                "SparkShower", "Spark Shower",
                "3 hits to random enemies, 2.0x ATK each.",
                SkillTargetType.RandomEnemies, SkillEffectType.Damage,
                damageMultiplier: 2.0f, hitCount: 3,
                glowCost: 4f, requiredQuestId: QuestWellStreet, cooldownTurns: 4
            ),
            // 4,5x -> 7,5x saat HP musuh <= 25%, jadi pengalinya 1,6667.
            Create(
                "Meteor", "Meteor",
                "4.5x ATK to every enemy, 7.5x on enemies at or below 25% HP.",
                SkillTargetType.AllEnemies, SkillEffectType.Damage,
                damageMultiplier: 4.5f,
                executeHpThresholdPercent: 25f,
                executeDamageMultiplier: 1.6667f,
                glowCost: 5f,
                requiredItemId: RelicWorld, cooldownTurns: 5
            )
        };
    }

    // Ivo (karakter utama, Lamplighter), Tabel 3.3. Aksi Lanternworks
    // (Brighten dan Install) diatur BattleManager, bukan lewat SkillData.
    private static List<SkillData> BuildMcSkills()
    {
        return new List<SkillData>
        {
            Create(
                "Heal", "Heal",
                "Heals one ally for 28% of their max HP.",
                SkillTargetType.SingleAlly, SkillEffectType.Heal,
                healMultiplier: 0.28f,
                glowCost: 2f, cooldownTurns: 2
            ),
            Create(
                "TacticalOrder", "Tactical Order",
                "One ally gets ATK +30% until the end of their next turn.",
                SkillTargetType.SingleAlly, SkillEffectType.BuffAtk,
                statModifierPercent: 30f, statModifierDuration: 2,
                glowCost: 1f, cooldownTurns: 2
            ),
            Create(
                "GuardOrder", "Guard Order",
                "The whole party takes 18% less damage for 2 rounds.",
                SkillTargetType.AllAllies, SkillEffectType.DamageReduction,
                statModifierPercent: 18f, statModifierDuration: 2,
                glowCost: 2f, cooldownTurns: 3
            ),
            Create(
                "EmergencySupport", "Emergency Support",
                "Heals every standing ally for 12% of their max HP.",
                SkillTargetType.AllAllies, SkillEffectType.Heal,
                healMultiplier: 0.12f,
                glowCost: 2f, cooldownTurns: 2
            ),
            Create(
                "Analyze", "Analyze",
                "Finds one enemy's weak point: it takes 30% more damage for 2 rounds. Also shows its HP, DEF, and next two intents.",
                SkillTargetType.SingleEnemy, SkillEffectType.Analyze,
                statModifierPercent: 30f, statModifierDuration: 2,
                glowCost: 0.5f, requiredLevel: 3, cooldownTurns: 1
            ),
            Create(
                "Rekindle", "Rekindle",
                "Revives one fallen ally with 30% of their max HP.",
                SkillTargetType.SingleAlly, SkillEffectType.Revive,
                reviveHpPercent: 30f,
                glowCost: 3f, requiredLevel: 9, cooldownTurns: 4
            ),
            Create(
                "DoubleWick", "Double Wick",
                "Brightens two unlit frames at once (the ones with the most charms).",
                SkillTargetType.Self, SkillEffectType.DoubleWick,
                glowCost: 2f, requiredQuestId: QuestOilForCommittee, cooldownTurns: 3
            ),
            Create(
                "CoreflameResonance", "Coreflame Resonance",
                "Paid with full Warmth: 3.2x Ivo's ATK to every enemy, " +
                "ignoring DEF, and heals the party for 30% of max HP. " +
                "Once per battle.",
                SkillTargetType.AllEnemies, SkillEffectType.CoreflameResonance,
                damageMultiplier: 3.2f,
                oncePerBattle: true,
                glowCost: 0f, requiresFullWarmth: true,
                requiredItemId: RelicWorld
            )
        };
    }

    // -------------------
    // Jurus musuh (Tabel 3.15)
    // -------------------
    // Musuh memakai jurusnya berurutan dari atas ke bawah lalu mengulang,
    // dan rencana berikutnya tampil sebagai intent. Jurus ber-QTE memicu
    // QTE bertahan; jurus wind-up didahului satu aksi bersiap.
    private static List<SkillData> BuildShadowWardenMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("ShadowClaw", "Shadow Claw", "Basic claw: 1.0x ATK to one target.", 1.0f),
            EnemyMove("HeavySlam", "Heavy Slam", "Heavy blow: 1.7x ATK to one target.", 1.7f, qte: QteTemplate.Timing),
            EnemyMove("TwinSlash", "Twin Slash", "2 hits to one target, 0.55x ATK each.", 0.55f, hits: 2)
        };
    }

    private static List<SkillData> BuildMonarchMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("RegalSlash", "Regal Slash", "Basic slash: 1.0x ATK to one target.", 1.0f),
            EnemyMove("RoyalSmash", "Royal Smash", "Its strongest blow: 1.8x ATK to one target.", 1.8f, qte: QteTemplate.Timing),
            EnemyMove("ShadowDecree", "Shadow Decree", "2 hits to one target, 0.6x ATK each.", 0.6f, hits: 2)
        };
    }

    private static List<SkillData> BuildSnowolfMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("FrozenPounce", "Frozen Pounce", "Basic pounce: 1.0x ATK to one target.", 1.0f),
            EnemyMove("TwinSnowClaw", "Twin Snow Claw", "2 hits to one target, 0.5x ATK each.", 0.5f, hits: 2),
            EnemyMove("FreezingHowl", "Freezing Howl", "Charges for one action, then 1.6x ATK to one target.", 1.6f,
                qte: QteTemplate.Timing, windUp: true)
        };
    }

    private static List<SkillData> BuildDreamDragonMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("ResonantEcho", "Resonant Echo", "1.1x ATK to one target.", 1.1f),
            EnemyMove("InvertedChant", "Inverted Chant", "1.9x ATK to one target.", 1.9f, qte: QteTemplate.Timing),
            EnemyMove("RelentlessStrikes", "Relentless Strikes", "3 hits to one target, 0.5x ATK each.", 0.5f, hits: 3)
        };
    }

    private static List<SkillData> BuildCateractaMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("FangBite", "Fang Bite", "Basic bite: 1.0x ATK to one target.", 1.0f),
            EnemyMove("CoilingStrike", "Coiling Strike", "2 hits to one target, 0.5x ATK each.", 0.5f, hits: 2,
                qte: QteTemplate.Sequence, qteLength: 4)
        };
    }

    private static List<SkillData> BuildHeavenwingMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("WingSlash", "Wing Slash", "Basic slash: 1.0x ATK to one target.", 1.0f),
            EnemyMove("FeatherSweep", "Feather Sweep", "0.65x ATK to every standing character.", 0.65f,
                area: true, qte: QteTemplate.Sequence, qteLength: 4)
        };
    }

    private static List<SkillData> BuildTyrannodrakeMoves()
    {
        return new List<SkillData>
        {
            EnemyMove("ClawStrike", "Claw Strike", "Basic claw: 1.0x ATK to one target.", 1.0f),
            EnemyMove("DrakeCharge", "Drake Charge", "Charges for one action, then 1.8x ATK to one target.", 1.8f,
                qte: QteTemplate.Timing, windUp: true)
        };
    }

    private static SkillData EnemyMove(
        string id,
        string name,
        string description,
        float multiplier,
        int hits = 1,
        bool area = false,
        QteTemplate qte = QteTemplate.None,
        int qteLength = 4,
        bool windUp = false
    )
    {
        SkillData move = Create(
            id, name, description,
            area ? SkillTargetType.AllAllies : SkillTargetType.SingleEnemy,
            SkillEffectType.Damage,
            damageMultiplier: multiplier,
            hitCount: hits,
            qteTemplate: qte,
            qteLength: qteLength
        );

        move.windUp = windUp;
        return move;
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
        string requiredItemId = null,
        float glowCost = 1f,
        bool isBasicAttack = false,
        bool requiresFullWarmth = false,
        int requiredLevel = 0,
        string requiredQuestId = null,
        bool oncePerTurn = false,
        bool cancelsNextAction = false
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
        skill.glowCost = glowCost;
        skill.isBasicAttack = isBasicAttack;
        skill.requiresFullWarmth = requiresFullWarmth;
        skill.requiredLevel = requiredLevel;
        skill.requiredQuestId = requiredQuestId;
        skill.oncePerTurn = oncePerTurn;
        skill.cancelsNextAction = cancelsNextAction;

        return skill;
    }
}

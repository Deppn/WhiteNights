using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum PartyRole
{
    Custom = 0,
    MaleFriend = 1,
    FemaleFriend = 2,
    MC = 3
}

public class PlayerBattle : MonoBehaviour
{
    public string characterName = "MC";

    public int maxHP = 100;
    private int currentHP;
    private bool isDead;

    [Header("Peran di Pertarungan")]
    [Tooltip(
        "Centang untuk karakter yang punya status HP dan bisa jadi " +
        "sasaran musuh. Sesuai proposal versi Lanternworks, ketiga " +
        "karakter (termasuk Ivo/MC) punya HP; kalau Role = MC field ini " +
        "otomatis dinyalakan saat Start()."
    )]
    public bool hasOwnHp = true;

    [Header("Stats")]
    public int baseAtk = 20;
    public int baseDef = 10;

    [Tooltip("SPD: makin tinggi makin awal giliran di tiap ronde (mode urutan Speed).")]
    [Min(1)]
    public int speed = 10;

    private int defDebuffAmount;
    private int defDebuffTurnsRemaining;

    private float atkBuffMultiplier = 1f;
    private int atkBuffTurnsRemaining;

    private float damageReductionMultiplier = 1f;
    private int damageReductionTurnsRemaining;

    // Defend: damage masuk -30% sampai giliran karakter ini berikutnya.
    // Digabung (dikali) dengan Guard Order, total pengurangan maks. 60%.
    public static float DefendMultiplier => BattleRules.Current.defendMultiplier;
    public static float MinDamageTaken => BattleRules.Current.minDamageTaken;

    // QTE bertahan yang berhasil: damage serangan itu -50% (ikut batas 60%).
    public static float QteGuardMultiplier => BattleRules.Current.qteGuardMultiplier;
    private bool isDefending;

    // Efek skill yang berlaku sampai giliran karakter ini berikutnya
    // (Night Watch, Watchman's Counter, Last Patrol) atau sampai giliran
    // Corin berikutnya (Hold the Line), plus Temper milik Wren.
    private bool nightWatch;
    private float nightWatchMultiplier = 1f;
    private bool counterReady;
    private float counterMultiplier = 1.5f;
    private EnemyBattle counterTarget;
    private bool lastPatrol;
    private bool tempered;
    private float temperMultiplier = 1f;
    private float guardBonusMultiplier = 1f;
    private PlayerBattle guardBonusSource;
    private readonly HashSet<SkillData> usedThisTurn = new HashSet<SkillData>();

    [Header("Skill")]
    [Tooltip(
        "Kalau List Skills di bawah dikosongkan, 5 skill karakter ini " +
        "otomatis diisi dari SkillDatabase sesuai Role saat Start(). " +
        "Isi manual di List Skills selalu didahulukan kalau ada isinya."
    )]
    public PartyRole role = PartyRole.Custom;

    public List<SkillData> skills = new List<SkillData>();

    public Animator animator;

    [Header("Gerakan Maju Saat Menyerang")]
    [Tooltip("Seberapa dekat ke musuh sebelum menyerang. 1 = sampai posisi musuh.")]
    [Range(0.1f, 1f)]
    public float attackApproachFraction = 0.6f;

    [Min(0.01f)]
    public float moveForwardDuration = 0.2f;

    [Min(0.1f)]
    [Tooltip(
        "Batas maksimum menunggu animasi selesai sebelum tetap dipaksa " +
        "balik ke tempat -- jaga-jaga kalau Animator belum terisi atau " +
        "clip attack/skill-nya di-loop terus."
    )]
    public float maxAnimationWaitDuration = 3f;

    [Min(0.01f)]
    public float moveBackDuration = 0.2f;

    private Vector3 homePosition;
    private Coroutine actionRoutine;

    // ON setelah HP battle ini diisi (ResetForNewBattle / ApplyProgress),
    // supaya Start() yang berjalan sesudahnya tidak menimpa HP tersimpan.
    private bool hpInitialized;

    // Cooldown skill (Tabel 3.3 proposal). Dihitung per SKILL, berkurang
    // satu setiap ronde lewat TickStatusTurn().
    private readonly Dictionary<SkillData, int> skillCooldowns =
        new Dictionary<SkillData, int>();

    // Skill yang ditandai Once Per Battle (mis. Coreflame Resonance).
    private readonly HashSet<SkillData> usedOncePerBattleSkills =
        new HashSet<SkillData>();

    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

    // Level dari PartyProgress (0 = karakter di luar Ivo/Wren/Corin).
    public int Level { get; private set; }
    public bool IsDefending => isDefending;
    public bool IsNightWatching => nightWatch && !isDead;
    public bool IsTempered => tempered;
    public bool HasCounterReady => counterReady;
    public bool HasLastPatrol => lastPatrol;

    public float DamageTakenMultiplier => DamageTakenMultiplierWith(1f);

    // Semua pengurangan dikalikan (Defend, Guard Order, QTE), maks. 60%.
    public float DamageTakenMultiplierWith(float extra) =>
        Mathf.Max(
            MinDamageTaken,
            (isDefending ? DefendMultiplier : 1f) * damageReductionMultiplier * guardBonusMultiplier *
            (nightWatch ? nightWatchMultiplier : 1f) * extra
        );

    // True selama aksi (maju, animasi sampai benturan terakhir, kembali)
    // masih berjalan. BattleManager menunggu ini sebelum giliran berikutnya.
    public bool IsActing => actionRoutine != null;

    // MC tidak punya status HP, tidak bisa disasar musuh, dan tidak
    // dihitung dalam syarat kalah. Ketiganya diturunkan dari satu flag
    // supaya tidak bisa jadi tidak konsisten.
    public bool HasOwnHp => hasOwnHp;
    public bool IsTargetable => hasOwnHp && !isDead;
    public bool CountsForPartyDefeat => hasOwnHp;

    // Urutan giliran dikunci dari Role, bukan dari urutan Player Prefabs
    // di BattleSetup -- supaya menggeser isi array di Inspector tidak
    // diam-diam menukar siapa yang jalan lebih dulu. Urutannya tetap:
    // karakter utama (dukungan), teman perempuan, lalu teman laki-laki.
    public int TurnPriority
    {
        get
        {
            if (!hasOwnHp || role == PartyRole.MC) return 0;

            switch (role)
            {
                case PartyRole.FemaleFriend: return 1;
                case PartyRole.MaleFriend:   return 2;
                default:                     return 3;
            }
        }
    }

    public float HpPercent =>
        maxHP > 0 ? (float)currentHP / maxHP * 100f : 0f;

    public int CurrentDef =>
        Mathf.Max(0, baseDef - defDebuffAmount);

    void Start()
    {
        homePosition = transform.position;

        // Ivo (MC) sekarang punya HP dan bisa diserang seperti Wren dan Corin.
        if (role == PartyRole.MC)
        {
            hasOwnHp = true;
        }

        if (!hpInitialized)
        {
            currentHP = hasOwnHp ? maxHP : 0;
            hpInitialized = true;
        }

        if (skills == null || skills.Count == 0)
        {
            skills = GetSkillsForRole(role);
        }

        BattleImpactRelay.Ensure(animator);
        BattleHitReaction.For(this);
    }

    // -------------------
    // Cooldown / batas pemakaian skill
    // -------------------
    public int GetCooldownRemaining(SkillData skill)
    {
        if (skill == null) return 0;

        return skillCooldowns.TryGetValue(skill, out int remaining)
            ? remaining
            : 0;
    }

    // Dipakai BattleUIController untuk menyalakan/mematikan tombol, dan
    // BattleManager untuk menolak aksi yang belum boleh dipakai.
    public bool IsSkillAvailable(SkillData skill)
    {
        if (skill == null || !skill.IsUnlockedAt(EffectiveLevel))
        {
            return false;
        }

        if (skill.oncePerBattle && usedOncePerBattleSkills.Contains(skill))
        {
            return false;
        }

        if (skill.oncePerTurn && usedThisTurn.Contains(skill))
        {
            return false;
        }

        // Stoke the Bellows tidak boleh membuat Wren pingsan.
        if (skill.effectType == SkillEffectType.StokeTheBellows && currentHP <= BellowsHpCost(skill))
        {
            return false;
        }

        return GetCooldownRemaining(skill) <= 0;
    }

    // Level untuk syarat skill: dari PartyProgress; karakter di luar
    // Ivo/Wren/Corin tidak dibatasi level.
    public int EffectiveLevel
    {
        get
        {
            if (Level > 0) return Level;
            return PartyProgress.TryGetMember(role, out PartyMemberId id) ? PartyProgress.Level(id) : PartyProgress.MaxLevel;
        }
    }

    private int BellowsHpCost(SkillData skill) =>
        Mathf.CeilToInt(maxHP * skill.statModifierPercent / 100f);

    // Dipanggil BattleManager setelah skill benar-benar dipakai (termasuk
    // kalau QTE-nya gagal -- proposal: giliran itu tetap terbuang).
    public void NotifySkillUsed(SkillData skill)
    {
        if (skill == null) return;

        if (skill.cooldownTurns > 0)
        {
            skillCooldowns[skill] = skill.cooldownTurns;
        }

        if (skill.oncePerBattle)
        {
            usedOncePerBattleSkills.Add(skill);
        }

        if (skill.oncePerTurn)
        {
            usedThisTurn.Add(skill);
        }
    }

    // Dipanggil sekali di awal tiap pertarungan supaya cooldown dan
    // batas once-per-battle tidak terbawa dari battle sebelumnya --
    // SkillData dari SkillDatabase itu instance statis yang dipakai ulang.
    public void ResetForNewBattle()
    {
        skillCooldowns.Clear();
        usedOncePerBattleSkills.Clear();

        atkBuffMultiplier = 1f;
        atkBuffTurnsRemaining = 0;
        damageReductionMultiplier = 1f;
        damageReductionTurnsRemaining = 0;
        defDebuffAmount = 0;
        defDebuffTurnsRemaining = 0;
        isDefending = false;
        ClearTurnEffects();
        tempered = false;
        temperMultiplier = 1f;
        ClearGuardBonus();

        isDead = false;
        currentHP = hasOwnHp ? maxHP : 0;
        hpInitialized = true;
    }

    // Statistik level dan HP tersimpan dari PartyProgress, dipanggil
    // BattleManager di awal battle. HP 0 berarti karakter mulai pingsan.
    public void ApplyProgress(int level, int maxHp, int atk, int def, int hp)
    {
        Level = level;
        maxHP = Mathf.Max(1, maxHp);
        baseAtk = atk;
        baseDef = def;

        if (role == PartyRole.MC)
        {
            hasOwnHp = true;
        }

        currentHP = hasOwnHp ? Mathf.Clamp(hp, 0, maxHP) : 0;
        isDead = hasOwnHp && currentHP <= 0;
        hpInitialized = true;
    }

    private void TickCooldowns()
    {
        if (skillCooldowns.Count == 0) return;

        List<SkillData> keys = new List<SkillData>(skillCooldowns.Keys);

        for (int i = 0; i < keys.Count; i++)
        {
            int remaining = skillCooldowns[keys[i]] - 1;

            if (remaining <= 0)
            {
                skillCooldowns.Remove(keys[i]);
            }
            else
            {
                skillCooldowns[keys[i]] = remaining;
            }
        }
    }

    private static List<SkillData> GetSkillsForRole(PartyRole partyRole)
    {
        switch (partyRole)
        {
            case PartyRole.MaleFriend:
                return SkillDatabase.GetMaleFriendSkills();

            case PartyRole.FemaleFriend:
                return SkillDatabase.GetFemaleFriendSkills();

            case PartyRole.MC:
                return SkillDatabase.GetMcSkills();

            default:
                return new List<SkillData>();
        }
    }

    // Dipakai BattleManager (basic attack) dan BattleUIController (tombol
    // skill) supaya skill yang belum terbuka (lihat SkillData.IsUnlocked)
    // tidak bisa dipakai/tidak muncul, tanpa mengubah urutan List Skills
    // aslinya.
    public List<SkillData> GetUnlockedSkills()
    {
        List<SkillData> unlocked = new List<SkillData>();

        if (skills == null)
        {
            return unlocked;
        }

        for (int i = 0; i < skills.Count; i++)
        {
            if (skills[i] != null && skills[i].IsUnlockedAt(EffectiveLevel))
            {
                unlocked.Add(skills[i]);
            }
        }

        return unlocked;
    }

    // Karakter utama sengaja hanya punya satu Trigger di Animator
    // Controller-nya (proposal subbab 3.1.2.2), jadi memanggil
    // SetTrigger("Attack"/"Defend"/"Hit") untuknya akan memicu peringatan
    // Unity terus-menerus. Diperiksa dulu supaya trigger yang tidak ada
    // dilewati diam-diam.
    private void SetAnimatorTrigger(string triggerName)
    {
        if (BattleTiming.HasTrigger(animator, triggerName))
        {
            animator.SetTrigger(triggerName);
        }
    }

    // Animasi serangan tanpa damage (dipakai script lama).
    public void Attack()
    {
        StartAction("Attack", GetAttackTarget(), 1, null, () => BattleCamera.Action(this, false));
    }

    // Serangan dasar dengan damage tetap, masuk tepat di frame benturan.
    public void AttackTarget(EnemyBattle target, int damage)
    {
        StartAction(
            "Attack",
            target != null ? target.transform : GetAttackTarget(),
            1,
            hit =>
            {
                if (target == null || target.IsDead) return;
                BattleVfx.PlayHits(null, new List<Component> { target }, false, hit);
                target.TakeDamage(damage);
            },
            () => BattleCamera.Action(this, false)
        );
    }

    // Method lama, dipertahankan supaya alur QTE lama (BattleManager.SkillRoutine)
    // tetap kompatibel. Untuk skill baru pakai UseSkill(SkillData, ...).
    public void Skill()
    {
        SetAnimatorTrigger("Skill");
    }

    public void Defend()
    {
        isDefending = true;
        SetAnimatorTrigger("Defend");
        BattleHitReaction.For(this).Label("Defend -30%", new Color(0.6f, 0.85f, 1f));
    }

    // Dipanggil BattleManager saat giliran karakter ini dimulai: Defend
    // dari giliran sebelumnya berakhir di sini.
    public void OnTurnStart()
    {
        isDefending = false;
        ClearTurnEffects();

        // Hold the Line berakhir saat giliran pemakainya (Corin) dimulai lagi.
        if (BattleManager.instance != null)
        {
            foreach (PlayerBattle member in BattleManager.instance.party)
            {
                if (member != null && member.guardBonusSource == this)
                {
                    member.ClearGuardBonus();
                }
            }
        }
    }

    private void ClearTurnEffects()
    {
        nightWatch = false;
        counterReady = false;
        counterTarget = null;
        lastPatrol = false;
        usedThisTurn.Clear();
    }

    private void ClearGuardBonus()
    {
        guardBonusMultiplier = 1f;
        guardBonusSource = null;
    }

    // Hold the Line: damage masuk dikurangi sampai giliran source berikutnya.
    public void ApplyGuardBonus(PlayerBattle source, float percent)
    {
        guardBonusMultiplier = Mathf.Clamp01(1f - percent / 100f);
        guardBonusSource = source;
        BattleHitReaction.For(this).Label("Damage -" + Mathf.RoundToInt(percent) + "%", new Color(0.6f, 0.85f, 1f));
    }

    // Dipanggil musuh sebelum serangannya mengenai karakter ini; dipakai
    // Watchman's Counter untuk mengingat siapa yang dibalas.
    public void NotifyAttackedBy(EnemyBattle attacker)
    {
        if (counterReady && !isDead && counterTarget == null)
        {
            counterTarget = attacker;
        }
    }

    // Musuh yang harus dibalas (sekali), atau null. Dipanggil BattleManager
    // setelah serangan musuh selesai.
    public EnemyBattle TakeCounterTarget()
    {
        EnemyBattle target = counterTarget;
        counterTarget = null;

        if (target == null || target.IsDead || isDead)
        {
            return null;
        }

        counterReady = false;
        return target;
    }

    public void Counter(EnemyBattle target)
    {
        int damage = Mathf.Max(1, Mathf.RoundToInt(baseAtk * atkBuffMultiplier * counterMultiplier) - target.CurrentDef);
        BattleHitReaction.For(this).Label("Watchman's Counter", new Color(1f, 0.8f, 0.45f));
        AttackTarget(target, damage);
    }

    // extraMultiplier: pengurangan dari luar, mis. QTE bertahan (0,5).
    public void TakeDamage(int damage, float extraMultiplier = 1f)
    {
        // MC tidak punya status HP dan tidak menjadi target serangan
        // musuh. Dijaga di sini juga, bukan cuma di pemilihan target,
        // supaya efek area musuh pun tidak pernah mengenainya.
        if (isDead || !hasOwnHp)
        {
            return;
        }

        // Cheat Invincible (Tester Controls): party tidak menerima damage.
        if (BattleCheats.Invincible)
        {
            BattleHitReaction.For(this).Label("Invincible", new Color(0.7f, 0.9f, 1f));
            return;
        }

        int finalDamage = Mathf.Max(
            1,
            Mathf.RoundToInt(damage * DamageTakenMultiplierWith(extraMultiplier))
        );

        if (isDefending && BattleManager.instance != null)
        {
            BattleManager.instance.Lantern.OnGuardedHit();
        }

        ApplyHpLoss(finalDamage);
    }

    // Kehilangan HP tetap tanpa pengurangan damage (Falling Shelves: 10% HP
    // maksimum per benturan). HP boleh mencapai 0.
    public void LoseHp(int amount)
    {
        if (isDead || !hasOwnHp || amount <= 0)
        {
            return;
        }

        // Cheat Invincible (Tester Controls) juga berlaku untuk minigame battle.
        if (BattleCheats.Invincible)
        {
            return;
        }

        ApplyHpLoss(amount);
    }

    private void ApplyHpLoss(int amount)
    {
        currentHP -= amount;

        SetAnimatorTrigger("Hit");
        BattleHitReaction.For(this).Hit(amount, amount >= maxHP * 0.2f);

        // Last Patrol: HP tidak bisa turun di bawah 1 sampai giliran berikutnya.
        if (lastPatrol && currentHP <= 0)
        {
            currentHP = 1;
            BattleHitReaction.For(this).Label("Last Patrol", new Color(1f, 0.9f, 0.5f));
        }

        Debug.Log($"{characterName} HP: {currentHP}");

        if (currentHP <= 0)
        {
            currentHP = 0;
            isDead = true;
            isDefending = false;
            Debug.Log($"{characterName} Dead");
            ShowKnockedOut(true);

            if (BattleManager.instance != null)
            {
                BattleManager.instance.NotifyAllyFell(this);
            }
        }
    }

    public void Heal(int amount)
    {
        if (isDead || amount <= 0 || !hasOwnHp)
        {
            return;
        }

        int before = currentHP;
        currentHP = Mathf.Min(maxHP, currentHP + amount);
        BattleHitReaction.For(this).Heal(currentHP - before);
    }

    // Animasi KO sederhana (seperti musuh): sprite memudar keabuan, sedikit
    // merunduk, dan animasinya berhenti; Revive mengembalikannya.
    private Coroutine knockOutRoutine;

    private void ShowKnockedOut(bool down)
    {
        if (!isActiveAndEnabled) return;
        if (knockOutRoutine != null) StopCoroutine(knockOutRoutine);
        knockOutRoutine = StartCoroutine(KnockOutRoutine(down));
        if (down) BattleHitReaction.For(this).Label("Down", new Color(0.7f, 0.7f, 0.75f));
    }

    private System.Collections.IEnumerator KnockOutRoutine(bool down)
    {
        SpriteRenderer[] sprites = GetComponentsInChildren<SpriteRenderer>(true);
        Color[] from = new Color[sprites.Length];
        for (int i = 0; i < sprites.Length; i++) from[i] = sprites[i].color;
        Color target = down ? new Color(0.5f, 0.5f, 0.56f, 0.6f) : Color.white;
        Transform visual = animator != null ? animator.transform : null;
        Vector3 baseScale = visual != null ? visual.localScale : Vector3.one;
        float fromSquash = visual != null ? visual.localScale.y / Mathf.Max(0.0001f, Mathf.Abs(visual.localScale.x)) : 1f;
        float toSquash = down ? 0.86f : 1f;

        if (!down && animator != null) animator.speed = 1f;

        const float duration = 0.45f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            for (int i = 0; i < sprites.Length; i++) if (sprites[i] != null) sprites[i].color = Color.Lerp(from[i], target, k);
            if (visual != null)
            {
                float squash = Mathf.Lerp(fromSquash, toSquash, k);
                visual.localScale = new Vector3(baseScale.x, Mathf.Abs(baseScale.x) * squash * Mathf.Sign(baseScale.y), baseScale.z);
            }
            yield return null;
        }

        for (int i = 0; i < sprites.Length; i++) if (sprites[i] != null) sprites[i].color = target;
        if (down && animator != null) animator.speed = 0f;
        knockOutRoutine = null;
    }

    public void Revive(float hpPercent)
    {
        if (!isDead)
        {
            return;
        }

        isDead = false;
        currentHP = Mathf.Max(
            1,
            Mathf.RoundToInt(maxHP * hpPercent / 100f)
        );
        BattleHitReaction.For(this).Label("Rekindled!", new Color(1f, 0.9f, 0.5f));
        ShowKnockedOut(false);

        if (BattleManager.instance != null)
        {
            BattleManager.instance.NotifyAllyRevived(this);
        }
    }

    public void ApplyAtkBuff(float percent, int turns)
    {
        atkBuffMultiplier = 1f + percent / 100f;
        atkBuffTurnsRemaining = turns;
        BattleHitReaction.For(this).Label("ATK +" + Mathf.RoundToInt(percent) + "%", new Color(1f, 0.7f, 0.4f));
    }

    public void ApplyDamageReduction(float percent, int turns)
    {
        damageReductionMultiplier = Mathf.Clamp01(1f - percent / 100f);
        damageReductionTurnsRemaining = turns;
        BattleHitReaction.For(this).Label("Damage -" + Mathf.RoundToInt(percent) + "%", new Color(0.6f, 0.85f, 1f));
    }

    public void ApplyDefDebuff(float percent, int turns)
    {
        defDebuffAmount = Mathf.RoundToInt(baseDef * percent / 100f);
        defDebuffTurnsRemaining = turns;
    }

    // Panggil di akhir giliran karakter ini supaya durasi buff/debuff
    // berkurang. BattleManager pihak yang harus memanggil ini tiap turn.
    public void TickStatusTurn()
    {
        if (atkBuffTurnsRemaining > 0)
        {
            atkBuffTurnsRemaining--;

            if (atkBuffTurnsRemaining <= 0)
            {
                atkBuffMultiplier = 1f;
            }
        }

        if (damageReductionTurnsRemaining > 0)
        {
            damageReductionTurnsRemaining--;

            if (damageReductionTurnsRemaining <= 0)
            {
                damageReductionMultiplier = 1f;
            }
        }

        if (defDebuffTurnsRemaining > 0)
        {
            defDebuffTurnsRemaining--;

            if (defDebuffTurnsRemaining <= 0)
            {
                defDebuffAmount = 0;
            }
        }

        TickCooldowns();
    }

    public void UseSkill(
        SkillData skill,
        List<PlayerBattle> allyTargets,
        List<EnemyBattle> enemyTargets
    )
    {
        if (skill == null)
        {
            return;
        }

        // Sasaran damage dikunci di awal aksi supaya tidak berpindah di
        // tengah animasi. Efeknya baru masuk di frame benturan clip.
        List<EnemyBattle> damageTargets = ResolveEnemyTargets(
            skill,
            enemyTargets
        );

        int hits = skill.effectType == SkillEffectType.Damage
            ? Mathf.Max(1, skill.hitCount)
            : 1;

        // Temper: skill damage berikutnya (bukan Attack biasa) +40%.
        float bonus = 1f;
        if (tempered && skill.DealsDamage && !skill.isBasicAttack)
        {
            bonus = temperMultiplier;
            tempered = false;
        }

        bool randomTargets = skill.targetType == SkillTargetType.RandomEnemies;

        // VFX dan kamera: efek cast saat aksi mulai, efek hit tepat di
        // frame benturan bersama damage/heal-nya.
        List<Component> vfxTargets = ResolveVfxTargets(skill, allyTargets, enemyTargets, damageTargets);
        BattleVfxEntry vfx = BattleVfx.EntryFor(skill, false);
        bool special = (vfx != null && vfx.special) || skill.UsesQte || skill.oncePerBattle;

        StartAction(
            ResolveSkillTrigger(skill),
            ResolveLungeTarget(skill, enemyTargets),
            hits,
            hit =>
            {
                // Spark Shower: tiap hit memilih satu musuh hidup secara acak.
                List<EnemyBattle> hitTargets = randomTargets ? RandomAliveEnemy(enemyTargets) : damageTargets;
                BattleVfx.PlayHits(skill, randomTargets ? new List<Component>(hitTargets) : vfxTargets, false, hit);
                if (skill.effectType != SkillEffectType.Damage && hit == 0 && vfxTargets.Count > 0)
                    BattleCamera.Impact(vfxTargets[0], 0f);

                ApplySkillHit(skill, hit, allyTargets, enemyTargets, hitTargets, bonus);
            },
            () =>
            {
                BattleCamera.Action(this, special);
                BattleVfx.PlayCast(skill, this, false);
            }
        );
    }

    // Karakter yang menerima efek visual skill (sama dengan sasaran efeknya).
    private List<Component> ResolveVfxTargets(
        SkillData skill,
        List<PlayerBattle> allyTargets,
        List<EnemyBattle> enemyTargets,
        List<EnemyBattle> damageTargets
    )
    {
        var result = new List<Component>();

        switch (skill.effectType)
        {
            case SkillEffectType.Damage:
            case SkillEffectType.DebuffDef:
            case SkillEffectType.DebuffAtk:
            case SkillEffectType.Analyze:
                result.AddRange(damageTargets);
                break;

            case SkillEffectType.CoreflameResonance:
                if (enemyTargets != null) result.AddRange(enemyTargets.FindAll(e => e != null && !e.IsDead));
                break;

            case SkillEffectType.Revive:
                PlayerBattle fallen = allyTargets != null ? allyTargets.Find(a => a != null && a.IsDead) : null;
                if (fallen != null) result.Add(fallen);
                break;

            default:
                result.AddRange(ResolveAllyTargets(skill, allyTargets));
                break;
        }

        result.RemoveAll(c => c == null);
        return result;
    }

    // Trigger skill yang tidak ada di controller karakter ini jatuh ke
    // "Skill", lalu "Attack" (karakter utama hanya punya trigger Attack).
    private string ResolveSkillTrigger(SkillData skill)
    {
        string requested = string.IsNullOrWhiteSpace(skill.animationTrigger)
            ? "Skill"
            : skill.animationTrigger;

        foreach (string trigger in new[] { requested, "Skill", "Attack" })
        {
            if (BattleTiming.HasTrigger(animator, trigger))
            {
                return trigger;
            }
        }

        return null;
    }

    private static List<EnemyBattle> RandomAliveEnemy(List<EnemyBattle> enemyTargets)
    {
        List<EnemyBattle> alive = enemyTargets != null
            ? enemyTargets.FindAll(e => e != null && !e.IsDead)
            : new List<EnemyBattle>();

        return alive.Count > 0
            ? new List<EnemyBattle> { alive[Random.Range(0, alive.Count)] }
            : alive;
    }

    private void ApplySkillHit(
        SkillData skill,
        int hit,
        List<PlayerBattle> allyTargets,
        List<EnemyBattle> enemyTargets,
        List<EnemyBattle> damageTargets,
        float bonus = 1f
    )
    {
        if (skill.effectType == SkillEffectType.Damage)
        {
            ExecuteDamageHit(skill, damageTargets, bonus, hit);
            return;
        }

        // Efek non-damage cukup sekali, di benturan pertama.
        if (hit > 0)
        {
            return;
        }

        switch (skill.effectType)
        {
            case SkillEffectType.Heal:
                ExecuteHeal(skill, allyTargets);
                break;

            case SkillEffectType.BuffAtk:
                ExecuteBuffAtk(skill, allyTargets);
                break;

            case SkillEffectType.DebuffDef:
            case SkillEffectType.DebuffAtk:
                ExecuteDebuffDef(skill, enemyTargets, bonus);
                break;

            case SkillEffectType.DamageReduction:
                ExecuteDamageReduction(skill, allyTargets);
                break;

            case SkillEffectType.Revive:
                ExecuteRevive(skill, allyTargets);
                break;

            case SkillEffectType.Analyze:
                ExecuteAnalyze(skill, enemyTargets);
                break;

            case SkillEffectType.CoreflameResonance:
                ExecuteCoreflameResonance(skill, allyTargets, enemyTargets);
                break;

            case SkillEffectType.StokeTheBellows:
                ExecuteStokeTheBellows(skill);
                break;

            case SkillEffectType.Temper:
                tempered = true;
                temperMultiplier = 1f + skill.statModifierPercent / 100f;
                BattleHitReaction.For(this).Label("Temper: next skill +" + Mathf.RoundToInt(skill.statModifierPercent) + "%", new Color(1f, 0.7f, 0.4f));
                break;

            case SkillEffectType.NightWatch:
                nightWatch = true;
                nightWatchMultiplier = Mathf.Clamp01(1f - skill.statModifierPercent / 100f);
                BattleHitReaction.For(this).Label("Night Watch", new Color(0.6f, 0.85f, 1f));
                break;

            case SkillEffectType.HoldTheLine:
                ExecuteHoldTheLine(skill, allyTargets);
                break;

            case SkillEffectType.WatchmansCounter:
                counterReady = true;
                counterTarget = null;
                counterMultiplier = skill.damageMultiplier;
                BattleHitReaction.For(this).Label("Counter ready", new Color(1f, 0.8f, 0.45f));
                break;

            case SkillEffectType.LastPatrol:
                lastPatrol = true;
                BattleHitReaction.For(this).Label("Last Patrol", new Color(1f, 0.9f, 0.5f));
                break;

            // Double Wick dijalankan BattleManager lewat Lanternworks.
        }
    }

    // Wren membayar 10% HP maksimum (tidak sampai pingsan), tim +1 Glow.
    private void ExecuteStokeTheBellows(SkillData skill)
    {
        int cost = BellowsHpCost(skill);
        currentHP = Mathf.Max(1, currentHP - cost);
        BattleHitReaction.For(this).Label("-" + cost + " HP", new Color(1f, 0.6f, 0.5f));

        if (BattleManager.instance != null)
        {
            BattleManager.instance.Lantern.Gain(2);
        }
    }

    // Corin dan sekutu ber-HP terendah (persen) yang masih berdiri.
    private void ExecuteHoldTheLine(SkillData skill, List<PlayerBattle> allyTargets)
    {
        ApplyGuardBonus(this, skill.statModifierPercent);

        PlayerBattle lowest = null;
        if (allyTargets != null)
        {
            foreach (PlayerBattle ally in allyTargets)
            {
                if (ally != null && ally != this && ally.HasOwnHp && !ally.IsDead &&
                    (lowest == null || ally.HpPercent < lowest.HpPercent))
                {
                    lowest = ally;
                }
            }
        }

        if (lowest != null)
        {
            lowest.ApplyGuardBonus(this, skill.statModifierPercent);
        }
    }

    private Transform ResolveLungeTarget(
        SkillData skill,
        List<EnemyBattle> enemyTargets
    )
    {
        if (
            skill.effectType != SkillEffectType.Damage &&
            skill.effectType != SkillEffectType.DebuffDef &&
            skill.effectType != SkillEffectType.DebuffAtk
        )
        {
            return null;
        }

        if (enemyTargets == null || enemyTargets.Count == 0)
        {
            return null;
        }

        return enemyTargets[0] != null
            ? enemyTargets[0].transform
            : null;
    }

    // Satu benturan skill damage ke setiap sasaran yang masih hidup.
    // bonus: pengali Temper; hit: indeks benturan (Quench membatalkan aksi
    // musuh sekali, di benturan pertama).
    private void ExecuteDamageHit(
        SkillData skill,
        List<EnemyBattle> targets,
        float bonus = 1f,
        int hit = 0
    )
    {
        for (int t = 0; t < targets.Count; t++)
        {
            EnemyBattle target = targets[t];

            if (target == null || target.IsDead)
            {
                continue;
            }

            if (Random.Range(0, 100) >= skill.accuracy)
            {
                BattleHitReaction.For(target).Miss();
                continue;
            }

            int damage = CalculateDamage(
                skill,
                target.CurrentDef
            );

            if (
                skill.executeHpThresholdPercent > 0f &&
                target.HpPercent <= skill.executeHpThresholdPercent
            )
            {
                damage = Mathf.RoundToInt(
                    damage * skill.executeDamageMultiplier
                );
            }

            if (bonus != 1f)
            {
                damage = Mathf.Max(1, Mathf.RoundToInt(damage * bonus));
            }

            target.TakeDamage(damage);

            if (skill.cancelsNextAction && hit == 0)
            {
                target.CancelNextAction();
            }
        }
    }

    private void ExecuteHeal(
        SkillData skill,
        List<PlayerBattle> allyTargets
    )
    {
        List<PlayerBattle> targets = ResolveAllyTargets(
            skill,
            allyTargets
        );

        for (int i = 0; i < targets.Count; i++)
        {
            PlayerBattle target = targets[i];

            if (target == null)
            {
                continue;
            }

            // Angka tetap (Tabel 3.3: Heal 40 HP, Emergency Support 15 HP)
            // didahulukan. Heal Multiplier cuma dipakai kalau angka tetap
            // dikosongkan -- dan itu berbasis maxHP TARGET, bukan maxHP
            // pemakainya, supaya skill MC (yang tidak punya HP) tetap
            // menyembuhkan jumlah yang masuk akal.
            int healAmount =
                skill.healFlatAmount > 0
                    ? skill.healFlatAmount
                    : Mathf.RoundToInt(target.maxHP * skill.healMultiplier);

            target.Heal(healAmount);
        }
    }

    private void ExecuteBuffAtk(
        SkillData skill,
        List<PlayerBattle> allyTargets
    )
    {
        List<PlayerBattle> targets = ResolveAllyTargets(
            skill,
            allyTargets
        );

        for (int i = 0; i < targets.Count; i++)
        {
            targets[i]?.ApplyAtkBuff(
                skill.statModifierPercent,
                skill.statModifierDuration
            );
        }
    }

    private void ExecuteDamageReduction(
        SkillData skill,
        List<PlayerBattle> allyTargets
    )
    {
        List<PlayerBattle> targets = ResolveAllyTargets(
            skill,
            allyTargets
        );

        for (int i = 0; i < targets.Count; i++)
        {
            targets[i]?.ApplyDamageReduction(
                skill.statModifierPercent,
                skill.statModifierDuration
            );
        }
    }

    private void ExecuteDebuffDef(
        SkillData skill,
        List<EnemyBattle> enemyTargets,
        float bonus = 1f
    )
    {
        List<EnemyBattle> targets = ResolveEnemyTargets(
            skill,
            enemyTargets
        );

        for (int i = 0; i < targets.Count; i++)
        {
            if (targets[i] == null)
            {
                continue;
            }

            if (skill.damageMultiplier > 0f)
            {
                int damage = CalculateDamage(
                    skill,
                    targets[i].CurrentDef
                );

                targets[i].TakeDamage(Mathf.Max(1, Mathf.RoundToInt(damage * bonus)));
            }

            if (skill.effectType == SkillEffectType.DebuffAtk)
                targets[i].ApplyAtkDebuff(skill.statModifierPercent, skill.statModifierDuration);
            else
                targets[i].ApplyDefDebuff(skill.statModifierPercent, skill.statModifierDuration);
        }
    }

    private void ExecuteRevive(
        SkillData skill,
        List<PlayerBattle> allyTargets
    )
    {
        if (allyTargets == null)
        {
            return;
        }

        for (int i = 0; i < allyTargets.Count; i++)
        {
            if (allyTargets[i] != null && allyTargets[i].IsDead)
            {
                allyTargets[i].Revive(skill.reviveHpPercent);
                return;
            }
        }
    }

    // Analyze: HP dan DEF musuh tampil di atasnya, dan intent musuh itu
    // menampilkan dua aksi berikutnya sampai battle selesai.
    private void ExecuteAnalyze(SkillData skill, List<EnemyBattle> enemyTargets)
    {
        List<EnemyBattle> targets = ResolveEnemyTargets(skill, enemyTargets);

        foreach (EnemyBattle target in targets)
        {
            if (target == null || target.IsDead)
            {
                continue;
            }

            target.RevealIntents();
            BattleHitReaction.For(target).Label(
                $"HP {target.CurrentHP}/{target.maxHP}  DEF {target.CurrentDef}",
                new Color(0.85f, 0.9f, 1f)
            );

            // Titik lemah: damage party ke musuh ini naik beberapa ronde.
            if (skill.statModifierPercent > 0f)
            {
                target.ApplyExposed(skill.statModifierPercent, Mathf.Max(1, skill.statModifierDuration));
            }
        }
    }

    // Sesuai Tabel 3.3: damage area x1,5 ATK karakter utama ke SELURUH
    // musuh sambil menembus pertahanan mereka, sekaligus memulihkan 30%
    // HP maksimal seluruh party. Skill ini baru terbuka setelah relik
    // disatukan menjadi Coreflame - World dan hanya bisa dipakai sekali
    // per pertarungan (diatur lewat SkillData.oncePerBattle).
    private void ExecuteCoreflameResonance(
        SkillData skill,
        List<PlayerBattle> allyTargets,
        List<EnemyBattle> enemyTargets
    )
    {
        if (enemyTargets != null)
        {
            for (int i = 0; i < enemyTargets.Count; i++)
            {
                EnemyBattle target = enemyTargets[i];

                if (target == null || target.IsDead)
                {
                    continue;
                }

                // targetDef = 0: serangan ini menembus pertahanan musuh.
                target.TakeDamage(CalculateDamage(skill, 0));
            }
        }

        if (allyTargets == null)
        {
            return;
        }

        for (int i = 0; i < allyTargets.Count; i++)
        {
            PlayerBattle ally = allyTargets[i];

            if (ally == null || !ally.HasOwnHp)
            {
                continue;
            }

            ally.Heal(Mathf.RoundToInt(ally.maxHP * 0.3f));
        }
    }

    private int CalculateDamage(SkillData skill, int targetDef)
    {
        float attack = baseAtk * atkBuffMultiplier;

        // Bram's Wristband: Attack biasa memakai pengali 1,2.
        if (skill.isBasicAttack && BattleManager.instance != null)
        {
            attack *= BattleManager.instance.Lantern.AttackMultiplier;
        }

        int raw = Mathf.RoundToInt(attack * skill.damageMultiplier) -
            targetDef;

        return Mathf.Max(1, raw);
    }

    private List<EnemyBattle> ResolveEnemyTargets(
        SkillData skill,
        List<EnemyBattle> enemyTargets
    )
    {
        if (enemyTargets == null)
        {
            return new List<EnemyBattle>();
        }

        if (skill == null || skill.targetType == SkillTargetType.AllEnemies)
        {
            return enemyTargets;
        }

        if (skill.targetType == SkillTargetType.RandomEnemies)
        {
            return enemyTargets.FindAll(e => e != null && !e.IsDead);
        }

        for (int i = 0; i < enemyTargets.Count; i++)
        {
            if (enemyTargets[i] != null && !enemyTargets[i].IsDead)
            {
                return new List<EnemyBattle> { enemyTargets[i] };
            }
        }

        return new List<EnemyBattle>();
    }

    private List<PlayerBattle> ResolveAllyTargets(
        SkillData skill,
        List<PlayerBattle> allyTargets
    )
    {
        if (skill.targetType == SkillTargetType.Self)
        {
            return new List<PlayerBattle> { this };
        }

        // Skill dukungan hanya berlaku untuk anggota party yang punya
        // status HP, yaitu kedua bayangan teman. Tanpa saringan ini,
        // LowestHpAlly selalu memilih MC -- HP-nya 0/100 sehingga
        // persentasenya selalu paling rendah.
        List<PlayerBattle> healable = new List<PlayerBattle>();

        if (allyTargets != null)
        {
            for (int i = 0; i < allyTargets.Count; i++)
            {
                if (allyTargets[i] != null && allyTargets[i].HasOwnHp)
                {
                    healable.Add(allyTargets[i]);
                }
            }
        }

        if (healable.Count == 0)
        {
            return new List<PlayerBattle>();
        }

        switch (skill.targetType)
        {
            case SkillTargetType.AllAllies:
                return healable;

            case SkillTargetType.LowestHpAlly:
                PlayerBattle lowest = null;

                for (int i = 0; i < healable.Count; i++)
                {
                    if (healable[i].IsDead)
                    {
                        continue;
                    }

                    if (
                        lowest == null ||
                        healable[i].HpPercent < lowest.HpPercent
                    )
                    {
                        lowest = healable[i];
                    }
                }

                return lowest != null
                    ? new List<PlayerBattle> { lowest }
                    : new List<PlayerBattle>();

            default:
                // SingleAlly: pakai target yang dipilih pemain kalau ada
                // (BattleManager menaruhnya di urutan pertama), kalau
                // tidak jatuh ke anggota hidup pertama.
                for (int i = 0; i < healable.Count; i++)
                {
                    if (!healable[i].IsDead)
                    {
                        return new List<PlayerBattle> { healable[i] };
                    }
                }

                return new List<PlayerBattle>();
        }
    }

    private Transform GetAttackTarget()
    {
        if (
            BattleManager.instance == null ||
            BattleManager.instance.enemy == null
        )
        {
            return null;
        }

        return BattleManager.instance.enemy.transform;
    }

    private void StartAction(
        string trigger,
        Transform lungeTarget,
        int hits,
        System.Action<int> onHit,
        System.Action onStart = null
    )
    {
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
            transform.position = homePosition;
        }

        actionRoutine = StartCoroutine(
            ActionRoutine(trigger, lungeTarget, hits, onHit, onStart)
        );
    }

    // Maju dulu (serangan jarak dekat), baru animasi diputar di depan
    // sasaran; damage masuk di frame benturan clip; setelah clip habis
    // kembali ke tempat. Tinggi tetap di lantai party walau titik spawn
    // musuh lebih tinggi.
    private IEnumerator ActionRoutine(
        string trigger,
        Transform lungeTarget,
        int hits,
        System.Action<int> onHit,
        System.Action onStart
    )
    {
        BattleImpactRelay.Ensure(animator);
        onStart?.Invoke();

        if (lungeTarget != null)
        {
            Vector3 approach = Vector3.Lerp(
                homePosition,
                lungeTarget.position,
                attackApproachFraction
            );
            approach.y = homePosition.y;

            yield return MoveTo(approach, moveForwardDuration);
        }

        yield return BattleTiming.PlayTimed(
            animator,
            trigger,
            hits,
            onHit,
            maxAnimationWaitDuration
        );

        if (lungeTarget != null)
        {
            yield return MoveTo(homePosition, moveBackDuration);
        }

        BattleCamera.Home();
        actionRoutine = null;
    }

    private IEnumerator MoveTo(Vector3 destination, float duration)
    {
        Vector3 start = transform.position;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;

            transform.position = Vector3.Lerp(
                start,
                destination,
                Mathf.Clamp01(elapsed / duration)
            );

            yield return null;
        }

        transform.position = destination;
    }
}

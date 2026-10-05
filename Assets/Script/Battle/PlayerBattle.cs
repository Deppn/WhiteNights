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
        "Centang untuk karakter yang PUNYA status HP dan bisa jadi " +
        "sasaran musuh (kedua bayangan teman). Kosongkan untuk karakter " +
        "utama: sesuai proposal, MC tidak punya status HP, tidak menjadi " +
        "target serangan musuh, dan pertarungan hanya dianggap kalah " +
        "kalau KEDUA bayangan teman gugur. Kalau Role = MC, field ini " +
        "otomatis dimatikan saat Start()."
    )]
    public bool hasOwnHp = true;

    [Header("Stats")]
    public int baseAtk = 20;
    public int baseDef = 10;

    private int defDebuffAmount;
    private int defDebuffTurnsRemaining;

    private float atkBuffMultiplier = 1f;
    private int atkBuffTurnsRemaining;

    private float damageReductionMultiplier = 1f;
    private int damageReductionTurnsRemaining;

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
    private Coroutine attackMoveRoutine;

    // Cooldown skill (Tabel 3.3 proposal). Dihitung per SKILL, berkurang
    // satu setiap ronde lewat TickStatusTurn().
    private readonly Dictionary<SkillData, int> skillCooldowns =
        new Dictionary<SkillData, int>();

    // Skill yang ditandai Once Per Battle (mis. Coreflame Resonance).
    private readonly HashSet<SkillData> usedOncePerBattleSkills =
        new HashSet<SkillData>();

    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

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

        if (role == PartyRole.MC)
        {
            hasOwnHp = false;
        }

        currentHP = hasOwnHp ? maxHP : 0;

        if (skills == null || skills.Count == 0)
        {
            skills = GetSkillsForRole(role);
        }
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
        if (skill == null || !skill.IsUnlocked())
        {
            return false;
        }

        if (skill.oncePerBattle && usedOncePerBattleSkills.Contains(skill))
        {
            return false;
        }

        return GetCooldownRemaining(skill) <= 0;
    }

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

        isDead = false;
        currentHP = hasOwnHp ? maxHP : 0;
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
            if (skills[i] != null && skills[i].IsUnlocked())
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
        if (animator == null || string.IsNullOrWhiteSpace(triggerName))
        {
            return;
        }

        for (int i = 0; i < animator.parameterCount; i++)
        {
            AnimatorControllerParameter parameter = animator.GetParameter(i);

            if (
                parameter.type == AnimatorControllerParameterType.Trigger &&
                parameter.name == triggerName
            )
            {
                animator.SetTrigger(triggerName);
                return;
            }
        }
    }

    public void Attack()
    {
        SetAnimatorTrigger("Attack");

        Transform target = GetAttackTarget();

        if (target == null)
        {
            return;
        }

        PlayApproachAndReturn(target.position);
    }

    // Method lama, dipertahankan supaya alur QTE lama (BattleManager.SkillRoutine)
    // tetap kompatibel. Untuk skill baru pakai UseSkill(SkillData, ...).
    public void Skill()
    {
        SetAnimatorTrigger("Skill");
    }

    public void Defend()
    {
        SetAnimatorTrigger("Defend");
    }

    public void TakeDamage(int damage)
    {
        // MC tidak punya status HP dan tidak menjadi target serangan
        // musuh. Dijaga di sini juga, bukan cuma di pemilihan target,
        // supaya efek area musuh pun tidak pernah mengenainya.
        if (isDead || !hasOwnHp)
        {
            return;
        }

        int finalDamage = Mathf.Max(
            1,
            Mathf.RoundToInt(damage * damageReductionMultiplier)
        );

        currentHP -= finalDamage;

        SetAnimatorTrigger("Hit");

        Debug.Log($"{characterName} HP: {currentHP}");

        if (currentHP <= 0)
        {
            currentHP = 0;
            isDead = true;
            Debug.Log($"{characterName} Dead");
        }
    }

    public void Heal(int amount)
    {
        if (isDead || amount <= 0 || !hasOwnHp)
        {
            return;
        }

        currentHP = Mathf.Min(maxHP, currentHP + amount);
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
    }

    public void ApplyAtkBuff(float percent, int turns)
    {
        atkBuffMultiplier = 1f + percent / 100f;
        atkBuffTurnsRemaining = turns;
    }

    public void ApplyDamageReduction(float percent, int turns)
    {
        damageReductionMultiplier = Mathf.Clamp01(1f - percent / 100f);
        damageReductionTurnsRemaining = turns;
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

        SetAnimatorTrigger(
            string.IsNullOrWhiteSpace(skill.animationTrigger)
                ? "Skill"
                : skill.animationTrigger
        );

        Transform lungeTarget = ResolveLungeTarget(
            skill,
            enemyTargets
        );

        if (lungeTarget != null)
        {
            PlayApproachAndReturn(lungeTarget.position);
        }

        switch (skill.effectType)
        {
            case SkillEffectType.Damage:
                ExecuteDamage(skill, enemyTargets);
                break;

            case SkillEffectType.Heal:
                ExecuteHeal(skill, allyTargets);
                break;

            case SkillEffectType.BuffAtk:
                ExecuteBuffAtk(skill, allyTargets);
                break;

            case SkillEffectType.DebuffDef:
                ExecuteDebuffDef(skill, enemyTargets);
                break;

            case SkillEffectType.DamageReduction:
                ExecuteDamageReduction(skill, allyTargets);
                break;

            case SkillEffectType.Revive:
                ExecuteRevive(skill, allyTargets);
                break;

            case SkillEffectType.Analyze:
                ExecuteAnalyze(enemyTargets);
                break;

            case SkillEffectType.CoreflameResonance:
                ExecuteCoreflameResonance(skill, allyTargets, enemyTargets);
                break;
        }
    }

    private Transform ResolveLungeTarget(
        SkillData skill,
        List<EnemyBattle> enemyTargets
    )
    {
        if (
            skill.effectType != SkillEffectType.Damage &&
            skill.effectType != SkillEffectType.DebuffDef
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

    private void ExecuteDamage(
        SkillData skill,
        List<EnemyBattle> enemyTargets
    )
    {
        List<EnemyBattle> targets = ResolveEnemyTargets(
            skill,
            enemyTargets
        );

        for (int t = 0; t < targets.Count; t++)
        {
            EnemyBattle target = targets[t];

            if (target == null || target.IsDead)
            {
                continue;
            }

            for (int hit = 0; hit < Mathf.Max(1, skill.hitCount); hit++)
            {
                if (Random.Range(0, 100) >= skill.accuracy)
                {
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

                target.TakeDamage(damage);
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
        List<EnemyBattle> enemyTargets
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

                targets[i].TakeDamage(damage);
            }

            targets[i].ApplyDefDebuff(
                skill.statModifierPercent,
                skill.statModifierDuration
            );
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

    private void ExecuteAnalyze(List<EnemyBattle> enemyTargets)
    {
        if (enemyTargets == null)
        {
            return;
        }

        for (int i = 0; i < enemyTargets.Count; i++)
        {
            EnemyBattle target = enemyTargets[i];

            if (target == null)
            {
                continue;
            }

            string message =
                $"{target.characterName}: HP " +
                $"{target.CurrentHP}/{target.maxHP}, " +
                $"DEF {target.CurrentDef}, " +
                $"Kelemahan: {target.weakness}";

            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(message);
            }
            else
            {
                Debug.Log(message);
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

        if (skill.targetType == SkillTargetType.AllEnemies)
        {
            return enemyTargets;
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

    private void PlayApproachAndReturn(Vector3 targetPosition)
    {
        if (attackMoveRoutine != null)
        {
            StopCoroutine(attackMoveRoutine);
        }

        attackMoveRoutine = StartCoroutine(
            AttackMoveRoutine(targetPosition)
        );
    }

    private IEnumerator AttackMoveRoutine(Vector3 targetPosition)
    {
        Vector3 approachPosition = Vector3.Lerp(
            homePosition,
            targetPosition,
            attackApproachFraction
        );

        // Maju
        yield return MoveTo(approachPosition, moveForwardDuration);

        // Tunggu animasi attack/skill (sudah di-trigger sebelum lunge ini
        // dipanggil) benar-benar selesai diputar, baru balik ke tempat.
        yield return WaitForAnimationToFinish();

        // Balik ke tempat
        yield return MoveTo(homePosition, moveBackDuration);

        attackMoveRoutine = null;
    }

    private IEnumerator WaitForAnimationToFinish()
    {
        if (animator == null)
        {
            yield break;
        }

        float elapsed = 0f;

        // SetTrigger butuh beberapa frame untuk benar-benar mulai
        // bertransisi ke state attack/skill -- tunggu transisi itu selesai
        // dulu supaya tidak salah baca state idle sebagai "sudah selesai".
        while (
            animator.IsInTransition(0) &&
            elapsed < maxAnimationWaitDuration
        )
        {
            elapsed += Time.deltaTime;
            yield return null;
        }

        // Lalu tunggu clip di state saat ini selesai diputar satu putaran
        // penuh (normalizedTime mencapai 1).
        while (
            animator.GetCurrentAnimatorStateInfo(0).normalizedTime < 1f &&
            !animator.IsInTransition(0) &&
            elapsed < maxAnimationWaitDuration
        )
        {
            elapsed += Time.deltaTime;
            yield return null;
        }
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

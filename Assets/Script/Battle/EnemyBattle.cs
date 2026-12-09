using UnityEngine;
using System.Collections;
using System.Collections.Generic;

// Serangan khusus bos (EnemyBattle.specialRotation). Angka tetap supaya prefab tidak berubah.
public enum BossSpecial
{
    HammerQte = 0,
    SurvivorSwarm = 1,
    ClickTargets = 2
}

// Empat musuh pada Tabel 3.7 proposal. Nilai lama (ShadowGuardian = 1,
// ThreeFacedShadow = 2) sengaja dipertahankan angkanya supaya prefab
// yang sudah tersimpan tidak berubah peran diam-diam saat Unity membaca
// ulang serialisasinya -- keduanya sekarang jadi alias Shadow Warden dan
// Dream Dragon.
public enum EnemyRole
{
    Custom = 0,
    ShadowGuardian = 1,
    ThreeFacedShadow = 2,
    ShadowWarden = 3,
    Monarch = 4,
    Snowolf = 5,
    DreamDragon = 6,
    Cateracta = 7,
    Heavenwing = 8,
    Tyrannodrake = 9
}

public class EnemyBattle : MonoBehaviour
{
    public string characterName = "Enemy";

    [Tooltip("Teks bebas, dipakai skill Analyze milik MC. Boleh kosong.")]
    public string weakness = "-";

    public int maxHP = 100;
    private int currentHP;
    private bool isDead;

    [Header("Stats")]
    public int baseAtk = 15;
    public int baseDef = 5;

    [Tooltip("SPD: makin tinggi makin awal giliran di tiap ronde (mode urutan Speed).")]
    [Min(1)]
    public int speed = 10;

    [Tooltip(
        "Nilai EXP musuh ini untuk pool encounter (Tabel 3.16), dibagi ke " +
        "party dengan Glow Share saat menang. -1 = otomatis dari nama " +
        "musuh proposal (Shadow Warden 90, Monarch 180, Snowolf 120, " +
        "Dream Dragon 900, Cateracta 60, Heavenwing 135, Tyrannodrake 210)."
    )]
    public int expValue = -1;

    private int defDebuffAmount;
    private int defDebuffTurnsRemaining;
    private int atkDebuffAmount;
    private int atkDebuffTurnsRemaining;

    [Header("Jurus")]
    [Tooltip(
        "Kalau List Moves di bawah dikosongkan, 3 jurus musuh ini " +
        "otomatis diisi dari SkillDatabase sesuai Role saat Start(). " +
        "Isi manual di List Moves selalu didahulukan kalau ada isinya."
    )]
    public EnemyRole role = EnemyRole.Custom;

    public List<SkillData> moves = new List<SkillData>();

    [Header("Bos Rahasia")]
    [Tooltip("ON: intent (rencana aksi berikutnya) musuh ini tidak ditampilkan.")]
    public bool hideIntent = false;

    [Tooltip("Jumlah QTE beruntun dalam satu giliran musuh ini. Tiap QTE yang gagal = satu serangan masuk.")]
    [Min(1)]
    public int qteBarrage = 1;

    [Tooltip("ON: saat HP habis musuh tidak mati, tetapi mengalah (tetap berdiri).")]
    public bool yieldsInsteadOfDying = false;

    [Tooltip("Teks yang muncul di atas musuh saat mengalah.")]
    public string yieldLabel = "Yields";

    [Tooltip("Sprite yang dipakai saat mengalah, mis. menghadap depan. Boleh kosong.")]
    public Sprite yieldSprite;

    [Tooltip(
        "Urutan serangan bos per giliran, diulang terus. Kosong = serangan biasa. " +
        "HammerQte = QTE palu (Qte Barrage), SurvivorSwarm = minigame bertahan ala Vampire Survivors, " +
        "ClickTargets = Pop Quiz, klik lingkaran yang muncul acak di layar."
    )]
    public List<BossSpecial> specialRotation = new List<BossSpecial>();

    [Tooltip("Persen HP maksimum yang hilang dari setiap anggota party yang berdiri tiap kali terkena di minigame serangan khusus.")]
    [Range(0f, 50f)]
    public float specialHitPercent = 4f;

    private int specialIndex;

    public bool HasSpecials => specialRotation != null && specialRotation.Count > 0;

    /// <summary>Serangan khusus giliran ini, lalu maju ke berikutnya di urutan.</summary>
    public BossSpecial NextSpecial()
    {
        BossSpecial special = specialRotation[specialIndex % specialRotation.Count];
        specialIndex++;
        return special;
    }

    private Animator animator;
    private Coroutine actionRoutine;

    // Posisi di pola jurus dan apakah jurus wind-up sudah disiapkan.
    private int patternIndex;
    private bool charged;

    // Quench: aksi berikutnya batal. Analyze: dua intent berikutnya terlihat.
    private bool cancelNext;
    private bool intentsRevealed;

    public bool IntentsRevealed => intentsRevealed;

    // Fase bos (Dream Dragon): 1 normal, 2 Enrage (HP <= 50%), 3 (HP <= 35%).
    // Fase hanya naik; pergantiannya memakai satu giliran bos.
    public static float EnragePercent => BattleRules.Current.enragePercent;
    public static float FinalPhasePercent => BattleRules.Current.finalPhasePercent;
    private bool shelvesFallen;

    public int Phase { get; private set; } = 1;

    public bool HasPhases => PatternRole == EnemyRole.DreamDragon;

    private int TargetPhase =>
        !HasPhases ? Phase
        : HpPercent <= FinalPhasePercent ? 3
        : HpPercent <= EnragePercent ? Mathf.Max(Phase, 2)
        : Phase;

    private bool PhaseShiftPending => HasPhases && !isDead && TargetPhase > Phase;

    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

    // Level hasil EnemyScaling (0 = statistik prefab apa adanya).
    public int Level { get; set; }

    // True selama animasi serangan masih berjalan (sampai clip habis).
    public bool IsActing => actionRoutine != null;

    public float HpPercent =>
        maxHP > 0 ? (float)currentHP / maxHP * 100f : 0f;

    public int CurrentDef =>
        Mathf.Max(0, baseDef - defDebuffAmount);

    public int CurrentAtk =>
        Mathf.Max(1, baseAtk - atkDebuffAmount);

    void Start()
    {
        currentHP = maxHP;
        // Animator boleh di child (sprite yang digeser supaya menapak lantai).
        animator = GetComponentInChildren<Animator>();

        moves = HasPhases ? SkillDatabase.GetDreamDragonPhaseMoves(1) : BuildPattern(moves, PatternRole);
        Phase = 1;
        shelvesFallen = false;
        patternIndex = 0;
        charged = false;
        cancelNext = false;
        intentsRevealed = false;

        BattleImpactRelay.Ensure(animator);
        BattleHitReaction.For(this);
    }

    private static List<SkillData> GetMovesForRole(EnemyRole enemyRole)
    {
        switch (enemyRole)
        {
            case EnemyRole.ShadowGuardian:
            case EnemyRole.ShadowWarden:
                return SkillDatabase.GetShadowWardenMoves();

            case EnemyRole.Monarch:
                return SkillDatabase.GetMonarchMoves();

            case EnemyRole.Snowolf:
                return SkillDatabase.GetSnowolfMoves();

            case EnemyRole.ThreeFacedShadow:
            case EnemyRole.DreamDragon:
                return SkillDatabase.GetDreamDragonMoves();

            case EnemyRole.Cateracta:
                return SkillDatabase.GetCateractaMoves();

            case EnemyRole.Heavenwing:
                return SkillDatabase.GetHeavenwingMoves();

            case EnemyRole.Tyrannodrake:
                return SkillDatabase.GetTyrannodrakeMoves();

            default:
                return new List<SkillData>();
        }
    }

    // Role untuk pola jurus: field Role, atau nama musuh kalau Role = Custom.
    public EnemyRole PatternRole => role != EnemyRole.Custom ? role : RoleFromName(characterName);

    // Nama musuh proposal, plus monster Octopath di game yang disetarakan
    // dengan musuh proposal yang perannya paling mirip.
    public static EnemyRole RoleFromName(string enemyName)
    {
        switch (enemyName?.Trim())
        {
            case "Shadow Warden":
            case "Lajackal of the Sorrowful Moon":
            case "Forest Moth":
                return EnemyRole.ShadowWarden;

            case "Monarch":
            case "Grotesque Monster":
                return EnemyRole.Monarch;

            case "Snowolf":
            case "Emerald Direwolf":
                return EnemyRole.Snowolf;

            case "Dream Dragon": return EnemyRole.DreamDragon;
            case "Cateracta": return EnemyRole.Cateracta;
            case "Heavenwing": return EnemyRole.Heavenwing;
            case "Tyrannodrake": return EnemyRole.Tyrannodrake;
            default: return EnemyRole.Custom;
        }
    }

    // Pola jurus Tabel 3.15.
    // - List Moves kosong: pola penuh menurut Role/nama.
    // - Satu jurus (serangan dasar monster Octopath): jurus itu menjadi
    //   serangan dasar (animasi dan VFX miliknya), sisanya dari pola.
    // - Dua jurus atau lebih: susunan manual di Inspector dipakai apa adanya.
    private static List<SkillData> BuildPattern(List<SkillData> own, EnemyRole patternRole)
    {
        if (own != null && own.Count >= 2)
        {
            return own;
        }

        List<SkillData> pattern = GetMovesForRole(patternRole);

        if (own == null || own.Count == 0 || own[0] == null)
        {
            return pattern;
        }

        var built = new List<SkillData> { own[0] };
        for (int i = 1; i < pattern.Count; i++)
        {
            built.Add(pattern[i]);
        }

        return built;
    }

    // -------------------
    // Intent
    // -------------------

    // Aksi ke-n berikutnya tanpa mengubah keadaan (0 = yang tampil sebagai intent).
    public EnemyAction NextAction(int ahead = 0)
    {
        List<SkillData> list = moves;
        int index = patternIndex;
        bool isCharged = charged;
        int first = 0;

        // Pergantian fase bos selalu jadi aksi berikutnya, lalu pola fase baru.
        if (PhaseShiftPending)
        {
            if (ahead == 0)
            {
                return EnemyAction.PhaseShift(TargetPhase, !shelvesFallen);
            }

            list = SkillDatabase.GetDreamDragonPhaseMoves(TargetPhase);
            index = 0;
            isCharged = false;
            first = 1;
        }

        if (list == null || list.Count == 0)
        {
            return default;
        }

        for (int step = first; ; step++)
        {
            SkillData move = list[index % list.Count];
            bool charge = move != null && move.windUp && !isCharged;

            if (step >= ahead)
            {
                return new EnemyAction(move, charge, step == first && cancelNext);
            }

            if (charge)
            {
                isCharged = true;
            }
            else
            {
                isCharged = false;
                index++;
            }
        }
    }

    // Dipanggil BattleManager di awal giliran musuh: aksi intent dipakai
    // dan pola maju satu langkah.
    public EnemyAction TakeNextAction()
    {
        EnemyAction action = NextAction();

        // Bos berganti fase: pola baru dari awal. Quench tetap berlaku untuk
        // aksi sesudahnya.
        if (action.IsPhaseShift)
        {
            Phase = action.phase;
            shelvesFallen |= action.fallingShelves;
            moves = SkillDatabase.GetDreamDragonPhaseMoves(Phase);
            patternIndex = 0;
            charged = false;
            return action;
        }

        // Aksi bersiap yang batal harus diulang; serangan yang batal hilang.
        if (action.cancelled)
        {
            cancelNext = false;

            if (!action.charge)
            {
                charged = false;
                patternIndex++;
            }

            return action;
        }

        if (action.charge)
        {
            charged = true;
        }
        else
        {
            charged = false;
            patternIndex++;
        }

        return action;
    }

    public void CancelNextAction()
    {
        if (isDead)
        {
            return;
        }

        cancelNext = true;
        BattleHitReaction.For(this).Label("Next action cancelled", EnemyAction.ColorOf(IntentKind.Cancelled));
    }

    public void RevealIntents() => intentsRevealed = true;

    // Raungan pergantian fase (Enrage/Frenzy): kilat, getar, kamera spesial.
    public void ShiftPhase(EnemyAction action)
    {
        BattleCamera.Action(this, true);
        BattleHitReaction reaction = BattleHitReaction.For(this);
        reaction.Flash(0.7f, 0.45f);
        reaction.Shake(0.22f, 0.5f);
        reaction.Label(action.Label + "!", EnemyAction.ColorOf(IntentKind.PhaseShift));
    }

    // Aksi bersiap sebelum jurus wind-up: tidak menyerang, hanya memberi
    // tanda supaya pemain sempat Defend atau memakai Guard Order.
    public void Charge(SkillData move)
    {
        AudioDirector.Play("enemy_charge", 0.8f);
        BattleCamera.Action(this, false);
        BattleHitReaction reaction = BattleHitReaction.For(this);
        reaction.Flash(0.45f, 0.3f);
        reaction.Label("Charging " + (move != null ? move.skillName : string.Empty), EnemyAction.ColorOf(IntentKind.Charging));
    }

    public int ExpValue => expValue >= 0 ? expValue : DefaultExp(characterName, role);

    // Tabel 3.16 menurut nama (lihat RoleFromName); kalau nama tidak dikenal,
    // menurut Role (alias lama ShadowGuardian/ThreeFacedShadow tidak dipakai).
    public static int DefaultExp(string enemyName, EnemyRole enemyRole)
    {
        if (enemyName?.Trim() == "Elite Monarch")
        {
            return 0;
        }

        EnemyRole byName = RoleFromName(enemyName);
        return ExpForRole(byName != EnemyRole.Custom ? byName : enemyRole);
    }

    private static int ExpForRole(EnemyRole enemyRole)
    {
        switch (enemyRole)
        {
            case EnemyRole.Monarch: return 180;
            case EnemyRole.Snowolf: return 120;
            case EnemyRole.DreamDragon: return 900;
            case EnemyRole.Cateracta: return 60;
            case EnemyRole.Heavenwing: return 135;
            case EnemyRole.Tyrannodrake: return 210;
            default: return 90;
        }
    }

    // Statistik Tabel 3.7. Dipakai Tools > Battle > Terapkan Statistik
    // Musuh supaya nilai di prefab tidak perlu diketik ulang satu-satu.
    public static bool TryGetRoleStats(
        EnemyRole enemyRole,
        out string displayName,
        out int hp,
        out int atk,
        out int def
    )
    {
        switch (enemyRole)
        {
            case EnemyRole.ShadowGuardian:
            case EnemyRole.ShadowWarden:
                displayName = "Shadow Warden";
                hp = 100; atk = 15; def = 5;
                return true;

            case EnemyRole.Monarch:
                displayName = "Monarch";
                hp = 140; atk = 20; def = 8;
                return true;

            case EnemyRole.Snowolf:
                displayName = "Snowolf";
                hp = 80; atk = 18; def = 3;
                return true;

            case EnemyRole.ThreeFacedShadow:
            case EnemyRole.DreamDragon:
                displayName = "Dream Dragon";
                hp = 300; atk = 30; def = 10;
                return true;

            default:
                displayName = null;
                hp = 0; atk = 0; def = 0;
                return false;
        }
    }

    // Musuh menyerang dari tempatnya sendiri, tidak maju ke arah party.
    public void Attack()
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
    }

    // damageTaken: pengali damage dari QTE bertahan (0,5 kalau berhasil),
    // berlaku untuk seluruh hit dan sasaran serangan ini.
    public void UseMove(
        SkillData move,
        List<PlayerBattle> partyTargets,
        float damageTaken = 1f
    )
    {
        if (move == null)
        {
            Attack();
            return;
        }

        // Sasaran dikunci di awal; damage masuk di frame benturan clip.
        List<PlayerBattle> targets = ResolvePartyTargets(
            move,
            partyTargets
        );

        BattleVfxEntry vfx = BattleVfx.EntryFor(move, true);
        bool special = vfx != null && vfx.special;
        var vfxTargets = new List<Component>(targets);

        StartAction(Mathf.Max(1, move.hitCount), hit =>
        {
            BattleVfx.PlayHits(move, vfxTargets, true, hit);

            for (int t = 0; t < targets.Count; t++)
            {
                PlayerBattle target = targets[t];

                if (target == null || target.IsDead)
                {
                    continue;
                }

                if (Random.Range(0, 100) >= move.accuracy)
                {
                    BattleHitReaction.For(target).Miss();
                    continue;
                }

                target.NotifyAttackedBy(this);
                target.TakeDamage(CalculateDamage(move, target.CurrentDef), damageTaken);
            }
        }, () =>
        {
            BattleCamera.Action(this, special);
            BattleVfx.PlayCast(move, this, true);
        });
    }

    // Serangan dengan damage tetap (musuh tanpa daftar Moves).
    public void AttackTarget(PlayerBattle target, int damage)
    {
        StartAction(1, hit =>
        {
            if (target == null || target.IsDead) return;
            BattleVfx.PlayHits(null, new List<Component> { target }, true, hit);
            target.TakeDamage(damage);
        }, () => BattleCamera.Action(this, false));
    }

    private void StartAction(int hits, System.Action<int> onHit, System.Action onStart = null)
    {
        if (actionRoutine != null)
        {
            StopCoroutine(actionRoutine);
        }

        actionRoutine = StartCoroutine(ActionRoutine(hits, onHit, onStart));
    }

    private IEnumerator ActionRoutine(int hits, System.Action<int> onHit, System.Action onStart)
    {
        BattleImpactRelay.Ensure(animator);
        onStart?.Invoke();

        yield return BattleTiming.PlayTimed(animator, "Attack", hits, onHit, 4f);

        BattleCamera.Home();
        actionRoutine = null;
    }

    // Debuff DEF tidak saling menimpa: yang lebih kuat dan lebih lama yang
    // dipakai (mis. Fenn's Spare Glasses -20% tidak melemahkan Break Guard -40%).
    /// <summary>
    /// Pengali serangan musuh ke party (31 Okt, playtest): dulu satu pukulan Lv 1 hanya
    /// ±7% HP, jadi menahan serangan (Corin) tidak terasa perlu.
    /// </summary>
    public static float DamageScale => BattleRules.Current.enemyDamageScale;

    private float exposedMultiplier = 1f;
    private int exposedTurnsRemaining;

    /// <summary>Titik lemah ditemukan (Analyze): sementara menerima damage lebih besar.</summary>
    public bool IsExposed => exposedTurnsRemaining > 0;

    public void ApplyExposed(float percent, int turns)
    {
        exposedMultiplier = Mathf.Max(IsExposed ? exposedMultiplier : 1f, 1f + percent / 100f);
        exposedTurnsRemaining = Mathf.Max(exposedTurnsRemaining, turns);
        BattleHitReaction.For(this).Label("Weak point: +" + Mathf.RoundToInt(percent) + "% damage", new Color(1f, 0.85f, 0.4f));
    }

    public void ApplyDefDebuff(float percent, int turns)
    {
        defDebuffAmount = Mathf.Max(defDebuffTurnsRemaining > 0 ? defDebuffAmount : 0, Mathf.RoundToInt(baseDef * percent / 100f));
        defDebuffTurnsRemaining = Mathf.Max(defDebuffTurnsRemaining, turns);
        BattleHitReaction.For(this).Label("DEF -" + Mathf.RoundToInt(percent) + "%", new Color(0.75f, 0.6f, 1f));
    }

    // Debuff ATK (Wren): sama seperti DEF, yang lebih kuat dan lebih lama yang dipakai.
    public void ApplyAtkDebuff(float percent, int turns)
    {
        atkDebuffAmount = Mathf.Max(atkDebuffTurnsRemaining > 0 ? atkDebuffAmount : 0, Mathf.RoundToInt(baseAtk * percent / 100f));
        atkDebuffTurnsRemaining = Mathf.Max(atkDebuffTurnsRemaining, turns);
        BattleHitReaction.For(this).Label("ATK -" + Mathf.RoundToInt(percent) + "%", new Color(0.55f, 0.8f, 1f));
    }

    public void TickStatusTurn()
    {
        if (exposedTurnsRemaining > 0 && --exposedTurnsRemaining <= 0)
        {
            exposedMultiplier = 1f;
        }

        if (atkDebuffTurnsRemaining > 0 && --atkDebuffTurnsRemaining <= 0)
        {
            atkDebuffAmount = 0;
        }

        if (defDebuffTurnsRemaining > 0)
        {
            defDebuffTurnsRemaining--;

            if (defDebuffTurnsRemaining <= 0)
            {
                defDebuffAmount = 0;
            }
        }
    }

    public void TakeDamage(int damage)
    {
        if (isDead)
        {
            return;
        }

        // Titik lemah (Analyze): semua damage dari party lebih besar.
        if (IsExposed && damage > 0)
        {
            damage = Mathf.RoundToInt(damage * exposedMultiplier);
        }

        // Cheat One Hit (menu Select Day): pukulan apa pun menghabiskan HP.
        if (BattleCheats.OneHit && damage > 0)
        {
            damage = Mathf.Max(damage, currentHP);
        }

        currentHP -= damage;

        BattleHitReaction.For(this).Hit(damage, damage >= maxHP * 0.2f);
        Debug.Log($"{characterName} HP: {currentHP}");

        if (currentHP <= 0)
        {
            currentHP = 0;
            isDead = true;

            Debug.Log($"{characterName} Dead");

            if (yieldsInsteadOfDying)
            {
                ShowYield();
            }
            else if (animator != null)
            {
                animator.SetTrigger("Die");
            }

            // Tidak langsung pindah scene di sini lagi -- battle bisa
            // punya lebih dari 1 musuh. BattleManager yang memeriksa
            // apakah SEMUA musuh sudah kalah sebelum battle diakhiri.
            if (BattleManager.instance != null)
            {
                BattleManager.instance.NotifyEnemyDefeated();
            }
        }
    }

    // Mengalah, bukan kalah: tetap berdiri, menghadap depan, dan sedikit
    // menunduk tanpa efek mati.
    private void ShowYield()
    {
        SpriteFrameLoop loop = GetComponentInChildren<SpriteFrameLoop>();
        if (loop != null) loop.enabled = false;

        SpriteRenderer sprite = GetComponentInChildren<SpriteRenderer>();
        if (sprite != null && yieldSprite != null) sprite.sprite = yieldSprite;

        BattleHitReaction.For(this).Label(yieldLabel, new Color(0.95f, 0.88f, 0.62f));
    }

    // DEF anggota party ikut mengurangi damage, sama seperti DEF musuh
    // pada PlayerBattle.CalculateDamage -- sesuai subbab 2.2.7 proposal:
    // "DEF mengurangi dampak serangan yang diterima".
    private int CalculateDamage(SkillData move, int targetDef)
    {
        // Fury: battle yang berlarut membuat musuh makin ganas (BattleManager).
        // Bos berfase memakai Enrage/Frenzy-nya sendiri.
        float fury = BattleManager.instance != null && !HasPhases ? BattleManager.instance.EnemyFury : 1f;
        int raw =
            Mathf.RoundToInt(CurrentAtk * move.damageMultiplier * fury * DamageScale) - targetDef;

        return Mathf.Max(1, raw);
    }

    private List<PlayerBattle> ResolvePartyTargets(
        SkillData move,
        List<PlayerBattle> partyTargets
    )
    {
        if (partyTargets == null || partyTargets.Count == 0)
        {
            Transform fallback = GetAttackTarget();

            return fallback != null
                ? new List<PlayerBattle> {
                    fallback.GetComponent<PlayerBattle>()
                }
                : new List<PlayerBattle>();
        }

        if (move.targetType == SkillTargetType.AllAllies)
        {
            return partyTargets;
        }

        for (int i = 0; i < partyTargets.Count; i++)
        {
            if (partyTargets[i] != null && !partyTargets[i].IsDead)
            {
                return new List<PlayerBattle> { partyTargets[i] };
            }
        }

        return new List<PlayerBattle>();
    }

    // Cadangan kalau BattleManager tidak mengirim daftar target. Harus
    // memilih anggota yang BOLEH disasar -- karakter utama tidak pernah
    // jadi target serangan musuh (proposal subbab 2.2.7).
    private Transform GetAttackTarget()
    {
        if (BattleManager.instance == null)
        {
            return null;
        }

        List<PlayerBattle> party = BattleManager.instance.party;

        for (int i = 0; i < party.Count; i++)
        {
            if (party[i] != null && party[i].IsTargetable)
            {
                return party[i].transform;
            }
        }

        return null;
    }

}

using UnityEngine;
using System.Collections;
using System.Collections.Generic;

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
    DreamDragon = 6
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

    private int defDebuffAmount;
    private int defDebuffTurnsRemaining;

    [Header("Jurus")]
    [Tooltip(
        "Kalau List Moves di bawah dikosongkan, 3 jurus musuh ini " +
        "otomatis diisi dari SkillDatabase sesuai Role saat Start(). " +
        "Isi manual di List Moves selalu didahulukan kalau ada isinya."
    )]
    public EnemyRole role = EnemyRole.Custom;

    public List<SkillData> moves = new List<SkillData>();

    private Animator animator;

    public int CurrentHP => currentHP;
    public bool IsDead => isDead;

    public float HpPercent =>
        maxHP > 0 ? (float)currentHP / maxHP * 100f : 0f;

    public int CurrentDef =>
        Mathf.Max(0, baseDef - defDebuffAmount);

    void Start()
    {
        currentHP = maxHP;
        animator = GetComponent<Animator>();

        if (moves == null || moves.Count == 0)
        {
            moves = GetMovesForRole(role);
        }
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

            default:
                return new List<SkillData>();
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

    // Pilih 1 jurus secara acak dari daftar Moves. Kembalikan null
    // kalau daftar kosong (BattleManager lalu jatuh ke Attack() biasa).
    public SkillData ChooseMove()
    {
        if (moves == null || moves.Count == 0)
        {
            return null;
        }

        return moves[Random.Range(0, moves.Count)];
    }

    public void UseMove(
        SkillData move,
        List<PlayerBattle> partyTargets
    )
    {
        if (move == null)
        {
            Attack();
            return;
        }

        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }

        List<PlayerBattle> targets = ResolvePartyTargets(
            move,
            partyTargets
        );

        for (int t = 0; t < targets.Count; t++)
        {
            PlayerBattle target = targets[t];

            if (target == null || target.IsDead)
            {
                continue;
            }

            for (int hit = 0; hit < Mathf.Max(1, move.hitCount); hit++)
            {
                if (Random.Range(0, 100) >= move.accuracy)
                {
                    continue;
                }

                int damage = CalculateDamage(move, target.CurrentDef);
                target.TakeDamage(damage);
            }
        }
    }

    public void ApplyDefDebuff(float percent, int turns)
    {
        defDebuffAmount = Mathf.RoundToInt(baseDef * percent / 100f);
        defDebuffTurnsRemaining = turns;
    }

    public void TickStatusTurn()
    {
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

        currentHP -= damage;

        Debug.Log($"{characterName} HP: {currentHP}");

        if (currentHP <= 0)
        {
            currentHP = 0;
            isDead = true;

            Debug.Log($"{characterName} Dead");

            if (animator != null)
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

    // DEF anggota party ikut mengurangi damage, sama seperti DEF musuh
    // pada PlayerBattle.CalculateDamage -- sesuai subbab 2.2.7 proposal:
    // "DEF mengurangi dampak serangan yang diterima".
    private int CalculateDamage(SkillData move, int targetDef)
    {
        int raw =
            Mathf.RoundToInt(baseAtk * move.damageMultiplier) - targetDef;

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

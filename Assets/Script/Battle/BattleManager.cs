using System.Collections;
using UnityEngine;

public class BattleManager : MonoBehaviour
{
    public static BattleManager instance;

    [Header("References (assign in Inspector)")]
    public PlayerBattle player;
    public EnemyBattle enemy;
    public QTEManager qteManager;

    [Header("Settings")]
    public float playerAttackDelay = 0.8f;
    public float postAttackDelay = 1f;
    public int baseAttackDamage = 10;

    private bool playerTurn = true;

    void Awake()
    {
        if (instance == null) instance = this;
        else if (instance != this) Destroy(gameObject);
    }

    // -------------------
    // Registration API
    // Dipanggil oleh BattleSetup setelah spawn
    // -------------------
    public void RegisterPlayer(PlayerBattle p)
    {
        player = p;
    }

    public void RegisterEnemy(EnemyBattle e)
    {
        enemy = e;
    }

    // -------------------
    // UI / Button API
    // -------------------
    public void PlayerAttack()
    {
        if (!playerTurn) return;
        if (player == null || enemy == null)
        {
            Debug.LogWarning("Player or Enemy not assigned in BattleManager.");
            return;
        }

        StartCoroutine(PlayerAttackRoutine());
    }

    public void UseSkill()
    {
        if (!playerTurn) return;
        if (player == null)
        {
            Debug.LogWarning("Player not assigned in BattleManager.");
            return;
        }

        StartCoroutine(SkillRoutine());
    }

    public void Defend()
    {
        if (!playerTurn) return;
        if (player == null)
        {
            Debug.LogWarning("Player not assigned in BattleManager.");
            return;
        }

        playerTurn = false;
        player.Defend();
        // langsung giliran musuh setelah defend
        StartCoroutine(EnemyTurn());
    }

    // Dipanggil QTEManager ketika QTE selesai
    public void OnQTEResult(bool success, int successCount)
    {
        // Jalankan coroutine yang menangani animasi player -> hit -> enemy turn
        StartCoroutine(QTEAttackRoutine(success, successCount));
    }

    // -------------------
    // Routines / Coroutines
    // -------------------
    IEnumerator PlayerAttackRoutine()
    {
        playerTurn = false;

        // player animasi attack
        player.Attack();

        yield return new WaitForSeconds(playerAttackDelay);

        // hit calculation
        int damage = baseAttackDamage;
        enemy.TakeDamage(damage);

        yield return new WaitForSeconds(postAttackDelay);

        StartCoroutine(EnemyTurn());
    }

    IEnumerator SkillRoutine()
    {
        playerTurn = false;

        // putar animasi skill dulu (player.Skill triggers animator)
        player.Skill();

        // tunggu animasi skill selesai (sesuaikan)
        yield return new WaitForSeconds(1f);

        if (qteManager != null)
        {
            qteManager.StartQTE(4); // QTEManager akan memanggil OnQTEResult saat selesai
        }
        else
        {
            Debug.LogWarning("QTEManager not assigned in BattleManager inspector.");
            // kembalikan giliran agar tidak stuck
            playerTurn = true;
        }
    }

    IEnumerator QTEAttackRoutine(bool success, int successCount)
    {
        // pastikan player animasi attack (atau skill)
        player.Attack();

        yield return new WaitForSeconds(playerAttackDelay);

        // contoh rumus damage: setiap sukses +5, bonus if success (perfect) +10
        int damage = successCount * 5 + (success ? 10 : 0);

        if (enemy != null)
            enemy.TakeDamage(damage);

        yield return new WaitForSeconds(postAttackDelay);

        StartCoroutine(EnemyTurn());
    }

    IEnumerator EnemyTurn()
    {
        // jeda kecil sebelum enemy bergerak
        yield return new WaitForSeconds(0.5f);

        if (enemy == null)
        {
            Debug.LogWarning("Enemy is null in EnemyTurn.");
            playerTurn = true;
            yield break;
        }

        // enemy animasi attack (enemy hanya punya Attack)
        enemy.Attack();

        yield return new WaitForSeconds(playerAttackDelay);

        // contoh damage musuh (acak)
        int damage = Random.Range(5, 12);

        if (player != null)
            player.TakeDamage(damage);

        yield return new WaitForSeconds(postAttackDelay);

        // kembali ke giliran player
        playerTurn = true;
    }
}
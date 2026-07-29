using UnityEngine;
using UnityEngine.SceneManagement;
using System.Collections;

public class EnemyBattle : MonoBehaviour
{
    public int maxHP = 100;
    private int currentHP;

    private Animator animator;

    void Start()
    {
        currentHP = maxHP;
        animator = GetComponent<Animator>();
    }

    public void Attack()
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
    }

    public void TakeDamage(int damage)
    {
        currentHP -= damage;

        Debug.Log("Enemy HP: " + currentHP);

        if (currentHP <= 0)
        {
            StartCoroutine(EnemyDie());
        }
    }

    IEnumerator EnemyDie()
    {
        Debug.Log("Enemy Dead");

        // tandai trigger sudah selesai
        BattleState.clearedTriggers.Add(BattleState.currentTriggerID);

        yield return new WaitForSeconds(5f);

        BattleState.battleStarting = false;

        SceneManager.LoadScene(BattleState.returnScene);
    }
}
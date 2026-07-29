using UnityEngine;

public class PlayerBattle : MonoBehaviour
{
    public int maxHP = 100;
    private int currentHP;

    public Animator animator;

    void Start()
    {
        currentHP = maxHP;
    }

    public void Attack()
    {
        if (animator != null)
        {
            animator.SetTrigger("Attack");
        }
    }

    public void Skill()
    {
        if (animator != null)
        {
            animator.SetTrigger("Skill");
        }
    }

    public void Defend()
    {
        if (animator != null)
        {
            animator.SetTrigger("Defend");
        }
    }

    public void TakeDamage(int damage)
    {
        currentHP -= damage;

        if (animator != null)
        {
            animator.SetTrigger("Hit");
        }

        Debug.Log("Player HP: " + currentHP);

        if (currentHP <= 0)
        {
            Debug.Log("Player Dead");
        }
    }
}
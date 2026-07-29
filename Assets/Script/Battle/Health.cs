using UnityEngine;
using UnityEngine.UI;

public class Health : MonoBehaviour
{
    public int maxHP = 100;
    int currentHP;
    Slider hpBar;

    void Start()
    {
        currentHP = maxHP;
        if (hpBar != null)
        {
            hpBar.maxValue = maxHP;
            hpBar.value = currentHP;
        }
    }

    // dipanggil setelah Instantiate oleh BattleSetup untuk assign slider scene
    public void SetHPBar(Slider slider)
    {
        hpBar = slider;
        if (hpBar != null)
        {
            hpBar.maxValue = maxHP;
            hpBar.value = currentHP;
        }
    }

    public void TakeDamage(int damage)
    {
        currentHP -= damage;
        if (currentHP < 0) currentHP = 0;
        if (hpBar != null) hpBar.value = currentHP;
        Debug.Log($"{gameObject.name} HP: {currentHP}/{maxHP}");
        if (currentHP == 0) Die();
    }

    void Die()
    {
        Debug.Log(gameObject.name + " died");
        // tambahkan aksi death (animasi, disable, notify BattleManager) sesuai kebutuhan
    }

    public int GetHP() => currentHP;

    public void Heal(int amount)
    {
        currentHP = Mathf.Min(maxHP, currentHP + amount);
        if (hpBar != null) hpBar.value = currentHP;
    }
}
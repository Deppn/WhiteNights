using UnityEngine;

public class BattleSkillQTE : MonoBehaviour
{
    public QTEManager qteManager;

    public void UseSkill()
    {
        qteManager.StartQTE(4);
    }
}
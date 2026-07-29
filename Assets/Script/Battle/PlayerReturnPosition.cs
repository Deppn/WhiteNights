using UnityEngine;

public class PlayerReturnPosition : MonoBehaviour
{
    void Start()
    {
        if (BattleState.playerPosition != Vector3.zero)
        {
            transform.position = BattleState.playerPosition;

            // reset supaya tidak dipakai lagi
            BattleState.playerPosition = Vector3.zero;
        }
    }
}
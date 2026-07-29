using UnityEngine;
using UnityEngine.SceneManagement;

public class BattleTrigger : MonoBehaviour
{
    public string battleSceneName = "BattleScene";

    private string triggerID;
    private bool used = false;

    void Awake()
    {
        triggerID = gameObject.scene.name + "_" + transform.position.ToString();

        if (BattleState.clearedTriggers.Contains(triggerID))
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (used) return;
        if (BattleState.battleStarting) return;

        if (other.CompareTag("Player"))
        {
            used = true;
            BattleState.battleStarting = true;

            BattleState.returnScene = SceneManager.GetActiveScene().name;

            // spawn sedikit mundur supaya tidak langsung trigger lagi
            BattleState.playerPosition = other.transform.position - other.transform.forward * 0.5f;

            BattleState.currentTriggerID = triggerID;

            SceneManager.LoadScene(battleSceneName);
        }
    }
}
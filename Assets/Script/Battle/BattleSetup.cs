using UnityEngine;

public class BattleSetup : MonoBehaviour
{
    [Header("Prefabs")]
    public GameObject playerPrefab;
    public GameObject enemyPrefab;

    [Header("Spawn Points")]
    public Transform playerSpawn;
    public Transform enemySpawn;

    void Start()
    {
        SpawnCharacters();
    }

    void SpawnCharacters()
    {
        if (playerPrefab != null && playerSpawn != null)
        {
            GameObject playerObj = Instantiate(playerPrefab, playerSpawn.position, Quaternion.identity);

            PlayerBattle player = playerObj.GetComponent<PlayerBattle>();

            if (BattleManager.instance != null)
                BattleManager.instance.RegisterPlayer(player);
        }

        if (enemyPrefab != null && enemySpawn != null)
        {
            GameObject enemyObj = Instantiate(enemyPrefab, enemySpawn.position, Quaternion.identity);

            EnemyBattle enemy = enemyObj.GetComponent<EnemyBattle>();

            if (BattleManager.instance != null)
                BattleManager.instance.RegisterEnemy(enemy);
        }
    }
}
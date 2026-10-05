using UnityEngine;

public class BattleSetup : MonoBehaviour
{
    [Header("Party (MC, Female Friend, Male Friend)")]
    [Tooltip("Urutan prefab harus sejajar dengan urutan Player Spawns di bawah.")]
    public GameObject[] playerPrefabs;
    public Transform[] playerSpawns;

    [Header("Musuh")]
    [Tooltip("Urutan prefab harus sejajar dengan urutan Enemy Spawns di bawah.")]
    public GameObject[] enemyPrefabs;
    public Transform[] enemySpawns;

    [Header("Kamera Battle")]
    [Tooltip(
        "Kamera lokal scene ini yang menghadap formasi party/musuh. " +
        "Kamera persistent milik overworld (PersistentPlayerRig) ikut " +
        "terbawa DontDestroyOnLoad ke scene battle dan tetap menyala -- " +
        "field ini dipakai untuk mematikannya sementara supaya tidak " +
        "bentrok. Boleh dikosongkan kalau belum ada kamera battle sendiri."
    )]
    public Camera battleCamera;

    void Start()
    {
        PrepareBattleCamera();
        SpawnCharacters();
    }

    void PrepareBattleCamera()
    {
        if (PersistentPlayerRig.Instance != null)
        {
            // Battle scene tidak punya lantai di posisi rig persistent --
            // bekukan geraknya (termasuk gravitasi PlayerWalk) supaya tidak
            // jatuh ke void selama battle. Dipulihkan otomatis begitu
            // scene manapun berikutnya dimuat.
            PersistentPlayerRig.Instance.FreezeMovementForBattle();

            if (PersistentPlayerRig.Instance.MainCamera != null)
            {
                PersistentPlayerRig.Instance.MainCamera.gameObject.SetActive(false);
            }
        }

        if (battleCamera != null)
        {
            battleCamera.gameObject.SetActive(true);
        }
    }

    void SpawnCharacters()
    {
        if (BattleManager.instance == null)
        {
            Debug.LogWarning("BattleSetup: BattleManager belum ada di scene ini.");
            return;
        }

        SpawnParty();
        SpawnEnemies();

        BattleManager.instance.BeginBattle();
    }

    void SpawnParty()
    {
        if (playerPrefabs == null) return;

        int partySpawnCount = playerSpawns != null ? playerSpawns.Length : 0;

        if (playerPrefabs.Length > partySpawnCount)
        {
            Debug.LogError(
                $"[BattleSetup] Ada {playerPrefabs.Length} prefab party " +
                $"tapi hanya {partySpawnCount} Player Spawns. " +
                "Anggota party yang kelebihan tidak akan muncul.",
                this
            );
        }

        for (int i = 0; i < playerPrefabs.Length; i++)
        {
            GameObject prefab = playerPrefabs[i];

            if (prefab == null) continue;
            if (playerSpawns == null || i >= playerSpawns.Length) continue;

            Transform spawn = playerSpawns[i];
            if (spawn == null) continue;

            GameObject playerObj = Instantiate(
                prefab,
                spawn.position,
                Quaternion.identity
            );

            PlayerBattle playerBattle = playerObj.GetComponent<PlayerBattle>();

            if (playerBattle != null)
            {
                BattleManager.instance.RegisterPartyMember(playerBattle);
            }
        }
    }

    void SpawnEnemies()
    {
        // Kalau ada BattleTrigger/StoryBattleTrigger yang mengisi Encounter
        // (battle1/2/3/boss, dst), pakai daftar musuh dari situ. Kalau
        // tidak ada (battle dimulai langsung/dites di scene ini), pakai
        // Enemy Prefabs default yang diisi manual di Inspector.
        // pendingEncounter diisi trigger sebelum LoadScene. Setelah
        // dibaca, dipindah ke activeEncounter supaya Retry (yang memuat
        // ulang scene battle ini) tetap mendapat susunan musuh yang sama.
        if (BattleState.pendingEncounter != null)
        {
            BattleState.activeEncounter = BattleState.pendingEncounter;
            BattleState.pendingEncounter = null;
        }

        BattleEncounterData encounter = BattleState.activeEncounter;

        System.Collections.Generic.IList<GameObject> prefabsToSpawn =
            encounter != null &&
            encounter.enemyPrefabs != null &&
            encounter.enemyPrefabs.Count > 0
                ? encounter.enemyPrefabs
                : enemyPrefabs;

        if (prefabsToSpawn == null) return;

        // Kekurangan spawn point dulu membuat musuh terakhir hilang
        // diam-diam. Sekarang dilaporkan, karena susunan pertarungan
        // pada proposal memakai dua sampai tiga musuh per battle.
        int spawnCount = enemySpawns != null ? enemySpawns.Length : 0;

        if (prefabsToSpawn.Count > spawnCount)
        {
            Debug.LogError(
                $"[BattleSetup] Ada {prefabsToSpawn.Count} prefab musuh " +
                $"tapi hanya {spawnCount} Enemy Spawns. " +
                $"{prefabsToSpawn.Count - spawnCount} musuh tidak akan " +
                "muncul. Tambah Transform kosong sebagai titik spawn, " +
                "lalu masukkan ke daftar Enemy Spawns.",
                this
            );
        }

        for (int i = 0; i < prefabsToSpawn.Count; i++)
        {
            GameObject prefab = prefabsToSpawn[i];

            if (prefab == null) continue;
            if (enemySpawns == null || i >= enemySpawns.Length) continue;

            Transform spawn = enemySpawns[i];
            if (spawn == null) continue;

            GameObject enemyObj = Instantiate(
                prefab,
                spawn.position,
                Quaternion.identity
            );

            EnemyBattle enemyBattle = enemyObj.GetComponent<EnemyBattle>();

            if (enemyBattle != null)
            {
                BattleManager.instance.RegisterEnemyMember(enemyBattle);
            }
        }
    }
}

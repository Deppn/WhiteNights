using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-10000)]
public sealed class GameProgressManager : MonoBehaviour
{
    public static GameProgressManager Instance { get; private set; }

    public GameSaveData CurrentData { get; private set; }
    public string SaveFilePath => Path.Combine(Application.persistentDataPath, saveFileName);

    [Header("Save File")]
    [SerializeField] private string saveFileName = "savegame.json";

    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";
    [SerializeField, Min(0f)] private float sceneReadyDelay = 0.25f;

    private bool restorePlayerOnNextGameplayScene;
    private bool isQuitting;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null)
        {
            return;
        }

        GameObject managerObject = new GameObject(nameof(GameProgressManager));
        managerObject.AddComponent<GameProgressManager>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
        LoadSaveFromDisk(false);
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        SceneManager.activeSceneChanged += OnActiveSceneChanged;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.activeSceneChanged -= OnActiveSceneChanged;
        WatchInventory(null);
    }

    // Isi tas disimpan setiap kali berubah. Tanda "item sudah diambil" langsung masuk
    // PlayerPrefs, sedangkan isi tas dulu hanya disimpan saat pindah scene: Continue
    // setelah keluar game memulihkan tas lama sementara itemnya sudah hilang dari dunia.
    private InventoryManager watchedInventory;

    private void Update()
    {
        if (InventoryManager.Instance != watchedInventory) WatchInventory(InventoryManager.Instance);
    }

    private void WatchInventory(InventoryManager inventory)
    {
        if (watchedInventory != null) watchedInventory.InventoryChanged -= OnInventoryChanged;
        watchedInventory = inventory;
        if (watchedInventory != null) watchedInventory.InventoryChanged += OnInventoryChanged;
    }

    private void OnInventoryChanged()
    {
        Scene active = SceneManager.GetActiveScene();
        if (CurrentData == null || !CurrentData.hasStarted || !active.IsValid() || IsMainMenu(active.name)) return;
        CaptureInventoryIntoCurrentData();
        WriteCurrentSaveToDisk();
    }

    public void SetMainMenuSceneName(string sceneName)
    {
        if (!string.IsNullOrWhiteSpace(sceneName))
        {
            mainMenuSceneName = sceneName;
        }
    }

    public bool HasValidSave()
    {
        return TryGetSaveData(out _);
    }

    public bool TryGetSaveData(out GameSaveData saveData)
    {
        saveData = null;

        if (!LoadSaveFromDisk(false) || CurrentData == null)
        {
            return false;
        }

        if (!CurrentData.hasStarted || string.IsNullOrWhiteSpace(CurrentData.sceneName))
        {
            return false;
        }

        // Legacy area-one saves predate the split and use the old, smaller coordinates.
        if (CurrentData.sceneName == "Dungeon")
        {
            CurrentData.sceneName = "Dungeon 1.1";
            CurrentData.spawnId = "Dungeon_FromForest";
            CurrentData.hasPlayerTransform = false;
        }

        // Save lama yang terlanjur menunjuk scene battle (keluar game di tengah battle):
        // lanjut dari tujuan Retreat (BattleRules) karena encounter-nya sudah hilang.
        if (BattleState.IsBattleScene(CurrentData.sceneName))
        {
            CurrentData.sceneName = BattleRules.Current.retreatScene;
            CurrentData.spawnId = BattleRules.Current.retreatSpawnId;
            CurrentData.hasPlayerTransform = false;
        }

        if (!Application.CanStreamedLevelBeLoaded(CurrentData.sceneName))
        {
            Debug.LogWarning(
                $"Save ditemukan, tetapi scene '{CurrentData.sceneName}' belum ada di Build Profiles."
            );
            return false;
        }

        saveData = CurrentData;
        return true;
    }

    public bool PrepareNewGame(string firstSceneName, string firstSpawnId = "")
    {
        if (string.IsNullOrWhiteSpace(firstSceneName))
        {
            Debug.LogError("Nama scene awal New Game masih kosong.");
            return false;
        }

        if (!Application.CanStreamedLevelBeLoaded(firstSceneName))
        {
            Debug.LogError(
                $"Scene New Game '{firstSceneName}' belum dimasukkan ke Build Profiles > Scene List."
            );
            return false;
        }

        if (!ResetExistingProjectProgress())
        {
            return false;
        }

        BattleState.ResetSession();
        FieldTutorial.ResetForNewGame();
        DeleteSaveFileOnly();

        CurrentData = new GameSaveData
        {
            hasStarted = true,
            sceneName = firstSceneName,
            spawnId = firstSpawnId ?? string.Empty,
            hasPlayerTransform = false,
            inventoryItems =
                new System.Collections.Generic.List<InventorySaveEntryData>(),
            savedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")
        };

        restorePlayerOnNextGameplayScene = false;
        return WriteCurrentSaveToDisk();
    }

    public bool PrepareContinue(out string sceneName)
    {
        sceneName = string.Empty;

        if (!TryGetSaveData(out GameSaveData saveData))
        {
            return false;
        }

        sceneName = saveData.sceneName;
        BattleState.ResetSession();

        /*
         * Spawn ID lebih aman daripada posisi dunia ketika setiap scene
         * memakai koordinat map yang berbeda. Posisi tersimpan hanya menjadi
         * fallback jika save memang tidak memiliki Spawn ID.
         */
        restorePlayerOnNextGameplayScene =
            saveData.hasPlayerTransform &&
            string.IsNullOrWhiteSpace(saveData.spawnId);

        return true;
    }

    public void SaveNow(string spawnId = null)
    {
        Scene activeScene = SceneManager.GetActiveScene();

        if (!activeScene.IsValid() || IsMainMenu(activeScene.name))
        {
            return;
        }

        SaveSceneProgress(activeScene.name, spawnId, true);
    }

    public void SaveDestination(string destinationSceneName, string destinationSpawnId = "")
    {
        if (string.IsNullOrWhiteSpace(destinationSceneName))
        {
            return;
        }

        if (CurrentData == null)
        {
            CurrentData = new GameSaveData();
        }

        CurrentData.hasStarted = true;
        CurrentData.sceneName = destinationSceneName;
        CurrentData.spawnId = destinationSpawnId ?? string.Empty;
        CurrentData.hasPlayerTransform = false;
        CurrentData.savedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        CaptureInventoryIntoCurrentData();

        WriteCurrentSaveToDisk();
    }

    public void DeleteAllGameProgress()
    {
        if (!ResetExistingProjectProgress())
        {
            PlayerPrefs.DeleteAll();
            PlayerPrefs.Save();
        }

        DeleteSaveFileOnly();
        CurrentData = null;
        restorePlayerOnNextGameplayScene = false;
    }

    public void CleanupOldPersistentGameplayObjects()
    {
        if (PersistentPlayerRig.Instance != null)
        {
            Destroy(PersistentPlayerRig.Instance.gameObject);
        }

        if (PersistentGameSystems.Instance != null)
        {
            Destroy(PersistentGameSystems.Instance.gameObject);
        }

        if (InventoryUIController.Instance != null)
        {
            Destroy(InventoryUIController.Instance.gameObject);
        }

        if (InventoryManager.Instance != null)
        {
            Destroy(InventoryManager.Instance.gameObject);
        }

        if (GameHUD.Instance != null)
        {
            Destroy(GameHUD.Instance.gameObject);
        }

        DestroyPlayersInMenu();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || IsMainMenu(scene.name))
        {
            return;
        }

        StartCoroutine(HandleGameplaySceneReady(scene.name));
    }

    private void OnActiveSceneChanged(Scene previousScene, Scene nextScene)
    {
        if (!previousScene.IsValid() || IsMainMenu(previousScene.name))
        {
            return;
        }

        if (nextScene.IsValid() && IsMainMenu(nextScene.name))
        {
            SaveSceneProgress(previousScene.name, null, true);
        }
    }

    private IEnumerator HandleGameplaySceneReady(string loadedSceneName)
    {
        yield return null;

        if (sceneReadyDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(sceneReadyDelay);
        }

        if (restorePlayerOnNextGameplayScene && CurrentData != null)
        {
            RestorePlayerTransform(CurrentData);
        }

        restorePlayerOnNextGameplayScene = false;

        string currentSpawnId = CurrentData != null ? CurrentData.spawnId : string.Empty;
        SaveSceneProgress(loadedSceneName, currentSpawnId, true);
    }

    private void SaveSceneProgress(string sceneName, string spawnId, bool capturePlayer)
    {
        if (string.IsNullOrWhiteSpace(sceneName) || IsMainMenu(sceneName))
        {
            return;
        }

        // Scene battle bukan titik lanjut: tanpa data encounter, Continue memuat musuh lain
        // dan setelah menang tidak tahu harus kembali ke mana. Save tetap menunjuk scene
        // field tempat battle dimulai, jadi Continue kembali ke sana. Ruang rahasia Darius
        // (Easter) juga bukan titik lanjut (titik kembalinya hanya ada di memori).
        if (BattleState.IsBattleScene(sceneName) || sceneName == SecretRoomScene)
        {
            // Isi tas tetap disimpan (hadiah battle), titik lanjutnya tidak.
            if (CurrentData != null && CurrentData.hasStarted)
            {
                CaptureInventoryIntoCurrentData();
                WriteCurrentSaveToDisk();
            }

            return;
        }

        if (CurrentData == null)
        {
            CurrentData = new GameSaveData();
        }

        CurrentData.hasStarted = true;
        CurrentData.sceneName = sceneName;

        if (spawnId != null)
        {
            CurrentData.spawnId = spawnId;
        }

        if (capturePlayer)
        {
            Transform player = FindPlayerTransform();

            if (player != null)
            {
                CurrentData.hasPlayerTransform = true;
                CurrentData.playerPosition = player.position;
                CurrentData.playerRotation = player.rotation;
            }
        }

        // Spawn ID harus milik scene yang disimpan. Perjalanan yang tidak lewat portal (cahaya
        // putih dari ruang Darius, kembali dari battle, Select Day) tidak memperbarui spawn,
        // sehingga dulu tersimpan mis. "Dungeon 1.2" dengan spawn Forest dan Continue jatuh
        // keluar map. Bila tidak cocok, pakai spawn point terdekat dari posisi pemain.
        CurrentData.spawnId = SpawnInScene(sceneName, CurrentData.spawnId,
            CurrentData.hasPlayerTransform ? CurrentData.playerPosition : (Vector3?)null);

        CurrentData.savedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        CaptureInventoryIntoCurrentData();

        WriteCurrentSaveToDisk();
    }

    private const string SecretRoomScene = "Easter";

    private static string SpawnInScene(string sceneName, string spawnId, Vector3? near)
    {
        Scene scene = SceneManager.GetSceneByName(sceneName);
        if (!scene.IsValid() || !scene.isLoaded) return spawnId;

        if (!string.IsNullOrWhiteSpace(spawnId))
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (SceneSpawnPoint point in root.GetComponentsInChildren<SceneSpawnPoint>(true))
                {
                    if (point != null && string.Equals(point.SpawnId, spawnId, StringComparison.OrdinalIgnoreCase)) return spawnId;
                }
            }
        }

        SceneSpawnPoint nearest = PersistentPlayerRig.NearestSpawnPoint(scene, near);
        return nearest != null ? nearest.SpawnId : spawnId;
    }

    private void CaptureInventoryIntoCurrentData()
    {
        if (
            CurrentData != null &&
            InventoryManager.Instance != null
        )
        {
            InventoryManager.Instance.CaptureToSaveData(
                CurrentData
            );
        }
    }

    private bool LoadSaveFromDisk(bool logError)
    {
        if (!File.Exists(SaveFilePath))
        {
            CurrentData = null;
            return false;
        }

        try
        {
            string json = File.ReadAllText(SaveFilePath);
            CurrentData = JsonUtility.FromJson<GameSaveData>(json);
            return CurrentData != null;
        }
        catch (Exception exception)
        {
            CurrentData = null;

            if (logError)
            {
                Debug.LogError($"Gagal membaca save: {exception.Message}");
            }

            return false;
        }
    }

    private bool WriteCurrentSaveToDisk()
    {
        if (CurrentData == null)
        {
            return false;
        }

        try
        {
            string directory = Path.GetDirectoryName(SaveFilePath);

            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }

            string json = JsonUtility.ToJson(CurrentData, true);
            File.WriteAllText(SaveFilePath, json);
            return true;
        }
        catch (Exception exception)
        {
            Debug.LogError($"Gagal menyimpan game: {exception.Message}");
            return false;
        }
    }

    private void DeleteSaveFileOnly()
    {
        try
        {
            if (File.Exists(SaveFilePath))
            {
                File.Delete(SaveFilePath);
            }
        }
        catch (Exception exception)
        {
            Debug.LogError($"Gagal menghapus save: {exception.Message}");
        }
    }

    private void RestorePlayerTransform(GameSaveData saveData)
    {
        if (
            PersistentPlayerRig.Instance != null &&
            PersistentPlayerRig.Instance.RestoreSavedPose(
                saveData.playerPosition,
                saveData.playerRotation
            )
        )
        {
            return;
        }

        Transform player = FindPlayerTransform();

        if (player == null)
        {
            Debug.LogWarning("Continue berhasil membuka scene, tetapi Player belum ditemukan.");
            return;
        }

        CharacterController characterController = player.GetComponent<CharacterController>();
        Rigidbody playerRigidbody = player.GetComponent<Rigidbody>();

        bool controllerWasEnabled = characterController != null && characterController.enabled;
        bool rigidbodyWasKinematic = playerRigidbody != null && playerRigidbody.isKinematic;

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        if (playerRigidbody != null)
        {
            playerRigidbody.isKinematic = true;
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
        }

        player.SetPositionAndRotation(saveData.playerPosition, saveData.playerRotation);
        Physics.SyncTransforms();

        if (characterController != null)
        {
            characterController.enabled = controllerWasEnabled;
        }

        if (playerRigidbody != null)
        {
            playerRigidbody.isKinematic = rigidbodyWasKinematic;
        }
    }

    private Transform FindPlayerTransform()
    {
        if (
            PersistentPlayerRig.Instance != null &&
            PersistentPlayerRig.Instance.PlayerObject != null
        )
        {
            return PersistentPlayerRig.Instance
                .PlayerObject.transform;
        }

        try
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            return player != null ? player.transform : null;
        }
        catch (UnityException)
        {
            Debug.LogError("Tag 'Player' belum dibuat atau belum dipasang pada karakter.");
            return null;
        }
    }

    private bool IsMainMenu(string sceneName)
    {
        return string.Equals(sceneName, mainMenuSceneName, StringComparison.Ordinal);
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus && !isQuitting)
        {
            SaveNow();
        }
    }

    private void OnApplicationQuit()
    {
        isQuitting = true;
        SaveNow();
    }

    private static bool ResetExistingProjectProgress()
    {
        InventoryManager inventory =
            InventoryManager.Instance;

        if (inventory == null)
        {
            Debug.LogError(
                "New Game gagal: InventoryManager belum dibuat. " +
                "Isi Persistent Systems Prefab pada MainMenuController."
            );

            return false;
        }

        inventory.ResetAllGameData();

        if (PersistentPlayerRig.Instance != null)
        {
            PersistentPlayerRig.Instance
                .ResetRuntimeStateForNewGame();
        }

        return true;
    }

    private static void DestroyPlayersInMenu()
    {
        try
        {
            GameObject[] players = GameObject.FindGameObjectsWithTag("Player");

            for (int i = 0; i < players.Length; i++)
            {
                if (players[i] != null)
                {
                    Destroy(players[i]);
                }
            }
        }
        catch (UnityException)
        {
            // Tidak perlu menghentikan menu jika tag Player belum tersedia.
        }
    }

}

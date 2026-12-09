using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-3000)]
public class PersistentPlayerRig : MonoBehaviour
{
    public static PersistentPlayerRig Instance { get; private set; }

    [Header("Referensi Player")]
    [Tooltip("Masukkan root Player yang memiliki CharacterController.")]
    [SerializeField] private Transform playerRoot;

    [Tooltip("CharacterController milik Player.")]
    [SerializeField] private CharacterController characterController;

    [Tooltip("Rigidbody Player jika dipakai. Boleh kosong.")]
    [SerializeField] private Rigidbody playerRigidbody;

    [Header("Referensi Kamera")]
    [SerializeField] private Camera mainCamera;

    [Tooltip(
        "Target kamera. Untuk hierarchy proyek ini isi dengan child Mc. " +
        "Jika kosong, sistem mencari child bernama Mc secara otomatis."
    )]
    [SerializeField]
    private Transform cameraFollowTarget;

    [Header("Duplikat Player di Scene")]
    [Tooltip(
        "Aktifkan jika Player dan Main Camera berasal dari prefab " +
        "PersistentPlayerRig. Player/kamera lama yang masih ada di scene " +
        "akan dinonaktifkan agar tidak bentrok."
    )]
    [SerializeField]
    private bool removeSceneDuplicates = true;

    [Header("Script yang Dimatikan Saat Teleport")]
    [Tooltip(
        "Masukkan PlayerMovement dan script lain yang mengubah posisi Player."
    )]
    [SerializeField]
    private MonoBehaviour[] behavioursToDisableDuringTeleport;

    [Header("Pengaturan Spawn")]
    [Tooltip(
        "ON: titik spawn dianggap posisi telapak kaki Player.\n" +
        "OFF: titik spawn dianggap posisi pivot Transform Player."
    )]
    [SerializeField]
    private bool spawnPointIsFeetPosition = true;

    [Tooltip(
        "Tambahan posisi setelah teleport. Biasanya cukup 0 atau Y = 0.02."
    )]
    [SerializeField]
    private Vector3 spawnOffset = new Vector3(0f, 0.02f, 0f);

    [Min(1)]
    [SerializeField]
    private int lockPositionFrames = 5;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = true;

    private string pendingSpawnId = string.Empty;
    private Coroutine teleportCoroutine;
    private bool firstGameplaySceneHandled;

    private readonly Dictionary<MonoBehaviour, bool> frozenBattleStates =
        new Dictionary<MonoBehaviour, bool>();

    private bool isFrozenForBattle;
    public bool IsFrozenForBattle => isFrozenForBattle;
    /// <summary>Spawn Id terakhir yang dipakai untuk masuk scene (mis. Forest_FromVillage).</summary>
    public string LastArrivalSpawnId { get; private set; } = string.Empty;

    public bool IsSpawning => !string.IsNullOrWhiteSpace(pendingSpawnId) || teleportCoroutine != null;

    public GameObject PlayerObject
    {
        get
        {
            return playerRoot != null
                ? playerRoot.gameObject
                : null;
        }
    }

    public Camera MainCamera => mainCamera;

    public Transform PlayerTransform => playerRoot;

    public bool IsReady =>
        playerRoot != null &&
        mainCamera != null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            // Rig dari menu tetap hidup, tetapi kamera mengikuti pengaturan
            // scene tujuan sebelum rig lokalnya dihapus. Ini juga berlaku
            // saat ada pending spawn atau kembali dari battle.
            Instance.UseSceneCameraSettings(this);

            /*
             * Jika prefab PersistentPlayerRig lama masih diletakkan di Scene 1,
             * gunakan posisi Player scene tersebut sebagai posisi awal sebelum
             * menghancurkan rig duplikatnya.
             */
            Instance.UseDuplicateRigAsFirstSpawn(this);
            // Jangan biarkan kamera duplikat menjalankan OnEnable dan
            // mengambil singleton/target sebelum Destroy di akhir frame.
            gameObject.SetActive(false);
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        FindReferencesAutomatically();
        ValidateReferences();

        /*
         * RemoveDuplicatePlayerAndCamera biasanya hanya jalan lewat event
         * SceneManager.sceneLoaded, yang TIDAK terpanggil untuk scene yang
         * sedang aktif saat rig ini pertama kali Awake (mis. saat Play
         * ditekan langsung di scene Room, tanpa lewat Main Menu). Akibatnya
         * Main Camera bawaan scene itu tidak pernah dimatikan, dan
         * AudioListener miliknya tetap aktif berdampingan dengan
         * AudioListener milik rig ini -> "2 audio listener" di Console.
         * Panggil manual di sini supaya scene pertama juga dibersihkan.
         */
        RemoveDuplicatePlayerAndCamera(SceneManager.GetActiveScene());
        firstGameplaySceneHandled = true;

        RefreshCameraBindings();

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void FindReferencesAutomatically()
    {
        if (playerRoot == null)
        {
            Transform[] children =
                GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < children.Length; i++)
            {
                Transform current = children[i];

                if (current.CompareTag("Player"))
                {
                    playerRoot = current;
                    break;
                }
            }
        }

        if (
            characterController == null &&
            playerRoot != null
        )
        {
            characterController =
                playerRoot.GetComponent<CharacterController>();
        }

        if (
            playerRigidbody == null &&
            playerRoot != null
        )
        {
            playerRigidbody =
                playerRoot.GetComponent<Rigidbody>();
        }

        if (mainCamera == null)
        {
            mainCamera =
                GetComponentInChildren<Camera>(true);
        }

        if (cameraFollowTarget == null && playerRoot != null)
        {
            Transform[] playerChildren =
                playerRoot.GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < playerChildren.Length; i++)
            {
                Transform current = playerChildren[i];

                if (
                    current != null &&
                    string.Equals(
                        current.name,
                        "Mc",
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    cameraFollowTarget = current;
                    break;
                }
            }
        }
    }

    private void ValidateReferences()
    {
        if (playerRoot == null)
        {
            Debug.LogError(
                "[PersistentPlayerRig] Player Root belum diisi.",
                this
            );
        }

        if (
            spawnPointIsFeetPosition &&
            characterController == null
        )
        {
            Debug.LogWarning(
                "[PersistentPlayerRig] CharacterController tidak ditemukan. " +
                "Spawn akan memakai posisi pivot Player.",
                this
            );
        }

        if (mainCamera != null)
        {
            mainCamera.tag = "MainCamera";
        }
    }

    public void RefreshCameraBindings()
    {
        FindReferencesAutomatically();

        if (playerRoot != null && !playerRoot.gameObject.activeSelf)
        {
            playerRoot.gameObject.SetActive(true);
        }

        if (mainCamera == null)
        {
            Debug.LogError(
                "[PersistentPlayerRig] Main Camera tidak ditemukan.",
                this
            );

            return;
        }

        if (!mainCamera.gameObject.activeSelf)
        {
            mainCamera.gameObject.SetActive(true);
        }

        mainCamera.enabled = true;
        mainCamera.tag = "MainCamera";

        AudioListener audioListener =
            mainCamera.GetComponent<AudioListener>();

        if (audioListener != null)
        {
            audioListener.enabled = true;
        }

        Transform cameraTarget =
            cameraFollowTarget != null
                ? cameraFollowTarget
                : playerRoot;

        OctopathCamera cameraFollow =
            mainCamera.GetComponent<OctopathCamera>();

        if (cameraFollow == null)
        {
            cameraFollow =
                mainCamera.GetComponentInParent<OctopathCamera>();
        }

        if (cameraFollow == null)
        {
            cameraFollow =
                GetComponentInChildren<OctopathCamera>(true);
        }

        if (cameraFollow != null && cameraTarget != null)
        {
            cameraFollow.enabled = true;
            cameraFollow.SetTarget(cameraTarget, true);
            cameraFollow.RefreshTarget(true);
        }
        else
        {
            Debug.LogError(
                "[PersistentPlayerRig] OctopathCamera tidak ditemukan " +
                "pada Main Camera, parent kamera, atau child rig.",
                this
            );
        }

        CameraObstacleConeFade obstacleFade =
            mainCamera.GetComponent<CameraObstacleConeFade>();

        if (obstacleFade == null)
        {
            obstacleFade =
                mainCamera.GetComponentInChildren<CameraObstacleConeFade>(true);
        }

        if (obstacleFade == null)
        {
            obstacleFade =
                GetComponentInChildren<CameraObstacleConeFade>(true);
        }

        if (obstacleFade != null && cameraTarget != null)
        {
            obstacleFade.target = cameraTarget;
        }
    }

    // Dipanggil BattleSetup begitu scene battle mulai. Battle scene tidak
    // punya lantai di posisi rig ini (rig-nya cuma numpang lewat lewat
    // DontDestroyOnLoad), jadi PlayerWalk yang masih aktif akan terus
    // menerapkan gravitasi dan bikin karakter jatuh terus ke void selama
    // battle berlangsung. Bekukan dulu di sini, pulihkan otomatis begitu
    // scene manapun berikutnya dimuat (lihat OnSceneLoaded).
    public void FreezeMovementForBattle()
    {
        if (isFrozenForBattle)
        {
            return;
        }

        isFrozenForBattle = true;
        frozenBattleStates.Clear();

        PlayerWalk[] movements =
            UnityEngine.Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < movements.Length; i++)
        {
            PlayerWalk movement = movements[i];

            if (movement == null)
            {
                continue;
            }

            frozenBattleStates[movement] = movement.enabled;
            movement.enabled = false;
        }
    }

    public void UnfreezeMovementAfterBattle()
    {
        if (!isFrozenForBattle)
        {
            return;
        }

        isFrozenForBattle = false;

        foreach (
            KeyValuePair<MonoBehaviour, bool> pair
            in frozenBattleStates
        )
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = pair.Value;
            }
        }

        frozenBattleStates.Clear();
    }

    public void ResetRuntimeStateForNewGame()
    {
        pendingSpawnId = string.Empty;

        if (teleportCoroutine != null)
        {
            StopCoroutine(teleportCoroutine);
            teleportCoroutine = null;
        }

        RefreshCameraBindings();
    }

    public bool RestoreSavedPose(
        Vector3 savedPosition,
        Quaternion savedRotation
    )
    {
        FindReferencesAutomatically();

        if (playerRoot == null)
        {
            Debug.LogError(
                "[PersistentPlayerRig] Tidak dapat restore save karena Player Root null.",
                this
            );

            return false;
        }

        bool[] behaviourStates =
            DisableTeleportBehaviours();

        bool controllerWasEnabled =
            characterController != null &&
            characterController.enabled;

        bool rigidbodyWasKinematic =
            playerRigidbody != null &&
            playerRigidbody.isKinematic;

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

        ApplyExactPlayerPose(
            savedPosition,
            savedRotation
        );

        Physics.SyncTransforms();

        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.isKinematic =
                rigidbodyWasKinematic;
        }

        if (
            characterController != null &&
            controllerWasEnabled
        )
        {
            characterController.enabled = true;
        }

        RestoreTeleportBehaviours(behaviourStates);
        RefreshCameraBindings();

        return true;
    }

    /// <summary>
    /// Pindahkan pemain dengan kaki tepat di titik (sama seperti Spawn Point).
    /// RestoreSavedPose menaruh pivot di titik itu; untuk titik di permukaan tanah
    /// kaki jadi terbenam setengah tinggi badan dan pemain jatuh menembus map.
    /// </summary>
    public bool PlaceFeetAt(Vector3 feetPosition, Quaternion rotation)
    {
        FindReferencesAutomatically();

        if (playerRoot == null)
        {
            return RestoreSavedPose(feetPosition, rotation);
        }

        return RestoreSavedPose(
            CalculateTargetPlayerPivot(feetPosition, rotation),
            rotation
        );
    }

    public void QueueSpawn(string spawnId)
    {
        if (string.IsNullOrWhiteSpace(spawnId))
        {
            Debug.LogError(
                "[PersistentPlayerRig] Spawn ID kosong.",
                this
            );

            return;
        }

        pendingSpawnId = spawnId.Trim();
        LastArrivalSpawnId = pendingSpawnId;

        if (showDebugLog)
        {
            Debug.Log(
                $"[PersistentPlayerRig] Menyiapkan spawn: " +
                $"'{pendingSpawnId}'.",
                this
            );
        }
    }

    private void OnSceneLoaded(
        Scene loadedScene,
        LoadSceneMode loadMode
    )
    {
        // Scene tujuan sudah aktif; portal manapun yang tadi dipakai
        // boleh menerima sentuhan lagi (lihat ScenePortal.anyPortalLoading).
        ScenePortal.ClearGlobalLoadingFlag();

        // Kalau sebelumnya dibekukan untuk battle (lihat FreezeMovementForBattle,
        // dipanggil BattleSetup), pulihkan begitu scene manapun berikutnya
        // aktif. No-op kalau memang tidak sedang dibekukan.
        UnfreezeMovementAfterBattle();

        RemoveDuplicatePlayerAndCamera(loadedScene);
        firstGameplaySceneHandled = true;
        RefreshCameraBindings();

        // Baru saja kembali dari battle -- pulihkan posisi/rotasi persis
        // sebelum battle dimulai (dicatat oleh BattleTrigger/StoryBattleTrigger
        // lewat BattleState.BeginBattle). Tanpa ini, rig persistent tetap
        // berada di posisi mentah dari scene battle begitu scene overworld
        // dimuat ulang, sehingga terlihat "keluar map".
        if (
            BattleState.hasPendingReturnPosition &&
            string.Equals(
                loadedScene.name,
                BattleState.returnScene,
                StringComparison.Ordinal
            )
        )
        {
            BattleState.hasPendingReturnPosition = false;

            RestoreSavedPose(
                BattleState.playerPosition,
                BattleState.playerRotation
            );

            // Rig scene ini baru saja mengembalikan kamera ke sisi awal scene
            // (UseSceneCameraSettings); pakai lagi sudut sebelum battle.
            if (BattleState.hasCameraView && OctopathCamera.Instance != null)
            {
                OctopathCamera.Instance.RestoreView(BattleState.cameraView);
            }

            BattleState.hasCameraView = false;
        }

        if (string.IsNullOrWhiteSpace(pendingSpawnId))
        {
            return;
        }

        if (teleportCoroutine != null)
        {
            StopCoroutine(teleportCoroutine);
        }

        teleportCoroutine = StartCoroutine(
            TeleportAfterSceneLoaded(
                loadedScene,
                pendingSpawnId
            )
        );
    }

    private void UseSceneCameraSettings(PersistentPlayerRig sceneRig)
    {
        OctopathCamera sceneFollow =
            sceneRig.GetComponentInChildren<OctopathCamera>(true);
        OctopathCamera persistentFollow =
            GetComponentInChildren<OctopathCamera>(true);

        if (sceneFollow == null || persistentFollow == null)
        {
            return;
        }

        sceneRig.FindReferencesAutomatically();
        FindReferencesAutomatically();

        if (sceneRig.mainCamera != null && mainCamera != null)
        {
            // Posisi child Main Camera juga merupakan bagian framing,
            // terpisah dari offset dan rotasi komponen CameraRig.
            Vector3 relativePosition = sceneFollow.transform.InverseTransformPoint(
                sceneRig.mainCamera.transform.position);
            Quaternion relativeRotation = Quaternion.Inverse(sceneFollow.transform.rotation) *
                sceneRig.mainCamera.transform.rotation;

            persistentFollow.ApplySceneSettings(sceneFollow);
            mainCamera.CopyFrom(sceneRig.mainCamera);
            mainCamera.transform.SetPositionAndRotation(
                persistentFollow.transform.TransformPoint(relativePosition),
                persistentFollow.transform.rotation * relativeRotation);
        }
        else
        {
            persistentFollow.ApplySceneSettings(sceneFollow);
        }
    }

    private void UseDuplicateRigAsFirstSpawn(
        PersistentPlayerRig duplicateRig
    )
    {
        if (
            firstGameplaySceneHandled ||
            !string.IsNullOrWhiteSpace(pendingSpawnId) ||
            duplicateRig == null
        )
        {
            return;
        }

        duplicateRig.FindReferencesAutomatically();

        if (duplicateRig.playerRoot == null || playerRoot == null)
        {
            return;
        }

        ApplyExactPlayerPose(
            duplicateRig.playerRoot.position,
            duplicateRig.playerRoot.rotation
        );
    }

    private void RemoveDuplicatePlayerAndCamera(Scene loadedScene)
    {
        if (
            !removeSceneDuplicates ||
            !loadedScene.IsValid() ||
            !loadedScene.isLoaded
        )
        {
            return;
        }

        GameObject[] roots = loadedScene.GetRootGameObjects();
        Transform firstScenePlayer = null;

        for (int rootIndex = 0; rootIndex < roots.Length; rootIndex++)
        {
            GameObject root = roots[rootIndex];

            if (root == null)
            {
                continue;
            }

            Transform[] sceneTransforms =
                root.GetComponentsInChildren<Transform>(true);

            for (int i = 0; i < sceneTransforms.Length; i++)
            {
                Transform current = sceneTransforms[i];

                if (
                    current == null ||
                    current == playerRoot ||
                    current.IsChildOf(transform)
                )
                {
                    continue;
                }

                try
                {
                    if (current.CompareTag("Player"))
                    {
                        firstScenePlayer = current;
                        break;
                    }
                }
                catch (UnityException)
                {
                    break;
                }
            }

            Camera[] sceneCameras =
                root.GetComponentsInChildren<Camera>(true);

            for (int i = 0; i < sceneCameras.Length; i++)
            {
                Camera sceneCamera = sceneCameras[i];

                if (sceneCamera == null || sceneCamera == mainCamera)
                {
                    continue;
                }

                bool isGameplayCamera =
                    sceneCamera.GetComponent<OctopathCamera>() != null;

                try
                {
                    isGameplayCamera |=
                        sceneCamera.CompareTag("MainCamera");
                }
                catch (UnityException)
                {
                    // Tag MainCamera bawaan Unity seharusnya selalu tersedia.
                }

                if (!isGameplayCamera)
                {
                    continue;
                }

                sceneCamera.enabled = false;

                AudioListener listener =
                    sceneCamera.GetComponent<AudioListener>();

                if (listener != null)
                {
                    listener.enabled = false;
                }
            }
        }

        if (firstScenePlayer == null)
        {
            return;
        }

        /*
         * First Spawn ID tetap menjadi prioritas. Jika ID kosong, posisi Player
         * lama di Scene 1 dipakai sebagai fallback agar Player persistent tidak
         * muncul di posisi prefab yang jauh dari map.
         */
        if (
            !firstGameplaySceneHandled &&
            string.IsNullOrWhiteSpace(pendingSpawnId)
        )
        {
            ApplyExactPlayerPose(
                firstScenePlayer.position,
                firstScenePlayer.rotation
            );
        }

        GameObject duplicatePlayerObject =
            firstScenePlayer.gameObject;

        duplicatePlayerObject.SetActive(false);
        Destroy(duplicatePlayerObject);

        if (showDebugLog)
        {
            Debug.Log(
                "[PersistentPlayerRig] Player lokal duplikat pada scene " +
                $"'{loadedScene.name}' telah dihapus.",
                this
            );
        }
    }

    private IEnumerator TeleportAfterSceneLoaded(
        Scene loadedScene,
        string requestedSpawnId
    )
    {
        // Tunggu semua objek scene baru selesai Awake dan Start.
        yield return null;
        yield return new WaitForEndOfFrame();

        SceneSpawnPoint spawnPoint =
            FindSpawnPoint(
                loadedScene,
                requestedSpawnId
            );

        if (spawnPoint == null)
        {
            // Spawn ID milik scene lain (mis. save lama yang menyimpan scene Vault dengan
            // spawn Forest): jangan biarkan pemain di posisi sembarang di luar map. Pakai
            // spawn point scene ini yang paling dekat dengan posisi terakhir yang tersimpan.
            spawnPoint = NearestSpawnPoint(loadedScene, SavedPositionFor(loadedScene.name));

            Debug.LogWarning(
                $"[PersistentPlayerRig] Spawn Point " +
                $"'{requestedSpawnId}' tidak ditemukan di " +
                $"scene '{loadedScene.name}'. " +
                (spawnPoint != null ? $"Memakai '{spawnPoint.SpawnId}'." : "Tidak ada spawn point lain."),
                this
            );

            if (spawnPoint == null)
            {
                pendingSpawnId = string.Empty;
                teleportCoroutine = null;

                yield break;
            }
        }

        /*
         * Selalu dipanggil, bukan hanya saat Player Root kosong.
         * CharacterController bisa dibuat PlayerWalk setelah rig ini Awake,
         * dan controller yang aktif akan membatalkan teleport bila tidak
         * dimatikan lebih dulu.
         */
        FindReferencesAutomatically();

        if (playerRoot == null)
        {
            Debug.LogError(
                "[PersistentPlayerRig] Player Root tidak ditemukan.",
                this
            );

            pendingSpawnId = string.Empty;
            teleportCoroutine = null;

            yield break;
        }

        bool[] behaviourStates =
            DisableTeleportBehaviours();

        bool controllerWasEnabled =
            characterController != null &&
            characterController.enabled;

        bool rigidbodyWasKinematic =
            playerRigidbody != null &&
            playerRigidbody.isKinematic;

        if (characterController != null)
        {
            characterController.enabled = false;
        }

        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.isKinematic = true;
        }

        Quaternion targetRotation =
            spawnPoint.transform.rotation;

        Vector3 targetPlayerPivotPosition =
            CalculateTargetPlayerPivot(
                spawnPoint.transform.position,
                targetRotation
            );

        int frameCount =
            Mathf.Max(1, lockPositionFrames);

        for (int frame = 0; frame < frameCount; frame++)
        {
            ApplyExactPlayerPose(
                targetPlayerPivotPosition,
                targetRotation
            );

            Physics.SyncTransforms();

            yield return null;
        }

        ApplyExactPlayerPose(
            targetPlayerPivotPosition,
            targetRotation
        );

        Physics.SyncTransforms();

        if (playerRigidbody != null)
        {
            playerRigidbody.linearVelocity = Vector3.zero;
            playerRigidbody.angularVelocity = Vector3.zero;
            playerRigidbody.isKinematic =
                rigidbodyWasKinematic;
        }

        if (
            characterController != null &&
            controllerWasEnabled
        )
        {
            characterController.enabled = true;
        }

        RestoreTeleportBehaviours(
            behaviourStates
        );

        Vector3 actualFeetPosition =
            GetCurrentFeetPosition();

        Vector3 expectedFeetPosition =
            spawnPoint.transform.position +
            spawnPoint.transform.TransformVector(
                spawnOffset
            );

        if (showDebugLog)
        {
            Debug.Log(
                $"[PersistentPlayerRig] SPAWN SELESAI\n" +
                $"Scene: {loadedScene.name}\n" +
                $"Spawn ID: {requestedSpawnId}\n" +
                $"Spawn Object Position: " +
                $"{spawnPoint.transform.position}\n" +
                $"Player Pivot Position: " +
                $"{playerRoot.position}\n" +
                $"Player Feet Position: " +
                $"{actualFeetPosition}\n" +
                $"Target Feet Position: " +
                $"{expectedFeetPosition}\n" +
                $"Selisih: " +
                $"{Vector3.Distance(actualFeetPosition, expectedFeetPosition):F4}",
                this
            );
        }

        pendingSpawnId = string.Empty;
        teleportCoroutine = null;
    }

    private Vector3 CalculateTargetPlayerPivot(
        Vector3 spawnWorldPosition,
        Quaternion targetRotation
    )
    {
        Vector3 targetPosition =
            spawnWorldPosition;

        targetPosition +=
            targetRotation * spawnOffset;

        if (
            !spawnPointIsFeetPosition ||
            characterController == null
        )
        {
            return targetPosition;
        }

        Vector3 scale = playerRoot.lossyScale;

        Vector3 scaledCenter =
            Vector3.Scale(
                characterController.center,
                scale
            );

        float scaledHeight =
            characterController.height *
            Mathf.Abs(scale.y);

        Vector3 worldCenterOffset =
            targetRotation * scaledCenter;

        Vector3 worldUp =
            targetRotation * Vector3.up;

        /*
         * Posisi kaki CharacterController:
         *
         * pivot + center - up * setengah tinggi
         *
         * Jadi posisi pivot target:
         *
         * spawn - center + up * setengah tinggi
         */
        return targetPosition
               - worldCenterOffset
               + worldUp * (scaledHeight * 0.5f);
    }

    private void ApplyExactPlayerPose(
        Vector3 targetPlayerPosition,
        Quaternion targetPlayerRotation
    )
    {
        if (
            playerRoot != transform &&
            playerRoot.IsChildOf(transform)
        )
        {
            /*
             * Geser seluruh PersistentPlayerRig berdasarkan
             * selisih posisi dunia Player.
             *
             * Local Position Player tidak diubah.
             */
            Vector3 positionDifference =
                targetPlayerPosition -
                playerRoot.position;

            transform.position += positionDifference;
        }
        else
        {
            playerRoot.position =
                targetPlayerPosition;
        }

        playerRoot.rotation =
            targetPlayerRotation;

        if (playerRigidbody != null)
        {
            playerRigidbody.position =
                targetPlayerPosition;

            playerRigidbody.rotation =
                targetPlayerRotation;

            playerRigidbody.linearVelocity =
                Vector3.zero;

            playerRigidbody.angularVelocity =
                Vector3.zero;
        }
    }

    private Vector3 GetCurrentFeetPosition()
    {
        if (
            characterController == null ||
            !spawnPointIsFeetPosition
        )
        {
            return playerRoot.position;
        }

        Vector3 scale = playerRoot.lossyScale;

        Vector3 scaledCenter =
            Vector3.Scale(
                characterController.center,
                scale
            );

        float scaledHeight =
            characterController.height *
            Mathf.Abs(scale.y);

        Vector3 worldCenter =
            playerRoot.position +
            playerRoot.rotation * scaledCenter;

        Vector3 worldUp =
            playerRoot.up;

        return worldCenter -
               worldUp * (scaledHeight * 0.5f);
    }

    private SceneSpawnPoint FindSpawnPoint(
        Scene scene,
        string requestedSpawnId
    )
    {
        if (!scene.IsValid() || !scene.isLoaded)
        {
            return null;
        }

        GameObject[] rootObjects =
            scene.GetRootGameObjects();

        for (
            int rootIndex = 0;
            rootIndex < rootObjects.Length;
            rootIndex++
        )
        {
            SceneSpawnPoint[] spawnPoints =
                rootObjects[rootIndex]
                    .GetComponentsInChildren<SceneSpawnPoint>(
                        true
                    );

            for (
                int spawnIndex = 0;
                spawnIndex < spawnPoints.Length;
                spawnIndex++
            )
            {
                SceneSpawnPoint current =
                    spawnPoints[spawnIndex];

                if (current == null)
                {
                    continue;
                }

                if (
                    string.Equals(
                        current.SpawnId,
                        requestedSpawnId,
                        StringComparison.OrdinalIgnoreCase
                    )
                )
                {
                    return current;
                }
            }
        }

        return null;
    }

    // Posisi pemain di save untuk scene ini (bila ada), untuk memilih spawn cadangan terdekat.
    private static Vector3? SavedPositionFor(string sceneName)
    {
        GameSaveData data = GameProgressManager.Instance != null ? GameProgressManager.Instance.CurrentData : null;
        if (data == null || !data.hasPlayerTransform || data.sceneName != sceneName) return null;
        return data.playerPosition;
    }

    /// <summary>Spawn point di scene ini yang paling dekat dengan posisi (atau yang pertama bila tidak ada posisi).</summary>
    public static SceneSpawnPoint NearestSpawnPoint(Scene scene, Vector3? near)
    {
        if (!scene.IsValid() || !scene.isLoaded) return null;

        SceneSpawnPoint best = null;
        float bestDistance = float.MaxValue;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (SceneSpawnPoint point in root.GetComponentsInChildren<SceneSpawnPoint>(true))
            {
                if (point == null || string.IsNullOrWhiteSpace(point.SpawnId)) continue;
                float distance = near.HasValue ? (point.transform.position - near.Value).sqrMagnitude : 0f;
                if (best == null || distance < bestDistance)
                {
                    best = point;
                    bestDistance = distance;
                }
            }
        }

        return best;
    }

    private bool[] DisableTeleportBehaviours()
    {
        if (
            behavioursToDisableDuringTeleport == null
        )
        {
            return Array.Empty<bool>();
        }

        bool[] previousStates =
            new bool[
                behavioursToDisableDuringTeleport.Length
            ];

        for (
            int i = 0;
            i < behavioursToDisableDuringTeleport.Length;
            i++
        )
        {
            MonoBehaviour behaviour =
                behavioursToDisableDuringTeleport[i];

            if (behaviour == null || behaviour == this)
            {
                continue;
            }

            previousStates[i] =
                behaviour.enabled;

            behaviour.enabled = false;
        }

        return previousStates;
    }

    private void RestoreTeleportBehaviours(
        bool[] previousStates
    )
    {
        if (
            behavioursToDisableDuringTeleport == null ||
            previousStates == null
        )
        {
            return;
        }

        int count = Mathf.Min(
            behavioursToDisableDuringTeleport.Length,
            previousStates.Length
        );

        for (int i = 0; i < count; i++)
        {
            MonoBehaviour behaviour =
                behavioursToDisableDuringTeleport[i];

            if (behaviour == null || behaviour == this)
            {
                continue;
            }

            behaviour.enabled =
                previousStates[i];
        }
    }
}

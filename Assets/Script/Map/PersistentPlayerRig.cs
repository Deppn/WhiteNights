using System;
using System.Collections;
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
            /*
             * Jika prefab PersistentPlayerRig lama masih diletakkan di Scene 1,
             * gunakan posisi Player scene tersebut sebagai posisi awal sebelum
             * menghancurkan rig duplikatnya.
             */
            Instance.UseDuplicateRigAsFirstSpawn(this);
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        FindReferencesAutomatically();
        ValidateReferences();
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
        RemoveDuplicatePlayerAndCamera(loadedScene);
        firstGameplaySceneHandled = true;
        RefreshCameraBindings();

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
            Debug.LogError(
                $"[PersistentPlayerRig] Spawn Point " +
                $"'{requestedSpawnId}' tidak ditemukan di " +
                $"scene '{loadedScene.name}'.",
                this
            );

            pendingSpawnId = string.Empty;
            teleportCoroutine = null;

            yield break;
        }

        if (playerRoot == null)
        {
            FindReferencesAutomatically();
        }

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
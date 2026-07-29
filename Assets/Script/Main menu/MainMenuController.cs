using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class MainMenuController : MonoBehaviour
{
    [Header("Scene New Game")]
    [Tooltip("Isi dengan nama scene prolog/scene permainan pertama.")]
    [SerializeField] private string firstGameSceneName = "Prologue";

    [Tooltip("Spawn ID awal. Boleh kosong jika posisi prefab Player sudah benar.")]
    [SerializeField] private string firstSpawnId = "";

    [Header("Prefab Sistem Persistent")]
    [Tooltip(
        "Prefab root yang berisi Canvas, InventorySystem, GameHUD, " +
        "InventoryUIController, dan EventSystem."
    )]
    [SerializeField] private PersistentGameSystems persistentSystemsPrefab;

    [Tooltip(
        "Prefab PersistentPlayerRig yang berisi Player dan kamera gameplay."
    )]
    [SerializeField] private PersistentPlayerRig persistentPlayerRigPrefab;

    [Min(1)]
    [SerializeField] private int systemInitializationFrames = 2;

    [Header("Tombol Utama")]
    [SerializeField] private Button newGameButton;
    [SerializeField] private Button continueButton;
    [SerializeField] private Button exitButton;

    [Header("Konfirmasi New Game")]
    [SerializeField] private GameObject newGameConfirmationPanel;
    [SerializeField] private Button confirmNewGameButton;
    [SerializeField] private Button cancelNewGameButton;

    [Header("Konfirmasi Exit")]
    [SerializeField] private GameObject exitConfirmationPanel;
    [SerializeField] private Button confirmExitButton;
    [SerializeField] private Button cancelExitButton;

    [Header("Informasi")]
    [SerializeField] private TMP_Text saveInfoText;
    [SerializeField] private TMP_Text statusText;

    [Header("Transisi dan Loading")]
    [SerializeField] private CanvasGroup fadeCanvasGroup;
    [SerializeField] private GameObject loadingPanel;
    [SerializeField] private Slider loadingSlider;
    [SerializeField] private TMP_Text loadingText;
    [Tooltip("Durasi dari tampilan menu menuju layar hitam.")]
    [SerializeField, Min(0.05f)]
    private float fadeToBlackDuration = 0.8f;

    [Tooltip("Durasi dari layar hitam menuju tampilan scene gameplay.")]
    [SerializeField, Min(0.05f)]
    private float fadeFromBlackDuration = 1.8f;

    [Tooltip(
        "Layar tetap hitam setelah scene gameplay selesai dimuat. " +
        "Setelah durasi ini habis, fade baru mulai menghilang."
    )]
    [SerializeField, Min(0f)]
    private float blackHoldAfterSceneLoad = 2f;
    [SerializeField, Min(0f)] private float minimumLoadingTime = 0.35f;
    [Tooltip(
        "Fade awal Main Menu sengaja dimatikan. Fade dari hitam dijalankan " +
        "setelah scene gameplay selesai dimuat."
    )]
    [SerializeField]
    private bool fadeInWhenMenuOpened = false;

    [Header("Audio Tombol (Opsional)")]
    [SerializeField] private AudioSource uiAudioSource;
    [SerializeField] private AudioClip buttonClickSound;

    [Header("Pembersihan Session Lama")]
    [Tooltip(
        "Membersihkan Player, kamera, Canvas, dan inventory persistent lama " +
        "ketika kembali ke Main Menu."
    )]
    [SerializeField] private bool cleanupOldGameplayObjects = true;

    private bool isBusy;
    private bool gameplaySystemsReady;

    private void Awake()
    {
        Time.timeScale = 1f;

        EnsureFadeOverlay();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SetMainMenuSceneName(
                gameObject.scene.name
            );
        }

        RegisterButtonEvents();

        SetPanelActive(newGameConfirmationPanel, false);
        SetPanelActive(exitConfirmationPanel, false);
        SetPanelActive(loadingPanel, false);

        if (statusText != null)
        {
            statusText.text = string.Empty;
        }
    }

    private void Start()
    {
        if (
            cleanupOldGameplayObjects &&
            GameProgressManager.Instance != null
        )
        {
            GameProgressManager.Instance
                .CleanupOldPersistentGameplayObjects();
        }

        RefreshContinueButton();

        /*
         * Jangan fade ketika tombol Play baru ditekan dan Main Menu dibuka.
         * Overlay menjadi hitam ketika New Game/Continue dipilih, tetap hitam
         * selama loading, lalu menghilang perlahan di scene gameplay.
         */
        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.alpha = 0f;
            fadeCanvasGroup.blocksRaycasts = false;
        }
    }

    private void OnDestroy()
    {
        UnregisterButtonEvents();
    }

    public void OpenNewGame()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        CloseAllConfirmationPanels();

        if (
            GameProgressManager.Instance != null &&
            GameProgressManager.Instance.HasValidSave() &&
            newGameConfirmationPanel != null
        )
        {
            SetPanelActive(newGameConfirmationPanel, true);
            return;
        }

        ConfirmNewGame();
    }

    public void ConfirmNewGame()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        CloseAllConfirmationPanels();

        if (
            string.IsNullOrWhiteSpace(firstGameSceneName) ||
            !Application.CanStreamedLevelBeLoaded(firstGameSceneName)
        )
        {
            ShowStatus(
                $"Scene '{firstGameSceneName}' belum siap. " +
                "Periksa nama scene dan Build Profiles."
            );

            return;
        }

        StartCoroutine(
            LoadGameplaySceneRoutine(
                firstGameSceneName,
                true
            )
        );
    }

    public void CancelNewGame()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        SetPanelActive(newGameConfirmationPanel, false);
    }

    public void ContinueGame()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        CloseAllConfirmationPanels();

        if (
            GameProgressManager.Instance == null ||
            !GameProgressManager.Instance.PrepareContinue(
                out string savedSceneName
            )
        )
        {
            ShowStatus(
                "Save belum tersedia atau scene save belum ada di Build Profiles."
            );

            RefreshContinueButton();
            return;
        }

        StartCoroutine(
            LoadGameplaySceneRoutine(
                savedSceneName,
                false
            )
        );
    }

    public void OpenExitConfirmation()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        CloseAllConfirmationPanels();

        if (exitConfirmationPanel != null)
        {
            SetPanelActive(exitConfirmationPanel, true);
            return;
        }

        ConfirmExit();
    }

    public void CancelExit()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        SetPanelActive(exitConfirmationPanel, false);
    }

    public void ConfirmExit()
    {
        if (isBusy)
        {
            return;
        }

        PlayButtonSound();
        isBusy = true;
        SetMainButtonsInteractable(false);

        Application.Quit();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    private IEnumerator LoadGameplaySceneRoutine(
        string sceneName,
        bool startNewGame
    )
    {
        if (string.IsNullOrWhiteSpace(sceneName))
        {
            ShowStatus("Nama scene tujuan kosong.");
            yield break;
        }

        if (!Application.CanStreamedLevelBeLoaded(sceneName))
        {
            ShowStatus(
                $"Scene '{sceneName}' belum dimasukkan ke Build Profiles."
            );

            yield break;
        }

        isBusy = true;
        gameplaySystemsReady = false;

        SetMainButtonsInteractable(false);
        CloseAllConfirmationPanels();

        if (fadeCanvasGroup != null)
        {
            fadeCanvasGroup.blocksRaycasts = true;
            yield return FadeCanvas(1f);
        }

        SetPanelActive(loadingPanel, true);
        UpdateLoadingDisplay(0f);

        yield return EnsureGameplaySystemsRoutine();

        if (!gameplaySystemsReady)
        {
            RestoreMenuAfterLoadingFailure();
            yield break;
        }

        UpdateLoadingDisplay(0.15f);

        /*
         * Reset New Game wajib dilakukan setelah prefab persistent dibuat.
         * Dengan begitu InventoryManager.Instance sudah tersedia dan dapat
         * menghapus inventory serta PlayerPrefs puzzle, pickup, dan pintu.
         */
        if (startNewGame)
        {
            bool prepared =
                GameProgressManager.Instance != null &&
                GameProgressManager.Instance.PrepareNewGame(
                    firstGameSceneName,
                    firstSpawnId
                );

            if (!prepared)
            {
                ShowStatus(
                    "New Game gagal mereset progres. " +
                    "Periksa prefab PersistentGameSystems."
                );

                RestoreMenuAfterLoadingFailure();
                yield break;
            }

            if (
                !string.IsNullOrWhiteSpace(firstSpawnId) &&
                PersistentPlayerRig.Instance != null
            )
            {
                PersistentPlayerRig.Instance.QueueSpawn(firstSpawnId);
            }
        }
        else
        {
            /*
             * Continue harus menyiapkan Spawn ID sebelum scene dimuat.
             * Jangan membawa koordinat prefab/scene sebelumnya ke scene save
             * karena posisi map setiap scene dapat berbeda.
             */
            GameSaveData saveData =
                GameProgressManager.Instance != null
                    ? GameProgressManager.Instance.CurrentData
                    : null;

            if (InventoryManager.Instance != null)
            {
                InventoryManager.Instance.RestoreFromSaveData(
                    saveData
                );
            }

            if (
                saveData != null &&
                !string.IsNullOrWhiteSpace(saveData.spawnId) &&
                PersistentPlayerRig.Instance != null
            )
            {
                PersistentPlayerRig.Instance.QueueSpawn(
                    saveData.spawnId
                );
            }
        }

        /*
         * MainMenuManager membawa TransitionCanvas sampai loading dan fade
         * scene tujuan selesai. MainMenuManager harus merupakan root object.
         */
        transform.SetParent(null, true);
        DontDestroyOnLoad(gameObject);

        AsyncOperation loadOperation =
            SceneManager.LoadSceneAsync(
                sceneName,
                LoadSceneMode.Single
            );

        if (loadOperation == null)
        {
            ShowStatus(
                $"Unity gagal memulai loading scene '{sceneName}'."
            );

            RestoreMenuAfterLoadingFailure();
            yield break;
        }

        loadOperation.allowSceneActivation = false;

        float loadingTimer = 0f;

        while (
            loadOperation.progress < 0.9f ||
            loadingTimer < minimumLoadingTime
        )
        {
            loadingTimer += Time.unscaledDeltaTime;

            float sceneProgress =
                Mathf.Clamp01(loadOperation.progress / 0.9f);

            float timeProgress =
                minimumLoadingTime <= 0f
                    ? 1f
                    : Mathf.Clamp01(
                        loadingTimer / minimumLoadingTime
                    );

            float progress =
                Mathf.Min(sceneProgress, timeProgress);

            UpdateLoadingDisplay(
                Mathf.Lerp(0.15f, 1f, progress)
            );

            yield return null;
        }

        UpdateLoadingDisplay(1f);
        loadOperation.allowSceneActivation = true;

        while (!loadOperation.isDone)
        {
            yield return null;
        }

        if (PersistentPlayerRig.Instance != null)
        {
            PersistentPlayerRig.Instance.RefreshCameraBindings();
        }

        SetPanelActive(loadingPanel, false);

        if (fadeCanvasGroup != null)
        {
            yield return null;

            if (blackHoldAfterSceneLoad > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    blackHoldAfterSceneLoad
                );
            }

            yield return FadeCanvas(0f);
        }

        Destroy(gameObject);
    }

    private IEnumerator EnsureGameplaySystemsRoutine()
    {
        if (PersistentGameSystems.Instance == null)
        {
            if (persistentSystemsPrefab == null)
            {
                ShowStatus(
                    "Persistent Systems Prefab belum diisi pada MainMenuController."
                );

                yield break;
            }

            PersistentGameSystems systemsInstance =
                Instantiate(persistentSystemsPrefab);

            systemsInstance.name = persistentSystemsPrefab.name;
        }

        if (PersistentPlayerRig.Instance == null)
        {
            if (persistentPlayerRigPrefab == null)
            {
                ShowStatus(
                    "Persistent Player Rig Prefab belum diisi pada MainMenuController."
                );

                yield break;
            }

            PersistentPlayerRig rigInstance =
                Instantiate(persistentPlayerRigPrefab);

            rigInstance.name = persistentPlayerRigPrefab.name;
        }

        int framesToWait =
            Mathf.Max(1, systemInitializationFrames);

        for (int frame = 0; frame < framesToWait; frame++)
        {
            yield return null;
        }

        if (PersistentGameSystems.Instance == null)
        {
            ShowStatus(
                "PersistentGameSystems gagal dibuat dari prefab."
            );

            yield break;
        }

        if (InventoryManager.Instance == null)
        {
            ShowStatus(
                "InventoryManager tidak ditemukan di Persistent Systems Prefab."
            );

            yield break;
        }

        if (PersistentPlayerRig.Instance == null)
        {
            ShowStatus(
                "PersistentPlayerRig gagal dibuat dari prefab."
            );

            yield break;
        }

        if (
            PersistentPlayerRig.Instance.PlayerObject == null ||
            PersistentPlayerRig.Instance.MainCamera == null
        )
        {
            ShowStatus(
                "Player Root atau Main Camera belum diisi pada prefab PersistentPlayerRig."
            );

            yield break;
        }

        PersistentPlayerRig.Instance.RefreshCameraBindings();
        gameplaySystemsReady = true;
    }

    private void EnsureFadeOverlay()
    {
        Transform existingOverlay =
            transform.Find("AutoFadeCanvas");

        if (existingOverlay != null)
        {
            fadeCanvasGroup =
                existingOverlay.GetComponent<CanvasGroup>();

            return;
        }

        /*
         * Selalu gunakan overlay khusus. CanvasGroup yang diisi ke field lama
         * bisa saja hanya milik menu dan tidak mempunyai gambar hitam layar
         * penuh, sehingga alpha berubah tetapi tidak terlihat sebagai fade.
         */
        fadeCanvasGroup = null;

        GameObject canvasObject = new GameObject(
            "AutoFadeCanvas",
            typeof(RectTransform),
            typeof(Canvas),
            typeof(CanvasScaler),
            typeof(GraphicRaycaster),
            typeof(CanvasGroup)
        );

        canvasObject.transform.SetParent(transform, false);

        Canvas canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;

        CanvasScaler scaler =
            canvasObject.GetComponent<CanvasScaler>();

        scaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        scaler.referenceResolution =
            new Vector2(1920f, 1080f);

        fadeCanvasGroup =
            canvasObject.GetComponent<CanvasGroup>();

        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = false;

        GameObject imageObject = new GameObject(
            "BlackImage",
            typeof(RectTransform),
            typeof(Image)
        );

        imageObject.transform.SetParent(
            canvasObject.transform,
            false
        );

        RectTransform imageRect =
            imageObject.GetComponent<RectTransform>();

        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;

        Image blackImage = imageObject.GetComponent<Image>();
        blackImage.color = Color.black;
        blackImage.raycastTarget = true;
    }

    private void RestoreMenuAfterLoadingFailure()
    {
        isBusy = false;
        SetMainButtonsInteractable(true);
        SetPanelActive(loadingPanel, false);

        if (fadeCanvasGroup != null)
        {
            StartCoroutine(FadeCanvas(0f));
        }
    }

    private IEnumerator FadeCanvas(float targetAlpha)
    {
        if (fadeCanvasGroup == null)
        {
            yield break;
        }

        float startAlpha = fadeCanvasGroup.alpha;
        float elapsed = 0f;

        float selectedDuration =
            targetAlpha >= startAlpha
                ? fadeToBlackDuration
                : fadeFromBlackDuration;

        selectedDuration =
            Mathf.Max(0.05f, selectedDuration);

        while (elapsed < selectedDuration)
        {
            elapsed += Time.unscaledDeltaTime;

            float progress =
                Mathf.Clamp01(
                    elapsed / selectedDuration
                );

            fadeCanvasGroup.alpha =
                Mathf.Lerp(
                    startAlpha,
                    targetAlpha,
                    progress
                );

            yield return null;
        }

        fadeCanvasGroup.alpha = targetAlpha;

        fadeCanvasGroup.blocksRaycasts =
            targetAlpha > 0.001f;
    }

    private void RefreshContinueButton()
    {
        GameSaveData saveData = null;

        bool hasSave =
            GameProgressManager.Instance != null &&
            GameProgressManager.Instance.TryGetSaveData(
                out saveData
            );

        if (continueButton != null)
        {
            continueButton.interactable = hasSave;
        }

        if (saveInfoText == null)
        {
            return;
        }

        saveInfoText.text = hasSave
            ? $"Save terakhir: {saveData.sceneName}\n" +
              saveData.savedAtLocal
            : "Belum ada save";
    }

    private void RegisterButtonEvents()
    {
        AddListener(newGameButton, OpenNewGame);
        AddListener(continueButton, ContinueGame);
        AddListener(exitButton, OpenExitConfirmation);

        AddListener(confirmNewGameButton, ConfirmNewGame);
        AddListener(cancelNewGameButton, CancelNewGame);

        AddListener(confirmExitButton, ConfirmExit);
        AddListener(cancelExitButton, CancelExit);
    }

    private void UnregisterButtonEvents()
    {
        RemoveListener(newGameButton, OpenNewGame);
        RemoveListener(continueButton, ContinueGame);
        RemoveListener(exitButton, OpenExitConfirmation);

        RemoveListener(confirmNewGameButton, ConfirmNewGame);
        RemoveListener(cancelNewGameButton, CancelNewGame);

        RemoveListener(confirmExitButton, ConfirmExit);
        RemoveListener(cancelExitButton, CancelExit);
    }

    private void CloseAllConfirmationPanels()
    {
        SetPanelActive(newGameConfirmationPanel, false);
        SetPanelActive(exitConfirmationPanel, false);
    }

    private void SetMainButtonsInteractable(bool interactable)
    {
        if (newGameButton != null)
        {
            newGameButton.interactable = interactable;
        }

        if (exitButton != null)
        {
            exitButton.interactable = interactable;
        }

        if (continueButton != null)
        {
            continueButton.interactable =
                interactable &&
                GameProgressManager.Instance != null &&
                GameProgressManager.Instance.HasValidSave();
        }
    }

    private void UpdateLoadingDisplay(float progress)
    {
        progress = Mathf.Clamp01(progress);

        if (loadingSlider != null)
        {
            loadingSlider.value = progress;
        }

        if (loadingText != null)
        {
            loadingText.text =
                $"Loading... {Mathf.RoundToInt(progress * 100f)}%";
        }
    }

    private void ShowStatus(string message)
    {
        Debug.LogWarning(message, this);

        if (statusText != null)
        {
            statusText.text = message;
        }
    }

    private void PlayButtonSound()
    {
        if (
            uiAudioSource != null &&
            buttonClickSound != null
        )
        {
            uiAudioSource.PlayOneShot(buttonClickSound);
        }
    }

    private static void SetPanelActive(
        GameObject panel,
        bool active
    )
    {
        if (panel != null)
        {
            panel.SetActive(active);
        }
    }

    private static void AddListener(
        Button button,
        UnityEngine.Events.UnityAction action
    )
    {
        if (button != null)
        {
            button.onClick.AddListener(action);
        }
    }

    private static void RemoveListener(
        Button button,
        UnityEngine.Events.UnityAction action
    )
    {
        if (button != null)
        {
            button.onClick.RemoveListener(action);
        }
    }
}

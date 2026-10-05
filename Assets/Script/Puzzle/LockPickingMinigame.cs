using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class LockPickingMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    private sealed class LockPin
    {
        public float angleDegrees;
        public bool cleared;
        public Image marker;
    }

    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "LockPicking_Scene1_Door";

    [SerializeField]
    private string minigameDisplayName =
        "Pick the Lock";

    [SerializeField]
    private bool saveCompletionState = true;

    [Header("Item untuk Memulai")]
    [Tooltip(
        "Kosongkan jika minigame boleh dimulai langsung dengan " +
        "menekan E, tanpa membutuhkan item."
    )]
    [SerializeField]
    private InventoryItemData requiredStartItem;

    [Min(1)]
    [SerializeField]
    private int requiredStartAmount = 1;

    [SerializeField]
    private bool consumeStartItem = true;

    [Header("Hadiah")]
    [SerializeField]
    private InventoryItemData rewardItem;

    [Min(1)]
    [SerializeField]
    private int rewardAmount = 1;

    [TextArea(2, 4)]
    [SerializeField]
    private string completionMessage =
        "Gembok berhasil dibuka.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Panel Permainan")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [Tooltip(
        "Titik pusat roda kunci. Jarum dan seluruh pin diposisikan " +
        "relatif terhadap titik ini."
    )]
    [SerializeField]
    private RectTransform wheelCenter;

    [Tooltip(
        "RectTransform jarum. Pivot harus di 0.5, 0 (dasar jarum " +
        "tepat di tengah roda) supaya rotasi terlihat berputar dari pusat."
    )]
    [SerializeField]
    private RectTransform needleRect;

    [Min(10f)]
    [SerializeField]
    private float wheelRadius = 220f;

    [Header("Pin Kunci")]
    [Tooltip(
        "Prefab satu penanda pin (Image kecil/wedge). Akan " +
        "diposisikan otomatis di sekeliling roda."
    )]
    [SerializeField]
    private Image pinMarkerPrefab;

    [Range(3, 10)]
    [SerializeField]
    private int pinCount = 6;

    [Tooltip("Lebar zona target dalam derajat. Semakin kecil semakin sulit.")]
    [Range(4f, 40f)]
    [SerializeField]
    private float targetWindowDegrees = 16f;

    [Tooltip("Jarak minimum antar pin dalam derajat, supaya tidak menumpuk.")]
    [Range(20f, 90f)]
    [SerializeField]
    private float minPinSeparationDegrees = 40f;

    [SerializeField]
    private Color pinDefaultColor =
        new Color(0.85f, 0.7f, 0.35f);

    [SerializeField]
    private Color pinClearedColor =
        new Color(0.4f, 1f, 0.55f);

    [Header("Kecepatan Jarum")]
    [Min(5f)]
    [SerializeField]
    private float baseRotationSpeed = 90f;

    [Min(1f)]
    [SerializeField]
    private float speedBoostMultiplier = 2.2f;

    [Header("Waktu dan Skor")]
    [Min(1f)]
    [SerializeField]
    private float startingTime = 12f;

    [Min(0f)]
    [SerializeField]
    private float timeBonusPerHit = 3f;

    [Min(1f)]
    [SerializeField]
    private float maxTime = 12f;

    [Min(0f)]
    [SerializeField]
    private float missTimePenalty = 0f;

    [Min(1)]
    [SerializeField]
    private int scorePerHit = 100;

    [Header("Alur")]
    [Range(1, 5)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float failedAttemptDelay = 1.5f;

    [Header("HUD")]
    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text timeText;

    [SerializeField]
    private TMP_Text scoreText;

    [SerializeField]
    private TMP_Text feedbackText;

    [Header("Kontrol")]
    [Tooltip("Opsional. Tombol UI untuk PICK, selain tombol Space/E.")]
    [SerializeField]
    private Button pickButton;

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Pick the Lock";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat Bermain")]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Audio Opsional")]
    [SerializeField]
    private AudioSource soundSource;

    [SerializeField]
    private AudioClip pinHitClip;

    [SerializeField]
    private AudioClip missClip;

    [SerializeField]
    private AudioClip victoryClip;

    [SerializeField]
    private AudioClip failedClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onPinCleared;

    [SerializeField]
    private UnityEvent onAttemptFailed;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<LockPin> pins =
        new List<LockPin>();

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool completed;
    private bool pendingStart;
    private bool isPlaying;
    private bool gameplayActive;
    private bool attemptFinished;
    private bool attemptWon;
    private bool promptContactActive;

    private float currentAngle;
    private float timeRemaining;
    private int score;
    private float lastPlayerContactTime = -1f;

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private Coroutine minigameCoroutine;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsCompleted => completed;
    public bool IsPlaying => isPlaying;

    private string SaveKey
    {
        get
        {
            string finalId = minigameId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name + "_" + gameObject.name;
            }

            return "CompletedMinigame_" + finalId;
        }
    }

    private void Awake()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger = GetComponent<Collider>();
        }

        if (
            interactionTrigger != null &&
            !interactionTrigger.isTrigger
        )
        {
            interactionTrigger.isTrigger = true;
        }

        if (soundSource != null)
        {
            soundSource.playOnAwake = false;
            soundSource.loop = false;
            soundSource.spatialBlend = 0f;
        }

        if (pickButton != null)
        {
            pickButton.onClick.AddListener(PerformPickInput);
        }

        ApplyMinigameCanvas(false);
        SetCountdownActive(false);
    }

    private void Start()
    {
        completed =
            saveCompletionState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        ApplyCompletionState();
        HideWorldPrompt();
    }

    private void Update()
    {
        if (gameplayActive)
        {
            RunGameplayFrame(Time.unscaledDeltaTime);
            return;
        }

        ValidatePlayerContact();

        if (pendingStart)
        {
            bool inventoryOpen =
                InventoryUIController.Instance != null &&
                InventoryUIController.Instance.IsOpen;

            bool popupOpen =
                ItemPickupPopup.Instance != null &&
                ItemPickupPopup.Instance.IsOpen;

            if (!inventoryOpen && !popupOpen)
            {
                pendingStart = false;
                minigameCoroutine =
                    StartCoroutine(RunMinigame());
            }

            return;
        }

        if (
            completed ||
            isPlaying ||
            playerColliders.Count == 0
        )
        {
            return;
        }

        if (
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen
        )
        {
            return;
        }

        if (
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            return;
        }

        if (!InteractPressedThisFrame())
        {
            return;
        }

        if (requiredStartItem == null)
        {
            if (!HasRequiredSceneReferences())
            {
                ShowNotification(
                    "Referensi UI Pick the Lock belum lengkap."
                );
                return;
            }

            QueueStartWithoutItem();
            return;
        }

        if (InventoryUIController.Instance == null)
        {
            ShowNotification(
                "InventoryUIController tidak ditemukan."
            );
            return;
        }

        HideWorldPrompt();
        InventoryUIController.Instance.OpenForUseTarget(this);
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (minigameCoroutine != null)
        {
            StopCoroutine(minigameCoroutine);
            minigameCoroutine = null;
        }

        pendingStart = false;
        gameplayActive = false;
        ClearPins();

        if (isPlaying)
        {
            isPlaying = false;
            RestoreControls();
        }

        ApplyMinigameCanvas(false);
    }

    public string GetTargetHint()
    {
        if (completed)
        {
            return "Gembok ini sudah terbuka.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan F untuk mencoba membuka gembok.";
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            return
                $"Pilih {requiredStartItem.itemName}, lalu tekan Use " +
                "untuk mencoba membuka gembok.";
        }

        return
            $"Membutuhkan {requiredStartItem.itemName} " +
            $"x{requiredStartAmount} untuk memulai.";
    }

    public bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    )
    {
        if (completed)
        {
            resultMessage = "Gembok ini sudah terbuka.";
            return false;
        }

        if (isPlaying || pendingStart)
        {
            resultMessage = "Minigame sedang berjalan.";
            return false;
        }

        if (!HasRequiredSceneReferences())
        {
            resultMessage =
                "Referensi UI Pick the Lock belum lengkap.";
            return false;
        }

        if (requiredStartItem == null)
        {
            resultMessage = "Required Start Item belum diatur.";
            return false;
        }

        if (selectedItem == null)
        {
            resultMessage = "Pilih item terlebih dahulu.";
            return false;
        }

        if (selectedItem != requiredStartItem)
        {
            resultMessage =
                $"{selectedItem.itemName} tidak dapat digunakan " +
                "untuk memulai minigame ini.";
            return false;
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage = "InventoryManager tidak ditemukan.";
            return false;
        }

        if (
            !inventory.HasItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            resultMessage =
                $"Jumlah {requiredStartItem.itemName} tidak cukup.";
            return false;
        }

        if (
            consumeStartItem &&
            !inventory.RemoveItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            resultMessage =
                $"Gagal menggunakan {requiredStartItem.itemName}.";
            return false;
        }

        pendingStart = true;
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (interactionTrigger != null)
        {
            interactionTrigger.enabled = false;
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

        resultMessage =
            $"{requiredStartItem.itemName} digunakan. " +
            "Pick the Lock segera dimulai.";
        return true;
    }

    private void QueueStartWithoutItem()
    {
        pendingStart = true;
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (interactionTrigger != null)
        {
            interactionTrigger.enabled = false;
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }
    }

    private bool HasRequiredSceneReferences()
    {
        return
            minigameCanvasGroup != null &&
            wheelCenter != null &&
            needleRect != null &&
            pinMarkerPrefab != null;
    }

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyMinigameCanvas(true);

        bool cleared = false;

        while (!cleared)
        {
            PrepareAttempt();
            yield return RunCountdown();

            attemptFinished = false;
            attemptWon = false;
            gameplayActive = true;

            SetFeedback(
                "Klik PICK saat jarum melewati pin.",
                Color.white
            );

            while (!attemptFinished)
            {
                yield return null;
            }

            gameplayActive = false;
            cleared = attemptWon;

            if (!cleared)
            {
                PlaySfx(failedClip);
                onAttemptFailed?.Invoke();

                SetFeedback(
                    "WAKTU HABIS — DIULANG",
                    new Color(1f, 0.35f, 0.35f)
                );

                if (failedAttemptDelay > 0f)
                {
                    yield return new WaitForSecondsRealtime(
                        failedAttemptDelay
                    );
                }
            }
        }

        CompleteMinigame();
    }

    private IEnumerator RunCountdown()
    {
        SetCountdownActive(true);
        int safeStart = Mathf.Max(1, countdownFrom);

        for (int number = safeStart; number >= 1; number--)
        {
            if (countdownText != null)
            {
                countdownText.text = number.ToString();
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        if (countdownText != null)
        {
            countdownText.text = "MULAI!";
        }

        yield return new WaitForSecondsRealtime(0.45f);
        SetCountdownActive(false);
    }

    private void PrepareAttempt()
    {
        ClearPins();
        GeneratePins();

        currentAngle = 0f;
        timeRemaining = startingTime;
        score = 0;

        UpdateHUD();
    }

    private void GeneratePins()
    {
        List<float> placedAngles = new List<float>();

        for (int i = 0; i < pinCount; i++)
        {
            float angle = FindValidPinAngle(placedAngles);
            placedAngles.Add(angle);

            Image markerInstance = Instantiate(
                pinMarkerPrefab,
                wheelCenter
            );

            markerInstance.gameObject.SetActive(true);
            markerInstance.color = pinDefaultColor;

            RectTransform markerRect =
                markerInstance.rectTransform;

            float radians = angle * Mathf.Deg2Rad;

            markerRect.anchoredPosition = new Vector2(
                wheelRadius * Mathf.Sin(radians),
                wheelRadius * Mathf.Cos(radians)
            );

            pins.Add(
                new LockPin
                {
                    angleDegrees = angle,
                    cleared = false,
                    marker = markerInstance
                }
            );
        }
    }

    private float FindValidPinAngle(List<float> placedAngles)
    {
        for (int attempt = 0; attempt < 30; attempt++)
        {
            float candidate = Random.Range(0f, 360f);
            bool valid = true;

            for (int i = 0; i < placedAngles.Count; i++)
            {
                float delta = Mathf.Abs(
                    Mathf.DeltaAngle(candidate, placedAngles[i])
                );

                if (delta < minPinSeparationDegrees)
                {
                    valid = false;
                    break;
                }
            }

            if (valid)
            {
                return candidate;
            }
        }

        return Random.Range(0f, 360f);
    }

    private void RunGameplayFrame(float deltaTime)
    {
        if (attemptFinished)
        {
            return;
        }

        bool speedBoostHeld = IsSpeedBoostHeld();

        float speed =
            baseRotationSpeed *
            (speedBoostHeld ? speedBoostMultiplier : 1f);

        currentAngle += speed * deltaTime;
        currentAngle %= 360f;

        if (needleRect != null)
        {
            needleRect.localRotation =
                Quaternion.Euler(0f, 0f, -currentAngle);
        }

        timeRemaining -= deltaTime;

        if (timeRemaining <= 0f)
        {
            timeRemaining = 0f;
            FinishAttempt(false);
        }

        if (PickPressedThisFrame())
        {
            PerformPickInput();
        }

        UpdateHUD();
    }

    public void PerformPickInput()
    {
        if (!gameplayActive || attemptFinished)
        {
            return;
        }

        LockPin hitPin = FindPinUnderNeedle();

        if (hitPin != null)
        {
            hitPin.cleared = true;

            if (hitPin.marker != null)
            {
                hitPin.marker.color = pinClearedColor;
            }

            score += scorePerHit;
            timeRemaining = Mathf.Min(
                timeRemaining + timeBonusPerHit,
                maxTime
            );

            PlaySfx(pinHitClip);
            onPinCleared?.Invoke();

            if (AllPinsCleared())
            {
                FinishAttempt(true);
            }
        }
        else
        {
            if (missTimePenalty > 0f)
            {
                timeRemaining = Mathf.Max(
                    0f,
                    timeRemaining - missTimePenalty
                );
            }

            PlaySfx(missClip);
        }

        UpdateHUD();
    }

    private LockPin FindPinUnderNeedle()
    {
        for (int i = 0; i < pins.Count; i++)
        {
            LockPin pin = pins[i];

            if (pin.cleared)
            {
                continue;
            }

            float delta = Mathf.Abs(
                Mathf.DeltaAngle(currentAngle, pin.angleDegrees)
            );

            if (delta <= targetWindowDegrees * 0.5f)
            {
                return pin;
            }
        }

        return null;
    }

    private bool AllPinsCleared()
    {
        for (int i = 0; i < pins.Count; i++)
        {
            if (!pins[i].cleared)
            {
                return false;
            }
        }

        return true;
    }

    private void FinishAttempt(bool won)
    {
        if (attemptFinished)
        {
            return;
        }

        attemptWon = won;
        attemptFinished = true;
        gameplayActive = false;

        if (won)
        {
            SetFeedback(
                "GEMBOK TERBUKA!",
                new Color(0.45f, 1f, 0.55f)
            );
        }
    }

    private void CompleteMinigame()
    {
        completed = true;
        isPlaying = false;
        gameplayActive = false;
        minigameCoroutine = null;

        if (saveCompletionState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        bool rewardGranted = false;

        if (
            rewardItem != null &&
            InventoryManager.Instance != null
        )
        {
            rewardGranted =
                InventoryManager.Instance.AddItem(
                    rewardItem,
                    rewardAmount
                );
        }

        PlaySfx(victoryClip);

        ClearPins();
        ApplyMinigameCanvas(false);
        RestoreControls();
        ApplyCompletionState();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

        string resultMessage =
            rewardGranted && rewardItem != null
                ? completionMessage +
                    $" Hadiah: {rewardItem.itemName} " +
                    $"x{rewardAmount}."
                : completionMessage;

        ShowNotification(resultMessage);

        if (ItemPickupPopup.Instance != null)
        {
            ItemPickupPopup.Instance.ShowPuzzleCompleted(
                minigameDisplayName,
                completionMessage,
                completionPopupIcon,
                rewardGranted ? rewardItem : null,
                rewardGranted ? rewardAmount : 0
            );
        }

        onMinigameCompleted?.Invoke();
    }

    private void ClearPins()
    {
        for (int i = 0; i < pins.Count; i++)
        {
            if (pins[i] != null && pins[i].marker != null)
            {
                Destroy(pins[i].marker.gameObject);
            }
        }

        pins.Clear();
    }

    private void UpdateHUD()
    {
        if (timeText != null)
        {
            timeText.text =
                $"TIME REMAINING  {Mathf.CeilToInt(timeRemaining)}";
        }

        if (scoreText != null)
        {
            scoreText.text = $"SCORE  {score:N0}";
        }
    }

    private void SetFeedback(string message, Color color)
    {
        if (feedbackText == null)
        {
            return;
        }

        feedbackText.text = message;
        feedbackText.color = color;
    }

    private void SetCountdownActive(bool active)
    {
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(active);
        }
    }

    private void ApplyMinigameCanvas(bool open)
    {
        if (minigameCanvasGroup == null)
        {
            return;
        }

        minigameCanvasGroup.alpha = open ? 1f : 0f;
        minigameCanvasGroup.interactable = open;
        minigameCanvasGroup.blocksRaycasts = open;
    }

    private void ApplyCompletionState()
    {
        if (interactionTrigger != null)
        {
            interactionTrigger.enabled =
                !completed && !pendingStart && !isPlaying;
        }

        if (completed)
        {
            HideWorldPrompt();
        }
    }

    private void DisableControls()
    {
        previousBehaviourStates.Clear();
        previousCursorLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        if (disableWhilePlaying != null)
        {
            foreach (
                MonoBehaviour behaviour
                in disableWhilePlaying
            )
            {
                DisableBehaviour(behaviour);
            }
        }

        PlayerWalk[] playerMovements =
            Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < playerMovements.Length; i++)
        {
            DisableBehaviour(playerMovements[i]);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void DisableBehaviour(MonoBehaviour behaviour)
    {
        if (
            behaviour == null ||
            behaviour == this ||
            previousBehaviourStates.ContainsKey(behaviour)
        )
        {
            return;
        }

        previousBehaviourStates.Add(
            behaviour,
            behaviour.enabled
        );
        behaviour.enabled = false;
    }

    private void RestoreControls()
    {
        foreach (
            KeyValuePair<MonoBehaviour, bool> pair
            in previousBehaviourStates
        )
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = pair.Value;
            }
        }

        previousBehaviourStates.Clear();
        Cursor.lockState = previousCursorLockMode;
        Cursor.visible = previousCursorVisible;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (soundSource != null && clip != null)
        {
            soundSource.PlayOneShot(clip);
        }
    }

    private bool IsSpeedBoostHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            return Keyboard.current.leftShiftKey.isPressed;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKey(KeyCode.LeftShift);
#else
        return false;
#endif
    }

    private bool PickPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            return Keyboard.current.spaceKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }

    private bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.fKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F))
        {
            return true;
        }
#endif

        return false;
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
        {
            return false;
        }

        if (other.CompareTag(playerTag))
        {
            return true;
        }

        Transform root = other.transform.root;
        return root != null && root.CompareTag(playerTag);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (
            completed ||
            pendingStart ||
            isPlaying ||
            !IsPlayer(other)
        )
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;
        ShowWorldPrompt();
    }

    private void OnTriggerStay(Collider other)
    {
        if (
            completed ||
            pendingStart ||
            isPlaying ||
            !IsPlayer(other)
        )
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        bool inventoryOpen =
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen;

        if (!inventoryOpen)
        {
            ShowWorldPrompt();
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Remove(other);
        RemoveInvalidPlayerColliders();

        if (playerColliders.Count > 0)
        {
            return;
        }

        promptContactActive = false;
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }
    }

    private void ValidatePlayerContact()
    {
        if (!promptContactActive)
        {
            return;
        }

        RemoveInvalidPlayerColliders();

        bool contactExpired =
            playerColliders.Count > 0 &&
            lastPlayerContactTime >= 0f &&
            Time.unscaledTime - lastPlayerContactTime >
            triggerContactTimeout;

        if (contactExpired)
        {
            playerColliders.Clear();
        }

        if (playerColliders.Count > 0)
        {
            return;
        }

        promptContactActive = false;
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }
    }

    private void RemoveInvalidPlayerColliders()
    {
        playerColliders.RemoveWhere(
            collider =>
                collider == null ||
                !collider.enabled ||
                !collider.gameObject.activeInHierarchy
        );
    }

    private void ShowWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.gameObject.SetActive(true);
            worldPromptText.text = interactionPrompt;
        }
        else if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.SetPrompt(interactionPrompt);
        }
    }

    private void HideWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.text = string.Empty;
            worldPromptText.gameObject.SetActive(false);
        }

        if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.ClearPrompt();
        }
    }

    private static void ShowNotification(string message)
    {
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(message);
        }
        else
        {
            Debug.Log(message);
        }
    }

    [ContextMenu("Reset Minigame Ini")]
    public void ResetMinigameState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        completed = false;
        pendingStart = false;
        isPlaying = false;
        gameplayActive = false;

        ClearPins();
        ApplyMinigameCanvas(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

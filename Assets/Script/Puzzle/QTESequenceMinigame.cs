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
public class QTESequenceMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    private enum QTEKey
    {
        W,
        A,
        S,
        D
    }

    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId = "QTE_Scene1_TavernRhythm";

    [SerializeField]
    private string minigameDisplayName = "Ritual Irama Tavern";

    [SerializeField]
    private bool saveCompletionState = true;

    [Header("Item untuk Memulai")]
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
        "Seluruh rangkaian QTE berhasil diselesaikan.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Pengaturan 10 Stage")]
    [Min(1)]
    [SerializeField]
    private int totalStages = 10;

    [Min(1)]
    [SerializeField]
    private int firstStageQTECount = 3;

    [Min(1)]
    [SerializeField]
    private int lastStageQTECount = 7;

    [Tooltip(
        "Waktu per tombol. Timer total stage = nilai ini dikali jumlah QTE."
    )]
    [Min(0.2f)]
    [SerializeField]
    private float firstStageInputTime = 1.8f;

    [Tooltip(
        "Waktu per tombol pada stage terakhir. Semua ikon tetap muncul bersama."
    )]
    [Min(0.2f)]
    [SerializeField]
    private float lastStageInputTime = 0.7f;

    [Min(1)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float failedStageDelay = 1.2f;

    [Min(0f)]
    [SerializeField]
    private float completedStageDelay = 0.8f;

    [Header("Panel Minigame")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text stageText;

    [SerializeField]
    private TMP_Text progressText;

    [SerializeField]
    private TMP_Text feedbackText;

    [Header("Daftar Ikon QTE - Muncul Bersamaan")]
    [SerializeField]
    private Transform qteIconsParent;

    [SerializeField]
    private QTEPromptIconUI qteIconPrefab;

    [SerializeField]
    private Sprite wIcon;

    [SerializeField]
    private Sprite aIcon;

    [SerializeField]
    private Sprite sIcon;

    [SerializeField]
    private Sprite dIcon;

    [Header("Timer QTE")]
    [SerializeField]
    private Slider timerSlider;

    [SerializeField]
    private TMP_Text timerText;

    [Header("Warna Feedback")]
    [SerializeField]
    private Color normalColor = Color.white;

    [SerializeField]
    private Color correctColor = new Color(0.4f, 1f, 0.45f);

    [SerializeField]
    private Color wrongColor = new Color(1f, 0.35f, 0.35f);

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[E] Mainkan tantangan irama";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat QTE")]
    [Tooltip(
        "Masukkan script kamera. PlayerWalk dicari otomatis."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onCorrectInput;

    [SerializeField]
    private UnityEvent onWrongInput;

    [SerializeField]
    private UnityEvent onStageCompleted;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private readonly List<QTEPromptIconUI> activeQTEIcons =
        new List<QTEPromptIconUI>();

    private bool completed;
    private bool pendingStart;
    private bool isPlaying;
    private bool promptContactActive;
    private float lastPlayerContactTime = -1f;

    private bool currentInputSuccess;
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

        ApplyMinigameCanvas(false);
        SetQTEVisualActive(false);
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
            if (qteIconsParent == null || qteIconPrefab == null)
            {
                ShowNotification(
                    "QTE Icons Parent atau QTE Icon Prefab belum diatur."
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
        ClearStageIcons();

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
            return "Minigame ini sudah selesai.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan E untuk memulai QTE.";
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
                $"Pilih {requiredStartItem.itemName} lalu tekan Use " +
                "untuk memulai QTE.";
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
            resultMessage = "Minigame ini sudah selesai.";
            return false;
        }

        if (isPlaying || pendingStart)
        {
            resultMessage = "Minigame sedang berjalan.";
            return false;
        }

        if (requiredStartItem == null)
        {
            resultMessage = "Required Start Item belum diatur.";
            return false;
        }

        if (qteIconsParent == null || qteIconPrefab == null)
        {
            resultMessage =
                "QTE Icons Parent atau QTE Icon Prefab belum diatur.";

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

        resultMessage =
            $"{requiredStartItem.itemName} digunakan. " +
            "Countdown QTE segera dimulai.";

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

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

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyMinigameCanvas(true);

        SetFeedback(
            "Bersiaplah menekan W, A, S, atau D.",
            normalColor
        );

        yield return RunInitialCountdown();

        int safeTotalStages = Mathf.Max(1, totalStages);

        for (
            int stageIndex = 0;
            stageIndex < safeTotalStages;
            stageIndex++
        )
        {
            bool stageCompleted = false;

            while (!stageCompleted)
            {
                int qteCount =
                    GetQTECountForStage(stageIndex);

                float inputTime =
                    GetInputTimeForStage(stageIndex);

                UpdateStageUI(
                    stageIndex + 1,
                    safeTotalStages,
                    0,
                    qteCount
                );

                SetFeedback(
                    "Ikuti urutan tombol!",
                    normalColor
                );

                List<QTEKey> sequence =
                    CreateQTESequence(qteCount);

                BuildStageIcons(sequence);

                float totalStageTime =
                    Mathf.Max(0.2f, inputTime) * qteCount;

                yield return WaitForStageSequence(
                    sequence,
                    totalStageTime,
                    stageIndex + 1,
                    safeTotalStages
                );

                stageCompleted = currentInputSuccess;

                if (!stageCompleted)
                {
                    onWrongInput?.Invoke();

                    SetFeedback(
                        "GAGAL! Stage ini akan diulang.",
                        wrongColor
                    );

                    yield return new WaitForSecondsRealtime(
                        failedStageDelay
                    );

                    ClearStageIcons();
                    continue;
                }

                if (stageCompleted)
                {
                    onStageCompleted?.Invoke();

                    SetFeedback(
                        $"STAGE {stageIndex + 1} SELESAI",
                        correctColor
                    );

                    if (completedStageDelay > 0f)
                    {
                        yield return new WaitForSecondsRealtime(
                            completedStageDelay
                        );
                    }

                    ClearStageIcons();
                }
            }
        }

        CompleteMinigame();
    }

    private IEnumerator RunInitialCountdown()
    {
        SetQTEVisualActive(false);
        SetCountdownActive(true);

        int startNumber = Mathf.Max(1, countdownFrom);

        for (int number = startNumber; number >= 1; number--)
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

        yield return new WaitForSecondsRealtime(0.5f);
        SetCountdownActive(false);
    }

    private IEnumerator WaitForStageSequence(
        List<QTEKey> sequence,
        float totalTimeLimit,
        int stageNumber,
        int stageTotal
    )
    {
        currentInputSuccess = false;
        SetQTEVisualActive(true);

        if (sequence == null || sequence.Count == 0)
        {
            yield break;
        }

        int currentIndex = 0;
        SetCurrentIcon(currentIndex);

        float safeTimeLimit = Mathf.Max(0.2f, totalTimeLimit);
        float remainingTime = safeTimeLimit;

        while (
            remainingTime > 0f &&
            currentIndex < sequence.Count
        )
        {
            float normalizedTime =
                Mathf.Clamp01(remainingTime / safeTimeLimit);

            UpdateTimerUI(remainingTime, normalizedTime);

            if (TryGetPressedQTEKey(out QTEKey pressedKey))
            {
                QTEKey requiredKey = sequence[currentIndex];

                if (pressedKey != requiredKey)
                {
                    if (currentIndex < activeQTEIcons.Count)
                    {
                        activeQTEIcons[currentIndex].SetWrong();
                    }

                    SetFeedback(
                        $"SALAH! Seharusnya {GetKeyLetter(requiredKey)}.",
                        wrongColor
                    );

                    break;
                }

                if (currentIndex < activeQTEIcons.Count)
                {
                    activeQTEIcons[currentIndex].SetCompleted();
                }

                currentIndex++;
                onCorrectInput?.Invoke();

                UpdateStageUI(
                    stageNumber,
                    stageTotal,
                    currentIndex,
                    sequence.Count
                );

                if (currentIndex >= sequence.Count)
                {
                    currentInputSuccess = true;

                    SetFeedback(
                        "URUTAN BENAR!",
                        correctColor
                    );

                    break;
                }

                SetCurrentIcon(currentIndex);
            }

            remainingTime -= Time.unscaledDeltaTime;
            yield return null;
        }

        if (
            remainingTime <= 0f &&
            currentIndex < sequence.Count
        )
        {
            currentInputSuccess = false;

            if (currentIndex < activeQTEIcons.Count)
            {
                activeQTEIcons[currentIndex].SetWrong();
            }

            SetFeedback(
                "WAKTU HABIS!",
                wrongColor
            );
        }

        UpdateTimerUI(0f, 0f);
    }

    private void CompleteMinigame()
    {
        completed = true;
        isPlaying = false;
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

        ApplyMinigameCanvas(false);
        ClearStageIcons();
        RestoreControls();
        ApplyCompletionState();

        string resultMessage =
            $"{minigameDisplayName} selesai. " +
            $"Seluruh {Mathf.Max(1, totalStages)} stage berhasil.";

        if (rewardGranted)
        {
            resultMessage +=
                $" Mendapatkan {rewardItem.itemName} " +
                $"x{rewardAmount}.";
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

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

    private int GetQTECountForStage(int stageIndex)
    {
        int minimum = Mathf.Max(1, firstStageQTECount);
        int maximum = Mathf.Max(minimum, lastStageQTECount);
        int safeTotal = Mathf.Max(1, totalStages);
        int differentCounts = maximum - minimum + 1;

        int increase = Mathf.FloorToInt(
            stageIndex * differentCounts / (float)safeTotal
        );

        return Mathf.Clamp(
            minimum + increase,
            minimum,
            maximum
        );
    }

    private float GetInputTimeForStage(int stageIndex)
    {
        int safeTotal = Mathf.Max(1, totalStages);

        float progress =
            safeTotal <= 1
                ? 1f
                : stageIndex / (float)(safeTotal - 1);

        return Mathf.Lerp(
            Mathf.Max(0.2f, firstStageInputTime),
            Mathf.Max(0.2f, lastStageInputTime),
            progress
        );
    }

    private QTEKey GetRandomKey(QTEKey? previousKey)
    {
        QTEKey result;

        do
        {
            result = (QTEKey)Random.Range(0, 4);
        }
        while (
            previousKey.HasValue &&
            result == previousKey.Value
        );

        return result;
    }

    private List<QTEKey> CreateQTESequence(int count)
    {
        List<QTEKey> sequence = new List<QTEKey>();
        QTEKey? previousKey = null;

        for (int i = 0; i < Mathf.Max(1, count); i++)
        {
            QTEKey nextKey = GetRandomKey(previousKey);
            sequence.Add(nextKey);
            previousKey = nextKey;
        }

        return sequence;
    }

    private void BuildStageIcons(List<QTEKey> sequence)
    {
        ClearStageIcons();

        if (
            qteIconsParent == null ||
            qteIconPrefab == null ||
            sequence == null
        )
        {
            return;
        }

        qteIconsParent.gameObject.SetActive(true);

        for (int i = 0; i < sequence.Count; i++)
        {
            QTEKey key = sequence[i];

            QTEPromptIconUI newIcon = Instantiate(
                qteIconPrefab,
                qteIconsParent
            );

            newIcon.gameObject.SetActive(true);
            newIcon.Setup(
                GetKeySprite(key),
                GetKeyLetter(key)
            );

            activeQTEIcons.Add(newIcon);
        }
    }

    private void SetCurrentIcon(int index)
    {
        if (
            index < 0 ||
            index >= activeQTEIcons.Count ||
            activeQTEIcons[index] == null
        )
        {
            return;
        }

        activeQTEIcons[index].SetCurrent();
    }

    private void ClearStageIcons()
    {
        for (int i = 0; i < activeQTEIcons.Count; i++)
        {
            if (activeQTEIcons[i] != null)
            {
                activeQTEIcons[i].gameObject.SetActive(false);
                Destroy(activeQTEIcons[i].gameObject);
            }
        }

        activeQTEIcons.Clear();

        if (qteIconsParent != null)
        {
            qteIconsParent.gameObject.SetActive(false);
        }

        if (timerSlider != null)
        {
            timerSlider.gameObject.SetActive(false);
        }

        if (timerText != null)
        {
            timerText.gameObject.SetActive(false);
        }
    }

    private Sprite GetKeySprite(QTEKey key)
    {
        switch (key)
        {
            case QTEKey.W:
                return wIcon;

            case QTEKey.A:
                return aIcon;

            case QTEKey.S:
                return sIcon;

            case QTEKey.D:
                return dIcon;

            default:
                return null;
        }
    }

    private static string GetKeyLetter(QTEKey key)
    {
        return key.ToString();
    }

    private void UpdateStageUI(
        int stageNumber,
        int stageTotal,
        int qteNumber,
        int qteTotal
    )
    {
        if (stageText != null)
        {
            stageText.text =
                $"STAGE {stageNumber} / {stageTotal}";
        }

        if (progressText != null)
        {
            progressText.text =
                qteNumber <= 0
                    ? $"Bersiap: {qteTotal} QTE"
                    : $"QTE {qteNumber} / {qteTotal}";
        }
    }

    private void UpdateTimerUI(
        float remainingTime,
        float normalizedTime
    )
    {
        if (timerSlider != null)
        {
            timerSlider.minValue = 0f;
            timerSlider.maxValue = 1f;
            timerSlider.value = normalizedTime;
        }

        if (timerText != null)
        {
            timerText.text =
                Mathf.Max(0f, remainingTime).ToString("0.0") + "s";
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

    private void SetQTEVisualActive(bool active)
    {
        if (qteIconsParent != null)
        {
            qteIconsParent.gameObject.SetActive(active);
        }

        if (timerSlider != null)
        {
            timerSlider.gameObject.SetActive(active);
        }

        if (timerText != null)
        {
            timerText.gameObject.SetActive(active);
        }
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

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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

    private bool TryGetPressedQTEKey(out QTEKey pressedKey)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (Keyboard.current.wKey.wasPressedThisFrame)
            {
                pressedKey = QTEKey.W;
                return true;
            }

            if (Keyboard.current.aKey.wasPressedThisFrame)
            {
                pressedKey = QTEKey.A;
                return true;
            }

            if (Keyboard.current.sKey.wasPressedThisFrame)
            {
                pressedKey = QTEKey.S;
                return true;
            }

            if (Keyboard.current.dKey.wasPressedThisFrame)
            {
                pressedKey = QTEKey.D;
                return true;
            }
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.W))
        {
            pressedKey = QTEKey.W;
            return true;
        }

        if (Input.GetKeyDown(KeyCode.A))
        {
            pressedKey = QTEKey.A;
            return true;
        }

        if (Input.GetKeyDown(KeyCode.S))
        {
            pressedKey = QTEKey.S;
            return true;
        }

        if (Input.GetKeyDown(KeyCode.D))
        {
            pressedKey = QTEKey.D;
            return true;
        }
#endif

        pressedKey = QTEKey.W;
        return false;
    }

    private bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.E))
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

        return
            root != null &&
            root.CompareTag(playerTag);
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

        ApplyMinigameCanvas(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

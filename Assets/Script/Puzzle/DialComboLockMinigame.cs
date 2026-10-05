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
public class DialComboLockMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "DialCombo_Scene1_Room1";

    [SerializeField]
    private string minigameDisplayName =
        "Kunci Kombinasi";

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
        "Kombinasi yang tepat berhasil ditemukan. Mekanisme terbuka.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Panel Permainan")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [Tooltip(
        "Parent yang menampung seluruh dial. Pasang komponen " +
        "Horizontal Layout Group pada objek ini dan atur Spacing " +
        "di Inspector supaya tiap dial terlihat sebagai kotak " +
        "terpisah dengan pembatas jelas."
    )]
    [SerializeField]
    private RectTransform dialParent;

    [Tooltip(
        "Prefab satu dial. Harus memiliki komponen DialSlotUI " +
        "dengan referensi ke tombol naik, tombol turun, dan " +
        "Image simbol."
    )]
    [SerializeField]
    private DialSlotUI dialPrefab;

    [Header("Simbol dan Kombinasi")]
    [Tooltip(
        "Kumpulan simbol/rune yang bisa dipilih setiap dial, " +
        "diputar bergantian saat tombol naik/turun ditekan."
    )]
    [SerializeField]
    private List<Sprite> symbolSet =
        new List<Sprite>();

    [Tooltip(
        "Indeks simbol yang benar untuk tiap dial, dibaca dari " +
        "Symbol Set (mulai dari 0). Jumlah elemen di sini " +
        "menentukan jumlah dial yang muncul. Petunjuk kombinasi " +
        "ini sebaiknya ditaruh sebagai clue terpisah di dalam scene, " +
        "bukan ditebak langsung dari sini."
    )]
    [SerializeField]
    private List<int> correctCombination =
        new List<int> { 0, 0, 0, 0 };

    [Header("HUD Opsional")]
    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private Button closeButton;

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Buka kunci kombinasi";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat Bermain")]
    [Tooltip(
        "Masukkan script kamera bila perlu. " +
        "PlayerWalk dicari otomatis."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Audio Opsional")]
    [SerializeField]
    private AudioSource soundSource;

    [SerializeField]
    private AudioClip dialStepClip;

    [SerializeField]
    private AudioClip victoryClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onDialChanged;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<DialSlotUI> dialInstances =
        new List<DialSlotUI>();

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool completed;
    private bool pendingStart;
    private bool isPlaying;
    private bool puzzleSolvedThisAttempt;
    private bool promptContactActive;
    private float lastPlayerContactTime = -1f;

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private Coroutine minigameCoroutine;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsCompleted => completed;
    public bool IsPlaying => isPlaying;

    private int DialCount =>
        correctCombination != null ? correctCombination.Count : 0;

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

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(RequestClose);
        }

        ApplyMinigameCanvas(false);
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
            if (!HasRequiredSceneReferences())
            {
                ShowNotification(
                    "Referensi UI Kunci Kombinasi belum lengkap."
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
        ClearDials();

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
            return "Kunci kombinasi ini sudah terbuka.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan F untuk mencoba kunci kombinasi.";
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
                "untuk mencoba kunci kombinasi.";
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
            resultMessage = "Kunci kombinasi ini sudah terbuka.";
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
                "Referensi UI Kunci Kombinasi belum lengkap.";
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
            "Kunci kombinasi segera terbuka.";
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
            dialParent != null &&
            dialPrefab != null &&
            symbolSet != null &&
            symbolSet.Count > 0 &&
            DialCount > 0;
    }

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyMinigameCanvas(true);

        BuildDials();
        RandomizeDials();
        SetFeedback(
            "Putar tiap dial sampai simbolnya sesuai petunjuk.",
            Color.white
        );

        puzzleSolvedThisAttempt = false;

        yield return new WaitUntil(
            () => puzzleSolvedThisAttempt
        );

        CompleteMinigame();
    }

    private void BuildDials()
    {
        ClearDials();

        for (int i = 0; i < DialCount; i++)
        {
            DialSlotUI dialInstance = Instantiate(
                dialPrefab,
                dialParent
            );

            dialInstance.gameObject.SetActive(true);
            dialInstance.Setup(symbolSet, 0, OnDialChanged);
            dialInstances.Add(dialInstance);
        }
    }

    private void RandomizeDials()
    {
        if (dialInstances.Count == 0)
        {
            return;
        }

        do
        {
            for (int i = 0; i < dialInstances.Count; i++)
            {
                int randomIndex =
                    Random.Range(0, symbolSet.Count);

                dialInstances[i].Setup(
                    symbolSet,
                    randomIndex,
                    OnDialChanged
                );
            }
        }
        while (IsCombinationCorrect());
    }

    private void OnDialChanged()
    {
        if (!isPlaying || puzzleSolvedThisAttempt)
        {
            return;
        }

        PlaySfx(dialStepClip);
        onDialChanged?.Invoke();

        if (IsCombinationCorrect())
        {
            SetFeedback(
                "KOMBINASI TEPAT!",
                new Color(0.45f, 1f, 0.55f)
            );
            puzzleSolvedThisAttempt = true;
        }
    }

    private bool IsCombinationCorrect()
    {
        if (dialInstances.Count != DialCount)
        {
            return false;
        }

        for (int i = 0; i < DialCount; i++)
        {
            if (dialInstances[i].SymbolIndex != correctCombination[i])
            {
                return false;
            }
        }

        return true;
    }

    private void RequestClose()
    {
        if (!isPlaying || puzzleSolvedThisAttempt)
        {
            return;
        }

        if (minigameCoroutine != null)
        {
            StopCoroutine(minigameCoroutine);
            minigameCoroutine = null;
        }

        isPlaying = false;
        ClearDials();
        ApplyMinigameCanvas(false);
        RestoreControls();
        ApplyCompletionState();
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

        PlaySfx(victoryClip);

        ClearDials();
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

    private void ClearDials()
    {
        for (int i = 0; i < dialInstances.Count; i++)
        {
            if (dialInstances[i] != null)
            {
                Destroy(dialInstances[i].gameObject);
            }
        }

        dialInstances.Clear();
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

        ClearDials();
        ApplyMinigameCanvas(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

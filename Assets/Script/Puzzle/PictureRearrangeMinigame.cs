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
public class PictureRearrangeMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "PictureRearrange_Scene1_Room1";

    [SerializeField]
    private string minigameDisplayName =
        "Susun Gambar";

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
        "Gambar berhasil disusun kembali dengan benar.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Panel Permainan")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [Tooltip(
        "Parent grid yang menampung seluruh potongan gambar. " +
        "Pasang komponen GridLayoutGroup pada objek ini dan atur " +
        "Cell Size serta Spacing di Inspector — jarak (spacing) " +
        "itulah yang menjadi pembatas antar kotak, tanpa perlu " +
        "bentuk potongan seperti puzzle jigsaw."
    )]
    [SerializeField]
    private RectTransform gridParent;

    [Tooltip(
        "Prefab satu kotak/slot. Harus berbentuk kotak polos " +
        "(bukan bentuk puzzle jigsaw) dan memiliki komponen Button " +
        "serta Image untuk menampilkan potongan gambar. Beri bingkai " +
        "(outline/border) tipis pada prefab ini supaya batas tiap " +
        "kotak terlihat jelas."
    )]
    [SerializeField]
    private Button slotPrefab;

    [Header("Sumber Gambar")]
    [Tooltip("Jumlah baris grid. Contoh: 3 baris x 3 kolom = 9 potongan.")]
    [Range(2, 9)]
    [SerializeField]
    private int rows = 3;

    [Tooltip("Jumlah kolom grid. Contoh: 3 baris x 3 kolom = 9 potongan.")]
    [Range(2, 9)]
    [SerializeField]
    private int columns = 3;

    [Tooltip(
        "Potongan gambar sesuai urutan posisi akhir yang benar, " +
        "dibaca dari kiri-atas ke kanan-bawah. Jumlahnya harus sama " +
        "dengan Rows x Columns. Potong gambar sumber lewat Sprite " +
        "Editor (Slice > Grid By Cell Count) agar hasilnya kotak " +
        "polos, bukan bentuk jigsaw."
    )]
    [SerializeField]
    private List<Sprite> orderedPieceSprites =
        new List<Sprite>();

    [Tooltip("Opsional. Gambar utuh untuk ditampilkan sebagai petunjuk.")]
    [SerializeField]
    private Sprite referenceSprite;

    [SerializeField]
    private Color selectedTint =
        new Color(1f, 0.85f, 0.4f);

    [Header("HUD Opsional")]
    [SerializeField]
    private TMP_Text movesText;

    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private CanvasGroup hintCanvasGroup;

    [SerializeField]
    private Image hintImage;

    [SerializeField]
    private Button hintButton;

    [SerializeField]
    private Button closeButton;

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Susun gambar";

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
    private AudioClip pieceSwapClip;

    [SerializeField]
    private AudioClip victoryClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onPieceSwapped;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<Image> slotImages =
        new List<Image>();

    private readonly List<Button> slotButtons =
        new List<Button>();

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private int[] pieceOrder;
    private int selectedSlotIndex = -1;
    private int moveCount;
    private bool hintVisible;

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

    private int TotalPieces => Mathf.Max(1, rows) * Mathf.Max(1, columns);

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

        if (hintButton != null)
        {
            hintButton.onClick.AddListener(ToggleHint);
        }

        if (closeButton != null)
        {
            closeButton.onClick.AddListener(RequestClose);
        }

        SetHintVisible(false);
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
                    "Referensi UI Susun Gambar belum lengkap."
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
        ClearGrid();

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
            return "Susunan gambar ini sudah selesai.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan F untuk mulai menyusun gambar.";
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
                "untuk mulai menyusun gambar.";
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
            resultMessage = "Susunan gambar ini sudah selesai.";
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
                "Referensi UI Susun Gambar belum lengkap.";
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
            "Susun gambar segera dimulai.";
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
            gridParent != null &&
            slotPrefab != null &&
            orderedPieceSprites != null &&
            orderedPieceSprites.Count == TotalPieces;
    }

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyMinigameCanvas(true);

        BuildGrid();
        ShuffleGrid();
        SetHintVisible(false);
        SetFeedback(
            "Klik dua kotak untuk menukar posisinya.",
            Color.white
        );

        puzzleSolvedThisAttempt = false;

        yield return new WaitUntil(
            () => puzzleSolvedThisAttempt
        );

        CompleteMinigame();
    }

    private void BuildGrid()
    {
        ClearGrid();

        GridLayoutGroup layoutGroup =
            gridParent.GetComponent<GridLayoutGroup>();

        if (layoutGroup != null)
        {
            layoutGroup.constraint =
                GridLayoutGroup.Constraint.FixedColumnCount;
            layoutGroup.constraintCount = Mathf.Max(1, columns);
        }

        int total = TotalPieces;
        pieceOrder = new int[total];

        for (int i = 0; i < total; i++)
        {
            pieceOrder[i] = i;

            Button slotInstance = Instantiate(
                slotPrefab,
                gridParent
            );

            slotInstance.gameObject.SetActive(true);

            Image pieceImage =
                slotInstance.GetComponent<Image>() ??
                slotInstance.GetComponentInChildren<Image>();

            slotImages.Add(pieceImage);
            slotButtons.Add(slotInstance);

            int capturedIndex = i;
            slotInstance.onClick.AddListener(
                () => OnSlotClicked(capturedIndex)
            );
        }

        for (int i = 0; i < total; i++)
        {
            RefreshSlotVisual(i);
        }

        if (hintImage != null && referenceSprite != null)
        {
            hintImage.sprite = referenceSprite;
        }
    }

    private void ShuffleGrid()
    {
        int total = pieceOrder.Length;

        do
        {
            for (int i = total - 1; i > 0; i--)
            {
                int swapIndex = Random.Range(0, i + 1);
                (pieceOrder[i], pieceOrder[swapIndex]) =
                    (pieceOrder[swapIndex], pieceOrder[i]);
            }
        }
        while (IsSolvedOrder());

        for (int i = 0; i < total; i++)
        {
            RefreshSlotVisual(i);
        }

        moveCount = 0;
        selectedSlotIndex = -1;
        UpdateHUD();
    }

    private void OnSlotClicked(int slotIndex)
    {
        if (!isPlaying || puzzleSolvedThisAttempt)
        {
            return;
        }

        if (selectedSlotIndex == -1)
        {
            selectedSlotIndex = slotIndex;
            slotImages[slotIndex].color = selectedTint;
            return;
        }

        if (selectedSlotIndex == slotIndex)
        {
            RefreshSlotVisual(slotIndex);
            selectedSlotIndex = -1;
            return;
        }

        (pieceOrder[selectedSlotIndex], pieceOrder[slotIndex]) =
            (pieceOrder[slotIndex], pieceOrder[selectedSlotIndex]);

        RefreshSlotVisual(selectedSlotIndex);
        RefreshSlotVisual(slotIndex);
        selectedSlotIndex = -1;

        moveCount++;
        UpdateHUD();
        PlaySfx(pieceSwapClip);
        onPieceSwapped?.Invoke();

        if (IsSolvedOrder())
        {
            SetFeedback(
                "SUSUNAN BENAR!",
                new Color(0.45f, 1f, 0.55f)
            );
            puzzleSolvedThisAttempt = true;
        }
    }

    private void RefreshSlotVisual(int slotIndex)
    {
        Image image = slotImages[slotIndex];

        if (image == null)
        {
            return;
        }

        int pieceIndex = pieceOrder[slotIndex];

        if (
            orderedPieceSprites != null &&
            pieceIndex >= 0 &&
            pieceIndex < orderedPieceSprites.Count
        )
        {
            image.sprite = orderedPieceSprites[pieceIndex];
        }

        image.color = Color.white;
    }

    private bool IsSolvedOrder()
    {
        for (int i = 0; i < pieceOrder.Length; i++)
        {
            if (pieceOrder[i] != i)
            {
                return false;
            }
        }

        return true;
    }

    private void ToggleHint()
    {
        SetHintVisible(!hintVisible);
    }

    private void SetHintVisible(bool visible)
    {
        hintVisible = visible;

        if (hintCanvasGroup != null)
        {
            hintCanvasGroup.alpha = visible ? 1f : 0f;
            hintCanvasGroup.blocksRaycasts = false;
            hintCanvasGroup.interactable = false;
        }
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
        ClearGrid();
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

        ClearGrid();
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

    private void ClearGrid()
    {
        for (int i = 0; i < slotButtons.Count; i++)
        {
            if (slotButtons[i] != null)
            {
                Destroy(slotButtons[i].gameObject);
            }
        }

        slotButtons.Clear();
        slotImages.Clear();
        selectedSlotIndex = -1;
    }

    private void UpdateHUD()
    {
        if (movesText != null)
        {
            movesText.text = $"LANGKAH  {moveCount}";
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

        ClearGrid();
        ApplyMinigameCanvas(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

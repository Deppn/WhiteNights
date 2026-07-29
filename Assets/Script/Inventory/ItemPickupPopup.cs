using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class ItemPickupPopup : MonoBehaviour
{
    private class PopupEntry
    {
        public string title;
        public string displayName;
        public string description;
        public string amountText;
        public Sprite icon;
    }

    public static ItemPickupPopup Instance { get; private set; }

    [Header("Panel Popup")]
    [SerializeField] private CanvasGroup popupCanvasGroup;

    [Header("Informasi Item")]
    [SerializeField] private TMP_Text popupTitleText;
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text itemNameText;
    [SerializeField] private TMP_Text itemDescriptionText;
    [SerializeField] private TMP_Text itemAmountText;
    [SerializeField] private TMP_Text continueText;

    [Header("Tampilan Icon")]
    [Tooltip(
        "Mengembalikan warna asli sprite. Matikan hanya jika memang ingin " +
        "memberikan tint khusus pada seluruh icon popup."
    )]
    [SerializeField]
    private bool forceWhiteIconTint = true;

    [Tooltip(
        "Menghapus material UI khusus yang dapat membuat icon menjadi siluet."
    )]
    [SerializeField]
    private bool useDefaultIconMaterial = true;

    [SerializeField]
    private bool preserveIconAspect = true;

    [Header("Tombol")]
    [SerializeField] private Button continueButton;

    [Header("Kontrol")]
    [Tooltip(
        "Opsional: masukkan script kamera atau kontrol lain yang harus " +
        "berhenti selama popup terbuka. PlayerWalk dicari otomatis."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePopupOpen;

    [Tooltip(
        "Mencegah tombol E yang dipakai mengambil item langsung " +
        "menutup popup pada frame yang sama."
    )]
    [Min(0f)]
    [SerializeField]
    private float inputDelay = 0.2f;

    private readonly Queue<PopupEntry> popupQueue =
        new Queue<PopupEntry>();

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;
    private float inputAllowedAt;

    public bool IsOpen { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (popupCanvasGroup == null)
        {
            popupCanvasGroup = GetComponent<CanvasGroup>();
        }

        if (continueButton != null)
        {
            continueButton.onClick.AddListener(ContinuePopup);
        }

        if (
            continueText != null &&
            string.IsNullOrWhiteSpace(continueText.text)
        )
        {
            continueText.text = "[E] Lanjut";
        }

        ApplyPopupState(false);
    }

    private void Update()
    {
        if (!IsOpen)
        {
            bool inventoryIsOpen =
                InventoryUIController.Instance != null &&
                InventoryUIController.Instance.IsOpen;

            if (popupQueue.Count > 0 && !inventoryIsOpen)
            {
                OpenNextItem();
            }

            return;
        }

        if (
            Time.unscaledTime < inputAllowedAt
        )
        {
            return;
        }

        if (ConfirmPressedThisFrame())
        {
            ContinuePopup();
        }
    }

    private void OnDestroy()
    {
        if (continueButton != null)
        {
            continueButton.onClick.RemoveListener(ContinuePopup);
        }

        if (IsOpen)
        {
            RestoreControls();
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    public void ShowItem(
        InventoryItemData item,
        int amount = 1
    )
    {
        if (item == null || amount <= 0)
        {
            return;
        }

        popupQueue.Enqueue(
            new PopupEntry
            {
                title = "ITEM DIPEROLEH",
                displayName = item.itemName,
                description = item.description,
                amountText =
                    amount > 1
                        ? "x" + amount
                        : string.Empty,
                icon = item.icon
            }
        );

        bool inventoryIsOpen =
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen;

        if (!IsOpen && !inventoryIsOpen)
        {
            OpenNextItem();
        }
    }

    public void ShowPuzzleCompleted(
        string puzzleName,
        string message,
        Sprite puzzleIcon = null,
        InventoryItemData rewardItem = null,
        int rewardAmount = 0
    )
    {
        string finalName =
            string.IsNullOrWhiteSpace(puzzleName)
                ? "Puzzle Selesai"
                : puzzleName;

        string finalDescription =
            string.IsNullOrWhiteSpace(message)
                ? "Mekanisme puzzle berhasil diaktifkan."
                : message;

        Sprite finalIcon = puzzleIcon;
        string finalAmountText = string.Empty;

        if (rewardItem != null)
        {
            finalDescription +=
                "\n\nHadiah: " + rewardItem.itemName;

            finalAmountText =
                "Hadiah x" + Mathf.Max(1, rewardAmount);

            if (finalIcon == null)
            {
                finalIcon = rewardItem.icon;
            }
        }

        popupQueue.Enqueue(
            new PopupEntry
            {
                title = "PUZZLE SELESAI",
                displayName = finalName,
                description = finalDescription,
                amountText = finalAmountText,
                icon = finalIcon
            }
        );

        bool inventoryIsOpen =
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen;

        if (!IsOpen && !inventoryIsOpen)
        {
            OpenNextItem();
        }
    }

    public void ContinuePopup()
    {
        if (!IsOpen)
        {
            return;
        }

        if (popupQueue.Count > 0)
        {
            OpenNextItem();
            return;
        }

        ClosePopup();
    }

    public void ClosePopup()
    {
        popupQueue.Clear();
        IsOpen = false;
        ApplyPopupState(false);
        RestoreControls();
    }

    private void OpenNextItem()
    {
        if (popupQueue.Count == 0)
        {
            ClosePopup();
            return;
        }

        bool wasAlreadyOpen = IsOpen;
        PopupEntry entry = popupQueue.Dequeue();

        if (!wasAlreadyOpen)
        {
            previousCursorLockMode = Cursor.lockState;
            previousCursorVisible = Cursor.visible;
            DisableControls();
        }

        IsOpen = true;
        ApplyPopupState(true);
        DisplayItem(entry);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        inputAllowedAt =
            Time.unscaledTime + inputDelay;
    }

    private void DisplayItem(PopupEntry entry)
    {
        if (popupTitleText != null)
        {
            popupTitleText.text = entry.title;
        }

        if (itemIcon != null)
        {
            itemIcon.sprite = entry.icon;
            itemIcon.enabled = entry.icon != null;

            if (entry.icon != null)
            {
                if (forceWhiteIconTint)
                {
                    itemIcon.color = Color.white;
                }

                if (useDefaultIconMaterial)
                {
                    itemIcon.material = null;
                }

                itemIcon.preserveAspect = preserveIconAspect;
                itemIcon.type = Image.Type.Simple;
            }
        }

        if (itemNameText != null)
        {
            itemNameText.text = entry.displayName;
        }

        if (itemDescriptionText != null)
        {
            itemDescriptionText.text = entry.description;
        }

        if (itemAmountText != null)
        {
            itemAmountText.text = entry.amountText;
        }
    }

    private void ApplyPopupState(bool open)
    {
        if (popupCanvasGroup == null)
        {
            return;
        }

        popupCanvasGroup.alpha = open ? 1f : 0f;
        popupCanvasGroup.interactable = open;
        popupCanvasGroup.blocksRaycasts = open;
    }

    private void DisableControls()
    {
        previousBehaviourStates.Clear();

        if (disableWhilePopupOpen != null)
        {
            foreach (
                MonoBehaviour behaviour
                in disableWhilePopupOpen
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

    private bool ConfirmPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            return
                Keyboard.current.eKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.spaceKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return
            Input.GetKeyDown(KeyCode.E) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.Space);
#else
        return false;
#endif
    }
}

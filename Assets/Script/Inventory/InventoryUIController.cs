using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class InventoryUIController : MonoBehaviour
{
    public static InventoryUIController Instance { get; private set; }

    [Header("Panel Inventory")]
    [SerializeField] private CanvasGroup inventoryCanvasGroup;

    [Header("Daftar Item")]
    [SerializeField] private Transform slotsParent;
    [SerializeField] private InventorySlotUI slotPrefab;

    [Header("Informasi Item")]
    [SerializeField] private TMP_Text selectedItemNameText;
    [SerializeField] private TMP_Text selectedItemDescriptionText;
    [SerializeField] private TMP_Text statusText;

    [Header("Tombol")]
    [SerializeField] private Button useButton;

    [Header("Kontrol yang Dimatikan Saat Inventory Terbuka")]
    [Tooltip("Masukkan script movement dan camera controller player.")]
    [SerializeField] private MonoBehaviour[] disableWhileInventoryOpen;

    private readonly Dictionary<MonoBehaviour, bool> previousBehaviourStates =
        new Dictionary<MonoBehaviour, bool>();

    private InventoryItemData selectedItem;
    private InventorySlotUI selectedSlot;
    private IInventoryUseTarget currentUseTarget;

    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;
    private bool openedForUseTarget;

    public bool IsOpen { get; private set; }

    private bool pausedTime;
    private float previousTimeScale = 1f;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (useButton != null)
        {
            useButton.onClick.AddListener(UseSelectedItem);
        }

        IsOpen = false;
        ApplyCanvasState();
        ClearSelection();
    }

    private void Start()
    {
        if (InventoryManager.Instance == null)
        {
            Debug.LogError(
                "InventoryUIController: InventoryManager tidak ditemukan di scene."
            );

            return;
        }

        InventoryManager.Instance.InventoryChanged += RebuildInventory;
        RebuildInventory();
    }

    private void OnDestroy()
    {
        if (pausedTime && Time.timeScale == 0f) Time.timeScale = previousTimeScale;

        if (InventoryManager.Instance != null)
        {
            InventoryManager.Instance.InventoryChanged -= RebuildInventory;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            return;
        }

        // Di battle Tab mengatur kecepatan (BattleQuickBar), bukan membuka tas.
        // Tas tidak dibuka di atas minigame, dialog, menu lain, cutscene, atau saat pindah scene.
        if (TabPressedThisFrame() && !BattleSpeed.InBattle && (IsOpen || !GameUiState.BlocksField))
        {
            ToggleInventory();
        }
    }

    private bool TabPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame)
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            return true;
        }
#endif

        return false;
    }

    public void ToggleInventory()
    {
        /*
         * Membuka dengan Tab selalu menjadi mode melihat inventory.
         * Tombol Use hanya tersedia melalui OpenForUseTarget().
         */
        if (!IsOpen)
        {
            currentUseTarget = null;
            openedForUseTarget = false;
        }

        SetInventoryOpen(!IsOpen);
    }

    public void SetInventoryOpen(bool open)
    {
        if (IsOpen == open)
        {
            return;
        }

        IsOpen = open;
        AudioDirector.PlayUi(open ? "bag_open" : "bag_close");

        // Tas terbuka = permainan berhenti (seperti Journal dan Pause), jadi simbol
        // musuh tidak bisa menyerang selagi pemain memilih item.
        // Tas yang dibuka untuk memakai item (F di socket/pintu/minigame) tidak menghentikan waktu:
        // target itu memeriksa kontak pemain lewat fisika (OnTriggerStay); tanpa fisika kontaknya
        // dianggap habis dan tombol Use langsung hilang. Simbol musuh tetap diam karena GameUiState.
        if (IsOpen)
        {
            pausedTime = !BattleSpeed.InBattle && Time.timeScale > 0f && !openedForUseTarget;
            if (pausedTime)
            {
                previousTimeScale = Time.timeScale > 0.06f ? Time.timeScale : 1f;
                Time.timeScale = 0f;
            }
        }
        else if (pausedTime)
        {
            pausedTime = false;
            if (Time.timeScale == 0f) Time.timeScale = previousTimeScale;
        }

        if (IsOpen)
        {
            previousCursorLockMode = Cursor.lockState;
            previousCursorVisible = Cursor.visible;

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            DisablePlayerControls();
            RebuildInventory();

            if (currentUseTarget != null)
            {
                SetStatus(currentUseTarget.GetTargetHint());
            }
            else
            {
                SetStatus("Select an item from the inventory.");
            }
        }
        else
        {
            Cursor.lockState = previousCursorLockMode;
            Cursor.visible = previousCursorVisible;

            RestorePlayerControls();

            if (openedForUseTarget)
            {
                currentUseTarget = null;
                openedForUseTarget = false;
            }
        }

        ApplyCanvasState();
        UpdateUseButtonState();
    }

    private void ApplyCanvasState()
    {
        UpdateUseButtonState();

        if (inventoryCanvasGroup == null)
        {
            return;
        }

        inventoryCanvasGroup.alpha = IsOpen ? 1f : 0f;
        inventoryCanvasGroup.interactable = IsOpen;
        inventoryCanvasGroup.blocksRaycasts = IsOpen;
    }

    private void DisablePlayerControls()
    {
        previousBehaviourStates.Clear();

        if (disableWhileInventoryOpen != null)
        {
            foreach (MonoBehaviour behaviour in disableWhileInventoryOpen)
            {
                if (behaviour == null || behaviour == this)
                {
                    continue;
                }

                previousBehaviourStates[behaviour] = behaviour.enabled;
                behaviour.enabled = false;
            }
        }

        PlayerWalk[] playerMovements =
            Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < playerMovements.Length; i++)
        {
            PlayerWalk movement = playerMovements[i];

            if (
                movement == null ||
                previousBehaviourStates.ContainsKey(movement)
            )
            {
                continue;
            }

            previousBehaviourStates.Add(
                movement,
                movement.enabled
            );

            movement.enabled = false;
        }
    }

    private void RestorePlayerControls()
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
    }

    public void RebuildInventory()
    {
        if (slotsParent == null || slotPrefab == null)
        {
            return;
        }

        for (int i = slotsParent.childCount - 1; i >= 0; i--)
        {
            Destroy(slotsParent.GetChild(i).gameObject);
        }

        selectedSlot = null;

        if (InventoryManager.Instance == null)
        {
            ClearSelection();
            return;
        }

        foreach (InventoryEntry entry in InventoryManager.Instance.Items)
        {
            if (entry == null || entry.item == null)
            {
                continue;
            }

            InventorySlotUI newSlot = Instantiate(slotPrefab, slotsParent);

            newSlot.Setup(
                entry.item,
                entry.amount,
                this
            );

            if (entry.item == selectedItem && selectedSlot == null)
            {
                selectedSlot = newSlot;
                selectedSlot.SetSelected(true);
            }
        }

        if (selectedItem != null &&
            !InventoryManager.Instance.HasItem(selectedItem))
        {
            ClearSelection();
        }
        else
        {
            UpdateSelectedItemInformation();
        }
    }

    public void SelectItem(
        InventoryItemData item,
        InventorySlotUI clickedSlot
    )
    {
        if (item == null)
        {
            return;
        }

        if (selectedSlot != null)
        {
            selectedSlot.SetSelected(false);
        }

        selectedItem = item;
        selectedSlot = clickedSlot;

        if (selectedSlot != null)
        {
            selectedSlot.SetSelected(true);
        }

        UpdateSelectedItemInformation();

        if (currentUseTarget != null)
        {
            SetStatus(
                $"Selected: {selectedItem.itemName}. Press Use to use it."
            );
        }
        else
        {
            SetStatus(
                $"Selected: {selectedItem.itemName}."
            );
        }
    }

    private void UpdateSelectedItemInformation()
    {
        if (selectedItem == null)
        {
            if (selectedItemNameText != null)
            {
                selectedItemNameText.text = "Select Item";
            }

            if (selectedItemDescriptionText != null)
            {
                selectedItemDescriptionText.text =
                    "Click an item in the inventory.";
            }

            if (useButton != null)
            {
                UpdateUseButtonState();
            }

            return;
        }

        if (selectedItemNameText != null)
        {
            selectedItemNameText.text = selectedItem.itemName;
        }

        if (selectedItemDescriptionText != null)
        {
            selectedItemDescriptionText.text = selectedItem.description;
        }

        if (useButton != null)
        {
            UpdateUseButtonState();
        }
    }

    private void UpdateUseButtonState()
    {
        if (useButton == null)
        {
            return;
        }

        bool showUseButton =
            IsOpen &&
            openedForUseTarget &&
            currentUseTarget != null;

        useButton.gameObject.SetActive(showUseButton);
        useButton.interactable =
            showUseButton && selectedItem != null;
    }

    public void UseSelectedItem()
    {
        if (!openedForUseTarget)
        {
            SetStatus(
                "Use is only available after interacting with an object."
            );
            return;
        }

        if (selectedItem == null)
        {
            SetStatus("Select an item first.");
            return;
        }

        if (currentUseTarget == null)
        {
            SetStatus(
                "There is nowhere nearby to use this item."
            );

            return;
        }

        bool success = currentUseTarget.TryUseItem(
            selectedItem,
            out string resultMessage
        );

        SetStatus(resultMessage);

        if (success)
        {
            if (InventoryManager.Instance == null ||
                !InventoryManager.Instance.HasItem(selectedItem))
            {
                ClearSelection();
            }

            RebuildInventory();

            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(
                    resultMessage
                );
            }

            SetInventoryOpen(false);
        }
    }

    public void OpenForUseTarget(IInventoryUseTarget target)
    {
        if (target == null)
        {
            return;
        }

        currentUseTarget = target;
        openedForUseTarget = true;

        if (!IsOpen)
        {
            SetInventoryOpen(true);
        }
        else
        {
            RebuildInventory();
            SetStatus(target.GetTargetHint());
            UpdateUseButtonState();
        }
    }

    public void SetCurrentUseTarget(IInventoryUseTarget target)
    {
        currentUseTarget = target;

        if (
            target != null &&
            IsOpen &&
            openedForUseTarget
        )
        {
            SetStatus(target.GetTargetHint());
        }

        UpdateUseButtonState();
    }

    public void ClearCurrentUseTarget(IInventoryUseTarget target)
    {
        if (currentUseTarget != target)
        {
            return;
        }

        currentUseTarget = null;
        openedForUseTarget = false;
        UpdateUseButtonState();

        if (IsOpen)
        {
            SetStatus(
                "Interaction ended. The inventory is back to view mode."
            );
        }
    }

    public void ClearSelection()
    {
        if (selectedSlot != null)
        {
            selectedSlot.SetSelected(false);
        }

        selectedItem = null;
        selectedSlot = null;

        UpdateSelectedItemInformation();
    }

    public void ResetForNewGame()
    {
        if (IsOpen)
        {
            SetInventoryOpen(false);
        }

        currentUseTarget = null;
        openedForUseTarget = false;
        previousBehaviourStates.Clear();

        ClearSelection();
        RebuildInventory();

        if (statusText != null)
        {
            statusText.text = string.Empty;
        }
    }

    public void SetStatus(string message)
    {
        if (statusText != null)
        {
            statusText.text = message;
        }

        Debug.Log(message);
    }
}

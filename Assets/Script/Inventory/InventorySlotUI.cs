using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class InventorySlotUI : MonoBehaviour
{
    [Header("Komponen UI")]
    [SerializeField] private Button slotButton;
    [SerializeField] private Image itemIcon;
    [SerializeField] private TMP_Text amountText;
    [SerializeField] private GameObject selectedFrame;

    private InventoryItemData currentItem;
    private InventoryUIController inventoryUIController;

    public InventoryItemData CurrentItem => currentItem;

    private void Awake()
    {
        if (slotButton == null)
        {
            slotButton = GetComponent<Button>();
        }

        if (slotButton != null)
        {
            slotButton.onClick.AddListener(OnSlotClicked);
        }
    }

    public void Setup(
        InventoryItemData item,
        int amount,
        InventoryUIController controller
    )
    {
        currentItem = item;
        inventoryUIController = controller;

        if (itemIcon != null)
        {
            itemIcon.sprite = item != null ? item.icon : null;
            itemIcon.enabled = item != null && item.icon != null;
        }

        if (amountText != null)
        {
            amountText.text = amount > 1 ? amount.ToString() : string.Empty;
        }

        SetSelected(false);
    }

    public void SetSelected(bool selected)
    {
        if (selectedFrame != null)
        {
            selectedFrame.SetActive(selected);
        }
    }

    private void OnSlotClicked()
    {
        if (currentItem == null || inventoryUIController == null)
        {
            return;
        }

        inventoryUIController.SelectItem(currentItem, this);
    }
}
using UnityEngine;

[CreateAssetMenu(
    fileName = "New Inventory Item",
    menuName = "Game Skripsi/Inventory Item"
)]
public class InventoryItemData : ScriptableObject
{
    [Header("Identitas Item")]
    [Tooltip("ID harus unik. Contoh: puzzle_old_key")]
    public string itemId;

    public string itemName = "Item Baru";

    [TextArea(3, 6)]
    public string description;

    [Header("Tampilan")]
    public Sprite icon;

    [Header("Pengaturan")]
    public bool canStack = true;
    public bool isQuestItem = false;

    /*
     * Compatibility property.
     * Dipakai oleh script lama seperti GameHUD dan DoorHingeFixed.
     */
    public string ItemId => itemId;
    public string ItemName => itemName;
    public string Description => description;
    public Sprite Icon => icon;
    public bool CanStack => canStack;
    public bool IsQuestItem => isQuestItem;
}
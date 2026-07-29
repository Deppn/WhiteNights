using System;
using UnityEngine;

[Serializable]
public class InventoryEntry
{
    public InventoryItemData item;
    public int amount;

    // Alias agar script lama tetap bisa membaca data.
    public InventoryItemData Item => item;
    public int Amount => amount;

    public InventoryEntry(
        InventoryItemData newItem,
        int newAmount
    )
    {
        item = newItem;
        amount = Mathf.Max(0, newAmount);
    }
}
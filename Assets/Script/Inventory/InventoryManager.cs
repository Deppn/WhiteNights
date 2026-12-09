using System;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class InventoryManager : MonoBehaviour
{
    public static InventoryManager Instance { get; private set; }

    /*
     * Compatibility class untuk GameHUD lama.
     *
     * GameHUD lama memakai:
     * InventoryManager.InventoryEntry
     *
     * Sedangkan sistem baru memakai:
     * InventoryEntry
     *
     * Class nested ini menjadi penghubung keduanya.
     */
    [Serializable]
    public class InventoryEntry : global::InventoryEntry
    {
        public InventoryEntry(
            InventoryItemData newItem,
            int newAmount
        ) : base(newItem, newAmount)
        {
        }
    }

    /*
     * Alias tambahan apabila ada script lama
     * yang masih memakai InventorySlot.
     */
    [Serializable]
    public class InventorySlot : InventoryEntry
    {
        public InventorySlot(
            InventoryItemData newItem,
            int newAmount
        ) : base(newItem, newAmount)
        {
        }
    }

    [Header("Pengaturan")]
    [SerializeField] private bool persistBetweenScenes = true;

    [Header("Isi Inventory")]
    [SerializeField]
    private List<InventoryEntry> items =
        new List<InventoryEntry>();

    [Header("Database Item untuk Continue")]
    [Tooltip(
        "Masukkan seluruh asset InventoryItemData yang dapat dimiliki Player. " +
        "Database ini digunakan untuk mengubah itemId dari save menjadi item asset."
    )]
    [SerializeField]
    private List<InventoryItemData> itemDatabase =
        new List<InventoryItemData>();

    /*
     * Dipanggil ketika isi inventory berubah.
     */
    public event Action InventoryChanged;

    // Dipanggil setiap item berhasil ditambahkan (AudioDirector: bunyi ambil item).
    public static event Action<InventoryItemData> ItemAdded;

    /*
     * Dipakai oleh GameHUD lama untuk menampilkan pesan.
     */
    public event Action<string> MessageRaised;

    public IReadOnlyList<InventoryEntry> Items => items;

    /*
     * Alias untuk compatibility script lama.
     */
    public IReadOnlyList<InventoryEntry> InventorySlots => items;

    public void CaptureToSaveData(GameSaveData saveData)
    {
        if (saveData == null)
        {
            return;
        }

        if (saveData.inventoryItems == null)
        {
            saveData.inventoryItems =
                new List<InventorySaveEntryData>();
        }

        saveData.inventoryItems.Clear();

        Dictionary<string, int> amountsById =
            new Dictionary<string, int>(
                StringComparer.OrdinalIgnoreCase
            );

        for (int i = 0; i < items.Count; i++)
        {
            InventoryEntry entry = items[i];

            if (
                entry == null ||
                entry.item == null ||
                entry.amount <= 0 ||
                string.IsNullOrWhiteSpace(entry.item.itemId)
            )
            {
                continue;
            }

            string cleanId = entry.item.itemId.Trim();

            if (!amountsById.ContainsKey(cleanId))
            {
                amountsById.Add(cleanId, 0);
            }

            amountsById[cleanId] += entry.amount;
        }

        foreach (
            KeyValuePair<string, int> pair in amountsById
        )
        {
            saveData.inventoryItems.Add(
                new InventorySaveEntryData(
                    pair.Key,
                    pair.Value
                )
            );
        }
    }

    public void RestoreFromSaveData(GameSaveData saveData)
    {
        Dictionary<string, InventoryItemData> itemLookup =
            BuildItemLookup();

        items.Clear();

        if (
            saveData == null ||
            saveData.inventoryItems == null
        )
        {
            RefreshAfterRestore();
            return;
        }

        for (
            int i = 0;
            i < saveData.inventoryItems.Count;
            i++
        )
        {
            InventorySaveEntryData savedEntry =
                saveData.inventoryItems[i];

            if (
                savedEntry == null ||
                string.IsNullOrWhiteSpace(savedEntry.itemId) ||
                savedEntry.amount <= 0
            )
            {
                continue;
            }

            string cleanId = savedEntry.itemId.Trim();

            if (
                !itemLookup.TryGetValue(
                    cleanId,
                    out InventoryItemData itemData
                ) ||
                itemData == null
            )
            {
                Debug.LogError(
                    "Inventory gagal memuat item ID '" +
                    cleanId +
                    "'. Masukkan asset item tersebut ke Item Database " +
                    "pada prefab InventoryManager.",
                    this
                );

                continue;
            }

            if (itemData.canStack)
            {
                items.Add(
                    new InventoryEntry(
                        itemData,
                        savedEntry.amount
                    )
                );
            }
            else
            {
                for (
                    int amountIndex = 0;
                    amountIndex < savedEntry.amount;
                    amountIndex++
                )
                {
                    items.Add(
                        new InventoryEntry(itemData, 1)
                    );
                }
            }
        }

        RefreshAfterRestore();
    }

    // Data item menurut itemId (dipakai jurnal quest untuk ikon hadiah).
    public InventoryItemData FindItemData(string itemId)
    {
        if (string.IsNullOrWhiteSpace(itemId)) return null;
        return BuildItemLookup().TryGetValue(itemId.Trim(), out InventoryItemData item) ? item : null;
    }

    private Dictionary<string, InventoryItemData> BuildItemLookup()
    {
        Dictionary<string, InventoryItemData> lookup =
            new Dictionary<string, InventoryItemData>(
                StringComparer.OrdinalIgnoreCase
            );

        AddItemsToLookup(itemDatabase, lookup);

        for (int i = 0; i < items.Count; i++)
        {
            InventoryEntry entry = items[i];

            if (entry != null && entry.item != null)
            {
                AddItemToLookup(entry.item, lookup);
            }
        }

        InventoryItemData[] loadedItems =
            Resources.FindObjectsOfTypeAll<InventoryItemData>();

        AddItemsToLookup(loadedItems, lookup);
        return lookup;
    }

    private static void AddItemsToLookup(
        IEnumerable<InventoryItemData> source,
        Dictionary<string, InventoryItemData> lookup
    )
    {
        if (source == null)
        {
            return;
        }

        foreach (InventoryItemData itemData in source)
        {
            AddItemToLookup(itemData, lookup);
        }
    }

    private static void AddItemToLookup(
        InventoryItemData itemData,
        Dictionary<string, InventoryItemData> lookup
    )
    {
        if (
            itemData == null ||
            string.IsNullOrWhiteSpace(itemData.itemId)
        )
        {
            return;
        }

        string cleanId = itemData.itemId.Trim();

        if (!lookup.ContainsKey(cleanId))
        {
            lookup.Add(cleanId, itemData);
        }
    }

    private void RefreshAfterRestore()
    {
        InventoryChanged?.Invoke();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance.RebuildInventory();
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.RefreshInventory();
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (persistBetweenScenes)
        {
            PersistentGameSystems persistentRoot =
                GetComponentInParent<PersistentGameSystems>();

            /*
             * Jika InventoryManager berada di bawah PersistentGameSystems,
             * root tersebut yang menangani DontDestroyOnLoad. Unity hanya
             * mengizinkan DontDestroyOnLoad pada root GameObject.
             */
            if (persistentRoot == null)
            {
                transform.SetParent(null, true);
                DontDestroyOnLoad(gameObject);
            }
        }
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /*
     * Menambahkan item ke inventory.
     */
    public bool AddItem(
        InventoryItemData item,
        int amount = 1
    )
    {
        if (item == null)
        {
            Debug.LogWarning(
                "InventoryManager: Item yang ditambahkan null.",
                this
            );

            return false;
        }

        if (amount <= 0)
        {
            Debug.LogWarning(
                "InventoryManager: Jumlah item harus lebih dari 0.",
                this
            );

            return false;
        }

        ItemAdded?.Invoke(item);

        if (item.canStack)
        {
            InventoryEntry existingEntry =
                FindEntry(item);

            if (existingEntry != null)
            {
                existingEntry.amount += amount;
            }
            else
            {
                items.Add(
                    new InventoryEntry(item, amount)
                );
            }
        }
        else
        {
            for (int i = 0; i < amount; i++)
            {
                items.Add(
                    new InventoryEntry(item, 1)
                );
            }
        }

        InventoryChanged?.Invoke();

        Notify(
            $"Got {item.itemName} x{amount}."
        );

        return true;
    }

    /*
     * Menghapus item dari inventory.
     */
    public bool RemoveItem(
        InventoryItemData item,
        int amount = 1
    )
    {
        if (item == null)
        {
            return false;
        }

        if (amount <= 0)
        {
            return false;
        }

        if (!HasItem(item, amount))
        {
            return false;
        }

        int remainingAmount = amount;

        for (int i = items.Count - 1; i >= 0; i--)
        {
            InventoryEntry entry = items[i];

            if (entry == null || entry.item != item)
            {
                continue;
            }

            int removedAmount = Mathf.Min(
                entry.amount,
                remainingAmount
            );

            entry.amount -= removedAmount;
            remainingAmount -= removedAmount;

            if (entry.amount <= 0)
            {
                items.RemoveAt(i);
            }

            if (remainingAmount <= 0)
            {
                break;
            }
        }

        InventoryChanged?.Invoke();

        Notify(
            $"Used {item.itemName} x{amount}."
        );

        return true;
    }

    /*
     * Memeriksa apakah inventory memiliki item.
     */
    public bool HasItem(
        InventoryItemData item,
        int amount = 1
    )
    {
        if (item == null)
        {
            return false;
        }

        if (amount <= 0)
        {
            return false;
        }

        return GetItemAmount(item) >= amount;
    }

    /*
     * Mengambil jumlah total sebuah item.
     */
    public int GetItemAmount(
        InventoryItemData item
    )
    {
        if (item == null)
        {
            return 0;
        }

        int totalAmount = 0;

        for (int i = 0; i < items.Count; i++)
        {
            InventoryEntry entry = items[i];

            if (
                entry != null &&
                entry.item == item
            )
            {
                totalAmount += entry.amount;
            }
        }

        return totalAmount;
    }

    /*
     * Mencari entry berdasarkan asset item.
     */
    public InventoryEntry FindEntry(
        InventoryItemData item
    )
    {
        if (item == null)
        {
            return null;
        }

        for (int i = 0; i < items.Count; i++)
        {
            InventoryEntry entry = items[i];

            if (
                entry != null &&
                entry.item == item
            )
            {
                return entry;
            }
        }

        return null;
    }

    /*
     * Mencari item berdasarkan itemId.
     */
    public InventoryEntry FindEntryById(
        string itemId
    )
    {
        if (string.IsNullOrWhiteSpace(itemId))
        {
            return null;
        }

        for (int i = 0; i < items.Count; i++)
        {
            InventoryEntry entry = items[i];

            if (
                entry == null ||
                entry.item == null
            )
            {
                continue;
            }

            if (entry.item.itemId == itemId)
            {
                return entry;
            }
        }

        return null;
    }

    /*
     * Memeriksa item berdasarkan itemId.
     */
    public bool HasItemById(
        string itemId,
        int amount = 1
    )
    {
        InventoryEntry entry =
            FindEntryById(itemId);

        return
            entry != null &&
            entry.amount >= amount;
    }

    /*
     * Mengirim pesan ke GameHUD.
     *
     * GameHUD akan menerima pesan melalui MessageRaised.
     */
    public void Notify(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        MessageRaised?.Invoke(message);

        Debug.Log(
            $"[Inventory] {message}",
            this
        );
    }

    /*
     * Compatibility untuk sistem pintu lama.
     */
    public bool IsDoorUnlocked(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId))
        {
            return false;
        }

        string saveKey =
            "UnlockedDoor_" + doorId;

        return PlayerPrefs.GetInt(saveKey, 0) == 1;
    }

    /*
     * Compatibility untuk sistem pintu lama.
     */
    public void MarkDoorUnlocked(string doorId)
    {
        if (string.IsNullOrWhiteSpace(doorId))
        {
            return;
        }

        string saveKey =
            "UnlockedDoor_" + doorId;

        PlayerPrefs.SetInt(saveKey, 1);
        PlayerPrefs.Save();
    }

    /*
     * Compatibility untuk item pickup lama.
     */
    public bool IsPickupCollected(string pickupId)
    {
        if (string.IsNullOrWhiteSpace(pickupId))
        {
            return false;
        }

        string saveKey =
            "CollectedPickup_" + pickupId;

        return PlayerPrefs.GetInt(saveKey, 0) == 1;
    }

    /*
     * Compatibility untuk item pickup lama.
     */
    public void MarkPickupCollected(string pickupId)
    {
        if (string.IsNullOrWhiteSpace(pickupId))
        {
            return;
        }

        string saveKey =
            "CollectedPickup_" + pickupId;

        PlayerPrefs.SetInt(saveKey, 1);
        PlayerPrefs.Save();
    }

    /*
     * Menghapus seluruh item inventory.
     */
    [ContextMenu("Clear Inventory")]
    public void ClearInventory()
    {
        items.Clear();

        InventoryChanged?.Invoke();

        Notify("Inventory dikosongkan.");
    }

    /*
     * Menghapus seluruh data puzzle, pintu, pickup,
     * dan PlayerPrefs game.
     *
     * Gunakan hanya untuk testing.
     */
    [ContextMenu("Reset Semua Data Game")]
    public void ResetAllGameData()
    {
        items.Clear();

        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();

        InventoryChanged?.Invoke();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance.ResetForNewGame();
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
            GameHUD.Instance.RefreshInventory();
        }

        Notify("All game data has been reset.");
    }
}

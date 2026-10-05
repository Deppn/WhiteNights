using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class PuzzleItemSocket :
    MonoBehaviour,
    IInventoryUseTarget
{
    [System.Serializable]
    private class RequiredItemEntry
    {
        public InventoryItemData item;

        [Min(1)]
        public int amount = 1;
    }

    [Header("Identitas Puzzle")]
    [Tooltip(
        "Harus unik untuk setiap puzzle. " +
        "Contoh: Puzzle_Scene1_DreamlockAltar"
    )]
    [SerializeField]
    private string puzzleId =
        "Puzzle_Scene1_DreamlockAltar";

    [Tooltip(
        "Jika aktif, puzzle yang selesai tetap selesai setelah pindah scene."
    )]
    [SerializeField]
    private bool saveSolvedState = true;

    [Header("Item yang Dibutuhkan")]
    [SerializeField]
    private InventoryItemData requiredItem;

    [Min(1)]
    [SerializeField]
    private int requiredAmount = 1;

    [Header("Beberapa Item yang Dibutuhkan")]
    [Tooltip(
        "Isi 4 jenis item untuk puzzle multi-item. Jika daftar ini terisi, " +
        "Required Item lama di atas tidak digunakan oleh puzzle ini."
    )]
    [SerializeField]
    private List<RequiredItemEntry> requiredItems =
        new List<RequiredItemEntry>();

    [Tooltip(
        "Jika aktif, item yang digunakan akan hilang dari inventory."
    )]
    [SerializeField]
    private bool consumeRequiredItem = true;

    [Header("Hadiah Quest")]
    [SerializeField]
    private InventoryItemData rewardQuestItem;

    [Min(1)]
    [SerializeField]
    private int rewardAmount = 1;

    [Header("Popup Puzzle Selesai")]
    [SerializeField]
    private bool showCompletionPopup = true;

    [SerializeField]
    private string puzzleDisplayName = "Puzzle Selesai";

    [TextArea(2, 4)]
    [SerializeField]
    private string completionPopupMessage =
        "Mekanisme puzzle berhasil diaktifkan.";

    [Tooltip(
        "Opsional. Jika kosong dan puzzle memberi hadiah, ikon hadiah dipakai."
    )]
    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Tampilan Setelah Berhasil")]
    [SerializeField]
    private GameObject insertedItemVisual;

    [SerializeField]
    private GameObject unsolvedVisual;

    [Header("Trigger")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("UI")]
    [SerializeField]
    private TMP_Text worldPromptText;

    [Header("Event")]
    [SerializeField]
    private UnityEvent onPuzzleSolved;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool solved;
    private float lastPlayerContactTime = -1f;
    private bool promptContactActive;

    public bool IsSolved => solved;

    private string SaveKey
    {
        get
        {
            string finalId = puzzleId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name +
                    "_" +
                    gameObject.name;
            }

            return "SolvedPuzzle_" + finalId;
        }
    }

    private void Awake()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger =
                GetComponent<Collider>();
        }

        if (
            interactionTrigger != null &&
            !interactionTrigger.isTrigger
        )
        {
            interactionTrigger.isTrigger = true;
        }
    }

    private void Start()
    {
        solved =
            saveSolvedState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        ApplyPuzzleState();
    }

    private void Update()
    {
        ValidatePlayerContact();

        if (
            solved ||
            playerColliders.Count == 0 ||
            InventoryUIController.Instance == null ||
            InventoryUIController.Instance.IsOpen
        )
        {
            return;
        }

        if (InteractPressedThisFrame())
        {
            HideInteractionPrompt();
            InventoryUIController.Instance.OpenForUseTarget(this);
        }
    }

    private void ApplyPuzzleState()
    {
        if (insertedItemVisual != null)
        {
            insertedItemVisual.SetActive(solved);
        }

        if (unsolvedVisual != null)
        {
            unsolvedVisual.SetActive(!solved);
        }

        if (interactionTrigger != null)
        {
            interactionTrigger.enabled = !solved;
        }

        HideInteractionPrompt();
    }

    public string GetTargetHint()
    {
        if (solved)
        {
            return "Puzzle ini sudah selesai.";
        }

        Dictionary<InventoryItemData, int> requirements =
            GetRequirementTotals();

        if (requirements.Count > 0)
        {
            InventoryManager multiInventory =
                InventoryManager.Instance;

            string missingItems =
                BuildMissingItemsText(
                    requirements,
                    multiInventory
                );

            if (string.IsNullOrEmpty(missingItems))
            {
                return
                    $"Semua {requirements.Count} jenis item tersedia. " +
                    "Pilih salah satunya lalu tekan Use.";
            }

            return "Masih membutuhkan: " + missingItems + ".";
        }

        if (requiredItem == null)
        {
            return "Item puzzle belum diatur.";
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(
                requiredItem,
                requiredAmount
            )
        )
        {
            return
                $"Pilih {requiredItem.itemName}, " +
                "lalu tekan Use.";
        }

        return
            $"Tempat ini membutuhkan " +
            $"{requiredItem.itemName}.";
    }

    public bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    )
    {
        if (solved)
        {
            resultMessage =
                "Puzzle ini sudah selesai.";

            return false;
        }

        Dictionary<InventoryItemData, int> requirements =
            GetRequirementTotals();

        if (requirements.Count > 0)
        {
            return TryUseMultipleItems(
                selectedItem,
                requirements,
                out resultMessage
            );
        }

        if (requiredItem == null)
        {
            resultMessage =
                "Required Item belum diatur.";

            return false;
        }

        if (selectedItem == null)
        {
            resultMessage =
                "Pilih item terlebih dahulu.";

            return false;
        }

        if (selectedItem != requiredItem)
        {
            resultMessage =
                $"{selectedItem.itemName} tidak cocok " +
                "dengan tempat ini.";

            return false;
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage =
                "InventoryManager tidak ditemukan.";

            return false;
        }

        if (
            !inventory.HasItem(
                requiredItem,
                requiredAmount
            )
        )
        {
            resultMessage =
                $"Kamu tidak memiliki cukup " +
                $"{requiredItem.itemName}.";

            return false;
        }

        if (consumeRequiredItem)
        {
            bool removed =
                inventory.RemoveItem(
                    requiredItem,
                    requiredAmount
                );

            if (!removed)
            {
                resultMessage =
                    $"Gagal menggunakan " +
                    $"{requiredItem.itemName}.";

                return false;
            }
        }

        solved = true;

        if (saveSolvedState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        ApplyPuzzleState();

        if (rewardQuestItem != null)
        {
            inventory.AddItem(
                rewardQuestItem,
                rewardAmount
            );

            resultMessage =
                $"Berhasil menggunakan " +
                $"{requiredItem.itemName}. " +
                $"Mendapatkan {rewardQuestItem.itemName}.";
        }
        else
        {
            resultMessage =
                $"Berhasil menggunakan " +
                $"{requiredItem.itemName}.";
        }

        QueueCompletionPopup();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        playerColliders.Clear();

        onPuzzleSolved?.Invoke();

        return true;
    }

    private bool TryUseMultipleItems(
        InventoryItemData selectedItem,
        Dictionary<InventoryItemData, int> requirements,
        out string resultMessage
    )
    {
        if (selectedItem == null)
        {
            resultMessage =
                "Pilih salah satu item puzzle terlebih dahulu.";

            return false;
        }

        if (!requirements.ContainsKey(selectedItem))
        {
            resultMessage =
                $"{selectedItem.itemName} bukan bagian dari puzzle ini.";

            return false;
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage =
                "InventoryManager tidak ditemukan.";

            return false;
        }

        string missingItems =
            BuildMissingItemsText(
                requirements,
                inventory
            );

        if (!string.IsNullOrEmpty(missingItems))
        {
            resultMessage =
                "Item belum lengkap. Masih membutuhkan: " +
                missingItems + ".";

            return false;
        }

        if (consumeRequiredItem)
        {
            foreach (
                KeyValuePair<InventoryItemData, int> pair
                in requirements
            )
            {
                if (!inventory.RemoveItem(pair.Key, pair.Value))
                {
                    resultMessage =
                        $"Gagal menggunakan {pair.Key.itemName}.";

                    return false;
                }
            }
        }

        solved = true;

        if (saveSolvedState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        ApplyPuzzleState();

        resultMessage =
            $"Berhasil memasang {requirements.Count} jenis item.";

        if (rewardQuestItem != null)
        {
            inventory.AddItem(
                rewardQuestItem,
                rewardAmount
            );

            resultMessage +=
                $" Mendapatkan {rewardQuestItem.itemName}.";
        }

        QueueCompletionPopup();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        playerColliders.Clear();
        promptContactActive = false;

        onPuzzleSolved?.Invoke();
        return true;
    }

    private void QueueCompletionPopup()
    {
        if (
            !showCompletionPopup ||
            ItemPickupPopup.Instance == null
        )
        {
            return;
        }

        string finalPuzzleName =
            string.IsNullOrWhiteSpace(puzzleDisplayName)
                ? gameObject.name
                : puzzleDisplayName;

        ItemPickupPopup.Instance.ShowPuzzleCompleted(
            finalPuzzleName,
            completionPopupMessage,
            completionPopupIcon,
            rewardQuestItem,
            rewardAmount
        );
    }

    private Dictionary<InventoryItemData, int>
        GetRequirementTotals()
    {
        Dictionary<InventoryItemData, int> totals =
            new Dictionary<InventoryItemData, int>();

        if (requiredItems == null)
        {
            return totals;
        }

        for (int i = 0; i < requiredItems.Count; i++)
        {
            RequiredItemEntry entry = requiredItems[i];

            if (
                entry == null ||
                entry.item == null ||
                entry.amount <= 0
            )
            {
                continue;
            }

            if (!totals.ContainsKey(entry.item))
            {
                totals.Add(entry.item, 0);
            }

            totals[entry.item] += entry.amount;
        }

        return totals;
    }

    private static string BuildMissingItemsText(
        Dictionary<InventoryItemData, int> requirements,
        InventoryManager inventory
    )
    {
        StringBuilder builder = new StringBuilder();

        foreach (
            KeyValuePair<InventoryItemData, int> pair
            in requirements
        )
        {
            int ownedAmount =
                inventory != null
                    ? inventory.GetItemAmount(pair.Key)
                    : 0;

            int missingAmount =
                Mathf.Max(0, pair.Value - ownedAmount);

            if (missingAmount <= 0)
            {
                continue;
            }

            if (builder.Length > 0)
            {
                builder.Append(", ");
            }

            builder.Append(pair.Key.itemName);
            builder.Append(" x");
            builder.Append(missingAmount);
        }

        return builder.ToString();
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
        if (solved || !IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        ShowInteractionPrompt();
    }

    private void OnTriggerStay(Collider other)
    {
        if (solved || !IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        if (
            InventoryUIController.Instance == null ||
            !InventoryUIController.Instance.IsOpen
        )
        {
            ShowInteractionPrompt();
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

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        HideInteractionPrompt();
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        promptContactActive = false;

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        HideInteractionPrompt();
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

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        HideInteractionPrompt();
    }

    private void ShowInteractionPrompt()
    {
        const string message =
            "[F] Periksa tempat penggunaan item";

        if (worldPromptText != null)
        {
            worldPromptText.gameObject.SetActive(true);
            worldPromptText.text = message;
        }

        else if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(message);
        }
    }

    private void HideInteractionPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.text = string.Empty;
            worldPromptText.gameObject.SetActive(false);
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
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

    private void RemoveInvalidPlayerColliders()
    {
        playerColliders.RemoveWhere(
            collider =>
                collider == null ||
                !collider.enabled ||
                !collider.gameObject.activeInHierarchy
        );
    }

    [ContextMenu("Reset Puzzle Ini")]
    public void ResetPuzzleState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        solved = false;

        ApplyPuzzleState();

        Debug.Log(
            $"Status puzzle direset: {SaveKey}",
            this
        );
    }
}

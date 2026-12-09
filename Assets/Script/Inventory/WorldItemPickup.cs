using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(Collider))]
[RequireComponent(typeof(Rigidbody))]
[DisallowMultipleComponent]
public class WorldItemPickup : MonoBehaviour
{
    [System.Serializable]
    private class PickupItemEntry
    {
        public InventoryItemData item;

        [Min(1)]
        public int amount = 1;
    }

    [Header("Identitas Pickup")]
    [Tooltip(
        "Harus unik untuk setiap item dunia. " +
        "Contoh: Pickup_Scene1_VeilbreakerSeal"
    )]
    [SerializeField]
    private string pickupId = "Pickup_Scene1_Item01";

    [Tooltip(
        "Jika aktif, item yang sudah diambil tidak akan muncul lagi."
    )]
    [SerializeField]
    private bool saveCollectedState = true;

    [Header("Data Item")]
    [SerializeField]
    private InventoryItemData itemData;

    [Min(1)]
    [SerializeField]
    private int amount = 1;

    [Header("Beberapa Item Sekaligus")]
    [Tooltip(
        "Isi sampai 4 jenis item. Jika daftar ini terisi, Item Data lama " +
        "di atas tidak digunakan oleh pickup ini."
    )]
    [SerializeField]
    private List<PickupItemEntry> pickupItems =
        new List<PickupItemEntry>();

    [Header("Pengaturan Pickup")]
    [Tooltip(
        "Jika aktif, item langsung diambil saat player menyentuh trigger."
    )]
    [SerializeField]
    private bool pickupAutomatically = false;

    [Tooltip(
        "Jika pickup otomatis OFF, player harus menekan E."
    )]
    [SerializeField]
    private bool requireInteractButton = true;

    [Tooltip(
        "Jika aktif, object dihancurkan setelah item diambil."
    )]
    [SerializeField]
    private bool destroyAfterPickup = true;

    [Tooltip(
        "Isi jika hanya object visual tertentu yang ingin dimatikan."
    )]
    [SerializeField]
    private GameObject objectToDisable;

    [Header("UI Interaksi")]
    [Tooltip(
        "Boleh diisi langsung dengan InteractionText dari Canvas."
    )]
    [SerializeField]
    private TMP_Text interactionText;

    [Tooltip(
        "Gunakan GameHUD jika InteractionText tidak diisi."
    )]
    [SerializeField]
    private bool useGameHUDFallback = true;

    [Header("Player")]
    [SerializeField]
    private string playerTag = "Player";

    [Tooltip(
        "Prompt ditutup otomatis jika OnTriggerExit tidak terpanggil."
    )]
    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Event")]
    [SerializeField]
    private UnityEvent onItemPickedUp;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private Collider pickupCollider;
    private Rigidbody pickupRigidbody;

    private bool hasBeenPickedUp;
    private float lastPlayerContactTime = -1f;
    private bool promptContactActive;

    /// <summary>Masih bisa diambil (dipakai LootGlow).</summary>
    public bool IsAvailable => !hasBeenPickedUp && isActiveAndEnabled;

    private string SaveKey
    {
        get
        {
            string finalId = pickupId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name +
                    "_" +
                    gameObject.name;
            }

            return "CollectedPickup_" + finalId;
        }
    }

    private void Reset()
    {
        ConfigurePhysics();
    }

    private void Awake()
    {
        ConfigurePhysics();
    }

    private void Start()
    {
        HidePrompt();

        if (
            saveCollectedState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1
        )
        {
            hasBeenPickedUp = true;
            Destroy(gameObject);
        }
    }

    private void ConfigurePhysics()
    {
        pickupCollider = GetComponent<Collider>();

        if (pickupCollider != null)
        {
            pickupCollider.isTrigger = true;
        }

        pickupRigidbody = GetComponent<Rigidbody>();

        if (pickupRigidbody != null)
        {
            pickupRigidbody.useGravity = false;
            pickupRigidbody.isKinematic = true;
            pickupRigidbody.constraints =
                RigidbodyConstraints.FreezeAll;
        }
    }

    private void Update()
    {
        if (hasBeenPickedUp)
        {
            return;
        }

        ValidatePlayerContact();

        if (playerColliders.Count == 0)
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

        if (pickupAutomatically)
        {
            PickupItem();
            return;
        }

        if (
            requireInteractButton &&
            InteractionChoice.Pressed(this, GetPromptText())
        )
        {
            PickupItem();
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

    public void PickupItem()
    {
        if (hasBeenPickedUp)
        {
            return;
        }

        List<PickupItemEntry> configuredItems =
            GetConfiguredPickupItems();

        if (configuredItems.Count == 0)
        {
            Debug.LogError(
                $"{name}: Tidak ada Item Data yang valid.",
                this
            );

            return;
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (inventory == null)
        {
            Debug.LogError(
                $"{name}: InventoryManager tidak ditemukan.",
                this
            );

            return;
        }

        for (int i = 0; i < configuredItems.Count; i++)
        {
            PickupItemEntry entry = configuredItems[i];

            if (!inventory.AddItem(entry.item, entry.amount))
            {
                Debug.LogError(
                    $"{name}: Gagal mengambil {entry.item.itemName}.",
                    this
                );

                return;
            }
        }

        hasBeenPickedUp = true;

        if (saveCollectedState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        HidePrompt();

        if (ItemPickupPopup.Instance != null)
        {
            for (int i = 0; i < configuredItems.Count; i++)
            {
                PickupItemEntry entry = configuredItems[i];

                ItemPickupPopup.Instance.ShowItem(
                    entry.item,
                    entry.amount
                );
            }
        }
        else if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance.SetStatus(
                BuildPickupResultText(configuredItems)
            );
        }

        onItemPickedUp?.Invoke();

        playerColliders.Clear();

        if (destroyAfterPickup)
        {
            Destroy(gameObject);
        }
        else
        {
            GameObject targetObject =
                objectToDisable != null
                    ? objectToDisable
                    : gameObject;

            targetObject.SetActive(false);
        }
    }

    private string GetPromptText()
    {
        List<PickupItemEntry> configuredItems =
            GetConfiguredPickupItems();

        if (configuredItems.Count == 0)
        {
            return "[F] Take item";
        }

        if (configuredItems.Count == 1)
        {
            return
                $"[F] Take {configuredItems[0].item.itemName}";
        }

        return
            $"[F] Take {configuredItems.Count} items";
    }

    private List<PickupItemEntry> GetConfiguredPickupItems()
    {
        List<PickupItemEntry> result =
            new List<PickupItemEntry>();

        if (pickupItems != null)
        {
            for (int i = 0; i < pickupItems.Count; i++)
            {
                PickupItemEntry entry = pickupItems[i];

                if (
                    entry != null &&
                    entry.item != null &&
                    entry.amount > 0
                )
                {
                    result.Add(entry);
                }
            }
        }

        if (result.Count > 0)
        {
            return result;
        }

        if (itemData != null && amount > 0)
        {
            result.Add(
                new PickupItemEntry
                {
                    item = itemData,
                    amount = amount
                }
            );
        }

        return result;
    }

    private static string BuildPickupResultText(
        List<PickupItemEntry> configuredItems
    )
    {
        StringBuilder builder =
            new StringBuilder("Mendapatkan ");

        for (int i = 0; i < configuredItems.Count; i++)
        {
            PickupItemEntry entry = configuredItems[i];

            if (i > 0)
            {
                builder.Append(", ");
            }

            builder.Append(entry.item.itemName);
            builder.Append(" x");
            builder.Append(entry.amount);
        }

        builder.Append(".");
        return builder.ToString();
    }

    private void ShowPrompt()
    {
        string message = GetPromptText();

        if (interactionText != null)
        {
            interactionText.gameObject.SetActive(true);
            interactionText.text = message;
        }

        if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.SetPrompt(message);
        }
    }

    private void HidePrompt()
    {
        if (interactionText != null)
        {
            interactionText.text = string.Empty;
            interactionText.gameObject.SetActive(false);
        }

        if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.ClearPrompt();
        }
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
        if (hasBeenPickedUp)
        {
            return;
        }

        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        if (pickupAutomatically)
        {
            PickupItem();
            return;
        }

        ShowPrompt();
    }

    private void OnTriggerStay(Collider other)
    {
        if (hasBeenPickedUp)
        {
            return;
        }

        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        if (!pickupAutomatically)
        {
            ShowPrompt();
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

        if (playerColliders.Count == 0)
        {
            promptContactActive = false;
            HidePrompt();
        }
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        promptContactActive = false;
        HidePrompt();
    }

    private void ValidatePlayerContact()
    {
        if (!promptContactActive)
        {
            return;
        }

        RemoveInvalidPlayerColliders();

        if (playerColliders.Count == 0)
        {
            promptContactActive = false;
            HidePrompt();
            return;
        }

        if (
            lastPlayerContactTime >= 0f &&
            Time.unscaledTime - lastPlayerContactTime >
            triggerContactTimeout
        )
        {
            playerColliders.Clear();
            promptContactActive = false;
            HidePrompt();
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

    [ContextMenu("Reset Pickup Ini")]
    public void ResetPickupState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        Debug.Log(
            $"Status pickup direset: {SaveKey}",
            this
        );
    }
}

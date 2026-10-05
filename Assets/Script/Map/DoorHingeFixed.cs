using System.Collections;
using System.Collections.Generic;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public class DoorHingeFixed :
    MonoBehaviour,
    IInventoryUseTarget
{
    [Header("Engsel / Pivot Pintu")]
    [SerializeField] private Transform doorHinge;

    [Header("Identitas Pintu")]
    [Tooltip("ID harus unik untuk setiap pintu.")]
    [SerializeField] private string doorId =
        "Door_Room1_Room2";

    [Tooltip(
        "Simpan kondisi pintu yang sudah terbuka menggunakan PlayerPrefs."
    )]
    [SerializeField] private bool saveUnlockedState = true;

    [Header("Persyaratan Item")]
    [Tooltip(
        "Aktifkan jika pintu tidak memerlukan item."
    )]
    [SerializeField] private bool startsUnlocked = false;

    [Tooltip(
        "Item inventory yang diperlukan untuk membuka pintu."
    )]
    [SerializeField] private InventoryItemData requiredItem;

    [Min(1)]
    [Tooltip("Jumlah item yang diperlukan.")]
    [SerializeField] private int requiredAmount = 1;

    [Tooltip(
        "Jika aktif, item akan hilang setelah tombol Use berhasil."
    )]
    [SerializeField] private bool consumeItemWhenUnlocked = false;

    [Tooltip(
        "Jika aktif, pintu langsung terbuka setelah item berhasil digunakan."
    )]
    [SerializeField] private bool openAfterUsingItem = true;

    [Header("Setting Buka Pintu")]
    [SerializeField] private float openAngle = 90f;
    [SerializeField] private float openSpeed = 120f;
    [SerializeField] private bool canCloseAgain = true;

    [Header("Portal di Belakang Pintu")]
    [Tooltip(
        "Masukkan Collider PortalZone. " +
        "Portal aktif setelah pintu selesai terbuka."
    )]
    [SerializeField] private Collider portalCollider;

    [Header("Interaksi")]
    [SerializeField] private string playerTag = "Player";

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Event Linked Door Jarak Jauh")]
    [SerializeField] private bool useLinkedEvent = false;

    [Tooltip(
        "Pintu lain di scene yang sama yang ikut terbuka."
    )]
    [SerializeField] private DoorHingeFixed[] linkedDoors;

    [Tooltip(
        "Jika aktif, pintu linked ikut tertutup."
    )]
    [SerializeField] private bool linkedDoorCanCloseTogether = true;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool isOpen;
    private bool isMoving;
    private bool isUnlocked;

    private float closedY;
    private float openedY;

    private Coroutine rotateCoroutine;
    private float lastPlayerContactTime = -1f;
    private bool promptContactActive;

    public bool IsOpen => isOpen;
    public bool IsMoving => isMoving;
    public bool IsUnlocked => isUnlocked;

    private string DoorSaveKey
    {
        get
        {
            string safeId = string.IsNullOrWhiteSpace(doorId)
                ? gameObject.scene.name + "_" + gameObject.name
                : doorId;

            return "UnlockedDoor_" + safeId;
        }
    }

    private void Reset()
    {
        ConfigureTrigger();
    }

    private void Awake()
    {
        ConfigureTrigger();
    }

    private void Start()
    {
        if (doorHinge == null)
        {
            Debug.LogError(
                "DoorHingeFixed: Door Hinge belum diisi.",
                this
            );

            enabled = false;
            return;
        }

        closedY = doorHinge.localEulerAngles.y;
        openedY = closedY + openAngle;

        bool savedAsUnlocked =
            saveUnlockedState &&
            PlayerPrefs.GetInt(DoorSaveKey, 0) == 1;

        isUnlocked =
            startsUnlocked ||
            requiredItem == null ||
            savedAsUnlocked;

        isOpen = false;
        isMoving = false;

        if (portalCollider != null)
        {
            portalCollider.enabled = false;
        }
    }

    private void ConfigureTrigger()
    {
        BoxCollider boxCollider = GetComponent<BoxCollider>();

        if (boxCollider != null)
        {
            boxCollider.isTrigger = true;
        }

        Rigidbody body = GetComponent<Rigidbody>();

        if (body != null)
        {
            body.useGravity = false;
            body.isKinematic = true;
            body.constraints = RigidbodyConstraints.FreezeAll;
        }
    }

    private void Update()
    {
        ValidatePlayerContact();

        if (doorHinge == null)
        {
            return;
        }

        if (playerColliders.Count == 0)
        {
            return;
        }

        if (!PressedInteract())
        {
            return;
        }

        if (!isUnlocked)
        {
            if (InventoryUIController.Instance != null)
            {
                InventoryUIController.Instance
                    .OpenForUseTarget(this);
            }
            else
            {
                ShowMessage(GetLockedInteractionMessage());
            }

            UpdatePrompt();
            return;
        }

        InteractDoor();
        UpdatePrompt();
    }

    public void InteractDoor()
    {
        if (doorHinge == null || isMoving)
        {
            return;
        }

        if (!isUnlocked)
        {
            ShowMessage(GetLockedInteractionMessage());
            return;
        }

        if (!isOpen)
        {
            OpenDoor(true);
            return;
        }

        if (canCloseAgain)
        {
            CloseDoor(true);
        }
    }

    /*
     * Dipanggil oleh InventoryUIController ketika player:
     * 1. Membuka inventory.
     * 2. Memilih item.
     * 3. Menekan tombol Use.
     */
    public bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    )
    {
        if (isMoving)
        {
            resultMessage =
                "Pintu sedang bergerak. Tunggu sebentar.";

            return false;
        }

        if (isUnlocked)
        {
            resultMessage =
                "Pintu ini sudah tidak terkunci.";

            return false;
        }

        if (requiredItem == null)
        {
            UnlockDoor();

            resultMessage =
                "Pintu berhasil dibuka.";

            if (openAfterUsingItem)
            {
                OpenDoor(true);
            }

            UpdatePrompt();
            return true;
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
                $"{selectedItem.itemName} tidak dapat " +
                "digunakan pada pintu ini.";

            return false;
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage =
                "InventoryManager tidak ditemukan.";

            Debug.LogError(
                "DoorHingeFixed: InventoryManager tidak ditemukan.",
                this
            );

            return false;
        }

        if (!inventory.HasItem(requiredItem, requiredAmount))
        {
            resultMessage =
                $"Kamu membutuhkan {requiredItem.itemName} " +
                $"sebanyak {requiredAmount}.";

            return false;
        }

        if (consumeItemWhenUnlocked)
        {
            bool removed = inventory.RemoveItem(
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

        UnlockDoor();

        if (consumeItemWhenUnlocked)
        {
            resultMessage =
                $"{requiredItem.itemName} digunakan. " +
                "Pintu berhasil dibuka.";
        }
        else
        {
            resultMessage =
                $"Pintu berhasil dibuka menggunakan " +
                $"{requiredItem.itemName}.";
        }

        if (openAfterUsingItem)
        {
            OpenDoor(true);
        }

        UpdatePrompt();
        return true;
    }

    /*
     * Pesan yang ditampilkan ketika player berada
     * dekat pintu dan membuka inventory.
     */
    public string GetTargetHint()
    {
        if (isMoving)
        {
            return "Pintu sedang bergerak.";
        }

        if (isUnlocked)
        {
            return "Pintu ini sudah tidak terkunci.";
        }

        if (requiredItem == null)
        {
            return "Pintu ini tidak memerlukan item.";
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(requiredItem, requiredAmount)
        )
        {
            return
                $"Pilih {requiredItem.itemName}, " +
                "lalu tekan tombol Use.";
        }

        return
            $"Pintu membutuhkan {requiredItem.itemName} " +
            $"sebanyak {requiredAmount}.";
    }

    private string GetLockedInteractionMessage()
    {
        if (requiredItem == null)
        {
            return "Pintu terkunci.";
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(requiredItem, requiredAmount)
        )
        {
            return
                $"Tekan Tab, pilih {requiredItem.itemName}, " +
                "lalu tekan Use.";
        }

        return
            $"Pintu terkunci. Kamu membutuhkan " +
            $"{requiredItem.itemName}.";
    }

    private void UnlockDoor()
    {
        if (isUnlocked)
        {
            return;
        }

        isUnlocked = true;

        if (saveUnlockedState)
        {
            PlayerPrefs.SetInt(DoorSaveKey, 1);
            PlayerPrefs.Save();
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }
    }

    public void OpenDoor(bool triggerLinkedDoor)
    {
        if (
            doorHinge == null ||
            isMoving ||
            isOpen
        )
        {
            return;
        }

        if (!isUnlocked)
        {
            ShowMessage(GetLockedInteractionMessage());
            return;
        }

        StartRotate(openedY, true);

        if (triggerLinkedDoor && useLinkedEvent)
        {
            TriggerLinkedDoors(true);
        }
    }

    public void CloseDoor(bool triggerLinkedDoor)
    {
        if (doorHinge == null)
        {
            return;
        }

        if (
            !canCloseAgain ||
            isMoving ||
            !isOpen
        )
        {
            return;
        }

        StartRotate(closedY, false);

        if (
            triggerLinkedDoor &&
            useLinkedEvent &&
            linkedDoorCanCloseTogether
        )
        {
            TriggerLinkedDoors(false);
        }
    }

    public void ForceUnlockAndOpen()
    {
        ForceUnlockAndOpenInternal(true);
    }

    private void ForceUnlockAndOpenInternal(
        bool triggerLinkedDoor
    )
    {
        if (!isUnlocked)
        {
            UnlockDoor();
        }

        OpenDoor(triggerLinkedDoor);
    }

    private void TriggerLinkedDoors(bool open)
    {
        if (linkedDoors == null)
        {
            return;
        }

        for (int i = 0; i < linkedDoors.Length; i++)
        {
            DoorHingeFixed linkedDoor =
                linkedDoors[i];

            if (
                linkedDoor == null ||
                linkedDoor == this
            )
            {
                continue;
            }

            if (open)
            {
                linkedDoor
                    .ForceUnlockAndOpenInternal(false);
            }
            else
            {
                linkedDoor.CloseDoor(false);
            }
        }
    }

    private void StartRotate(
        float targetY,
        bool openState
    )
    {
        if (rotateCoroutine != null)
        {
            StopCoroutine(rotateCoroutine);
        }

        if (!openState && portalCollider != null)
        {
            portalCollider.enabled = false;
        }

        rotateCoroutine = StartCoroutine(
            RotateDoor(targetY, openState)
        );
    }

    private IEnumerator RotateDoor(
        float targetY,
        bool openState
    )
    {
        isMoving = true;

        while (true)
        {
            Vector3 currentEuler =
                doorHinge.localEulerAngles;

            float newY = Mathf.MoveTowardsAngle(
                currentEuler.y,
                targetY,
                openSpeed * Time.deltaTime
            );

            doorHinge.localEulerAngles =
                new Vector3(
                    currentEuler.x,
                    newY,
                    currentEuler.z
                );

            float remainingAngle = Mathf.Abs(
                Mathf.DeltaAngle(newY, targetY)
            );

            if (remainingAngle <= 0.1f)
            {
                break;
            }

            yield return null;
        }

        Vector3 finalEuler =
            doorHinge.localEulerAngles;

        doorHinge.localEulerAngles =
            new Vector3(
                finalEuler.x,
                targetY,
                finalEuler.z
            );

        isOpen = openState;
        isMoving = false;
        rotateCoroutine = null;

        if (portalCollider != null)
        {
            portalCollider.enabled = isOpen;
        }

        UpdatePrompt();
    }

    private bool PressedInteract()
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

    public string GetPromptText()
    {
        if (isMoving)
        {
            return "Pintu sedang bergerak...";
        }

        if (isOpen)
        {
            if (canCloseAgain)
            {
                return "[F] Tutup pintu";
            }

            return string.Empty;
        }

        if (isUnlocked || requiredItem == null)
        {
            return "[F] Buka pintu";
        }

        InventoryManager inventory =
            InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(requiredItem, requiredAmount)
        )
        {
            return
                $"[Tab] Pilih {requiredItem.itemName}, " +
                "lalu tekan Use";
        }

        return
            $"Pintu terkunci — butuh " +
            $"{requiredItem.itemName}";
    }

    private void ShowMessage(string message)
    {
        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance.SetStatus(message);
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(message);
        }

        Debug.Log(message, this);
    }

    private void UpdatePrompt()
    {
        if (playerColliders.Count == 0)
        {
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(
                GetPromptText()
            );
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
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        UpdatePrompt();
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        UpdatePrompt();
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

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }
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

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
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

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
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

    [ContextMenu("Reset Status Pintu")]
    public void ResetDoorStatus()
    {
        PlayerPrefs.DeleteKey(DoorSaveKey);
        PlayerPrefs.Save();

        isUnlocked =
            startsUnlocked ||
            requiredItem == null;

        isOpen = false;
        isMoving = false;

        if (doorHinge != null)
        {
            Vector3 currentEuler =
                doorHinge.localEulerAngles;

            doorHinge.localEulerAngles =
                new Vector3(
                    currentEuler.x,
                    closedY,
                    currentEuler.z
                );
        }

        if (portalCollider != null)
        {
            portalCollider.enabled = false;
        }

        UpdatePrompt();

        Debug.Log(
            $"Status pintu {doorId} berhasil direset.",
            this
        );
    }
}

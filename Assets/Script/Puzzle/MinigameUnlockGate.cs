using UnityEngine;
using UnityEngine.Events;

public enum MinigameUnlockMode
{
    UseStartItemOnly = 0,
    PuzzleCompleted = 1,
    PickupCollected = 2,
    InventoryItemObtained = 3,
    ManualEvent = 4,
    MinigameCompleted = 5
}

[DefaultExecutionOrder(-200)]
[DisallowMultipleComponent]
public class MinigameUnlockGate : MonoBehaviour
{
    [Header("Identitas Gate")]
    [Tooltip("ID harus unik untuk setiap gate minigame.")]
    [SerializeField]
    private string gateId = "Gate_Scene1_Minigame01";

    [SerializeField]
    private bool saveUnlockedState = true;

    [Header("Cara Membuka Minigame")]
    [SerializeField]
    private MinigameUnlockMode unlockMode =
        MinigameUnlockMode.UseStartItemOnly;

    [Tooltip(
        "Untuk PuzzleCompleted, isi Puzzle ID tanpa awalan SolvedPuzzle_. " +
        "Contoh: Puzzle_Scene1_DreamlockAltar. " +
        "Untuk MinigameCompleted, isi Minigame ID tanpa awalan " +
        "CompletedMinigame_. Untuk PickupCollected, isi Pickup ID " +
        "tanpa awalan CollectedPickup_."
    )]
    [SerializeField]
    private string requiredProgressId;

    [Tooltip(
        "Digunakan hanya pada mode InventoryItemObtained. " +
        "Gate terbuka permanen ketika item pernah terdeteksi di inventory."
    )]
    [SerializeField]
    private InventoryItemData requiredInventoryItem;

    [Min(1)]
    [SerializeField]
    private int requiredInventoryAmount = 1;

    [Header("Target Interaksi")]
    [Tooltip(
        "Masukkan collider trigger yang dipakai script minigame. " +
        "Saat terkunci collider ini dimatikan."
    )]
    [SerializeField]
    private Collider interactionTrigger;

    [Header("Visual Opsional")]
    [SerializeField]
    private GameObject lockedVisual;

    [SerializeField]
    private GameObject unlockedVisual;

    [SerializeField]
    private string unlockNotification =
        "Sebuah minigame baru telah terbuka.";

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onUnlocked;

    private bool isUnlocked;
    private bool initialized;

    public bool IsUnlocked => isUnlocked;
    public MinigameUnlockMode UnlockMode => unlockMode;

    private string SaveKey
    {
        get
        {
            string finalId = gateId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name + "_" + gameObject.name;
            }

            return "UnlockedMinigameGate_" + finalId;
        }
    }

    private void Reset()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger = GetComponent<Collider>();
        }
    }

    private void Awake()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger = GetComponent<Collider>();
        }

        bool savedAsUnlocked =
            saveUnlockedState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        isUnlocked =
            unlockMode == MinigameUnlockMode.UseStartItemOnly ||
            savedAsUnlocked ||
            EvaluateSourceCondition();

        initialized = true;
        ApplyGateState(false);
    }

    private void Start()
    {
        RefreshNow(false);
    }

    private void Update()
    {
        if (!initialized)
        {
            return;
        }

        if (!isUnlocked)
        {
            if (EvaluateSourceCondition())
            {
                UnlockInternal(true);
            }
            else if (
                interactionTrigger != null &&
                interactionTrigger.enabled
            )
            {
                interactionTrigger.enabled = false;
            }
        }
    }

    private bool EvaluateSourceCondition()
    {
        switch (unlockMode)
        {
            case MinigameUnlockMode.UseStartItemOnly:
                return true;

            case MinigameUnlockMode.PuzzleCompleted:
                return HasProgressFlag(
                    "SolvedPuzzle_",
                    requiredProgressId
                );

            case MinigameUnlockMode.PickupCollected:
                return HasProgressFlag(
                    "CollectedPickup_",
                    requiredProgressId
                );

            case MinigameUnlockMode.MinigameCompleted:
                return HasProgressFlag(
                    "CompletedMinigame_",
                    requiredProgressId
                );

            case MinigameUnlockMode.InventoryItemObtained:
                return
                    requiredInventoryItem != null &&
                    InventoryManager.Instance != null &&
                    InventoryManager.Instance.HasItem(
                        requiredInventoryItem,
                        Mathf.Max(1, requiredInventoryAmount)
                    );

            case MinigameUnlockMode.ManualEvent:
            default:
                return false;
        }
    }

    private static bool HasProgressFlag(
        string prefix,
        string progressId
    )
    {
        if (string.IsNullOrWhiteSpace(progressId))
        {
            return false;
        }

        string cleanId = progressId.Trim();

        if (cleanId.StartsWith(prefix))
        {
            return PlayerPrefs.GetInt(cleanId, 0) == 1;
        }

        return
            PlayerPrefs.GetInt(prefix + cleanId, 0) == 1;
    }

    public void UnlockFromEvent()
    {
        UnlockInternal(true);
    }

    public void RefreshNow()
    {
        RefreshNow(true);
    }

    private void RefreshNow(bool notify)
    {
        if (isUnlocked)
        {
            ApplyGateState(false);
            return;
        }

        if (EvaluateSourceCondition())
        {
            UnlockInternal(notify);
        }
        else
        {
            ApplyGateState(false);
        }
    }

    private void UnlockInternal(bool notify)
    {
        if (isUnlocked)
        {
            return;
        }

        isUnlocked = true;

        if (saveUnlockedState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        ApplyGateState(true);
        onUnlocked?.Invoke();

        if (
            notify &&
            !string.IsNullOrWhiteSpace(unlockNotification)
        )
        {
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(
                    unlockNotification
                );
            }
            else
            {
                Debug.Log(unlockNotification, this);
            }
        }
    }

    private void ApplyGateState(bool justUnlocked)
    {
        if (interactionTrigger != null)
        {
            /*
             * Versi lama hanya menyalakan collider ketika gate baru saja
             * unlock. Akibatnya Continue dapat memuat isUnlocked = true,
             * tetapi collider tetap mati. Sekarang state collider selalu
             * disamakan dengan state gate saat gate diperiksa.
             *
             * Script minigame masih boleh mematikan collidernya sendiri
             * setelah minigame tersebut selesai.
             */
            interactionTrigger.enabled = isUnlocked;
        }

        if (lockedVisual != null)
        {
            lockedVisual.SetActive(!isUnlocked);
        }

        if (unlockedVisual != null)
        {
            unlockedVisual.SetActive(isUnlocked);
        }
    }

    [ContextMenu("Reset Gate Ini")]
    public void ResetGateState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        isUnlocked =
            unlockMode == MinigameUnlockMode.UseStartItemOnly;

        ApplyGateState(false);
    }

    [ContextMenu("Debug Syarat Gate")]
    public void DebugRequiredProgress()
    {
        string cleanId = string.IsNullOrWhiteSpace(requiredProgressId)
            ? ""
            : requiredProgressId.Trim();

        string expectedKey;

        switch (unlockMode)
        {
            case MinigameUnlockMode.PuzzleCompleted:
                expectedKey = AddPrefixIfNeeded(
                    "SolvedPuzzle_",
                    cleanId
                );
                break;

            case MinigameUnlockMode.MinigameCompleted:
                expectedKey = AddPrefixIfNeeded(
                    "CompletedMinigame_",
                    cleanId
                );
                break;

            case MinigameUnlockMode.PickupCollected:
                expectedKey = AddPrefixIfNeeded(
                    "CollectedPickup_",
                    cleanId
                );
                break;

            default:
                expectedKey = "Mode ini tidak memakai Required Progress ID";
                break;
        }

        int savedValue = string.IsNullOrWhiteSpace(expectedKey)
            ? 0
            : PlayerPrefs.GetInt(expectedKey, 0);

        Debug.Log(
            $"[MinigameUnlockGate] Mode={unlockMode}, " +
            $"RequiredId='{requiredProgressId}', " +
            $"ExpectedKey='{expectedKey}', SavedValue={savedValue}, " +
            $"IsUnlocked={isUnlocked}, " +
            $"TriggerEnabled=" +
            $"{(interactionTrigger != null && interactionTrigger.enabled)}",
            this
        );
    }

    private static string AddPrefixIfNeeded(
        string prefix,
        string progressId
    )
    {
        if (string.IsNullOrWhiteSpace(progressId))
        {
            return string.Empty;
        }

        return progressId.StartsWith(prefix)
            ? progressId
            : prefix + progressId;
    }
}

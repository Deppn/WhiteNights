using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.Events;

public enum MinigameUnlockMode
{
    UseStartItemOnly = 0,
    PuzzleCompleted = 1,
    PickupCollected = 2,
    InventoryItemObtained = 3,
    ManualEvent = 4,
    MinigameCompleted = 5,
    StoryStageReached = 6,
    BattleTriggerCleared = 7,
    AllOfMultiple = 8
}

[System.Serializable]
public class RequiredProgressEntry
{
    [Tooltip(
        "Mode syarat untuk entry ini. UseStartItemOnly, ManualEvent, " +
        "dan AllOfMultiple tidak berlaku di sini."
    )]
    public MinigameUnlockMode mode = MinigameUnlockMode.PuzzleCompleted;

    [Tooltip(
        "Dipakai untuk PuzzleCompleted/MinigameCompleted/PickupCollected/" +
        "BattleTriggerCleared. Isi tanpa awalan (SolvedPuzzle_, dst) " +
        "kecuali BattleTriggerCleared yang memang butuh TriggerID persis."
    )]
    public string progressId;

    [Tooltip("Dipakai untuk InventoryItemObtained.")]
    public InventoryItemData inventoryItem;

    [Min(1)]
    public int inventoryAmount = 1;

    [Tooltip("Dipakai untuk StoryStageReached.")]
    [Min(0)]
    public int storyStage;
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
        "tanpa awalan CollectedPickup_. Untuk BattleTriggerCleared, isi " +
        "dengan Trigger ID milik BattleTrigger/StoryBattleTrigger yang " +
        "bersangkutan (lihat properti TriggerID komponen tersebut saat " +
        "Play Mode, atau susun manual: NamaScene_PosisiTransform untuk " +
        "BattleTrigger, atau NamaScene_NamaObjek_StageX untuk " +
        "StoryBattleTrigger)."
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

    [Tooltip(
        "Digunakan hanya pada mode StoryStageReached. Gate terbuka " +
        "permanen begitu Story Stage saat ini sudah mencapai angka ini " +
        "(lihat StoryProgressManager)."
    )]
    [Min(0)]
    [SerializeField]
    private int requiredStoryStage = 0;

    [Tooltip(
        "Digunakan hanya pada mode AllOfMultiple. Gate terbuka HANYA " +
        "kalau SEMUA entry di bawah ini terpenuhi (AND, bukan OR). " +
        "Cocok untuk pintu yang butuh beberapa puzzle sekaligus selesai, " +
        "mis. pintu Room 5 yang butuh 3 puzzle berbeda."
    )]
    [SerializeField]
    private List<RequiredProgressEntry> requiredEntries =
        new List<RequiredProgressEntry>();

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

            case MinigameUnlockMode.StoryStageReached:
                return StoryProgressManager.HasReachedStage(
                    requiredStoryStage
                );

            case MinigameUnlockMode.BattleTriggerCleared:
                return BattleState.IsTriggerCleared(requiredProgressId);

            case MinigameUnlockMode.AllOfMultiple:
                return EvaluateAllEntries();

            case MinigameUnlockMode.ManualEvent:
            default:
                return false;
        }
    }

    private bool EvaluateAllEntries()
    {
        if (requiredEntries == null || requiredEntries.Count == 0)
        {
            return false;
        }

        for (int i = 0; i < requiredEntries.Count; i++)
        {
            if (!EvaluateEntry(requiredEntries[i]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool EvaluateEntry(RequiredProgressEntry entry)
    {
        if (entry == null)
        {
            return false;
        }

        switch (entry.mode)
        {
            case MinigameUnlockMode.PuzzleCompleted:
                return HasProgressFlag(
                    "SolvedPuzzle_",
                    entry.progressId
                );

            case MinigameUnlockMode.MinigameCompleted:
                return HasProgressFlag(
                    "CompletedMinigame_",
                    entry.progressId
                );

            case MinigameUnlockMode.PickupCollected:
                return HasProgressFlag(
                    "CollectedPickup_",
                    entry.progressId
                );

            case MinigameUnlockMode.BattleTriggerCleared:
                return BattleState.IsTriggerCleared(entry.progressId);

            case MinigameUnlockMode.StoryStageReached:
                return StoryProgressManager.HasReachedStage(
                    entry.storyStage
                );

            case MinigameUnlockMode.InventoryItemObtained:
                return
                    entry.inventoryItem != null &&
                    InventoryManager.Instance != null &&
                    InventoryManager.Instance.HasItem(
                        entry.inventoryItem,
                        Mathf.Max(1, entry.inventoryAmount)
                    );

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
        if (unlockMode == MinigameUnlockMode.StoryStageReached)
        {
            Debug.Log(
                $"[MinigameUnlockGate] Mode={unlockMode}, " +
                $"RequiredStoryStage={requiredStoryStage}, " +
                $"CurrentStoryStage={StoryProgressManager.CurrentStage}, " +
                $"IsUnlocked={isUnlocked}, " +
                $"TriggerEnabled=" +
                $"{(interactionTrigger != null && interactionTrigger.enabled)}",
                this
            );
            return;
        }

        if (unlockMode == MinigameUnlockMode.AllOfMultiple)
        {
            StringBuilder builder = new StringBuilder();

            builder.AppendLine(
                $"[MinigameUnlockGate] Mode=AllOfMultiple, " +
                $"IsUnlocked={isUnlocked}"
            );

            if (requiredEntries != null)
            {
                for (int i = 0; i < requiredEntries.Count; i++)
                {
                    RequiredProgressEntry entry = requiredEntries[i];
                    bool done = EvaluateEntry(entry);

                    builder.AppendLine(
                        $"  [{i}] Mode={entry?.mode}, " +
                        $"Id='{entry?.progressId}', Done={done}"
                    );
                }
            }

            Debug.Log(builder.ToString(), this);
            return;
        }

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

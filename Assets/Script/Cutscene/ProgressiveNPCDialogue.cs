using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[System.Serializable]
public sealed class StoryDialogueLine
{
    public string speaker = "NPC";

    [TextArea(2, 7)]
    public string dialogue;
}

[System.Serializable]
public sealed class ProgressiveDialogueStage
{
    [Tooltip("Nama unik tahap dialog NPC ini.")]
    public string stageId = "GoToRoom1";

    [Min(0)]
    [Tooltip(
        "Dialog ini aktif ketika Story Stage saat ini sama atau lebih besar. " +
        "Jika ada beberapa yang cocok, sistem memilih Required Stage tertinggi."
    )]
    public int requiredStoryStage;

    [Header("Percakapan Utama — Hanya Sekali")]
    public List<StoryDialogueLine> firstConversation =
        new List<StoryDialogueLine>();

    [Header("Rangkuman Setelah Pernah Berbicara")]
    [Tooltip(
        "Isi satu kalimat seperti: Kita harus kembali ke Room 1 " +
        "dan memeriksa perapian."
    )]
    public StoryDialogueLine summaryLine =
        new StoryDialogueLine();

    [Header("Progres Setelah Percakapan Pertama")]
    public bool setStoryStageAfterFirstConversation;

    [Min(0)]
    public int storyStageAfterFirstConversation;

    public UnityEvent onFirstConversationFinished;
}

[DisallowMultipleComponent]
public sealed class ProgressiveNPCDialogue :
    MonoBehaviour,
    IInteractable
{
    public static ProgressiveNPCDialogue ActiveConversation
    {
        get;
        private set;
    }

    [Header("Identitas NPC")]
    [SerializeField]
    private string npcDialogueId = "FemaleFriend_Room3";

    [SerializeField]
    private StoryNPCActor actorController;

    [Tooltip(
        "Isi BoxCollider khusus dialog yang Is Trigger = ON. " +
        "Jangan masukkan CapsuleCollider fisik NPC."
    )]
    [SerializeField]
    private Collider interactionTrigger;

    [Header("Daftar Dialog Berdasarkan Progres")]
    [SerializeField]
    private List<ProgressiveDialogueStage> dialogueStages =
        new List<ProgressiveDialogueStage>();

    [Header("Interaksi")]
    [Tooltip(
        "ON jika proyek memakai trigger NPC dan GameHUD tanpa PlayerInteractor."
    )]
    [SerializeField]
    private bool useTriggerInput = true;

    [SerializeField]
    private string interactionPrompt = "[F] Talk";

    [SerializeField, Min(0.5f)] private float talkRadius = 3f;
    [SerializeField, Min(0f)] private float talkHeightTolerance = 1.6f;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private bool facePlayerWhenTalking = true;

    [Tooltip(
        "ON: pemain bisa tekan Escape untuk langsung mengakhiri " +
        "percakapan ini. Efek penyelesaian normal (tandai selesai, " +
        "naikkan Story Stage, event) tetap diterapkan seperti biasa."
    )]
    [SerializeField]
    private bool allowSkip = true;

    [Header("UI Persistent")]
    [Tooltip(
        "Boleh kosong. Otomatis mencari CutsceneSubtitlePresenter."
    )]
    [SerializeField]
    private CutsceneSubtitlePresenter dialoguePresenter;

    [Header("Kontrol Tambahan yang Dikunci")]
    [Tooltip("PlayerWalk dikunci otomatis selama percakapan.")]
    [SerializeField]
    private MonoBehaviour[] additionalBehavioursToDisable;

    [Header("Event Umum")]
    [SerializeField]
    private UnityEvent onConversationStarted;

    [SerializeField]
    private UnityEvent onConversationFinished;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private readonly Dictionary<MonoBehaviour, bool> disabledStates =
        new Dictionary<MonoBehaviour, bool>();

    private ProgressiveDialogueStage activeStage;
    private List<StoryDialogueLine> activeLines;
    private int currentLineIndex;
    private bool conversationRunning;
    private bool activeConversationIsSummary;
    private float allowAdvanceAfter;

    private static float blockNewConversationUntil;

    public bool IsConversationRunning => conversationRunning;

    private void Reset()
    {
        actorController = GetComponentInParent<StoryNPCActor>();
        interactionTrigger = FindInteractionTrigger();
    }

    private void Awake()
    {
        if (actorController == null)
        {
            actorController =
                GetComponentInParent<StoryNPCActor>();
        }

        if (interactionTrigger == null)
        {
            interactionTrigger = FindInteractionTrigger();
        }
    }

    private void Start()
    {
        ResolvePresenter();

        if (
            useTriggerInput &&
            interactionTrigger == null
        )
        {
            Debug.LogError(
                $"{name}: Interaction Trigger belum diisi. " +
                "Buat child DialogueTrigger dengan BoxCollider " +
                "Is Trigger = ON, lalu masukkan ke kolom Interaction Trigger.",
                this
            );
        }
        else if (
            useTriggerInput &&
            interactionTrigger != null &&
            !interactionTrigger.isTrigger
        )
        {
            Debug.LogError(
                $"{name}: Collider '{interactionTrigger.name}' bukan Trigger. " +
                "Jangan gunakan CapsuleCollider fisik; gunakan BoxCollider " +
                "khusus dialog dengan Is Trigger = ON.",
                this
            );
        }
    }

    private Collider FindInteractionTrigger()
    {
        Collider[] localColliders =
            GetComponents<Collider>();

        for (int i = 0; i < localColliders.Length; i++)
        {
            if (
                localColliders[i] != null &&
                localColliders[i].isTrigger
            )
            {
                return localColliders[i];
            }
        }

        Collider[] childColliders =
            GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < childColliders.Length; i++)
        {
            if (
                childColliders[i] != null &&
                childColliders[i].isTrigger
            )
            {
                return childColliders[i];
            }
        }

        return null;
    }

    private void Update()
    {
        if (conversationRunning && ActiveConversation == this)
        {
            if (allowSkip && SkipPressedThisFrame())
            {
                SkipConversation();
                return;
            }

            if (
                Time.unscaledTime >= allowAdvanceAfter &&
                AdvancePressedThisFrame()
            )
            {
                HandleAdvanceInput();
            }

            return;
        }

        if (!useTriggerInput)
        {
            return;
        }

        if (!CanStartConversation())
        {
            if (
                IsPlayerInTalkRange() &&
                GameHUD.Instance != null
            )
            {
                GameHUD.Instance.ClearPrompt();
            }

            return;
        }

        if (!IsPlayerInTalkRange())
        {
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(interactionPrompt);
        }

        if (InteractionChoice.Pressed(this, interactionPrompt, name))
        {
            StartConversation();
        }
    }

    public string GetInteractionPrompt()
    {
        return CanStartConversation()
            ? interactionPrompt
            : string.Empty;
    }

    public void Interact(GameObject interactor)
    {
        if (CanStartConversation())
        {
            StartConversation();
        }
    }

    public void StartConversation()
    {
        if (!CanStartConversation())
        {
            return;
        }

        ResolvePresenter();

        if (dialoguePresenter == null)
        {
            Debug.LogError(
                $"{name}: CutsceneSubtitlePresenter tidak ditemukan.",
                this
            );

            return;
        }

        activeStage = GetCurrentDialogueStage();

        if (activeStage == null)
        {
            return;
        }

        bool firstConversationCompleted =
            PlayerPrefs.GetInt(
                GetCompletionKey(activeStage),
                0
            ) == 1;

        activeConversationIsSummary =
            firstConversationCompleted;

        activeLines = GetLinesForConversation(
            activeStage,
            activeConversationIsSummary
        );

        if (activeLines == null || activeLines.Count == 0)
        {
            Debug.LogWarning(
                $"{name}: Dialog untuk stage " +
                $"'{activeStage.stageId}' masih kosong.",
                this
            );

            return;
        }

        if (
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen
        )
        {
            InventoryUIController.Instance.SetInventoryOpen(false);
        }

        ActiveConversation = this;
        conversationRunning = true;
        currentLineIndex = 0;
        allowAdvanceAfter = Time.unscaledTime + 0.12f;

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }

        FaceNPCToPlayer();
        LockControls();
        onConversationStarted?.Invoke();
        ShowCurrentLine();
    }

    /*
     * Panggil dari On Cutscene Finished jika percakapan utama sudah
     * ditampilkan di dalam cutscene. Interaksi berikutnya memakai rangkuman.
     */
    public void MarkCurrentDialogueStageCompleted()
    {
        ProgressiveDialogueStage currentStage =
            GetCurrentDialogueStage();

        if (currentStage == null)
        {
            return;
        }

        PlayerPrefs.SetInt(
            GetCompletionKey(currentStage),
            1
        );

        PlayerPrefs.Save();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private bool CanStartConversation()
    {
        if (
            conversationRunning ||
            TownNPC.ActiveConversation != null || NPCDialogueInteractable.ActiveConversation != null || PartyDepartureInteraction.Active != null ||
            ActiveConversation != null ||
            StoryCutsceneDirector.IsAnyCutscenePlaying ||
            (
                ItemPickupPopup.Instance != null &&
                ItemPickupPopup.Instance.IsOpen
            ) ||
            Time.unscaledTime < blockNewConversationUntil ||
            (
                InteractionModeController.Instance != null &&
                InteractionModeController.Instance.CurrentMode ==
                    InteractionMode.Inspect
            )
        )
        {
            return false;
        }

        if (
            actorController != null &&
            !actorController.CanTalk
        )
        {
            return false;
        }

        ResolvePresenter();

        if (
            dialoguePresenter != null &&
            dialoguePresenter.IsVisible
        )
        {
            return false;
        }

        return GetCurrentDialogueStage() != null;
    }

    private ProgressiveDialogueStage GetCurrentDialogueStage()
    {
        if (dialogueStages == null)
        {
            return null;
        }

        int currentStoryStage =
            StoryProgressManager.CurrentStage;

        ProgressiveDialogueStage bestMatch = null;

        for (int i = 0; i < dialogueStages.Count; i++)
        {
            ProgressiveDialogueStage candidate =
                dialogueStages[i];

            if (
                candidate == null ||
                candidate.requiredStoryStage > currentStoryStage
            )
            {
                continue;
            }

            if (
                bestMatch == null ||
                candidate.requiredStoryStage >
                bestMatch.requiredStoryStage
            )
            {
                bestMatch = candidate;
            }
        }

        return bestMatch;
    }

    private List<StoryDialogueLine> GetLinesForConversation(
        ProgressiveDialogueStage stage,
        bool useSummary
    )
    {
        if (!useSummary)
        {
            return stage.firstConversation;
        }

        StoryDialogueLine summary = stage.summaryLine;

        if (
            summary == null ||
            string.IsNullOrWhiteSpace(summary.dialogue)
        )
        {
            summary = new StoryDialogueLine
            {
                speaker = name,
                dialogue = "Let's get back to what we were doing."
            };
        }

        return new List<StoryDialogueLine>
        {
            summary
        };
    }

    private string GetCompletionKey(
        ProgressiveDialogueStage stage
    )
    {
        string finalNpcId =
            string.IsNullOrWhiteSpace(npcDialogueId)
                ? gameObject.scene.name + "_" + gameObject.name
                : npcDialogueId.Trim();

        string finalStageId =
            stage == null ||
            string.IsNullOrWhiteSpace(stage.stageId)
                ? "Stage_" +
                    (stage != null
                        ? stage.requiredStoryStage
                        : 0)
                : stage.stageId.Trim();

        return
            "CompletedProgressiveDialogue_" +
            finalNpcId + "_" + finalStageId;
    }

    // Langsung akhiri percakapan seolah pemain membaca sampai baris
    // terakhir -- EndConversation(true) tetap menjalankan semua efek
    // penyelesaian normal (tandai selesai, naikkan Story Stage, event).
    public void SkipConversation()
    {
        if (!conversationRunning)
        {
            return;
        }

        EndConversation(true);
    }

    private void HandleAdvanceInput()
    {
        if (dialoguePresenter == null)
        {
            EndConversation(false);
            return;
        }

        if (dialoguePresenter.IsTyping)
        {
            dialoguePresenter.CompleteCurrentLine();
            return;
        }

        currentLineIndex++;

        if (
            activeLines == null ||
            currentLineIndex >= activeLines.Count
        )
        {
            EndConversation(true);
            return;
        }

        ShowCurrentLine();
    }

    private void ShowCurrentLine()
    {
        StoryDialogueLine line =
            activeLines[currentLineIndex];

        if (line == null)
        {
            dialoguePresenter.ShowLine(
                string.Empty,
                string.Empty
            );

            return;
        }

        dialoguePresenter.ShowLine(
            line.speaker,
            line.dialogue
        );
    }

    private void EndConversation(bool completedNormally)
    {
        if (!conversationRunning)
        {
            return;
        }

        if (dialoguePresenter != null)
        {
            dialoguePresenter.HideLine();
        }

        RestoreControls();

        ProgressiveDialogueStage completedStage =
            activeStage;

        bool completedFirstConversation =
            completedNormally &&
            !activeConversationIsSummary &&
            completedStage != null;

        conversationRunning = false;
        activeStage = null;
        activeLines = null;
        currentLineIndex = 0;
        activeConversationIsSummary = false;

        if (ActiveConversation == this)
        {
            ActiveConversation = null;
        }

        blockNewConversationUntil =
            Time.unscaledTime + 0.15f;

        if (!completedNormally)
        {
            return;
        }

        if (completedFirstConversation)
        {
            PlayerPrefs.SetInt(
                GetCompletionKey(completedStage),
                1
            );

            PlayerPrefs.Save();

            if (
                completedStage
                    .setStoryStageAfterFirstConversation
            )
            {
                StoryProgressManager.SetStageAtLeast(
                    completedStage
                        .storyStageAfterFirstConversation
                );
            }

            completedStage
                .onFirstConversationFinished
                ?.Invoke();
        }

        onConversationFinished?.Invoke();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private void FaceNPCToPlayer()
    {
        if (
            !facePlayerWhenTalking ||
            actorController == null ||
            PersistentPlayerRig.Instance == null ||
            PersistentPlayerRig.Instance.PlayerTransform == null
        )
        {
            return;
        }

        actorController.FaceTowards(
            PersistentPlayerRig.Instance
                .PlayerTransform.position
        );
    }

    private void ResolvePresenter()
    {
        if (dialoguePresenter != null)
        {
            return;
        }

        dialoguePresenter = CutsceneSubtitlePresenter.Instance;

        if (dialoguePresenter == null)
        {
            dialoguePresenter =
                UnityEngine.Object.FindFirstObjectByType<CutsceneSubtitlePresenter>(
                    FindObjectsInactive.Include
                );
        }
    }

    private void LockControls()
    {
        disabledStates.Clear();

        PlayerWalk[] movements =
            UnityEngine.Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < movements.Length; i++)
        {
            StoreAndDisable(movements[i]);
        }

        if (additionalBehavioursToDisable == null)
        {
            return;
        }

        for (
            int i = 0;
            i < additionalBehavioursToDisable.Length;
            i++
        )
        {
            StoreAndDisable(
                additionalBehavioursToDisable[i]
            );
        }
    }

    private void StoreAndDisable(MonoBehaviour behaviour)
    {
        if (
            behaviour == null ||
            behaviour == this ||
            disabledStates.ContainsKey(behaviour)
        )
        {
            return;
        }

        disabledStates.Add(
            behaviour,
            behaviour.enabled
        );

        behaviour.enabled = false;
    }

    private void RestoreControls()
    {
        foreach (
            KeyValuePair<MonoBehaviour, bool> pair
            in disabledStates
        )
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = pair.Value;
            }
        }

        disabledStates.Clear();
    }

    private bool IsPlayerCollider(Collider other)
    {
        if (other == null)
        {
            return false;
        }

        if (
            PersistentPlayerRig.Instance != null &&
            PersistentPlayerRig.Instance.PlayerTransform != null
        )
        {
            Transform playerRoot =
                PersistentPlayerRig.Instance.PlayerTransform;

            if (
                other.transform == playerRoot ||
                other.transform.IsChildOf(playerRoot)
            )
            {
                return true;
            }
        }

        Transform current = other.transform;

        while (current != null)
        {
            try
            {
                if (current.CompareTag(playerTag))
                {
                    return true;
                }
            }
            catch (UnityException)
            {
                return false;
            }

            current = current.parent;
        }

        return false;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            playerColliders.Add(other);
        }
    }

    private void OnTriggerStay(Collider other)
    {
        if (IsPlayerCollider(other))
        {
            playerColliders.Add(other);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        playerColliders.Remove(other);

        if (
            !IsPlayerInTalkRange() &&
            !conversationRunning &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.ClearPrompt();
        }
    }

    private bool IsPlayerInTalkRange()
    {
        return NPCTalkProximity.IsNear(transform, talkRadius, talkHeightTolerance);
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

    private bool AdvancePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        if (Keyboard.current != null)
        {
            return
                Keyboard.current.fKey.wasPressedThisFrame ||
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0)) return true;

        return
            Input.GetKeyDown(KeyCode.F) ||
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return);
#else
        return false;
#endif
    }

    private bool SkipPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.escapeKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            return true;
        }
#endif

        return false;
    }

    private void OnDisable()
    {
        playerColliders.Clear();

        if (conversationRunning)
        {
            EndConversation(false);
        }
        else if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }
    }

    [ContextMenu("Reset Semua Dialog NPC Ini")]
    private void ResetAllDialogueForTesting()
    {
        if (dialogueStages == null)
        {
            return;
        }

        for (int i = 0; i < dialogueStages.Count; i++)
        {
            ProgressiveDialogueStage stage =
                dialogueStages[i];

            if (stage != null)
            {
                PlayerPrefs.DeleteKey(
                    GetCompletionKey(stage)
                );
            }
        }

        PlayerPrefs.Save();

        Debug.Log(
            $"[ProgressiveNPCDialogue] Dialog '{npcDialogueId}' direset.",
            this
        );
    }

    [ContextMenu("Debug Syarat Interaksi NPC")]
    private void DebugInteractionState()
    {
        ProgressiveDialogueStage currentStage =
            GetCurrentDialogueStage();

        string selectedStage =
            currentStage != null
                ? currentStage.stageId +
                    " (Required " +
                    currentStage.requiredStoryStage +
                    ")"
                : "TIDAK ADA";

        Debug.Log(
            $"[ProgressiveNPCDialogue] NpcId={npcDialogueId}, " +
            $"CurrentStoryStage={StoryProgressManager.CurrentStage}, " +
            $"SelectedDialogueStage={selectedStage}, " +
            $"UseTriggerInput={useTriggerInput}, " +
            $"Trigger={(interactionTrigger != null ? interactionTrigger.name : "NULL")}, " +
            $"TriggerEnabled={(interactionTrigger != null && interactionTrigger.enabled)}, " +
            $"TriggerIsTrigger={(interactionTrigger != null && interactionTrigger.isTrigger)}, " +
            $"PlayerInsideCount={playerColliders.Count}, " +
            $"Actor={(actorController != null ? actorController.ActorId : "NULL")}, " +
            $"ActorCanTalk={(actorController != null && actorController.CanTalk)}, " +
            $"CutscenePlaying={StoryCutsceneDirector.IsAnyCutscenePlaying}, " +
            $"PopupOpen={(ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen)}, " +
            $"PresenterVisible={(dialoguePresenter != null && dialoguePresenter.IsVisible)}, " +
            $"ConversationRunning={conversationRunning}",
            this
        );
    }
}

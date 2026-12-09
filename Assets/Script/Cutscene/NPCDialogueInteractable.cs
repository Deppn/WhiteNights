using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[System.Serializable]
public class NPCDialogueLine
{
    public string speaker = "NPC";

    [TextArea(2, 6)]
    public string dialogue;
}

[RequireComponent(typeof(Collider))]
[DisallowMultipleComponent]
public class NPCDialogueInteractable : MonoBehaviour
{
    public static NPCDialogueInteractable ActiveConversation
    {
        get;
        private set;
    }

    [Header("Identitas Percakapan")]
    [Tooltip("Harus unik jika status percakapan pertama ingin disimpan.")]
    [SerializeField]
    private string dialogueId = "Dialogue_Room3_Friend01";

    [SerializeField]
    private bool saveFirstConversationCompleted = true;

    [Header("Dialog Pertama")]
    [SerializeField]
    private List<NPCDialogueLine> firstConversation =
        new List<NPCDialogueLine>();

    [Header("Dialog Setelah Pernah Berbicara")]
    [Tooltip(
        "Jika kosong, NPC mengulang Dialog Pertama. " +
        "Isi bagian ini untuk dialog pendek setelah percakapan pertama selesai."
    )]
    [SerializeField]
    private List<NPCDialogueLine> repeatConversation =
        new List<NPCDialogueLine>();

    [Header("UI Bersama")]
    [Tooltip(
        "Boleh kosong. Otomatis memakai CutsceneSubtitlePresenter " +
        "dari Canvas persistent."
    )]
    [SerializeField]
    private CutsceneSubtitlePresenter dialoguePresenter;

    [SerializeField]
    private string interactionPrompt = "[F] Talk";

    [SerializeField, Min(0.5f)] private float talkRadius = 3f;
    [SerializeField, Min(0f)] private float talkHeightTolerance = 1.6f;

    [Header("Player")]
    [SerializeField]
    private string playerTag = "Player";

    [Header("Script Tambahan yang Dikunci")]
    [Tooltip(
        "PlayerWalk dimatikan otomatis. Masukkan AI berjalan NPC " +
        "atau script lain yang harus berhenti selama percakapan."
    )]
    [SerializeField]
    private MonoBehaviour[] additionalBehavioursToDisable;

    [Header("Event")]
    [SerializeField]
    private UnityEvent onConversationStarted;

    [SerializeField]
    private UnityEvent onConversationFinished;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private readonly Dictionary<MonoBehaviour, bool> disabledStates =
        new Dictionary<MonoBehaviour, bool>();

    private Collider interactionTrigger;
    private List<NPCDialogueLine> activeLines;
    private int currentLineIndex;
    private bool conversationRunning;

    private static float blockNewConversationUntil;

    private string SaveKey
    {
        get
        {
            string finalId = string.IsNullOrWhiteSpace(dialogueId)
                ? gameObject.scene.name + "_" + gameObject.name
                : dialogueId.Trim();

            return "CompletedDialogue_" + finalId;
        }
    }

    private void Reset()
    {
        interactionTrigger = GetComponent<Collider>();

        if (interactionTrigger != null)
        {
            interactionTrigger.isTrigger = true;
        }
    }

    private void Awake()
    {
        interactionTrigger = GetComponent<Collider>();

        if (interactionTrigger != null)
        {
            interactionTrigger.isTrigger = true;
        }
    }

    private void Start()
    {
        ResolvePresenter();
    }

    private void Update()
    {
        if (conversationRunning && ActiveConversation == this)
        {
            if (AdvancePressedThisFrame())
            {
                HandleAdvanceInput();
            }

            return;
        }

        if (
            PartyDepartureInteraction.Active != null || ActiveConversation != null ||
            TownNPC.ActiveConversation != null || ProgressiveNPCDialogue.ActiveConversation != null || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            Time.unscaledTime < blockNewConversationUntil ||
            !IsPlayerInTalkRange()
        )
        {
            return;
        }

        ResolvePresenter();

        if (
            dialoguePresenter != null &&
            dialoguePresenter.IsVisible
        )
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

    public void StartConversation()
    {
        if (
            conversationRunning ||
            PartyDepartureInteraction.Active != null || ActiveConversation != null ||
            TownNPC.ActiveConversation != null || ProgressiveNPCDialogue.ActiveConversation != null || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            Time.unscaledTime < blockNewConversationUntil
        )
        {
            return;
        }

        ResolvePresenter();

        if (dialoguePresenter == null)
        {
            Debug.LogError(
                $"{name}: CutsceneSubtitlePresenter tidak ditemukan. " +
                "Pasang presenter pada DialoguePanel di Canvas persistent.",
                this
            );

            return;
        }

        activeLines = GetConversationLines();

        if (activeLines == null || activeLines.Count == 0)
        {
            Debug.LogWarning(
                $"{name}: Daftar dialog masih kosong.",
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

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }

        LockControls();
        onConversationStarted?.Invoke();
        ShowCurrentLine();
    }

    private List<NPCDialogueLine> GetConversationLines()
    {
        bool firstWasCompleted =
            saveFirstConversationCompleted &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        if (
            firstWasCompleted &&
            repeatConversation != null &&
            repeatConversation.Count > 0
        )
        {
            return repeatConversation;
        }

        return firstConversation;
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
        NPCDialogueLine line =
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

        conversationRunning = false;
        activeLines = null;
        currentLineIndex = 0;

        if (ActiveConversation == this)
        {
            ActiveConversation = null;
        }

        blockNewConversationUntil =
            Time.unscaledTime + 0.15f;

        if (completedNormally)
        {
            if (saveFirstConversationCompleted)
            {
                PlayerPrefs.SetInt(SaveKey, 1);
                PlayerPrefs.Save();
            }

            onConversationFinished?.Invoke();

            if (GameProgressManager.Instance != null)
            {
                GameProgressManager.Instance.SaveNow();
            }
        }
    }

    private void ResolvePresenter()
    {
        if (dialoguePresenter != null)
        {
            return;
        }

        dialoguePresenter =
            CutsceneSubtitlePresenter.Instance;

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
            KeyValuePair<MonoBehaviour, bool> pair in disabledStates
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

    [ContextMenu("Reset Percakapan Pertama")]
    public void ResetConversationForTesting()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        Debug.Log(
            "Status percakapan pertama dihapus.",
            this
        );
    }
}

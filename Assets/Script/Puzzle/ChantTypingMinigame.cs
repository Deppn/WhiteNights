using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[DisallowMultipleComponent]
public class ChantTypingMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "ChantTyping_Scene1_OneLevel";

    [SerializeField]
    private string minigameDisplayName =
        "Dream Gate Litany";

    [SerializeField]
    private bool saveCompletionState = true;

    [Header("Item untuk Memulai")]
    [SerializeField]
    private InventoryItemData requiredStartItem;

    [Min(1)]
    [SerializeField]
    private int requiredStartAmount = 1;

    [SerializeField]
    private bool consumeStartItem = true;

    [Header("Hadiah")]
    [SerializeField]
    private InventoryItemData rewardItem;

    [Min(1)]
    [SerializeField]
    private int rewardAmount = 1;

    [TextArea(2, 4)]
    [SerializeField]
    private string completionMessage =
        "Every verse of the chant was typed out.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Kalimat Chanting Original")]
    [Tooltip(
        "Kalimat fiksi original. Pemain mengetik sejumlah mantra " +
        "yang dipilih acak tanpa pengulangan."
    )]
    [SerializeField]
    private string[] chantingPhrases =
    {
        "vara lumen, etra solis.",
        "nox velaris, somna quies.",
        "astra venari, caelum aperi.",
        "ignis aeter, rune vigila.",
        "luna serena, memoria redi.",
        "umbra cadat, aurora mane.",
        "elyra ventis, porta revela.",
        "solis arcanum, vincula solve.",
        "aether lumina, draconis dormi.",
        "tempus velora, sigillum audi.",
        "anima clara, tenebrae recede.",
        "orbis astralis, somnium fini."
    };

    [Range(1, 20)]
    [SerializeField]
    private int phrasesPerLevel = 8;

    [Header("Aturan Satu Level")]
    [Min(10f)]
    [SerializeField]
    private float levelTimeLimit = 75f;

    [Range(0f, 100f)]
    [SerializeField]
    private float minimumAccuracy = 80f;

    [Range(1, 5)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float phraseCompletedDelay = 0.45f;

    [Min(0f)]
    [SerializeField]
    private float failedAttemptDelay = 2f;

    [Header("Panel Minigame")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text progressText;

    [Tooltip(
        "Teks mantra yang sedang ditiru. Rich Text harus aktif."
    )]
    [SerializeField]
    private TMP_Text targetPhraseText;

    [SerializeField]
    private TMP_InputField typingInputField;

    [SerializeField]
    private TMP_Text timerText;

    [SerializeField]
    private TMP_Text accuracyText;

    [SerializeField]
    private TMP_Text wpmText;

    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private Slider timerSlider;

    [Header("Warna Teks")]
    [SerializeField]
    private Color completedCharacterColor =
        new Color(0.42f, 1f, 0.55f);

    [SerializeField]
    private Color currentCharacterColor =
        new Color(1f, 0.82f, 0.25f);

    [SerializeField]
    private Color remainingCharacterColor =
        new Color(0.88f, 0.88f, 0.88f);

    [SerializeField]
    private Color validInputColor =
        new Color(0.65f, 0.9f, 1f);

    [SerializeField]
    private Color invalidInputColor =
        new Color(1f, 0.35f, 0.35f);

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Recite the Dream Gate Litany";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat Bermain")]
    [Tooltip(
        "PlayerWalk dicari otomatis. Masukkan script kamera " +
        "bila input kamera masih bergerak."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Audio Opsional")]
    [SerializeField]
    private AudioSource soundSource;

    [SerializeField]
    private AudioClip typingClip;

    [SerializeField]
    private AudioClip wrongInputClip;

    [SerializeField]
    private AudioClip phraseCompletedClip;

    [SerializeField]
    private AudioClip victoryClip;

    [SerializeField]
    private AudioClip failedClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onCorrectCharacter;

    [SerializeField]
    private UnityEvent onWrongCharacter;

    [SerializeField]
    private UnityEvent onPhraseCompleted;

    [SerializeField]
    private UnityEvent onAttemptFailed;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<string> selectedPhrases =
        new List<string>();

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private bool completed;
    private bool pendingStart;
    private bool isPlaying;
    private bool gameplayActive;
    private bool attemptFinished;
    private bool attemptWon;
    private bool phraseTransitionPending;
    private bool promptContactActive;

    private int currentPhraseIndex;
    private int totalKeystrokes;
    private int correctKeystrokes;
    private float elapsedTime;
    private float phraseAdvanceAt;
    private float lastPlayerContactTime = -1f;
    private string previousInput = string.Empty;

    private Coroutine minigameCoroutine;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsCompleted => completed;
    public bool IsPlaying => isPlaying;

    private string CurrentPhrase
    {
        get
        {
            if (
                currentPhraseIndex < 0 ||
                currentPhraseIndex >= selectedPhrases.Count
            )
            {
                return string.Empty;
            }

            return selectedPhrases[currentPhraseIndex];
        }
    }

    private float Accuracy
    {
        get
        {
            if (totalKeystrokes <= 0)
            {
                return 100f;
            }

            return
                (float)correctKeystrokes /
                totalKeystrokes *
                100f;
        }
    }

    private float WordsPerMinute
    {
        get
        {
            float minutes = Mathf.Max(elapsedTime / 60f, 0.01f);
            return correctKeystrokes / 5f / minutes;
        }
    }

    private string SaveKey
    {
        get
        {
            string finalId = minigameId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name + "_" + gameObject.name;
            }

            return "CompletedMinigame_" + finalId;
        }
    }

    private void Awake()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger = GetComponent<Collider>();
        }

        if (
            interactionTrigger != null &&
            !interactionTrigger.isTrigger
        )
        {
            interactionTrigger.isTrigger = true;
        }

        if (soundSource != null)
        {
            soundSource.playOnAwake = false;
            soundSource.loop = false;
            soundSource.spatialBlend = 0f;
        }

        if (typingInputField != null)
        {
            typingInputField.lineType =
                TMP_InputField.LineType.SingleLine;
            typingInputField.onValueChanged.AddListener(
                HandleInputChanged
            );
            typingInputField.interactable = false;
        }

        ApplyMinigameCanvas(false);
        SetCountdownActive(false);
    }

    private void Start()
    {
        completed =
            saveCompletionState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        ApplyCompletionState();
        HideWorldPrompt();
    }

    private void Update()
    {
        if (gameplayActive)
        {
            RunGameplayFrame(Time.unscaledDeltaTime);
            return;
        }

        ValidatePlayerContact();

        if (pendingStart)
        {
            bool inventoryOpen =
                InventoryUIController.Instance != null &&
                InventoryUIController.Instance.IsOpen;

            bool popupOpen =
                ItemPickupPopup.Instance != null &&
                ItemPickupPopup.Instance.IsOpen;

            if (!inventoryOpen && !popupOpen)
            {
                pendingStart = false;
                minigameCoroutine =
                    StartCoroutine(RunMinigame());
            }

            return;
        }

        if (
            completed ||
            isPlaying ||
            playerColliders.Count == 0
        )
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

        if (
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            return;
        }

        if (!InteractionChoice.Pressed(this, interactionPrompt, minigameDisplayName))
        {
            return;
        }

        if (requiredStartItem == null)
        {
            if (!HasRequiredReferences())
            {
                ShowNotification(
                    "Chant Typing UI references are incomplete."
                );
                return;
            }

            QueueStartWithoutItem();
            return;
        }

        if (InventoryUIController.Instance == null)
        {
            ShowNotification(
                "InventoryUIController not found."
            );
            return;
        }

        HideWorldPrompt();
        InventoryUIController.Instance.OpenForUseTarget(this);
    }

    private void OnDestroy()
    {
        if (typingInputField != null)
        {
            typingInputField.onValueChanged.RemoveListener(
                HandleInputChanged
            );
        }
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (minigameCoroutine != null)
        {
            StopCoroutine(minigameCoroutine);
            minigameCoroutine = null;
        }

        pendingStart = false;
        gameplayActive = false;

        if (typingInputField != null)
        {
            typingInputField.DeactivateInputField();
            typingInputField.interactable = false;
        }

        if (isPlaying)
        {
            isPlaying = false;
            RestoreControls();
        }

        ApplyMinigameCanvas(false);
    }

    public string GetTargetHint()
    {
        if (completed)
        {
            return "The Dream Gate Litany is already complete.";
        }

        if (requiredStartItem == null)
        {
            return "Press F to begin the Dream Gate Litany.";
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (
            inventory != null &&
            inventory.HasItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            return
                $"Select {requiredStartItem.itemName}, then press Use " +
                "to start the litany.";
        }

        return
            $"Requires {requiredStartItem.itemName} " +
            $"x{requiredStartAmount} to start.";
    }

    public bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    )
    {
        if (completed)
        {
            resultMessage = "This minigame is already complete.";
            return false;
        }

        if (isPlaying || pendingStart)
        {
            resultMessage = "Minigame in progress.";
            return false;
        }

        if (!HasRequiredReferences())
        {
            resultMessage =
                "Chant Typing UI references are incomplete.";
            return false;
        }

        if (requiredStartItem == null)
        {
            resultMessage = "Required Start Item is not set.";
            return false;
        }

        if (selectedItem == null)
        {
            resultMessage = "Select an item first.";
            return false;
        }

        if (selectedItem != requiredStartItem)
        {
            resultMessage =
                $"{selectedItem.itemName} cannot be used " +
                "to start this litany.";
            return false;
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage = "InventoryManager not found.";
            return false;
        }

        if (
            !inventory.HasItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            resultMessage =
                $"Not enough {requiredStartItem.itemName}.";
            return false;
        }

        if (
            consumeStartItem &&
            !inventory.RemoveItem(
                requiredStartItem,
                requiredStartAmount
            )
        )
        {
            resultMessage =
                $"Could not use {requiredStartItem.itemName}.";
            return false;
        }

        pendingStart = true;
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (interactionTrigger != null)
        {
            interactionTrigger.enabled = false;
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

        resultMessage =
            $"Used {requiredStartItem.itemName}. " +
            "The litany is starting.";
        return true;
    }

    // Wire to a director's On Cutscene Finished, after it releases player control.
    public void StartFromEvent()
    {
        if (!isActiveAndEnabled || completed || isPlaying || pendingStart) return;
        if (requiredStartItem != null)
        {
            Debug.LogWarning("[Chant] StartFromEvent memerlukan Required Start Item = None.", this);
            return;
        }
        if (!HasRequiredReferences())
        {
            Debug.LogWarning("[Chant] Referensi UI atau frasa belum lengkap.", this);
            return;
        }
        QueueStartWithoutItem();
    }

    private void QueueStartWithoutItem()
    {
        pendingStart = true;
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();

        if (interactionTrigger != null)
        {
            interactionTrigger.enabled = false;
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private bool HasRequiredReferences()
    {
        return
            minigameCanvasGroup != null &&
            targetPhraseText != null &&
            typingInputField != null &&
            HasAtLeastOneUsablePhrase();
    }

    private bool HasAtLeastOneUsablePhrase()
    {
        if (chantingPhrases == null)
        {
            return false;
        }

        for (int index = 0; index < chantingPhrases.Length; index++)
        {
            if (!string.IsNullOrWhiteSpace(chantingPhrases[index]))
            {
                return true;
            }
        }

        return false;
    }

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyMinigameCanvas(true);

        bool levelCleared = false;

        while (!levelCleared)
        {
            PrepareAttempt();
            yield return RunCountdown();

            attemptFinished = false;
            attemptWon = false;
            gameplayActive = true;
            EnableTypingInput();

            SetFeedback(
                "Type the chant exactly as shown above.",
                Color.white
            );

            while (!attemptFinished)
            {
                yield return null;
            }

            gameplayActive = false;
            levelCleared = attemptWon;

            if (typingInputField != null)
            {
                typingInputField.DeactivateInputField();
                typingInputField.interactable = false;
            }

            if (!levelCleared)
            {
                PlaySfx(failedClip);
                onAttemptFailed?.Invoke();

                SetFeedback(
                    $"LITANY FAILED: ACCURACY {Accuracy:0.0}%",
                    invalidInputColor
                );

                if (failedAttemptDelay > 0f)
                {
                    yield return new WaitForSecondsRealtime(
                        failedAttemptDelay
                    );
                }
            }
        }

        CompleteMinigame();
    }

    private IEnumerator RunCountdown()
    {
        SetCountdownActive(true);
        int safeStart = Mathf.Max(1, countdownFrom);

        for (int number = safeStart; number >= 1; number--)
        {
            if (countdownText != null)
            {
                countdownText.text = number.ToString();
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        if (countdownText != null)
        {
            countdownText.text = "START!";
        }

        yield return new WaitForSecondsRealtime(0.45f);
        SetCountdownActive(false);
    }

    private void PrepareAttempt()
    {
        BuildPhraseSelection();

        currentPhraseIndex = 0;
        totalKeystrokes = 0;
        correctKeystrokes = 0;
        elapsedTime = 0f;
        phraseTransitionPending = false;
        previousInput = string.Empty;

        SetInputWithoutNotification(string.Empty);
        RefreshPhraseDisplay();
        UpdateHUD();

        SetFeedback(
            "Get ready to recite the litany.",
            Color.white
        );
    }

    private void BuildPhraseSelection()
    {
        selectedPhrases.Clear();
        List<int> indices = new List<int>();

        for (int index = 0; index < chantingPhrases.Length; index++)
        {
            if (!string.IsNullOrWhiteSpace(chantingPhrases[index]))
            {
                indices.Add(index);
            }
        }

        for (int index = indices.Count - 1; index > 0; index--)
        {
            int randomIndex = UnityEngine.Random.Range(0, index + 1);
            int temporary = indices[index];
            indices[index] = indices[randomIndex];
            indices[randomIndex] = temporary;
        }

        int count = Mathf.Min(
            Mathf.Max(1, phrasesPerLevel),
            indices.Count
        );

        for (int index = 0; index < count; index++)
        {
            selectedPhrases.Add(
                PlainChant(chantingPhrases[indices[index]])
            );
        }
    }

    // Tanpa tanda baca: pemain cukup mengetik kata dan spasi. Koma/titik di ujung
    // kata mengganggu dan hampir tidak pernah dipakai di game mengetik.
    public static string PlainChant(string phrase)
    {
        var builder = new System.Text.StringBuilder();
        foreach (char character in (phrase ?? string.Empty).Trim())
        {
            if (char.IsLetterOrDigit(character) || char.IsWhiteSpace(character) || character == '\'')
            {
                builder.Append(character);
            }
        }

        return System.Text.RegularExpressions.Regex.Replace(builder.ToString(), @"\s+", " ").Trim();
    }

    private void RunGameplayFrame(float deltaTime)
    {
        if (attemptFinished)
        {
            return;
        }

        elapsedTime += deltaTime;

        if (elapsedTime >= levelTimeLimit)
        {
            FinishAttempt(false);
            return;
        }

        if (
            phraseTransitionPending &&
            Time.unscaledTime >= phraseAdvanceAt
        )
        {
            AdvanceToNextPhrase();
        }

        if (
            gameplayActive &&
            !phraseTransitionPending &&
            typingInputField != null &&
            !typingInputField.isFocused
        )
        {
            typingInputField.ActivateInputField();
        }

        UpdateHUD();
    }

    private void HandleInputChanged(string newValue)
    {
        if (
            !gameplayActive ||
            phraseTransitionPending ||
            typingInputField == null
        )
        {
            return;
        }

        string target = CurrentPhrase;

        if (newValue.Length > previousInput.Length)
        {
            for (
                int index = previousInput.Length;
                index < newValue.Length;
                index++
            )
            {
                totalKeystrokes++;

                bool correct =
                    index < target.Length &&
                    CharactersEqual(
                        newValue[index],
                        target[index]
                    );

                if (correct)
                {
                    correctKeystrokes++;
                    PlaySfx(typingClip);
                    onCorrectCharacter?.Invoke();
                }
                else
                {
                    PlaySfx(wrongInputClip);
                    onWrongCharacter?.Invoke();
                }
            }
        }

        previousInput = newValue;
        bool validPrefix = IsValidPrefix(newValue, target);

        if (typingInputField.textComponent != null)
        {
            typingInputField.textComponent.color =
                validPrefix
                    ? validInputColor
                    : invalidInputColor;
        }

        RefreshPhraseDisplay();
        UpdateHUD();

        if (
            string.Equals(
                newValue,
                target,
                StringComparison.OrdinalIgnoreCase
            )
        )
        {
            phraseTransitionPending = true;
            phraseAdvanceAt =
                Time.unscaledTime + phraseCompletedDelay;
            typingInputField.interactable = false;

            SetFeedback(
                "VERSE CORRECT",
                completedCharacterColor
            );

            PlaySfx(phraseCompletedClip);
            onPhraseCompleted?.Invoke();
        }
    }

    private static bool CharactersEqual(char first, char second)
    {
        return
            char.ToUpperInvariant(first) ==
            char.ToUpperInvariant(second);
    }

    private static bool IsValidPrefix(
        string input,
        string target
    )
    {
        if (input.Length > target.Length)
        {
            return false;
        }

        for (int index = 0; index < input.Length; index++)
        {
            if (!CharactersEqual(input[index], target[index]))
            {
                return false;
            }
        }

        return true;
    }

    private void AdvanceToNextPhrase()
    {
        phraseTransitionPending = false;
        currentPhraseIndex++;

        if (currentPhraseIndex >= selectedPhrases.Count)
        {
            bool accuracyPassed =
                Accuracy >= minimumAccuracy;

            FinishAttempt(accuracyPassed);
            return;
        }

        SetInputWithoutNotification(string.Empty);
        RefreshPhraseDisplay();
        EnableTypingInput();

        SetFeedback(
            "Next verse.",
            Color.white
        );
    }

    private void EnableTypingInput()
    {
        if (typingInputField == null)
        {
            return;
        }

        typingInputField.interactable = true;
        typingInputField.Select();
        typingInputField.ActivateInputField();
        typingInputField.MoveTextEnd(false);
    }

    private void SetInputWithoutNotification(string value)
    {
        previousInput = value ?? string.Empty;

        if (typingInputField == null)
        {
            return;
        }

        typingInputField.SetTextWithoutNotify(previousInput);

        if (typingInputField.textComponent != null)
        {
            typingInputField.textComponent.color =
                validInputColor;
        }
    }

    private void RefreshPhraseDisplay()
    {
        if (targetPhraseText == null)
        {
            return;
        }

        string target = CurrentPhrase;
        string input =
            typingInputField != null
                ? typingInputField.text
                : string.Empty;

        int correctPrefixLength = 0;
        int maximum = Mathf.Min(input.Length, target.Length);

        while (
            correctPrefixLength < maximum &&
            CharactersEqual(
                input[correctPrefixLength],
                target[correctPrefixLength]
            )
        )
        {
            correctPrefixLength++;
        }

        string completedPart =
            EscapeRichText(
                target.Substring(0, correctPrefixLength)
            );

        string currentPart = string.Empty;
        string remainingPart = string.Empty;

        if (correctPrefixLength < target.Length)
        {
            currentPart =
                EscapeRichText(
                    target.Substring(correctPrefixLength, 1)
                );

            remainingPart =
                EscapeRichText(
                    target.Substring(correctPrefixLength + 1)
                );
        }

        targetPhraseText.text =
            $"<color=#{ColorUtility.ToHtmlStringRGBA(completedCharacterColor)}>" +
            completedPart +
            "</color>" +
            $"<color=#{ColorUtility.ToHtmlStringRGBA(currentCharacterColor)}>" +
            currentPart +
            "</color>" +
            $"<color=#{ColorUtility.ToHtmlStringRGBA(remainingCharacterColor)}>" +
            remainingPart +
            "</color>";
    }

    private static string EscapeRichText(string value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return value
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    private void FinishAttempt(bool won)
    {
        if (attemptFinished)
        {
            return;
        }

        attemptWon = won;
        attemptFinished = true;
        gameplayActive = false;
        phraseTransitionPending = false;

        if (typingInputField != null)
        {
            typingInputField.DeactivateInputField();
            typingInputField.interactable = false;
        }

        if (won)
        {
            SetFeedback(
                $"LITANY COMPLETE: {Accuracy:0.0}% ACCURACY",
                completedCharacterColor
            );
        }
    }

    private void CompleteMinigame()
    {
        completed = true;
        isPlaying = false;
        gameplayActive = false;
        minigameCoroutine = null;

        if (saveCompletionState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        bool rewardGranted = false;

        if (
            rewardItem != null &&
            InventoryManager.Instance != null
        )
        {
            rewardGranted =
                InventoryManager.Instance.AddItem(
                    rewardItem,
                    rewardAmount
                );
        }

        PlaySfx(victoryClip);

        /*
         * Tutup minigame dan pulihkan kontrol lebih dahulu.
         * Jangan panggil event cutscene sebelum popup dibuat.
         */
        ApplyMinigameCanvas(false);
        RestoreControls();
        ApplyCompletionState();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

        string resultMessage =
            rewardGranted && rewardItem != null
                ? completionMessage +
                    $" Reward: {rewardItem.itemName} " +
                    $"x{rewardAmount}."
                : completionMessage;

        ShowNotification(resultMessage);

        if (ItemPickupPopup.Instance != null)
        {
            ItemPickupPopup.Instance.ShowPuzzleCompleted(
                minigameDisplayName,
                completionMessage,
                completionPopupIcon,
                rewardGranted ? rewardItem : null,
                rewardGranted ? rewardAmount : 0
            );
        }

        /*
         * Event cerita wajib dipanggil paling akhir.
         *
         * Jika On Minigame Completed memanggil
         * StoryCutsceneDirector.PlayCutscene(), director sekarang melihat
         * ItemPickupPopup.IsOpen = true dan menunggu sampai pemain menutup
         * popup. Setelah popup tertutup, cutscene baru dimulai.
         */
        onMinigameCompleted?.Invoke();
    }

    private void UpdateHUD()
    {
        float remaining =
            Mathf.Max(0f, levelTimeLimit - elapsedTime);

        if (progressText != null)
        {
            int shownIndex = Mathf.Min(
                currentPhraseIndex + 1,
                selectedPhrases.Count
            );

            progressText.text =
                $"VERSE {shownIndex} / {selectedPhrases.Count}";
        }

        if (timerText != null)
        {
            timerText.text = $"TIME {remaining:00.0}";
        }

        if (accuracyText != null)
        {
            accuracyText.text = $"ACCURACY  {Accuracy:0.0}%";
        }

        if (wpmText != null)
        {
            wpmText.text = $"WPM  {WordsPerMinute:0}";
        }

        if (timerSlider != null)
        {
            timerSlider.minValue = 0f;
            timerSlider.maxValue = 1f;
            timerSlider.value =
                levelTimeLimit > 0f
                    ? Mathf.Clamp01(remaining / levelTimeLimit)
                    : 0f;
        }
    }

    private void SetFeedback(string message, Color color)
    {
        if (feedbackText == null)
        {
            return;
        }

        feedbackText.text = message;
        feedbackText.color = color;
    }

    private void SetCountdownActive(bool active)
    {
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(active);
        }
    }

    private void ApplyMinigameCanvas(bool open)
    {
        if (minigameCanvasGroup == null)
        {
            return;
        }

        minigameCanvasGroup.alpha = open ? 1f : 0f;
        minigameCanvasGroup.interactable = open;
        minigameCanvasGroup.blocksRaycasts = open;
    }

    private void ApplyCompletionState()
    {
        if (interactionTrigger != null)
        {
            interactionTrigger.enabled =
                !completed && !pendingStart && !isPlaying;
        }

        if (completed)
        {
            HideWorldPrompt();
        }
    }

    private void DisableControls()
    {
        previousBehaviourStates.Clear();
        previousCursorLockMode = Cursor.lockState;
        previousCursorVisible = Cursor.visible;

        if (disableWhilePlaying != null)
        {
            foreach (
                MonoBehaviour behaviour
                in disableWhilePlaying
            )
            {
                DisableBehaviour(behaviour);
            }
        }

        PlayerWalk[] movements =
            UnityEngine.Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int index = 0; index < movements.Length; index++)
        {
            DisableBehaviour(movements[index]);
        }

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void DisableBehaviour(MonoBehaviour behaviour)
    {
        if (
            behaviour == null ||
            behaviour == this ||
            previousBehaviourStates.ContainsKey(behaviour)
        )
        {
            return;
        }

        previousBehaviourStates.Add(
            behaviour,
            behaviour.enabled
        );
        behaviour.enabled = false;
    }

    private void RestoreControls()
    {
        foreach (
            KeyValuePair<MonoBehaviour, bool> pair
            in previousBehaviourStates
        )
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = pair.Value;
            }
        }

        previousBehaviourStates.Clear();
        Cursor.lockState = previousCursorLockMode;
        Cursor.visible = previousCursorVisible;
    }

    private void PlaySfx(AudioClip clip)
    {
        if (soundSource != null && clip != null)
        {
            soundSource.PlayOneShot(clip);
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
        return root != null && root.CompareTag(playerTag);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (
            completed ||
            pendingStart ||
            isPlaying ||
            !IsPlayer(other)
        )
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;
        ShowWorldPrompt();
    }

    private void OnTriggerStay(Collider other)
    {
        if (
            completed ||
            pendingStart ||
            isPlaying ||
            !IsPlayer(other)
        )
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;

        bool inventoryOpen =
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen;

        if (!inventoryOpen)
        {
            ShowWorldPrompt();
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
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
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
        HideWorldPrompt();

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance
                .ClearCurrentUseTarget(this);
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

    private void ShowWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.gameObject.SetActive(true);
            worldPromptText.text = interactionPrompt;
        }
        else if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.SetPrompt(interactionPrompt);
        }
    }

    private void HideWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.text = string.Empty;
            worldPromptText.gameObject.SetActive(false);
        }

        if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.ClearPrompt();
        }
    }

    private static void ShowNotification(string message)
    {
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(message);
        }
        else
        {
            Debug.Log(message);
        }
    }

    [ContextMenu("Reset Minigame Ini")]
    public void ResetMinigameState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        completed = false;
        pendingStart = false;
        isPlaying = false;
        gameplayActive = false;

        ApplyMinigameCanvas(false);
        ApplyCompletionState();
    }
}

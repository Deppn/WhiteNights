using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[RequireComponent(typeof(AudioSource))]
[DisallowMultipleComponent]
public class TaikoRhythmMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    private struct BeatNoteData
    {
        public TaikoNoteType type;
        public float hitTime;

        public BeatNoteData(
            TaikoNoteType newType,
            float newHitTime
        )
        {
            type = newType;
            hitTime = newHitTime;
        }
    }

    private static readonly string[] DefaultPatterns =
    {
        "D-D-D-D-",
        "D-D-K-D-",
        "D-K-D-K-",
        "DD-KD-K-",
        "D-K-DK-D",
        "DD-K-KD-",
        "DDK-D-KD",
        "DK-DK-DK",
        "DDKK-DK-",
        "D-KDD-KD",
        "DDK-DKKD",
        "DKDK-DKD",
        "DDKKDDK-",
        "DKDDKDKD"
    };

    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame rhythm.")]
    [SerializeField]
    private string minigameId =
        "Taiko_Scene1_EchoesOfTheTavern";

    [SerializeField]
    private string minigameDisplayName =
        "Echoes of the Tavern";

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
        "Irama tavern berhasil dimainkan sampai selesai.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Lagu dan Beatmap 35 Detik")]
    [SerializeField]
    private AudioSource musicSource;

    [SerializeField]
    private AudioClip songClip;

    [Tooltip("Posisi awal potongan pada AudioClip. Isi 0 untuk memakai 35 detik pertama.")]
    [Min(0f)]
    [SerializeField]
    private float songStartOffset = 0f;

    [Tooltip("Lama bagian lagu yang dimainkan oleh minigame.")]
    [Min(1f)]
    [SerializeField]
    private float playableDuration = 35f;

    [Tooltip("Sesuaikan BPM dengan AudioClip yang dipasang.")]
    [Min(30f)]
    [SerializeField]
    private float songBpm = 120f;

    [Tooltip("Dua detik pertama dipakai sebagai intro musik.")]
    [Min(0f)]
    [SerializeField]
    private float beatmapStartTime = 2f;

    [Header("Kesulitan")]
    [Tooltip("Waktu perjalanan note dari Spawn Marker menuju Hit Marker.")]
    [Min(0.5f)]
    [SerializeField]
    private float approachTime = 1.7f;

    [Min(0.01f)]
    [SerializeField]
    private float perfectWindow = 0.075f;

    [Min(0.02f)]
    [SerializeField]
    private float goodWindow = 0.15f;

    [Min(0.05f)]
    [SerializeField]
    private float missWindow = 0.24f;

    [Range(0f, 100f)]
    [SerializeField]
    private float minimumAccuracy = 65f;

    [Min(1)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float retryDelay = 2f;

    [Header("Panel Minigame")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text scoreText;

    [SerializeField]
    private TMP_Text comboText;

    [SerializeField]
    private TMP_Text accuracyText;

    [SerializeField]
    private TMP_Text songTimeText;

    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private Slider songProgressSlider;

    [Header("Track Taiko")]
    [SerializeField]
    private RectTransform trackParent;

    [SerializeField]
    private RectTransform hitMarker;

    [SerializeField]
    private RectTransform spawnMarker;

    [SerializeField]
    private TaikoNoteUI notePrefab;

    [Header("Sprite Note Opsional")]
    [SerializeField]
    private Sprite donSprite;

    [SerializeField]
    private Sprite kaSprite;

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Mainkan drum tavern";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat Bermain")]
    [Tooltip("Masukkan script kamera. PlayerWalk dicari otomatis.")]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onPerfectHit;

    [SerializeField]
    private UnityEvent onGoodHit;

    [SerializeField]
    private UnityEvent onMiss;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<BeatNoteData> beatmap =
        new List<BeatNoteData>();

    private readonly List<TaikoNoteUI> activeNotes =
        new List<TaikoNoteUI>();

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private readonly Dictionary<MonoBehaviour, bool>
        previousBehaviourStates =
            new Dictionary<MonoBehaviour, bool>();

    private bool completed;
    private bool pendingStart;
    private bool isPlaying;
    private bool isSongRunning;
    private bool promptContactActive;
    private float lastPlayerContactTime = -1f;

    private int nextNoteIndex;
    private int score;
    private int combo;
    private int maxCombo;
    private int totalJudged;
    private int earnedAccuracyPoints;

    private double songStartDspTime;
    private Coroutine minigameCoroutine;

    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsSongRunning => isSongRunning;

    public float CurrentSongTime
    {
        get
        {
            if (!isSongRunning)
            {
                return 0f;
            }

            return Mathf.Clamp(
                (float)(AudioSettings.dspTime - songStartDspTime),
                0f,
                SongDuration
            );
        }
    }

    public float MissWindow => missWindow;

    private float SongDuration
    {
        get
        {
            if (songClip == null)
            {
                return playableDuration;
            }

            float safeOffset = Mathf.Clamp(
                songStartOffset,
                0f,
                songClip.length
            );

            float availableDuration =
                Mathf.Max(0f, songClip.length - safeOffset);

            return Mathf.Min(
                Mathf.Max(1f, playableDuration),
                availableDuration
            );
        }
    }

    private float Accuracy
    {
        get
        {
            if (totalJudged <= 0)
            {
                return 100f;
            }

            return
                earnedAccuracyPoints /
                (totalJudged * 300f) *
                100f;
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
        if (musicSource == null)
        {
            musicSource = GetComponent<AudioSource>();
        }

        if (musicSource != null)
        {
            musicSource.playOnAwake = false;
            musicSource.loop = false;
            musicSource.spatialBlend = 0f;
        }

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

        ApplyCanvasState(false);
        SetCountdownActive(false);
        BuildDefaultBeatmap();
        UpdateHUD();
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
        if (isSongRunning)
        {
            SpawnDueNotes();
            HandleRhythmInput();
            UpdateHUD();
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

        if (!InteractPressedThisFrame())
        {
            return;
        }

        if (requiredStartItem == null)
        {
            if (!HasRequiredRhythmReferences())
            {
                ShowNotification(
                    "Audio atau UI rhythm game belum dihubungkan lengkap."
                );
                return;
            }

            QueueStartWithoutItem();
            return;
        }

        if (InventoryUIController.Instance == null)
        {
            ShowNotification(
                "InventoryUIController tidak ditemukan."
            );

            return;
        }

        HideWorldPrompt();
        InventoryUIController.Instance.OpenForUseTarget(this);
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

        if (musicSource != null)
        {
            musicSource.Stop();
        }

        pendingStart = false;
        isSongRunning = false;
        ClearNotes();

        if (isPlaying)
        {
            isPlaying = false;
            RestoreControls();
        }

        ApplyCanvasState(false);
    }

    public string GetTargetHint()
    {
        if (completed)
        {
            return "Minigame rhythm ini sudah selesai.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan F untuk memainkan rhythm game.";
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
                $"Pilih {requiredStartItem.itemName}, lalu tekan Use " +
                "untuk memainkan rhythm game.";
        }

        return
            $"Membutuhkan {requiredStartItem.itemName} " +
            $"x{requiredStartAmount} untuk memulai.";
    }

    public bool TryUseItem(
        InventoryItemData selectedItem,
        out string resultMessage
    )
    {
        if (completed)
        {
            resultMessage = "Minigame rhythm ini sudah selesai.";
            return false;
        }

        if (isPlaying || pendingStart)
        {
            resultMessage = "Minigame sedang berjalan.";
            return false;
        }

        if (!HasRequiredRhythmReferences())
        {
            resultMessage =
                "Audio atau UI rhythm game belum dihubungkan lengkap.";

            return false;
        }

        if (requiredStartItem == null)
        {
            resultMessage = "Required Start Item belum diatur.";
            return false;
        }

        if (selectedItem == null)
        {
            resultMessage = "Pilih item terlebih dahulu.";
            return false;
        }

        if (selectedItem != requiredStartItem)
        {
            resultMessage =
                $"{selectedItem.itemName} tidak dapat digunakan " +
                "untuk memulai rhythm game ini.";

            return false;
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (inventory == null)
        {
            resultMessage = "InventoryManager tidak ditemukan.";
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
                $"Jumlah {requiredStartItem.itemName} tidak cukup.";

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
                $"Gagal menggunakan {requiredStartItem.itemName}.";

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
            $"{requiredStartItem.itemName} digunakan. " +
            "Rhythm game segera dimulai.";

        return true;
    }

    private bool HasRequiredRhythmReferences()
    {
        return
            musicSource != null &&
            songClip != null &&
            trackParent != null &&
            hitMarker != null &&
            spawnMarker != null &&
            notePrefab != null;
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

    private IEnumerator RunMinigame()
    {
        isPlaying = true;
        DisableControls();
        ApplyCanvasState(true);

        bool passed = false;

        while (!passed)
        {
            PrepareAttempt();
            yield return RunCountdown();

            musicSource.clip = songClip;
            musicSource.time = Mathf.Clamp(
                songStartOffset,
                0f,
                Mathf.Max(0f, songClip.length - 0.01f)
            );
            songStartDspTime = AudioSettings.dspTime + 0.075d;
            musicSource.PlayScheduled(songStartDspTime);
            isSongRunning = true;

            while (
                isPlaying &&
                CurrentSongTime < SongDuration
            )
            {
                yield return null;
            }

            isSongRunning = false;
            musicSource.Stop();
            FinalizeRemainingNotes();
            UpdateHUD();

            passed = Accuracy >= minimumAccuracy;

            if (!passed)
            {
                SetFeedback(
                    $"AKURASI {Accuracy:0.0}% — MINIMAL " +
                    $"{minimumAccuracy:0}%\nLAGU DIULANG",
                    new Color(1f, 0.35f, 0.35f)
                );

                onMiss?.Invoke();

                if (retryDelay > 0f)
                {
                    yield return new WaitForSecondsRealtime(
                        retryDelay
                    );
                }
            }
        }

        CompleteMinigame();
    }

    private IEnumerator RunCountdown()
    {
        SetCountdownActive(true);

        int startNumber = Mathf.Max(1, countdownFrom);

        for (int number = startNumber; number >= 1; number--)
        {
            if (countdownText != null)
            {
                countdownText.text = number.ToString();
            }

            yield return new WaitForSecondsRealtime(1f);
        }

        if (countdownText != null)
        {
            countdownText.text = "MULAI!";
        }

        yield return new WaitForSecondsRealtime(0.45f);
        SetCountdownActive(false);
    }

    private void PrepareAttempt()
    {
        ClearNotes();
        BuildDefaultBeatmap();

        nextNoteIndex = 0;
        score = 0;
        combo = 0;
        maxCombo = 0;
        totalJudged = 0;
        earnedAccuracyPoints = 0;

        SetFeedback(
            "F/J = DON (Merah)    D/K = KA (Biru)",
            Color.white
        );

        UpdateHUD();
    }

    private void BuildDefaultBeatmap()
    {
        beatmap.Clear();

        float safeBpm = Mathf.Max(30f, songBpm);
        float beatLength = 60f / safeBpm;
        float eighthNoteLength = beatLength * 0.5f;
        float measureLength = beatLength * 4f;

        int measureCount = Mathf.Max(
            0,
            Mathf.CeilToInt(
                (SongDuration - beatmapStartTime) /
                measureLength
            )
        );

        for (
            int measureIndex = 0;
            measureIndex < measureCount;
            measureIndex++
        )
        {
            string pattern =
                DefaultPatterns[
                    measureIndex % DefaultPatterns.Length
                ];

            for (int step = 0; step < pattern.Length; step++)
            {
                char token = pattern[step];

                if (token != 'D' && token != 'K')
                {
                    continue;
                }

                float hitTime =
                    beatmapStartTime +
                    measureIndex * measureLength +
                    step * eighthNoteLength;

                if (hitTime >= SongDuration - 0.05f)
                {
                    continue;
                }

                beatmap.Add(
                    new BeatNoteData(
                        token == 'D'
                            ? TaikoNoteType.Don
                            : TaikoNoteType.Ka,
                        hitTime
                    )
                );
            }
        }
    }

    private void SpawnDueNotes()
    {
        float songTime = CurrentSongTime;

        while (
            nextNoteIndex < beatmap.Count &&
            beatmap[nextNoteIndex].hitTime - songTime <=
            approachTime
        )
        {
            SpawnNote(beatmap[nextNoteIndex]);
            nextNoteIndex++;
        }
    }

    private void SpawnNote(BeatNoteData noteData)
    {
        if (
            notePrefab == null ||
            trackParent == null ||
            hitMarker == null ||
            spawnMarker == null
        )
        {
            return;
        }

        TaikoNoteUI note = Instantiate(
            notePrefab,
            trackParent
        );

        note.gameObject.SetActive(true);

        Sprite customSprite =
            noteData.type == TaikoNoteType.Don
                ? donSprite
                : kaSprite;

        note.Initialize(
            this,
            noteData.type,
            noteData.hitTime,
            spawnMarker.anchoredPosition.x,
            hitMarker.anchoredPosition.x,
            approachTime,
            customSprite
        );

        activeNotes.Add(note);
    }

    private void HandleRhythmInput()
    {
        if (!TryGetRhythmInput(out TaikoNoteType inputType))
        {
            return;
        }

        TaikoNoteUI targetNote = FindHittableNote();

        if (targetNote == null)
        {
            combo = 0;

            SetFeedback(
                "TERLALU CEPAT / TIDAK ADA NOTE",
                new Color(1f, 0.65f, 0.25f)
            );

            onMiss?.Invoke();
            UpdateHUD();
            return;
        }

        if (targetNote.NoteType != inputType)
        {
            RegisterMiss(targetNote, "SALAH WARNA");
            return;
        }

        float timingDifference = Mathf.Abs(
            CurrentSongTime - targetNote.HitTime
        );

        if (timingDifference <= perfectWindow)
        {
            JudgeSuccessfulHit(
                targetNote,
                300,
                "PERFECT!",
                new Color(1f, 0.84f, 0.25f),
                onPerfectHit
            );
        }
        else if (timingDifference <= goodWindow)
        {
            JudgeSuccessfulHit(
                targetNote,
                150,
                "GOOD",
                new Color(0.40f, 1f, 0.45f),
                onGoodHit
            );
        }
        else
        {
            RegisterMiss(targetNote, "TERLAMBAT");
        }
    }

    private TaikoNoteUI FindHittableNote()
    {
        float songTime = CurrentSongTime;

        for (int i = 0; i < activeNotes.Count; i++)
        {
            TaikoNoteUI note = activeNotes[i];

            if (note == null || note.IsJudged)
            {
                continue;
            }

            float difference = songTime - note.HitTime;

            if (difference < -missWindow)
            {
                return null;
            }

            if (Mathf.Abs(difference) <= missWindow)
            {
                return note;
            }
        }

        return null;
    }

    private void JudgeSuccessfulHit(
        TaikoNoteUI note,
        int accuracyPoints,
        string message,
        Color messageColor,
        UnityEvent hitEvent
    )
    {
        if (note == null || note.IsJudged)
        {
            return;
        }

        note.MarkJudged();
        activeNotes.Remove(note);

        combo++;
        maxCombo = Mathf.Max(maxCombo, combo);
        totalJudged++;
        earnedAccuracyPoints += accuracyPoints;
        score += accuracyPoints + combo * 10;

        SetFeedback(message, messageColor);
        hitEvent?.Invoke();
        UpdateHUD();

        note.gameObject.SetActive(false);
        Destroy(note.gameObject);
    }

    public void RegisterMiss(TaikoNoteUI note)
    {
        RegisterMiss(note, "MISS");
    }

    private void RegisterMiss(
        TaikoNoteUI note,
        string message
    )
    {
        if (note == null || note.IsJudged)
        {
            return;
        }

        note.MarkJudged();
        activeNotes.Remove(note);

        combo = 0;
        totalJudged++;

        SetFeedback(
            message,
            new Color(1f, 0.30f, 0.30f)
        );

        onMiss?.Invoke();
        UpdateHUD();

        note.gameObject.SetActive(false);
        Destroy(note.gameObject);
    }

    private void FinalizeRemainingNotes()
    {
        while (activeNotes.Count > 0)
        {
            TaikoNoteUI note = activeNotes[0];

            if (note == null)
            {
                activeNotes.RemoveAt(0);
                continue;
            }

            RegisterMiss(note, "MISS");
        }

        while (nextNoteIndex < beatmap.Count)
        {
            totalJudged++;
            nextNoteIndex++;
        }
    }

    private void UpdateHUD()
    {
        if (scoreText != null)
        {
            scoreText.text = $"SCORE  {score:0000000}";
        }

        if (comboText != null)
        {
            comboText.text = combo > 0 ? $"{combo}x COMBO" : string.Empty;
        }

        if (accuracyText != null)
        {
            accuracyText.text = $"AKURASI  {Accuracy:0.0}%";
        }

        float currentTime =
            isSongRunning
                ? CurrentSongTime
                : 0f;

        if (songTimeText != null)
        {
            songTimeText.text =
                $"{currentTime:00.0} / {SongDuration:00.0}";
        }

        if (songProgressSlider != null)
        {
            songProgressSlider.minValue = 0f;
            songProgressSlider.maxValue = 1f;
            songProgressSlider.value =
                SongDuration > 0f
                    ? Mathf.Clamp01(currentTime / SongDuration)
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

    private void CompleteMinigame()
    {
        completed = true;
        isPlaying = false;
        isSongRunning = false;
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

        ClearNotes();
        ApplyCanvasState(false);
        RestoreControls();
        ApplyCompletionState();

        string resultMessage =
            $"{minigameDisplayName} selesai dengan " +
            $"akurasi {Accuracy:0.0}% dan max combo {maxCombo}.";

        if (rewardGranted)
        {
            resultMessage +=
                $" Mendapatkan {rewardItem.itemName} " +
                $"x{rewardAmount}.";
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }

        ShowNotification(resultMessage);

        if (ItemPickupPopup.Instance != null)
        {
            ItemPickupPopup.Instance.ShowPuzzleCompleted(
                minigameDisplayName,
                completionMessage +
                $"\n\nAkurasi: {Accuracy:0.0}%" +
                $"\nMax Combo: {maxCombo}",
                completionPopupIcon,
                rewardGranted ? rewardItem : null,
                rewardGranted ? rewardAmount : 0
            );
        }

        onMinigameCompleted?.Invoke();
    }

    private void ClearNotes()
    {
        for (int i = 0; i < activeNotes.Count; i++)
        {
            if (activeNotes[i] != null)
            {
                activeNotes[i].gameObject.SetActive(false);
                Destroy(activeNotes[i].gameObject);
            }
        }

        activeNotes.Clear();
    }

    private void ApplyCanvasState(bool open)
    {
        if (minigameCanvasGroup == null)
        {
            return;
        }

        minigameCanvasGroup.alpha = open ? 1f : 0f;
        minigameCanvasGroup.interactable = open;
        minigameCanvasGroup.blocksRaycasts = open;
    }

    private void SetCountdownActive(bool active)
    {
        if (countdownText != null)
        {
            countdownText.gameObject.SetActive(active);
        }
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

        PlayerWalk[] playerMovements =
            Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < playerMovements.Length; i++)
        {
            DisableBehaviour(playerMovements[i]);
        }

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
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

    private bool TryGetRhythmInput(out TaikoNoteType inputType)
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (
                Keyboard.current.fKey.wasPressedThisFrame ||
                Keyboard.current.jKey.wasPressedThisFrame
            )
            {
                inputType = TaikoNoteType.Don;
                return true;
            }

            if (
                Keyboard.current.dKey.wasPressedThisFrame ||
                Keyboard.current.kKey.wasPressedThisFrame
            )
            {
                inputType = TaikoNoteType.Ka;
                return true;
            }
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (
            Input.GetKeyDown(KeyCode.F) ||
            Input.GetKeyDown(KeyCode.J)
        )
        {
            inputType = TaikoNoteType.Don;
            return true;
        }

        if (
            Input.GetKeyDown(KeyCode.D) ||
            Input.GetKeyDown(KeyCode.K)
        )
        {
            inputType = TaikoNoteType.Ka;
            return true;
        }
#endif

        inputType = TaikoNoteType.Don;
        return false;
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

        return
            root != null &&
            root.CompareTag(playerTag);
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

    [ContextMenu("Reset Minigame Rhythm Ini")]
    public void ResetMinigameState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        completed = false;
        pendingStart = false;
        isPlaying = false;
        isSongRunning = false;

        if (musicSource != null)
        {
            musicSource.Stop();
        }

        ClearNotes();
        ApplyCanvasState(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

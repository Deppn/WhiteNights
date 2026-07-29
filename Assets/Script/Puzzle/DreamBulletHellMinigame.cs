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
public class DreamBulletHellMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    private sealed class BulletState
    {
        public Image image;
        public RectTransform rect;
        public Vector2 velocity;
        public float rotationSpeed;
        public float hitRadius;
    }

    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "DreamBulletHell_Scene1_OneLevel";

    [SerializeField]
    private string minigameDisplayName =
        "Ritual Hujan Mimpi";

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
        "Pemain berhasil bertahan dari seluruh hujan sihir.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Panel dan Arena")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [Tooltip(
        "Kotak tempat pemain dan proyektil bergerak. " +
        "Gunakan anchor serta pivot tengah."
    )]
    [SerializeField]
    private RectTransform arena;

    [Tooltip(
        "Child arena dengan stretch penuh. " +
        "Semua proyektil dibuat di sini."
    )]
    [SerializeField]
    private RectTransform bulletParent;

    [SerializeField]
    private Image playerIcon;

    [Tooltip("Titik asal pola kipas dan lingkaran.")]
    [SerializeField]
    private RectTransform spellEmitter;

    [Tooltip("Prefab UI Image berwarna putih.")]
    [SerializeField]
    private Image bulletPrefab;

    [Header("HUD")]
    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text phaseText;

    [SerializeField]
    private TMP_Text livesText;

    [SerializeField]
    private TMP_Text timerText;

    [SerializeField]
    private TMP_Text feedbackText;

    [SerializeField]
    private TMP_Text focusText;

    [SerializeField]
    private Slider timerSlider;

    [Header("Satu Level")]
    [Min(10f)]
    [SerializeField]
    private float levelDuration = 45f;

    [Tooltip("Pola kedua dimulai pada detik ini.")]
    [Min(1f)]
    [SerializeField]
    private float phaseTwoStart = 10f;

    [Tooltip("Pola ketiga dimulai pada detik ini.")]
    [Min(2f)]
    [SerializeField]
    private float phaseThreeStart = 21f;

    [Tooltip("Pola terakhir dimulai pada detik ini.")]
    [Min(3f)]
    [SerializeField]
    private float phaseFourStart = 33f;

    [Range(1, 9)]
    [SerializeField]
    private int startingLives = 3;

    [Range(1, 5)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float failedAttemptDelay = 2f;

    [Header("Gerakan Pemain")]
    [Min(20f)]
    [SerializeField]
    private float playerMoveSpeed = 470f;

    [Range(0.1f, 1f)]
    [SerializeField]
    private float focusSpeedMultiplier = 0.45f;

    [Min(1f)]
    [SerializeField]
    private float playerHitRadius = 12f;

    [Min(0.1f)]
    [SerializeField]
    private float playerInvulnerability = 1.15f;

    [Header("Proyektil")]
    [SerializeField]
    private Vector2 normalBulletSize =
        new Vector2(22f, 22f);

    [Min(1f)]
    [SerializeField]
    private float normalBulletHitRadius = 8f;

    [Min(50f)]
    [SerializeField]
    private float slowBulletSpeed = 235f;

    [Min(50f)]
    [SerializeField]
    private float fastBulletSpeed = 330f;

    [Range(5, 40)]
    [SerializeField]
    private int radialBulletCount = 18;

    [Range(5, 16)]
    [SerializeField]
    private int wallColumns = 11;

    [Min(0f)]
    [SerializeField]
    private float bulletCleanupPadding = 100f;

    [Header("Warna Pola")]
    [SerializeField]
    private Color rainColor =
        new Color(0.35f, 0.75f, 1f);

    [SerializeField]
    private Color aimedColor =
        new Color(1f, 0.35f, 0.55f);

    [SerializeField]
    private Color radialColor =
        new Color(0.75f, 0.4f, 1f);

    [SerializeField]
    private Color wallColor =
        new Color(1f, 0.78f, 0.25f);

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[E] Mulai Ritual Hujan Mimpi";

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
        "jika kamera masih menerima input."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Audio Opsional")]
    [SerializeField]
    private AudioSource soundSource;

    [SerializeField]
    private AudioClip phaseChangeClip;

    [SerializeField]
    private AudioClip playerHitClip;

    [SerializeField]
    private AudioClip victoryClip;

    [SerializeField]
    private AudioClip failedClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onPhaseChanged;

    [SerializeField]
    private UnityEvent onPlayerHit;

    [SerializeField]
    private UnityEvent onAttemptFailed;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<BulletState> bullets =
        new List<BulletState>();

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
    private bool promptContactActive;
    private bool focusHeld;

    private int lives;
    private int currentPhase;
    private int phaseAttackCounter;
    private float elapsedTime;
    private float nextPrimaryAttackTime;
    private float nextSecondaryAttackTime;
    private float radialAngleOffset;
    private float playerInvulnerableUntil;
    private float lastPlayerContactTime = -1f;
    private Color playerBaseColor = Color.white;

    private Coroutine minigameCoroutine;
    private CursorLockMode previousCursorLockMode;
    private bool previousCursorVisible;

    public bool IsCompleted => completed;
    public bool IsPlaying => isPlaying;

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

        if (playerIcon != null)
        {
            playerBaseColor = playerIcon.color;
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

        if (!InteractPressedThisFrame())
        {
            return;
        }

        if (requiredStartItem == null)
        {
            if (!HasRequiredReferences())
            {
                ShowNotification(
                    "Referensi UI Dream Bullet Hell belum lengkap."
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

        pendingStart = false;
        gameplayActive = false;
        ClearBullets();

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
            return "Ritual Hujan Mimpi sudah selesai.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan E untuk memulai Ritual Hujan Mimpi.";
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
                "untuk memulai ritual.";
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
            resultMessage = "Minigame ini sudah selesai.";
            return false;
        }

        if (isPlaying || pendingStart)
        {
            resultMessage = "Minigame sedang berjalan.";
            return false;
        }

        if (!HasRequiredReferences())
        {
            resultMessage =
                "Referensi UI Dream Bullet Hell belum lengkap.";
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
                "untuk memulai ritual ini.";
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
            "Ritual segera dimulai.";
        return true;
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
            arena != null &&
            bulletParent != null &&
            playerIcon != null &&
            bulletPrefab != null;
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

            SetFeedback(
                "WASD bergerak — tahan SHIFT untuk fokus",
                Color.white
            );

            while (!attemptFinished)
            {
                yield return null;
            }

            gameplayActive = false;
            levelCleared = attemptWon;

            if (!levelCleared)
            {
                PlaySfx(failedClip);
                onAttemptFailed?.Invoke();

                SetFeedback(
                    "RITUAL GAGAL — MENCOBA KEMBALI",
                    new Color(1f, 0.35f, 0.35f)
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
            countdownText.text = "MULAI!";
        }

        yield return new WaitForSecondsRealtime(0.45f);
        SetCountdownActive(false);
    }

    private void PrepareAttempt()
    {
        ClearBullets();
        Canvas.ForceUpdateCanvases();

        lives = Mathf.Max(1, startingLives);
        elapsedTime = 0f;
        currentPhase = 0;
        phaseAttackCounter = 0;
        radialAngleOffset = 0f;
        nextPrimaryAttackTime = 0.5f;
        nextSecondaryAttackTime = 1f;
        playerInvulnerableUntil = 0f;

        PositionPlayerAtStart();

        if (playerIcon != null)
        {
            playerIcon.color = playerBaseColor;
            playerIcon.gameObject.SetActive(true);
        }

        ChangePhase(1);
        UpdateHUD();
    }

    private void PositionPlayerAtStart()
    {
        if (playerIcon == null)
        {
            return;
        }

        playerIcon.rectTransform.anchoredPosition =
            new Vector2(0f, -arena.rect.height * 0.22f);
    }

    private void RunGameplayFrame(float deltaTime)
    {
        if (attemptFinished)
        {
            return;
        }

        elapsedTime += deltaTime;

        if (elapsedTime >= levelDuration)
        {
            FinishAttempt(true);
            return;
        }

        int requiredPhase = GetPhaseForTime(elapsedTime);

        if (requiredPhase != currentPhase)
        {
            ChangePhase(requiredPhase);
        }

        UpdatePlayer(deltaTime);
        RunCurrentPattern();
        UpdateBullets(deltaTime);
        UpdatePlayerBlink();
        UpdateHUD();
    }

    private int GetPhaseForTime(float time)
    {
        if (time >= phaseFourStart)
        {
            return 4;
        }

        if (time >= phaseThreeStart)
        {
            return 3;
        }

        if (time >= phaseTwoStart)
        {
            return 2;
        }

        return 1;
    }

    private void ChangePhase(int phase)
    {
        currentPhase = Mathf.Clamp(phase, 1, 4);
        phaseAttackCounter = 0;
        nextPrimaryAttackTime = elapsedTime + 0.55f;
        nextSecondaryAttackTime = elapsedTime + 1.1f;
        ClearBullets();

        PlaySfx(phaseChangeClip);
        onPhaseChanged?.Invoke();

        if (phaseText != null)
        {
            phaseText.text =
                $"POLA {currentPhase} / 4 — " +
                GetPhaseName(currentPhase);
        }
    }

    private static string GetPhaseName(int phase)
    {
        switch (phase)
        {
            case 1:
                return "HUJAN EMBUN";
            case 2:
                return "KIPAS PEMBURU";
            case 3:
                return "LINGKARAN RUNE";
            default:
                return "DINDING CAHAYA";
        }
    }

    private void UpdatePlayer(float deltaTime)
    {
        Vector2 input = ReadMovementInput();
        focusHeld = IsFocusHeld();

        float speed =
            playerMoveSpeed *
            (focusHeld ? focusSpeedMultiplier : 1f);

        RectTransform playerRect = playerIcon.rectTransform;
        Vector2 position =
            playerRect.anchoredPosition +
            input * speed * deltaTime;

        float halfWidth = playerRect.rect.width * 0.5f;
        float halfHeight = playerRect.rect.height * 0.5f;
        float limitX =
            Mathf.Max(0f, arena.rect.width * 0.5f - halfWidth);
        float limitY =
            Mathf.Max(0f, arena.rect.height * 0.5f - halfHeight);

        position.x = Mathf.Clamp(position.x, -limitX, limitX);
        position.y = Mathf.Clamp(position.y, -limitY, limitY);
        playerRect.anchoredPosition = position;

        if (focusText != null)
        {
            focusText.text = focusHeld ? "FOCUS" : string.Empty;
        }
    }

    private void RunCurrentPattern()
    {
        if (elapsedTime >= nextPrimaryAttackTime)
        {
            switch (currentPhase)
            {
                case 1:
                    SpawnRainBullet();
                    nextPrimaryAttackTime = elapsedTime + 0.24f;
                    break;

                case 2:
                    SpawnAimedFan();
                    nextPrimaryAttackTime = elapsedTime + 0.82f;
                    break;

                case 3:
                    SpawnRadialRing();
                    nextPrimaryAttackTime = elapsedTime + 1.05f;
                    break;

                default:
                    if (phaseAttackCounter % 2 == 0)
                    {
                        SpawnWallWithGap();
                    }
                    else
                    {
                        SpawnAimedFan();
                    }

                    phaseAttackCounter++;
                    nextPrimaryAttackTime = elapsedTime + 0.82f;
                    break;
            }
        }

        if (
            currentPhase >= 3 &&
            elapsedTime >= nextSecondaryAttackTime
        )
        {
            SpawnRainBullet();
            nextSecondaryAttackTime = elapsedTime + 0.48f;
        }
    }

    private void SpawnRainBullet()
    {
        float halfWidth = arena.rect.width * 0.5f;
        float x = Random.Range(-halfWidth + 18f, halfWidth - 18f);
        float y = arena.rect.height * 0.5f + 25f;

        Vector2 velocity = new Vector2(
            Random.Range(-35f, 35f),
            -slowBulletSpeed
        );

        CreateBullet(
            new Vector2(x, y),
            velocity,
            rainColor,
            normalBulletSize,
            normalBulletHitRadius,
            Random.Range(-120f, 120f)
        );
    }

    private void SpawnAimedFan()
    {
        Vector2 origin = GetEmitterPosition();
        Vector2 target = playerIcon.rectTransform.anchoredPosition;
        Vector2 baseDirection = (target - origin).normalized;

        const int fanCount = 5;

        for (int index = 0; index < fanCount; index++)
        {
            float normalized =
                fanCount <= 1
                    ? 0f
                    : (float)index / (fanCount - 1);

            float angle = Mathf.Lerp(-27f, 27f, normalized);
            Vector2 direction = RotateVector(baseDirection, angle);

            CreateBullet(
                origin,
                direction * fastBulletSpeed,
                aimedColor,
                normalBulletSize,
                normalBulletHitRadius,
                angle * 2f
            );
        }
    }

    private void SpawnRadialRing()
    {
        Vector2 origin = GetEmitterPosition();
        int count = Mathf.Max(5, radialBulletCount);

        for (int index = 0; index < count; index++)
        {
            float angle =
                radialAngleOffset +
                360f * index / count;

            Vector2 direction = new Vector2(
                Mathf.Cos(angle * Mathf.Deg2Rad),
                Mathf.Sin(angle * Mathf.Deg2Rad)
            );

            CreateBullet(
                origin,
                direction * slowBulletSpeed,
                radialColor,
                normalBulletSize,
                normalBulletHitRadius,
                80f
            );
        }

        radialAngleOffset += 13f;
    }

    private void SpawnWallWithGap()
    {
        int columns = Mathf.Max(5, wallColumns);
        int gapIndex = Random.Range(1, columns - 1);
        float halfWidth = arena.rect.width * 0.5f;
        float usableWidth = arena.rect.width - 35f;
        float spacing = usableWidth / (columns - 1);
        float startX = -halfWidth + 17.5f;
        float y = arena.rect.height * 0.5f + 25f;

        for (int index = 0; index < columns; index++)
        {
            if (
                index == gapIndex ||
                index == gapIndex + 1
            )
            {
                continue;
            }

            CreateBullet(
                new Vector2(startX + index * spacing, y),
                Vector2.down * fastBulletSpeed,
                wallColor,
                new Vector2(28f, 28f),
                normalBulletHitRadius + 1f,
                0f
            );
        }
    }

    private Vector2 GetEmitterPosition()
    {
        if (spellEmitter != null)
        {
            return spellEmitter.anchoredPosition;
        }

        return new Vector2(
            0f,
            arena.rect.height * 0.5f - 55f
        );
    }

    private static Vector2 RotateVector(
        Vector2 vector,
        float degrees
    )
    {
        float radians = degrees * Mathf.Deg2Rad;
        float cosine = Mathf.Cos(radians);
        float sine = Mathf.Sin(radians);

        return new Vector2(
            vector.x * cosine - vector.y * sine,
            vector.x * sine + vector.y * cosine
        );
    }

    private void CreateBullet(
        Vector2 position,
        Vector2 velocity,
        Color color,
        Vector2 size,
        float hitRadius,
        float rotationSpeed
    )
    {
        Image bulletImage = Instantiate(
            bulletPrefab,
            bulletParent
        );

        bulletImage.gameObject.SetActive(true);
        bulletImage.color = color;
        bulletImage.raycastTarget = false;

        RectTransform bulletRect = bulletImage.rectTransform;
        bulletRect.sizeDelta = size;
        bulletRect.anchoredPosition = position;

        bullets.Add(
            new BulletState
            {
                image = bulletImage,
                rect = bulletRect,
                velocity = velocity,
                rotationSpeed = rotationSpeed,
                hitRadius = Mathf.Max(1f, hitRadius)
            }
        );
    }

    private void UpdateBullets(float deltaTime)
    {
        float limitX =
            arena.rect.width * 0.5f + bulletCleanupPadding;
        float limitY =
            arena.rect.height * 0.5f + bulletCleanupPadding;
        Vector2 playerPosition =
            playerIcon.rectTransform.anchoredPosition;

        for (int index = bullets.Count - 1; index >= 0; index--)
        {
            BulletState bullet = bullets[index];

            if (bullet == null || bullet.rect == null)
            {
                bullets.RemoveAt(index);
                continue;
            }

            bullet.rect.anchoredPosition +=
                bullet.velocity * deltaTime;

            if (!Mathf.Approximately(bullet.rotationSpeed, 0f))
            {
                bullet.rect.Rotate(
                    0f,
                    0f,
                    bullet.rotationSpeed * deltaTime
                );
            }

            Vector2 position = bullet.rect.anchoredPosition;

            if (
                Mathf.Abs(position.x) > limitX ||
                Mathf.Abs(position.y) > limitY
            )
            {
                RemoveBulletAt(index);
                continue;
            }

            if (Time.unscaledTime < playerInvulnerableUntil)
            {
                continue;
            }

            float collisionDistance =
                playerHitRadius + bullet.hitRadius;

            if (
                (position - playerPosition).sqrMagnitude <=
                collisionDistance * collisionDistance
            )
            {
                RemoveBulletAt(index);
                DamagePlayer();
                return;
            }
        }
    }

    private void DamagePlayer()
    {
        if (Time.unscaledTime < playerInvulnerableUntil)
        {
            return;
        }

        lives--;
        PlaySfx(playerHitClip);
        onPlayerHit?.Invoke();

        if (lives <= 0)
        {
            FinishAttempt(false);
            return;
        }

        playerInvulnerableUntil =
            Time.unscaledTime + playerInvulnerability;
        ClearBullets();
        PositionPlayerAtStart();
    }

    private void UpdatePlayerBlink()
    {
        if (Time.unscaledTime >= playerInvulnerableUntil)
        {
            playerIcon.color = playerBaseColor;
            return;
        }

        Color blinkColor = playerBaseColor;
        blinkColor.a =
            Mathf.PingPong(Time.unscaledTime * 9f, 1f) > 0.5f
                ? 1f
                : 0.25f;
        playerIcon.color = blinkColor;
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
        ClearBullets();

        if (won)
        {
            SetFeedback(
                "RITUAL SELESAI!",
                new Color(0.45f, 1f, 0.55f)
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
         * Semua kontrol minigame harus dipulihkan sebelum event cutscene
         * dipanggil. Jika event dipanggil lebih dahulu, Cutscene Director
         * dapat menyimpan PlayerWalk dalam keadaan OFF, lalu memulihkannya
         * menjadi OFF lagi setelah dialog selesai.
         */
        ClearBullets();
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
                    $" Hadiah: {rewardItem.itemName} " +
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
         * Panggil event paling akhir. StoryCutsceneDirector akan melihat
         * popup sedang terbuka, menunggunya ditutup, lalu memulai cutscene.
         */
        onMinigameCompleted?.Invoke();
    }

    private void RemoveBulletAt(int index)
    {
        if (index < 0 || index >= bullets.Count)
        {
            return;
        }

        BulletState bullet = bullets[index];
        bullets.RemoveAt(index);

        if (bullet != null && bullet.image != null)
        {
            Destroy(bullet.image.gameObject);
        }
    }

    private void ClearBullets()
    {
        for (int index = bullets.Count - 1; index >= 0; index--)
        {
            if (
                bullets[index] != null &&
                bullets[index].image != null
            )
            {
                Destroy(bullets[index].image.gameObject);
            }
        }

        bullets.Clear();
    }

    private void UpdateHUD()
    {
        float remaining =
            Mathf.Max(0f, levelDuration - elapsedTime);

        if (livesText != null)
        {
            livesText.text = $"NYAWA  {Mathf.Max(0, lives)}";
        }

        if (timerText != null)
        {
            timerText.text = $"WAKTU  {remaining:00.0}";
        }

        if (timerSlider != null)
        {
            timerSlider.minValue = 0f;
            timerSlider.maxValue = 1f;
            timerSlider.value =
                levelDuration > 0f
                    ? Mathf.Clamp01(remaining / levelDuration)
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
            Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Exclude,
                FindObjectsSortMode.None
            );

        for (int index = 0; index < movements.Length; index++)
        {
            DisableBehaviour(movements[index]);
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

    private void PlaySfx(AudioClip clip)
    {
        if (soundSource != null && clip != null)
        {
            soundSource.PlayOneShot(clip);
        }
    }

    private Vector2 ReadMovementInput()
    {
        Vector2 input = Vector2.zero;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (
                Keyboard.current.aKey.isPressed ||
                Keyboard.current.leftArrowKey.isPressed
            )
            {
                input.x -= 1f;
            }

            if (
                Keyboard.current.dKey.isPressed ||
                Keyboard.current.rightArrowKey.isPressed
            )
            {
                input.x += 1f;
            }

            if (
                Keyboard.current.wKey.isPressed ||
                Keyboard.current.upArrowKey.isPressed
            )
            {
                input.y += 1f;
            }

            if (
                Keyboard.current.sKey.isPressed ||
                Keyboard.current.downArrowKey.isPressed
            )
            {
                input.y -= 1f;
            }

            return Vector2.ClampMagnitude(input, 1f);
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        input = new Vector2(
            Input.GetAxisRaw("Horizontal"),
            Input.GetAxisRaw("Vertical")
        );
#endif

        return Vector2.ClampMagnitude(input, 1f);
    }

    private bool IsFocusHeld()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            return
                Keyboard.current.leftShiftKey.isPressed ||
                Keyboard.current.rightShiftKey.isPressed;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return
            Input.GetKey(KeyCode.LeftShift) ||
            Input.GetKey(KeyCode.RightShift);
#else
        return false;
#endif
    }

    private bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.eKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.E))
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
        ClearBullets();

        ApplyMinigameCanvas(false);
        ApplyCompletionState();
    }
}

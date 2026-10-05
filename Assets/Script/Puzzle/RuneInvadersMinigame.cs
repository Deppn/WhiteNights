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
public class RuneInvadersMinigame :
    MonoBehaviour,
    IInventoryUseTarget
{
    private sealed class EnemyState
    {
        public Image image;
        public RectTransform rect;
    }

    private sealed class ProjectileState
    {
        public Image image;
        public RectTransform rect;
        public bool hostile;
        public float speed;
    }

    [Header("Identitas Minigame")]
    [Tooltip("Harus unik untuk setiap minigame.")]
    [SerializeField]
    private string minigameId =
        "RuneInvaders_Scene1_OneLevel";

    [SerializeField]
    private string minigameDisplayName =
        "Rune Invaders";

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
        "Seluruh makhluk mimpi berhasil dipukul mundur.";

    [SerializeField]
    private Sprite completionPopupIcon;

    [Header("Panel dan Area Permainan")]
    [SerializeField]
    private CanvasGroup minigameCanvasGroup;

    [Tooltip(
        "Area persegi tempat seluruh UI gameplay berada. " +
        "Gunakan anchor tengah dan pivot 0.5, 0.5."
    )]
    [SerializeField]
    private RectTransform gameArea;

    [SerializeField]
    private RectTransform enemyParent;

    [SerializeField]
    private RectTransform projectileParent;

    [SerializeField]
    private Image playerShip;

    [Tooltip("Prefab UI Image untuk satu musuh.")]
    [SerializeField]
    private Image enemyPrefab;

    [Tooltip("Prefab UI Image untuk peluru pemain dan musuh.")]
    [SerializeField]
    private Image projectilePrefab;

    [Tooltip("Garis batas bawah musuh. Opsional.")]
    [SerializeField]
    private RectTransform dangerLine;

    [Header("HUD")]
    [SerializeField]
    private TMP_Text countdownText;

    [SerializeField]
    private TMP_Text scoreText;

    [SerializeField]
    private TMP_Text livesText;

    [SerializeField]
    private TMP_Text enemyCountText;

    [SerializeField]
    private TMP_Text feedbackText;

    [Header("Formasi Musuh - Satu Level")]
    [Range(1, 6)]
    [SerializeField]
    private int enemyRows = 3;

    [Range(1, 12)]
    [SerializeField]
    private int enemyColumns = 8;

    [SerializeField]
    private Vector2 enemySpacing = new Vector2(105f, 70f);

    [Min(0f)]
    [SerializeField]
    private float enemyTopPadding = 85f;

    [Min(10f)]
    [SerializeField]
    private float enemyMoveSpeed = 75f;

    [Min(1f)]
    [SerializeField]
    private float enemyDropDistance = 35f;

    [Range(0f, 3f)]
    [SerializeField]
    private float lowEnemySpeedBonus = 1.2f;

    [SerializeField]
    private Color[] enemyRowColors =
    {
        new Color(0.75f, 0.45f, 1f),
        new Color(0.35f, 0.85f, 1f),
        new Color(0.4f, 1f, 0.55f)
    };

    [SerializeField]
    private Sprite[] enemyRowSprites;

    [Header("Pemain")]
    [Range(1, 9)]
    [SerializeField]
    private int startingLives = 3;

    [Min(10f)]
    [SerializeField]
    private float playerMoveSpeed = 560f;

    [Min(0f)]
    [SerializeField]
    private float playerBottomPadding = 55f;

    [Min(0.05f)]
    [SerializeField]
    private float playerShotCooldown = 0.28f;

    [Min(0.1f)]
    [SerializeField]
    private float playerInvulnerability = 1.1f;

    [Header("Peluru")]
    [Min(50f)]
    [SerializeField]
    private float playerProjectileSpeed = 690f;

    [Min(50f)]
    [SerializeField]
    private float enemyProjectileSpeed = 330f;

    [SerializeField]
    private Vector2 playerProjectileSize =
        new Vector2(12f, 34f);

    [SerializeField]
    private Vector2 enemyProjectileSize =
        new Vector2(14f, 30f);

    [SerializeField]
    private Color playerProjectileColor =
        new Color(1f, 0.85f, 0.25f);

    [SerializeField]
    private Color enemyProjectileColor =
        new Color(1f, 0.25f, 0.45f);

    [Min(0.1f)]
    [SerializeField]
    private float enemyFireIntervalMin = 0.65f;

    [Min(0.1f)]
    [SerializeField]
    private float enemyFireIntervalMax = 1.15f;

    [Range(1, 10)]
    [SerializeField]
    private int maximumEnemyProjectiles = 4;

    [Header("Alur")]
    [Range(1, 5)]
    [SerializeField]
    private int countdownFrom = 3;

    [Min(0f)]
    [SerializeField]
    private float failedAttemptDelay = 2f;

    [Header("Trigger Dunia")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string interactionPrompt =
        "[F] Mainkan Rune Invaders";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    [Header("Kontrol yang Dimatikan Saat Bermain")]
    [Tooltip(
        "Masukkan script kamera bila perlu. " +
        "PlayerWalk dicari otomatis."
    )]
    [SerializeField]
    private MonoBehaviour[] disableWhilePlaying;

    [Header("Audio Opsional")]
    [SerializeField]
    private AudioSource soundSource;

    [SerializeField]
    private AudioClip playerShootClip;

    [SerializeField]
    private AudioClip enemyDestroyedClip;

    [SerializeField]
    private AudioClip playerHitClip;

    [SerializeField]
    private AudioClip victoryClip;

    [SerializeField]
    private AudioClip failedClip;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onPlayerShoot;

    [SerializeField]
    private UnityEvent onEnemyDestroyed;

    [SerializeField]
    private UnityEvent onPlayerHit;

    [SerializeField]
    private UnityEvent onAttemptFailed;

    [SerializeField]
    private UnityEvent onMinigameCompleted;

    private readonly List<EnemyState> enemies =
        new List<EnemyState>();

    private readonly List<ProjectileState> projectiles =
        new List<ProjectileState>();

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

    private int score;
    private int lives;
    private int startingEnemyCount;
    private float formationDirection = 1f;
    private float nextPlayerShotTime;
    private float nextEnemyShotTime;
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

        if (playerShip != null)
        {
            playerBaseColor = playerShip.color;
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
            if (!HasRequiredSceneReferences())
            {
                ShowNotification(
                    "Referensi UI Rune Invaders belum lengkap."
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
        ClearRuntimeObjects();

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
            return "Minigame Rune Invaders sudah selesai.";
        }

        if (requiredStartItem == null)
        {
            return "Tekan F untuk memulai Rune Invaders.";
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
                "untuk memulai Rune Invaders.";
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

        if (!HasRequiredSceneReferences())
        {
            resultMessage =
                "Referensi UI Rune Invaders belum lengkap.";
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
                "untuk memulai minigame ini.";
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
            "Rune Invaders segera dimulai.";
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

    private bool HasRequiredSceneReferences()
    {
        return
            minigameCanvasGroup != null &&
            gameArea != null &&
            enemyParent != null &&
            projectileParent != null &&
            playerShip != null &&
            enemyPrefab != null &&
            projectilePrefab != null;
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
                "A/D atau panah untuk bergerak — SPACE untuk menembak",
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
                    "PERTAHANAN RUNTUH — LEVEL DIULANG",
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
        ClearRuntimeObjects();
        Canvas.ForceUpdateCanvases();

        score = 0;
        lives = Mathf.Max(1, startingLives);
        formationDirection = 1f;
        nextPlayerShotTime = 0f;
        nextEnemyShotTime =
            Time.unscaledTime + GetEnemyFireDelay();
        playerInvulnerableUntil = 0f;

        PositionPlayerAtStart();
        CreateEnemyFormation();
        startingEnemyCount = enemies.Count;

        if (playerShip != null)
        {
            playerShip.color = playerBaseColor;
            playerShip.gameObject.SetActive(true);
        }

        UpdateHUD();
        SetFeedback(
            "Bersiap mempertahankan gerbang rune.",
            Color.white
        );
    }

    private void PositionPlayerAtStart()
    {
        if (playerShip == null || gameArea == null)
        {
            return;
        }

        RectTransform playerRect = playerShip.rectTransform;
        float halfHeight = playerRect.rect.height * 0.5f;
        float y =
            -gameArea.rect.height * 0.5f +
            playerBottomPadding +
            halfHeight;

        playerRect.anchoredPosition = new Vector2(0f, y);
    }

    private void CreateEnemyFormation()
    {
        int rows = Mathf.Max(1, enemyRows);
        int columns = Mathf.Max(1, enemyColumns);
        float width = (columns - 1) * enemySpacing.x;
        float startX = -width * 0.5f;
        float topY =
            gameArea.rect.height * 0.5f -
            enemyTopPadding;

        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                Image enemyImage = Instantiate(
                    enemyPrefab,
                    enemyParent
                );

                enemyImage.gameObject.SetActive(true);
                RectTransform enemyRect = enemyImage.rectTransform;
                enemyRect.anchoredPosition = new Vector2(
                    startX + column * enemySpacing.x,
                    topY - row * enemySpacing.y
                );

                if (
                    enemyRowColors != null &&
                    enemyRowColors.Length > 0
                )
                {
                    enemyImage.color =
                        enemyRowColors[
                            row % enemyRowColors.Length
                        ];
                }

                if (
                    enemyRowSprites != null &&
                    enemyRowSprites.Length > 0
                )
                {
                    Sprite rowSprite =
                        enemyRowSprites[
                            row % enemyRowSprites.Length
                        ];

                    if (rowSprite != null)
                    {
                        enemyImage.sprite = rowSprite;
                    }
                }

                enemies.Add(
                    new EnemyState
                    {
                        image = enemyImage,
                        rect = enemyRect
                    }
                );
            }
        }
    }

    private void RunGameplayFrame(float deltaTime)
    {
        if (
            attemptFinished ||
            playerShip == null ||
            gameArea == null
        )
        {
            return;
        }

        UpdatePlayer(deltaTime);
        UpdateEnemyFormation(deltaTime);
        TryEnemyFire();
        UpdateProjectiles(deltaTime);
        UpdatePlayerBlink();
        UpdateHUD();

        if (enemies.Count == 0)
        {
            FinishAttempt(true);
        }
    }

    private void UpdatePlayer(float deltaTime)
    {
        RectTransform playerRect = playerShip.rectTransform;
        Vector2 position = playerRect.anchoredPosition;
        position.x +=
            ReadHorizontalInput() *
            playerMoveSpeed *
            deltaTime;

        float halfWidth = playerRect.rect.width * 0.5f;
        float horizontalLimit =
            Mathf.Max(
                0f,
                gameArea.rect.width * 0.5f - halfWidth
            );

        position.x = Mathf.Clamp(
            position.x,
            -horizontalLimit,
            horizontalLimit
        );
        playerRect.anchoredPosition = position;

        if (
            FirePressedThisFrame() &&
            Time.unscaledTime >= nextPlayerShotTime
        )
        {
            SpawnPlayerProjectile();
            nextPlayerShotTime =
                Time.unscaledTime + playerShotCooldown;
        }
    }

    private void SpawnPlayerProjectile()
    {
        RectTransform playerRect = playerShip.rectTransform;
        Vector2 spawnPosition =
            playerRect.anchoredPosition +
            Vector2.up * (playerRect.rect.height * 0.5f + 10f);

        CreateProjectile(
            spawnPosition,
            false,
            playerProjectileSpeed,
            playerProjectileSize,
            playerProjectileColor
        );

        PlaySfx(playerShootClip);
        onPlayerShoot?.Invoke();
    }

    private void UpdateEnemyFormation(float deltaTime)
    {
        if (enemies.Count == 0)
        {
            return;
        }

        float remainingRatio =
            startingEnemyCount > 0
                ? (float)enemies.Count / startingEnemyCount
                : 0f;

        float speedMultiplier =
            1f + (1f - remainingRatio) * lowEnemySpeedBonus;

        float moveAmount =
            formationDirection *
            enemyMoveSpeed *
            speedMultiplier *
            deltaTime;

        GetFormationHorizontalBounds(
            out float left,
            out float right
        );

        float areaHalfWidth = gameArea.rect.width * 0.5f;
        bool touchesEdge =
            left + moveAmount <= -areaHalfWidth ||
            right + moveAmount >= areaHalfWidth;

        if (touchesEdge)
        {
            formationDirection *= -1f;

            for (int i = 0; i < enemies.Count; i++)
            {
                RectTransform rect = enemies[i].rect;
                rect.anchoredPosition +=
                    Vector2.down * enemyDropDistance;
            }

            if (HasFormationReachedDangerLine())
            {
                FinishAttempt(false);
            }

            return;
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            enemies[i].rect.anchoredPosition +=
                Vector2.right * moveAmount;
        }
    }

    private void GetFormationHorizontalBounds(
        out float left,
        out float right
    )
    {
        left = float.PositiveInfinity;
        right = float.NegativeInfinity;

        for (int i = 0; i < enemies.Count; i++)
        {
            RectTransform rect = enemies[i].rect;
            float halfWidth = rect.rect.width * 0.5f;
            float x = rect.anchoredPosition.x;
            left = Mathf.Min(left, x - halfWidth);
            right = Mathf.Max(right, x + halfWidth);
        }
    }

    private bool HasFormationReachedDangerLine()
    {
        float dangerY =
            dangerLine != null
                ? dangerLine.anchoredPosition.y
                : playerShip.rectTransform.anchoredPosition.y +
                    playerShip.rectTransform.rect.height;

        for (int i = 0; i < enemies.Count; i++)
        {
            RectTransform rect = enemies[i].rect;
            float enemyBottom =
                rect.anchoredPosition.y -
                rect.rect.height * 0.5f;

            if (enemyBottom <= dangerY)
            {
                return true;
            }
        }

        return false;
    }

    private void TryEnemyFire()
    {
        if (
            enemies.Count == 0 ||
            Time.unscaledTime < nextEnemyShotTime ||
            CountEnemyProjectiles() >= maximumEnemyProjectiles
        )
        {
            return;
        }

        EnemyState shooter =
            enemies[Random.Range(0, enemies.Count)];

        Vector2 spawnPosition =
            shooter.rect.anchoredPosition +
            Vector2.down *
            (shooter.rect.rect.height * 0.5f + 8f);

        CreateProjectile(
            spawnPosition,
            true,
            -enemyProjectileSpeed,
            enemyProjectileSize,
            enemyProjectileColor
        );

        nextEnemyShotTime =
            Time.unscaledTime + GetEnemyFireDelay();
    }

    private float GetEnemyFireDelay()
    {
        float minimum = Mathf.Max(0.1f, enemyFireIntervalMin);
        float maximum = Mathf.Max(minimum, enemyFireIntervalMax);
        return Random.Range(minimum, maximum);
    }

    private int CountEnemyProjectiles()
    {
        int count = 0;

        for (int i = 0; i < projectiles.Count; i++)
        {
            if (projectiles[i].hostile)
            {
                count++;
            }
        }

        return count;
    }

    private void CreateProjectile(
        Vector2 position,
        bool hostile,
        float speed,
        Vector2 size,
        Color color
    )
    {
        Image projectileImage = Instantiate(
            projectilePrefab,
            projectileParent
        );

        projectileImage.gameObject.SetActive(true);
        projectileImage.color = color;

        RectTransform rect = projectileImage.rectTransform;
        rect.sizeDelta = size;
        rect.anchoredPosition = position;

        projectiles.Add(
            new ProjectileState
            {
                image = projectileImage,
                rect = rect,
                hostile = hostile,
                speed = speed
            }
        );
    }

    private void UpdateProjectiles(float deltaTime)
    {
        float verticalLimit = gameArea.rect.height * 0.5f + 80f;

        for (int index = projectiles.Count - 1; index >= 0; index--)
        {
            ProjectileState projectile = projectiles[index];

            if (
                projectile == null ||
                projectile.rect == null
            )
            {
                projectiles.RemoveAt(index);
                continue;
            }

            projectile.rect.anchoredPosition +=
                Vector2.up * projectile.speed * deltaTime;

            if (
                Mathf.Abs(projectile.rect.anchoredPosition.y) >
                verticalLimit
            )
            {
                RemoveProjectileAt(index);
                continue;
            }

            if (projectile.hostile)
            {
                if (
                    Time.unscaledTime >= playerInvulnerableUntil &&
                    RectsOverlap(
                        projectile.rect,
                        playerShip.rectTransform
                    )
                )
                {
                    RemoveProjectileAt(index);
                    DamagePlayer();
                }

                continue;
            }

            for (int enemyIndex = enemies.Count - 1;
                enemyIndex >= 0;
                enemyIndex--)
            {
                if (
                    !RectsOverlap(
                        projectile.rect,
                        enemies[enemyIndex].rect
                    )
                )
                {
                    continue;
                }

                DestroyEnemyAt(enemyIndex);
                RemoveProjectileAt(index);
                break;
            }
        }
    }

    private static bool RectsOverlap(
        RectTransform first,
        RectTransform second
    )
    {
        if (first == null || second == null)
        {
            return false;
        }

        Vector2 difference =
            first.anchoredPosition - second.anchoredPosition;

        float maximumX =
            (first.rect.width + second.rect.width) * 0.5f;
        float maximumY =
            (first.rect.height + second.rect.height) * 0.5f;

        return
            Mathf.Abs(difference.x) <= maximumX &&
            Mathf.Abs(difference.y) <= maximumY;
    }

    private void DestroyEnemyAt(int index)
    {
        if (index < 0 || index >= enemies.Count)
        {
            return;
        }

        EnemyState enemy = enemies[index];
        enemies.RemoveAt(index);

        if (enemy != null && enemy.image != null)
        {
            Destroy(enemy.image.gameObject);
        }

        score += 100;
        PlaySfx(enemyDestroyedClip);
        onEnemyDestroyed?.Invoke();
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
        PositionPlayerAtStart();
        RemoveAllEnemyProjectiles();
    }

    private void UpdatePlayerBlink()
    {
        if (playerShip == null)
        {
            return;
        }

        if (Time.unscaledTime >= playerInvulnerableUntil)
        {
            playerShip.color = playerBaseColor;
            return;
        }

        Color blinkingColor = playerBaseColor;
        blinkingColor.a =
            Mathf.PingPong(Time.unscaledTime * 9f, 1f) > 0.5f
                ? 1f
                : 0.25f;
        playerShip.color = blinkingColor;
    }

    private void RemoveAllEnemyProjectiles()
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            if (projectiles[i].hostile)
            {
                RemoveProjectileAt(i);
            }
        }
    }

    private void RemoveProjectileAt(int index)
    {
        if (index < 0 || index >= projectiles.Count)
        {
            return;
        }

        ProjectileState projectile = projectiles[index];
        projectiles.RemoveAt(index);

        if (projectile != null && projectile.image != null)
        {
            Destroy(projectile.image.gameObject);
        }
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

        if (won)
        {
            SetFeedback(
                "LEVEL SELESAI!",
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

        ClearRuntimeObjects();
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
         * Event cerita dipanggil paling akhir. Dengan urutan ini, panel
         * Rune Invaders sudah ditutup dan kontrolnya sudah dipulihkan sebelum
         * StoryCutsceneDirector menerima perintah PlayCutscene(). Jika popup
         * penyelesaian aktif, director akan menunggu popup ditutup.
         */
        onMinigameCompleted?.Invoke();
    }

    private void ClearRuntimeObjects()
    {
        for (int i = enemies.Count - 1; i >= 0; i--)
        {
            if (enemies[i] != null && enemies[i].image != null)
            {
                Destroy(enemies[i].image.gameObject);
            }
        }

        enemies.Clear();

        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            if (
                projectiles[i] != null &&
                projectiles[i].image != null
            )
            {
                Destroy(projectiles[i].image.gameObject);
            }
        }

        projectiles.Clear();

        if (playerShip != null)
        {
            playerShip.color = playerBaseColor;
        }
    }

    private void UpdateHUD()
    {
        if (scoreText != null)
        {
            scoreText.text = $"SCORE  {score:000000}";
        }

        if (livesText != null)
        {
            livesText.text = $"NYAWA  {Mathf.Max(0, lives)}";
        }

        if (enemyCountText != null)
        {
            enemyCountText.text = $"MUSUH  {enemies.Count}";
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

    private void PlaySfx(AudioClip clip)
    {
        if (soundSource != null && clip != null)
        {
            soundSource.PlayOneShot(clip);
        }
    }

    private float ReadHorizontalInput()
    {
        float input = 0f;

#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null)
        {
            if (
                Keyboard.current.aKey.isPressed ||
                Keyboard.current.leftArrowKey.isPressed
            )
            {
                input -= 1f;
            }

            if (
                Keyboard.current.dKey.isPressed ||
                Keyboard.current.rightArrowKey.isPressed
            )
            {
                input += 1f;
            }

            return Mathf.Clamp(input, -1f, 1f);
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        input = Input.GetAxisRaw("Horizontal");
#endif

        return Mathf.Clamp(input, -1f, 1f);
    }

    private bool FirePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.spaceKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Space))
        {
            return true;
        }
#endif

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

        ClearRuntimeObjects();
        ApplyMinigameCanvas(false);
        ApplyCompletionState();

        Debug.Log(
            $"Status minigame direset: {SaveKey}",
            this
        );
    }
}

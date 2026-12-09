using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum StoryCutsceneActorSlot
{
    None = 0,
    MC = 1,
    FemaleFriend = 2,
    MaleFriend = 3,
    SceneNPC = 4
}

public enum StoryActorVisibilityAction
{
    NoChange = 0,
    Show = 1,
    Hide = 2
}

public enum StoryCutsceneLookDirection
{
    None = 0,
    Up = 1,
    Down = 2,
    Left = 3,
    Right = 4
}

public enum PartyJoinAfterCutscene
{
    None = 0,
    ActorsInCutscene = 1,
    FemaleFriend = 2,
    MaleFriend = 3,
    Both = 4
}

public enum CutsceneCameraSide
{
    Keep = 0,
    Front = 1,
    Right = 2,
    Back = 3,
    Left = 4
}

[System.Serializable]
public sealed class StoryCutsceneStartPoint
{
    public StoryCutsceneActorSlot actor;
    public string npcId;
    public StoryNPCActor actorOverride;
    public Transform point;
    [Tooltip("OFF: mulai dari posisi aktor sekarang. ON: tempatkan aktor di titik masuk ini.")]
    public bool placeOnStart;
}

[System.Serializable]
public sealed class StoryCutsceneStep
{
    public string stepName = "Cutscene Step";

    [Header("Aktor")]
    public StoryCutsceneActorSlot actor =
        StoryCutsceneActorSlot.None;

    [Tooltip(
        "Show/Hide hanya dipakai untuk NPC. Root NPC tetap aktif; " +
        "yang berubah adalah VisualRoot dan collider-nya."
    )]
    public StoryActorVisibilityAction visibility =
        StoryActorVisibilityAction.NoChange;

    [Tooltip("Untuk SceneNPC: id dari NPC Builder, misalnya mara, pip, nesta.")]
    public string npcId;
    [Tooltip("Opsional untuk NPC tertentu. Wren/Corin memakai slot FemaleFriend/MaleFriend agar otomatis memilih pendamping.")]
    public StoryNPCActor actorOverride;

    [Header("Gerakan Opsional")]
    [Tooltip("Opsional, khusus NPC: teleport ke sini saat step dimulai, lalu berjalan melalui Route Points menuju Destination Point. Tidak mengubah Day Spot atau tempat pulang. Kosong = berjalan dari posisi sekarang.")]
    public Transform arrivalTeleportPoint;
    [Tooltip("Lewati titik-titik ini berurutan sebelum Destination Point; pakai untuk pintu, tikungan, dan tangga.")]
    public List<Transform> routePoints = new List<Transform>();
    [Tooltip("Opsional: menoleh ke karakter/objek ini setelah sampai. Menggantikan Look Direction.")]
    public Transform lookAtTarget;
    [Tooltip("GameObject/Transform titik tujuan. Kosongkan jika tidak bergerak.")]
    public Transform destinationPoint;

    [Tooltip("OFF = jalan, ON = lari.")]
    public bool run;

    [Header("Menoleh Opsional (Tanpa Bergerak)")]
    [Tooltip(
        "Mengubah arah hadap aktor di tempat, tanpa memindahkan posisi. " +
        "Berguna untuk 'menengok' sebelum atau saat dialog. Diterapkan " +
        "setelah gerakan Destination Point (jika ada) dan sebelum dialog."
    )]
    public StoryCutsceneLookDirection lookDirection =
        StoryCutsceneLookDirection.None;

    [Tooltip("Trigger Animator setelah sampai. Boleh kosong.")]
    public string animationTriggerOnArrival;

    [Header("Kamera Opsional")]
    [Tooltip(
        "Objek yang disorot kamera pada step ini, misalnya NPC, pintu, " +
        "atau titik kosong. Kosongkan bila kamera tidak berpindah fokus."
    )]
    public Transform cameraFocus;

    [Tooltip(
        "ON: kamera kembali menyorot MC pada step ini. Dipakai setelah " +
        "sebelumnya menyorot objek lain."
    )]
    public bool returnCameraToPlayer;

    [Tooltip(
        "Mengubah sisi sudut pandang kamera pada step ini. Keep berarti " +
        "sisi kamera tidak diubah."
    )]
    public CutsceneCameraSide cameraSide = CutsceneCameraSide.Keep;

    [Tooltip(
        "ON: kamera langsung pindah tanpa geser halus."
    )]
    public bool cameraInstant;

    [Tooltip(
        "Waktu minimum sejak kamera mulai berpindah sebelum dialog muncul. " +
        "Gerakan aktor berjalan bersamaan dengan kamera."
    )]
    [Min(0f)]
    public float waitForCameraSeconds;

    [Header("Suara Opsional")]
    [Tooltip(
        "SFX yang dibunyikan setelah aktor sampai dan sebelum dialog " +
        "muncul. Boleh kosong."
    )]
    public AudioClip sfxOnStep;

    [Range(0f, 1f)]
    public float sfxVolume = 1f;

    [Tooltip(
        "ON: SFX dibunyikan di posisi aktor (3D). OFF: dibunyikan di " +
        "posisi kamera sehingga terdengar rata."
    )]
    public bool sfxAtActorPosition;

    [Header("Event Opsional")]
    [Tooltip(
        "Dipanggil setelah aktor sampai dan sebelum dialog muncul. " +
        "Dipakai untuk menyalakan lampu, membuka pintu, mengaktifkan " +
        "objek, memulai partikel, dan sejenisnya."
    )]
    public UnityEvent onStepReached;

    [Header("Jeda")]
    [Tooltip("Jeda sebelum step ini dijalankan.")]
    [Min(0f)]
    public float waitBeforeStep;

    [Header("Dialog Setelah Gerakan")]
    public string speaker;
    [Tooltip("Opsional: aktor yang berbicara jika berbeda dari Actor gerakan. Kosong = dicocokkan dari nama/ID NPC.")]
    public StoryNPCActor speakerActor;

    [TextArea(2, 7)]
    public string dialogue;

    [Min(0f)]
    public float waitAfterStep = 0.15f;
}

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public sealed class StoryCutsceneDirector : MonoBehaviour
{
    public static StoryCutsceneDirector ActiveDirector
    {
        get;
        private set;
    }

    public static bool IsAnyCutscenePlaying =>
        ActiveDirector != null && ActiveDirector.IsPlaying;

    [Header("Identitas Cutscene")]
    [SerializeField]
    private string cutsceneId = "Room3_MeetFemale";

    [SerializeField]
    private bool playAutomaticallyOnSceneStart = true;

    [SerializeField]
    private bool playOnlyOncePerNewGame = true;

    [Min(0f)]
    [SerializeField]
    private float sceneReadyDelay = 0.35f;

    [Header("Syarat Story Stage")]
    [Min(0)]
    [SerializeField]
    private int playAtOrAfterStoryStage;

    [Tooltip(
        "-1 = tidak ada batas. Jika diisi 4, cutscene tidak dimainkan " +
        "ketika Story Stage sudah 4 atau lebih."
    )]
    [SerializeField]
    private int doNotPlayAtOrAfterStoryStage = -1;

    [Tooltip("OFF: cutscene ini tidak dimainkan setelah MC pulang dari ekspedisi (desa mode terbatas sampai tidur).")]
    [SerializeField] private bool playAfterExpeditionReturn;

    [Header("Syarat Cutscene Sebelumnya")]
    [Tooltip("Semua ID ini harus sudah selesai. Bisa berasal dari scene lain. Kosong = tanpa syarat.")]
    public string[] requiredCutsceneIds = new string[0];
    public static bool HasCompletedId(string id) => !string.IsNullOrWhiteSpace(id) && PlayerPrefs.GetInt("CompletedStoryCutscene_" + id.Trim(), 0) == 1;
    /// <summary>Dipanggil dengan Cutscene Id setiap kali cutscene selesai normal (juga saat di-skip).</summary>
    public static event System.Action<string> CutsceneCompleted;
    public bool CanPlayNow => CanStartCutscene(out _);
    private bool HasRequiredCutscenes()
    {
        if (requiredCutsceneIds == null) return true;
        foreach (string id in requiredCutsceneIds)
            if (!string.IsNullOrWhiteSpace(id) && !HasCompletedId(id)) return false;
        return true;
    }

    [Header("Aktor NPC di Scene")]
    [SerializeField]
    private StoryNPCActor femaleFriend;

    [SerializeField]
    private StoryNPCActor maleFriend;

    [Header("MC Persistent — Boleh Kosong")]
    [SerializeField]
    private Transform playerRoot;

    [SerializeField]
    private Animator playerAnimator;

    [SerializeField]
    private SpriteRenderer playerSpriteRenderer;

    [Header("Kecepatan MC")]
    [Min(0.1f)]
    [SerializeField]
    private float playerWalkSpeed = 2.5f;

    [Min(0.1f)]
    [SerializeField]
    private float playerRunSpeed = 4.5f;

    [Min(0.01f)]
    [SerializeField]
    private float playerStoppingDistance = 0.08f;

    [Min(0.5f)]
    [SerializeField]
    private float playerMaximumMoveDuration = 15f;

    [HideInInspector, SerializeField]
    private bool keepPlayerCurrentY = true; // Kept for old scene serialization.

    [Header("Navigasi MC saat Cutscene")]
    public CutsceneNavigationSettings playerNavigation = new CutsceneNavigationSettings();
    private bool playerMoveSucceeded;

    [Header("Animator MC")]
    [SerializeField]
    private string moveXParameter = "MoveX";

    [SerializeField]
    private string moveYParameter = "MoveY";

    [SerializeField]
    private string speedParameter = "Speed";

    [SerializeField]
    private float walkAnimatorValue = 0.5f;

    [SerializeField]
    private float runAnimatorValue = 1f;

    [Header("UI Dialog Persistent")]
    [SerializeField]
    private CutsceneSubtitlePresenter dialoguePresenter;

    [HideInInspector]
    [SerializeField] private List<StoryCutsceneStartPoint> actorStarts = new List<StoryCutsceneStartPoint>();

    [Header("NPC Selesai Berperan")]
    [Tooltip("NPC kota pulang setelah step terakhir yang memakainya selesai, sementara cutscene lain tetap berjalan.")]
    public bool releaseNPCsAfterLastStep = true;

    [Header("Urutan Cutscene")]
    [SerializeField]
    private List<StoryCutsceneStep> steps =
        new List<StoryCutsceneStep>();

    [Header("Kamera")]
    [Tooltip(
        "ON: setelah cutscene selesai, kamera kembali menyorot MC dan " +
        "kembali ke sisi sudut pandang sebelum cutscene dimulai."
    )]
    [SerializeField]
    private bool restoreCameraAfterCutscene = true;

    [Header("Setelah Cutscene")]
    [SerializeField]
    private bool setStoryStageWhenFinished;
    [Tooltip("Akhir perjalanan: kembalikan Wren/Corin ke versi kota setelah cutscene selesai atau di-skip.")]
    [SerializeField] private bool returnPartyToTownWhenFinished;
    [Tooltip(
        "Siapa yang mulai ikut MC dari belakang setelah cutscene selesai atau di-skip, tanpa konfirmasi Prepare to leave. " +
        "Actors In Cutscene = hanya Wren/Corin yang bergerak atau berbicara di cutscene ini. " +
        "Pendamping berjalan menyusul dari posisi terakhirnya; yang bergabung lebih dulu berdiri paling dekat MC."
    )]
    [FormerlySerializedAs("partyFollowsPlayerWhenFinished")]
    [SerializeField] private PartyJoinAfterCutscene partyJoinWhenFinished = PartyJoinAfterCutscene.None;

    [Min(0)]
    [SerializeField]
    private int storyStageAfterCutscene;

    [Header("Sinkronisasi Popup Minigame")]
    [Tooltip(
        "ON: jika cutscene dipanggil dari event minigame, cutscene menunggu " +
        "popup Puzzle Selesai/Item Ditambahkan ditutup terlebih dahulu."
    )]
    [SerializeField]
    private bool waitForCompletionPopup = true;

    [Tooltip(
        "Contoh collider buku/pintu. Dinonaktifkan selama cutscene " +
        "dan diaktifkan setelah cutscene selesai."
    )]
    [SerializeField]
    private Collider[] collidersEnabledAfterCutscene;

    [Tooltip(
        "PlayerWalk dikunci otomatis. Isi kontrol tambahan bila diperlukan."
    )]
    [SerializeField]
    private MonoBehaviour[] additionalBehavioursToDisable;

    [Header("Pemulihan Kontrol Player")]
    [Tooltip(
        "ON: PlayerWalk selalu dikembalikan aktif setelah cutscene selesai. " +
        "Mencegah player tetap stuck jika minigame sebelumnya menyimpan " +
        "PlayerWalk dalam keadaan nonaktif."
    )]
    [SerializeField]
    private bool alwaysEnablePlayerWalkAfterCutscene = true;

    [Tooltip(
        "ON: selama cutscene berjalan, kontrol yang dikunci akan diperiksa " +
        "setiap LateUpdate agar script popup/minigame tidak mengaktifkannya " +
        "kembali di tengah cutscene."
    )]
    [SerializeField]
    private bool enforceControlLockDuringCutscene = true;

    [Header("Skip Cutscene")]
    [Tooltip(
        "ON: pemain bisa tekan Escape untuk langsung melewati sisa " +
        "cutscene ini. Posisi akhir tiap aktor tetap diterapkan (tidak " +
        "ada state yang hilang), cuma animasi jalan dan tunggu dialog " +
        "yang dilewati."
    )]
    [SerializeField]
    private bool allowSkip = true;

    [Tooltip(
        "Opsional. Teks yang ditampilkan selama cutscene berjalan, " +
        "mis. \"Tekan ESC untuk melewati\"."
    )]
    [SerializeField]
    private TMP_Text skipPromptText;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onCutsceneStarted;

    [SerializeField]
    private UnityEvent onCutsceneFinished;

    private readonly Dictionary<MonoBehaviour, bool> disabledStates =
        new Dictionary<MonoBehaviour, bool>();

    private CharacterController playerCharacterController;
    private readonly HashSet<int> reachedStepEvents = new HashSet<int>();
    private readonly HashSet<int> teleportedArrivalSteps = new HashSet<int>();
    private readonly CutsceneActorUseTracker<StoryNPCActor> actorUses = new CutsceneActorUseTracker<StoryNPCActor>();
    private readonly HashSet<StoryNPCActor> ownedActors = new HashSet<StoryNPCActor>();
    private readonly HashSet<StoryNPCActor> releasedActors = new HashSet<StoryNPCActor>();

    private Coroutine cutsceneRoutine;
    private Coroutine delayedPlayRoutine;
    private Vector3 playerLastDirection = Vector3.back;
    private Vector3 playerViewCardinal;
    private CameraSide cameraSideBeforeCutscene = CameraSide.Front;

    public bool IsPlaying { get; private set; }

    private string SaveKey
    {
        get
        {
            string finalId = string.IsNullOrWhiteSpace(cutsceneId)
                ? gameObject.scene.name + "_" + gameObject.name
                : cutsceneId.Trim();

            return "CompletedStoryCutscene_" + finalId;
        }
    }

    private bool HasCompleted
    {
        get
        {
            return
                playOnlyOncePerNewGame &&
                PlayerPrefs.GetInt(SaveKey, 0) == 1;
        }
    }

    /// <summary>Id cutscene, dipakai TownNPC untuk mencari director.</summary>
    public string CutsceneId => cutsceneId;

    /// <summary>ON bila cutscene sekali-main ini sudah pernah selesai.</summary>
    public bool IsCompleted => HasCompleted;

    /// <summary>Mencari director berdasarkan id di scene yang sedang terbuka.</summary>
    public static StoryCutsceneDirector FindById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        StoryCutsceneDirector[] directors =
            FindObjectsByType<StoryCutsceneDirector>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < directors.Length; i++)
        {
            if (directors[i].cutsceneId == id.Trim())
            {
                return directors[i];
            }
        }

        return null;
    }

    private IEnumerator Start()
    {
        yield return null;

        if (sceneReadyDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(
                sceneReadyDelay
            );
        }

        ResolveRuntimeReferences();

        // Permintaan dari pertarungan yang baru dimenangkan. Jalur ini
        // melewati syarat Story Stage dan juga Play Automatically On
        // Scene Start, karena yang meminta adalah hasil battle, bukan
        // kemajuan cerita.
        bool requestedAfterBattle =
            BattleState.ConsumeCutsceneRequest(cutsceneId);

        if (HasCompleted)
        {
            if (requestedAfterBattle)
            {
                Debug.Log(
                    $"[StoryCutsceneDirector] Cutscene \"{cutsceneId}\" " +
                    "diminta setelah battle, tetapi sudah pernah " +
                    "dimainkan dan Play Only Once Per New Game masih " +
                    "aktif, jadi dilewati.",
                    this
                );
            }

            SetFinishCollidersEnabled(true);
            yield break;
        }

        if (
            requestedAfterBattle ||
            (
                playAutomaticallyOnSceneStart &&
                MeetsStoryStageRequirement()
            )
        )
        {
            PlayCutscene();
        }
    }

    private void Update()
    {
        if (!IsPlaying || !allowSkip)
        {
            return;
        }

        if (SkipPressedThisFrame())
        {
            SkipCutscene();
        }
    }

    // Melewati sisa cutscene ini. Bisa dipanggil dari tombol UI Skip
    // juga, tidak cuma dari tombol Escape.
    public void SkipCutscene()
    {
        if (!IsPlaying)
        {
            return;
        }

        if (cutsceneRoutine != null)
        {
            StopCoroutine(cutsceneRoutine);
            cutsceneRoutine = null;
        }

        // Skip selalu menyelesaikan cutscene. Aktor yang gagal ditempatkan dibiarkan di
        // tempatnya; sebelumnya satu kegagalan membatalkan cutscene tanpa menandainya
        // selesai, jadi cerita tertahan (mis. menekan Esc saat pidato Mayor).
        if (!ApplyAllStepsInstantly())
        {
            Debug.LogWarning($"[StoryCutsceneDirector] '{cutsceneId}': sebagian aktor gagal ditempatkan saat Skip; cutscene tetap diselesaikan.", this);
        }

        FinishCutscene(true);
    }

    // Replay final transforms on skip; each arrival event fires at most once.
    // Dialogue, delays and one-shot animation triggers are skipped.
    // Returns false when an actor could not be placed, but always applies every step.
    private bool ApplyAllStepsInstantly()
    {
        bool allPlaced = true;
        for (int i = 0; i < steps.Count; i++)
        {
            StoryCutsceneStep step = steps[i];

            if (step == null)
            {
                continue;
            }

            StoryNPCActor npcActor = GetStepActor(step);
            // Already dismissed actors must not be snapped back when the player skips.
            if (npcActor != null && releasedActors.Contains(npcActor)) continue;

            ApplyVisibilityStep(npcActor, step.visibility);
            if (!TryApplyArrivalTeleport(step, npcActor, i)) allPlaced = false;
            if (step.routePoints != null)
                foreach (var via in step.routePoints)
                {
                    if (via == null) continue;
                    if (!(step.actor == StoryCutsceneActorSlot.MC ? SnapPlayerToPoint(via) : npcActor != null && npcActor.SnapToPoint(via))) allPlaced = false;
                }

            if (step.destinationPoint != null)
            {
                if (step.actor == StoryCutsceneActorSlot.MC)
                {
                    if (!SnapPlayerToPoint(step.destinationPoint)) allPlaced = false;
                }
                else
                {
                    if (npcActor == null || !npcActor.SnapToPoint(step.destinationPoint)) allPlaced = false;
                }
            }

            ApplyLookDirection(step.actor, npcActor, step.lookDirection);

            ApplyLookTarget(step, npcActor);
            if (reachedStepEvents.Add(i)) step.onStepReached?.Invoke();
        }

        if (dialoguePresenter != null)
        {
            dialoguePresenter.HideLine();
        }
        return allPlaced;
    }

    private bool SnapPlayerToPoint(Transform target)
    {
        if (target == null || playerRoot == null) return false;
        bool placed = CutsceneNavigation.Snap(playerRoot, playerCharacterController, target.position, playerNavigation);
        SetPlayerIdleAnimation();
        return placed;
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

    public void PlayCutscene()
    {
        if (
            waitForCompletionPopup &&
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            if (delayedPlayRoutine == null)
            {
                delayedPlayRoutine = StartCoroutine(
                    WaitForPopupThenPlayRoutine()
                );
            }

            return;
        }

        TryStartCutscene();
    }

    private IEnumerator WaitForPopupThenPlayRoutine()
    {
        while (
            ItemPickupPopup.Instance != null &&
            ItemPickupPopup.Instance.IsOpen
        )
        {
            yield return null;
        }

        /*
         * Hindari tombol E/Space yang menutup popup ikut melewati baris
         * dialog pertama cutscene pada frame yang sama.
         */
        yield return null;

        delayedPlayRoutine = null;
        TryStartCutscene();
    }

    private void TryStartCutscene()
    {
        if (
            !CanStartCutscene(out string reason)
        )
        {
            Debug.LogWarning(
                $"[StoryCutsceneDirector] Cutscene '{cutsceneId}' " +
                $"tidak dimulai. Alasan: {reason}",
                this
            );

            return;
        }

        ResolveRuntimeReferences();

        if (playerRoot == null)
        {
            Debug.LogError(
                "[StoryCutsceneDirector] Player persistent belum ditemukan.",
                this
            );

            return;
        }

        cutsceneRoutine = StartCoroutine(
            PlayCutsceneRoutine()
        );
    }

    private bool CanStartCutscene(out string reason)
    {
        if (IsPlaying)
        {
            reason = "cutscene ini sedang berjalan";
            return false;
        }

        if (HasCompleted)
        {
            reason =
                "status cutscene sudah Completed. Gunakan Reset Cutscene " +
                "untuk pengujian atau mulai New Game";
            return false;
        }

        if (!HasRequiredCutscenes()) { reason = "cutscene prasyarat belum selesai"; return false; }
        if (!playAfterExpeditionReturn && ExpeditionFlow.IsResting) { reason = "MC sudah pulang dari ekspedisi; tidur dulu untuk hari berikutnya"; return false; }
        int currentStage = StoryProgressManager.CurrentStage;

        if (currentStage < playAtOrAfterStoryStage)
        {
            reason =
                $"Story Stage masih {currentStage}, tetapi minimum " +
                $"cutscene adalah {playAtOrAfterStoryStage}";
            return false;
        }

        if (
            doNotPlayAtOrAfterStoryStage >= 0 &&
            currentStage >= doNotPlayAtOrAfterStoryStage
        )
        {
            reason =
                $"Story Stage sudah {currentStage}, sedangkan cutscene " +
                $"diblokir mulai Stage {doNotPlayAtOrAfterStoryStage}";
            return false;
        }

        if (
            ActiveDirector != null &&
            ActiveDirector != this
        )
        {
            reason =
                $"cutscene lain sedang berjalan: " +
                $"{ActiveDirector.cutsceneId}";
            return false;
        }

        reason = string.Empty;
        return true;
    }

    private IEnumerator PlayCutsceneRoutine()
    {
        IsPlaying = true;
        reachedStepEvents.Clear();
        teleportedArrivalSteps.Clear();
        ActiveDirector = this;

        SetFinishCollidersEnabled(false);
        SetNPCsCutsceneBusy(true);

        if (
            InventoryUIController.Instance != null &&
            InventoryUIController.Instance.IsOpen
        )
        {
            InventoryUIController.Instance.SetInventoryOpen(false);
        }

        LockPlayerControls();
        RememberCameraState();
        SetSkipPromptVisible(allowSkip);
        if (playerRoot != null && CutsceneNavigation.TryPosition(playerRoot, playerRoot.position, playerNavigation, out var groundedPlayer))
            CutsceneNavigation.Place(playerRoot, playerCharacterController, groundedPlayer);
        onCutsceneStarted?.Invoke();

        for (int i = 0; i < steps.Count; i++)
        {
            StoryCutsceneStep step = steps[i];

            if (step == null)
            {
                continue;
            }

            StoryNPCActor npcActor =
                GetStepActor(step);

            if (step.actor == StoryCutsceneActorSlot.SceneNPC && npcActor == null)
                Debug.LogWarning($"[StoryCutsceneDirector] '{cutsceneId}', step {i + 1}: NPC '{step.npcId}' tidak ditemukan. Pasang TownNPC dengan Npc Id yang sesuai dan StoryNPCActor, atau isi Actor Override pada step.", this);

            if (step.waitBeforeStep > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    step.waitBeforeStep
                );
            }

            ApplyVisibilityStep(
                npcActor,
                step.visibility
            );

            // Teleport gagal hanya dicatat (TryApplyArrivalTeleport memberi peringatan);
            // cutscene tetap jalan supaya cerita tidak tertahan.
            TryApplyArrivalTeleport(step, npcActor, i);

            ApplyCameraStep(step);
            float cameraReadyTime = Time.unscaledTime + step.waitForCameraSeconds;

            if (step.routePoints != null)
            {
                foreach (Transform via in step.routePoints)
                {
                    if (via == null) continue;
                    if (step.actor == StoryCutsceneActorSlot.MC) yield return MovePlayerToPoint(via, step.run, step.stepName);
                    else if (npcActor != null) yield return npcActor.MoveToPoint(via, step.run);
                    RecoverFailedMove(step, npcActor, via, i);
                }
            }

            if (step.destinationPoint != null)
            {
                if (step.actor == StoryCutsceneActorSlot.MC)
                {
                    yield return MovePlayerToPoint(
                        step.destinationPoint,
                        step.run,
                        step.stepName
                    );
                }
                else if (npcActor != null)
                {
                    yield return npcActor.MoveToPoint(
                        step.destinationPoint,
                        step.run
                    );
                }
                RecoverFailedMove(step, npcActor, step.destinationPoint, i);
            }

            // Actor movement overlaps the camera transition; only wait for
            // any remaining camera time before arrival actions and dialogue.
            float remainingCameraWait = cameraReadyTime - Time.unscaledTime;
            if (remainingCameraWait > 0f)
            {
                yield return new WaitForSecondsRealtime(remainingCameraWait);
            }

            ApplyLookDirection(
                step.actor,
                npcActor,
                step.lookDirection
            );

            ApplyLookTarget(step, npcActor);
            PlayArrivalTrigger(
                step.actor,
                npcActor,
                step.animationTriggerOnArrival
            );

            PlayStepSfx(step, npcActor);

            if (reachedStepEvents.Add(i)) step.onStepReached?.Invoke();

            if (!string.IsNullOrWhiteSpace(step.dialogue))
            {
                yield return ShowDialogueAndWait(
                    step.speaker,
                    step.dialogue
                );
            }

            // The final line has been advanced, so this NPC can leave immediately.
            ReleaseFinishedNPCs(i);

            if (step.waitAfterStep > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    step.waitAfterStep
                );
            }
        }

        FinishCutscene(true);
    }

    private bool TryApplyArrivalTeleport(StoryCutsceneStep step, StoryNPCActor npcActor, int index)
    {
        if (step.arrivalTeleportPoint == null || teleportedArrivalSteps.Contains(index)) return true;
        if (step.actor == StoryCutsceneActorSlot.MC || step.actor == StoryCutsceneActorSlot.None || npcActor == null)
        {
            Debug.LogWarning($"[StoryCutsceneDirector] '{cutsceneId}', step {index + 1}: Arrival Teleport Point memerlukan aktor NPC yang terhubung.", this);
            return false;
        }
        // Move the existing actor only. Its daily home/patrol remain owned by
        // WanderingNPC; never call SetHome or modify day spots for this arrival.
        if (!npcActor.SnapToPoint(step.arrivalTeleportPoint))
        {
            Debug.LogWarning($"[StoryCutsceneDirector] '{cutsceneId}', step {index + 1}: teleport kedatangan gagal. Pastikan NPC terlihat (Visibility = Show bila diperlukan) dan titik berada di lantai yang sesuai.", this);
            return false;
        }
        teleportedArrivalSteps.Add(index);
        return true;
    }

    private bool MeetsStoryStageRequirement()
    {
        if (!HasRequiredCutscenes()) return false;
        int currentStage = StoryProgressManager.CurrentStage;

        if (currentStage < playAtOrAfterStoryStage)
        {
            return false;
        }

        return
            doNotPlayAtOrAfterStoryStage < 0 ||
            currentStage < doNotPlayAtOrAfterStoryStage;
    }

    private void ResolveRuntimeReferences()
    {
        if (
            playerRoot == null &&
            PersistentPlayerRig.Instance != null
        )
        {
            playerRoot =
                PersistentPlayerRig.Instance.PlayerTransform;
        }

        PlayerWalk playerWalk = null;

        if (playerRoot != null)
        {
            playerCharacterController =
                playerRoot.GetComponent<CharacterController>();

            playerWalk =
                playerRoot.GetComponentInChildren<PlayerWalk>(true);
        }

        if (playerAnimator == null && playerWalk != null)
        {
            playerAnimator = playerWalk.animator;
        }

        if (playerAnimator == null && playerRoot != null)
        {
            playerAnimator =
                playerRoot.GetComponentInChildren<Animator>(true);
        }

        if (
            playerSpriteRenderer == null &&
            playerWalk != null
        )
        {
            playerSpriteRenderer = playerWalk.spriteRenderer;
        }

        if (
            playerSpriteRenderer == null &&
            playerRoot != null
        )
        {
            playerSpriteRenderer =
                playerRoot.GetComponentInChildren<SpriteRenderer>(true);
        }

        ResolveDialoguePresenter();
    }

    private IEnumerator MovePlayerToPoint(Transform target, bool run, string stepName)
    {
        playerMoveSucceeded = false;
        if (target == null || playerRoot == null) yield break;
        var result = new CutsceneNavigation.Result();
        float animationSpeed = run ? runAnimatorValue : walkAnimatorValue;
        yield return CutsceneNavigation.Move(playerRoot, playerCharacterController, target, playerNavigation,
            run ? playerRunSpeed : playerWalkSpeed, playerStoppingDistance, playerMaximumMoveDuration,
            direction =>
            {
                if (direction.sqrMagnitude > 0f) playerLastDirection = direction;
                UpdatePlayerMoveAnimation(playerLastDirection, direction.sqrMagnitude > 0f ? animationSpeed : 0f);
            }, () => IsPlaying && isActiveAndEnabled, result);
        playerMoveSucceeded = result.arrived;
        SetPlayerIdleAnimation();
        if (!playerMoveSucceeded) Debug.LogWarning($"[StoryCutsceneDirector] MC menuju '{stepName}': {result.reason}", this);
    }

    private bool StepMoveSucceeded(StoryCutsceneStep step, StoryNPCActor npc)
    {
        return step.actor == StoryCutsceneActorSlot.MC ? playerMoveSucceeded : npc != null && npc.LastMoveSucceeded;
    }

    // Gerak aktor gagal (terhalang, kelewat batas waktu, atau NPC tidak ditemukan):
    // pindahkan langsung ke titiknya lalu lanjutkan. Dulu cutscene dihentikan di sini
    // tanpa ditandai selesai, sehingga cutscene "hilang" dan cerita tidak bisa maju.
    private void RecoverFailedMove(StoryCutsceneStep step, StoryNPCActor npc, Transform point, int index)
    {
        if (point == null || StepMoveSucceeded(step, npc)) return;
        if (step.actor != StoryCutsceneActorSlot.MC && npc == null) return;

        bool placed = step.actor == StoryCutsceneActorSlot.MC ? SnapPlayerToPoint(point) : npc.SnapToPoint(point);
        Debug.LogWarning(
            $"[StoryCutsceneDirector] '{cutsceneId}', step {index + 1}: gerak ke '{point.name}' gagal; " +
            (placed ? "aktor dipindahkan langsung" : "aktor dibiarkan di tempat") + ", cutscene dilanjutkan.",
            this);
    }

    private StoryNPCActor GetNPCActor(
        StoryCutsceneActorSlot actorSlot
    )
    {
        var partyActor = PartyTravelController.Instance != null ? PartyTravelController.Instance.GetActor(actorSlot) : null;
        if (partyActor != null) return partyActor;
        foreach (var townActor in FindObjectsByType<PartyTownActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (townActor.slot == actorSlot) return townActor.GetComponent<StoryNPCActor>();
        switch (actorSlot)
        {
            case StoryCutsceneActorSlot.FemaleFriend:
                return femaleFriend;

            case StoryCutsceneActorSlot.MaleFriend:
                return maleFriend;

            default:
                return null;
        }
    }

    private StoryNPCActor ResolveSceneActor(StoryCutsceneActorSlot slot, string id, StoryNPCActor assigned)
    {
        if (slot == StoryCutsceneActorSlot.FemaleFriend || slot == StoryCutsceneActorSlot.MaleFriend)
        {
            var party = PartyTravelController.Instance != null ? PartyTravelController.Instance.GetActor(slot) : null;
            if (party != null) return party;
        }
        if (assigned != null) return assigned;
        if (slot != StoryCutsceneActorSlot.SceneNPC) return GetNPCActor(slot);
        foreach (var npc in FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (npc.npcId == id) return npc.GetComponent<StoryNPCActor>();
        foreach (var actor in FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (actor.ActorId == id) return actor;
        return null;
    }
    private StoryNPCActor GetStepActor(StoryCutsceneStep step) => ResolveSceneActor(step.actor, step.npcId, step.actorOverride);

    private void ApplyLookTarget(StoryCutsceneStep step, StoryNPCActor actor)
    {
        if (step.lookAtTarget == null) return;
        if (step.actor == StoryCutsceneActorSlot.MC) FacePlayerTowards(step.lookAtTarget.position);
        else actor?.FaceTowards(step.lookAtTarget.position);
    }

    private void RememberCameraState()
    {
        OctopathCamera camera = OctopathCamera.Instance;

        cameraSideBeforeCutscene =
            camera != null ? camera.Side : CameraSide.Front;
        freeYawBeforeCutscene = camera != null ? camera.FreeYaw : 0f;
    }

    // Sudut kamera bebas pemain sebelum cutscene (free view), dipulihkan setelahnya.
    private float freeYawBeforeCutscene;

    private void ApplyCameraStep(StoryCutsceneStep step)
    {
        OctopathCamera camera = OctopathCamera.Instance;

        if (camera == null)
        {
            return;
        }

        if (step.cameraSide != CutsceneCameraSide.Keep)
        {
            camera.SetSide(
                (CameraSide)((int)step.cameraSide - 1),
                step.cameraInstant
            );
        }

        if (step.returnCameraToPlayer)
        {
            camera.ClearFocus(step.cameraInstant);
        }
        else if (step.cameraFocus != null)
        {
            camera.SetFocus(
                step.cameraFocus,
                step.cameraInstant
            );
        }
    }

    private void RestoreCamera()
    {
        if (!restoreCameraAfterCutscene)
        {
            return;
        }

        OctopathCamera camera = OctopathCamera.Instance;

        if (camera == null)
        {
            return;
        }

        camera.ClearFocus();
        if (camera.IsFree) camera.SetFreeYaw(freeYawBeforeCutscene);
        else camera.SetSide(cameraSideBeforeCutscene);
    }

    private void PlayStepSfx(
        StoryCutsceneStep step,
        StoryNPCActor npcActor
    )
    {
        if (step.sfxOnStep == null || step.sfxVolume <= 0f)
        {
            return;
        }

        Vector3 position;

        if (step.sfxAtActorPosition)
        {
            Transform actorTransform =
                step.actor == StoryCutsceneActorSlot.MC
                    ? playerRoot
                    : npcActor != null
                        ? npcActor.transform
                        : null;

            position =
                actorTransform != null
                    ? actorTransform.position
                    : transform.position;
        }
        else
        {
            Camera camera = Camera.main;

            position =
                camera != null
                    ? camera.transform.position
                    : transform.position;
        }

        AudioSource.PlayClipAtPoint(
            step.sfxOnStep,
            position,
            step.sfxVolume
        );
    }

    private void ApplyVisibilityStep(
        StoryNPCActor actor,
        StoryActorVisibilityAction action
    )
    {
        if (actor == null)
        {
            if (action != StoryActorVisibilityAction.NoChange)
            {
                Debug.LogWarning(
                    "[StoryCutsceneDirector] Step meminta Show/Hide NPC, " +
                    "tetapi referensi Female Friend atau Male Friend masih None.",
                    this
                );
            }

            return;
        }

        switch (action)
        {
            case StoryActorVisibilityAction.Show:
                actor.ShowActor();
                break;

            case StoryActorVisibilityAction.Hide:
                actor.HideActor();
                break;
        }
    }

    private void ApplyLookDirection(
        StoryCutsceneActorSlot actorSlot,
        StoryNPCActor npcActor,
        StoryCutsceneLookDirection lookDirection
    )
    {
        if (lookDirection == StoryCutsceneLookDirection.None)
        {
            return;
        }

        /*
         * Up berarti membelakangi kamera dan Down berarti menghadap kamera,
         * jadi arahnya dihitung dari sisi kamera yang sedang aktif.
         */
        Vector3 direction = OctopathCamera.ViewToWorld(
            GetLookDirectionVector(lookDirection)
        );

        if (actorSlot == StoryCutsceneActorSlot.MC)
        {
            if (playerRoot == null)
            {
                return;
            }

            FacePlayerTowards(
                playerRoot.position + direction * 10f
            );
        }
        else if (npcActor != null)
        {
            npcActor.FaceTowards(
                npcActor.transform.position + direction * 10f
            );
        }
    }

    private static Vector3 GetLookDirectionVector(
        StoryCutsceneLookDirection lookDirection
    )
    {
        switch (lookDirection)
        {
            case StoryCutsceneLookDirection.Up:
                return Vector3.forward;

            case StoryCutsceneLookDirection.Down:
                return Vector3.back;

            case StoryCutsceneLookDirection.Left:
                return Vector3.left;

            case StoryCutsceneLookDirection.Right:
                return Vector3.right;

            default:
                return Vector3.zero;
        }
    }

    private void FacePlayerTowards(Vector3 worldPosition)
    {
        if (playerRoot == null)
        {
            return;
        }

        Vector3 direction = worldPosition - playerRoot.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        direction = direction.normalized;
        playerLastDirection = direction;
        SetPlayerIdleAnimation();

        Vector3 view = playerViewCardinal;

        if (
            playerSpriteRenderer != null &&
            Mathf.Abs(view.x) > 0.001f
        )
        {
            playerSpriteRenderer.flipX = view.x > 0f;
        }
    }

    private void PlayArrivalTrigger(
        StoryCutsceneActorSlot actorSlot,
        StoryNPCActor npcActor,
        string triggerName
    )
    {
        if (string.IsNullOrWhiteSpace(triggerName))
        {
            return;
        }

        if (actorSlot == StoryCutsceneActorSlot.MC)
        {
            SetPlayerAnimatorTrigger(triggerName);
        }
        else if (npcActor != null)
        {
            npcActor.PlayTrigger(triggerName);
        }
    }

    private IEnumerator ShowDialogueAndWait(
        string speaker,
        string dialogue
    )
    {
        ResolveDialoguePresenter();

        if (dialoguePresenter == null)
        {
            Debug.LogWarning(
                "[StoryCutsceneDirector] Dialogue Presenter tidak ditemukan.",
                this
            );

            yield break;
        }

        dialoguePresenter.ShowLine(speaker, dialogue);

        bool accepted = false;

        while (!accepted)
        {
            if (AdvancePressedThisFrame())
            {
                if (dialoguePresenter.IsTyping)
                {
                    dialoguePresenter.CompleteCurrentLine();
                }
                else
                {
                    accepted = true;
                }
            }

            yield return null;
        }

        dialoguePresenter.HideLine();
    }

    private void ResolveDialoguePresenter()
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

    private void LockPlayerControls()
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

        bool stateToRestore = behaviour.enabled;

        if (
            alwaysEnablePlayerWalkAfterCutscene &&
            behaviour is PlayerWalk
        )
        {
            stateToRestore = true;
        }

        disabledStates.Add(
            behaviour,
            stateToRestore
        );

        behaviour.enabled = false;
    }

    private void LateUpdate()
    {
        if (
            !IsPlaying ||
            !enforceControlLockDuringCutscene
        )
        {
            return;
        }

        foreach (
            KeyValuePair<MonoBehaviour, bool> pair
            in disabledStates
        )
        {
            if (
                pair.Key != null &&
                pair.Key.enabled
            )
            {
                pair.Key.enabled = false;
            }
        }
    }

    private void RestorePlayerControls()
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

        if (alwaysEnablePlayerWalkAfterCutscene)
        {
            EnablePersistentPlayerWalk();
        }
    }

    private void EnablePersistentPlayerWalk()
    {
        PlayerWalk persistentMovement =
            FindPersistentPlayerWalk();

        if (persistentMovement != null)
        {
            persistentMovement.enabled = true;
            return;
        }

        PlayerWalk[] movements =
            UnityEngine.Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < movements.Length; i++)
        {
            if (movements[i] != null)
            {
                movements[i].enabled = true;
            }
        }
    }

    private PlayerWalk FindPersistentPlayerWalk()
    {
        if (
            PersistentPlayerRig.Instance != null &&
            PersistentPlayerRig.Instance.PlayerTransform != null
        )
        {
            PlayerWalk persistentMovement =
                PersistentPlayerRig.Instance
                    .PlayerTransform
                    .GetComponentInChildren<PlayerWalk>(true);

            if (persistentMovement != null)
            {
                return persistentMovement;
            }
        }

        return
            UnityEngine.Object.FindFirstObjectByType<PlayerWalk>(
                FindObjectsInactive.Include
            );
    }

    private void SetNPCsCutsceneBusy(bool busy)
    {
        if (busy)
        {
            actorUses.Clear(); ownedActors.Clear(); releasedActors.Clear();
            for (int i = 0; i < steps.Count; i++)
            {
                var step = steps[i]; if (step == null) continue;
                var actor = GetStepActor(step);
                if (actor != null) actorUses.AddUse(actor, i);
                var speaker = ResolveSpeakerActor(step);
                if (speaker != null) actorUses.AddUse(speaker, i);
                // An actor still used as a look/focus target should remain in the scene.
                if (step.lookAtTarget != null) actorUses.AddUse(step.lookAtTarget.GetComponentInParent<StoryNPCActor>(), i);
                if (step.cameraFocus != null) actorUses.AddUse(step.cameraFocus.GetComponentInParent<StoryNPCActor>(), i);
            }
            foreach (var actor in actorUses.Actors)
            {
                if (actor == null) continue;
                ownedActors.Add(actor); SetActorBusy(actor, true);
            }
        }
        else
        {
            // Dismissed NPCs are already controlled by their own return routine.
            foreach (var actor in ownedActors) SetActorBusy(actor, false);
            ownedActors.Clear();
        }
    }

    private void ReleaseFinishedNPCs(int completedStep)
    {
        if (!releaseNPCsAfterLastStep) return;
        foreach (var actor in actorUses.FinishedAfter(completedStep))
        {
            if (actor == null || !ownedActors.Contains(actor)) continue;
            var npc = actor.GetComponent<TownNPC>();
            var wander = actor.GetComponent<WanderingNPC>();
            if (npc == null || !npc.IsPresent || wander == null || !wander.returnAfterCutscene) continue;
            ownedActors.Remove(actor); releasedActors.Add(actor);
            SetActorBusy(actor, false);
            wander.ReleaseFromCutscene(this);
        }
    }

    private StoryNPCActor ResolveSpeakerActor(StoryCutsceneStep step)
    {
        if (string.IsNullOrWhiteSpace(step.dialogue)) return null;
        if (step.speakerActor != null) return step.speakerActor;
        string name = SpeakerKey(step.speaker);
        if (name.Length == 0) return null;
        if (name == "wren" || name == "corin")
        {
            var friend = GetNPCActor(name == "wren" ? StoryCutsceneActorSlot.FemaleFriend : StoryCutsceneActorSlot.MaleFriend);
            if (friend != null) return friend;
        }
        foreach (var npc in FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc.gameObject.scene != gameObject.scene) continue;
            var entry = QuestManager.Catalog.Find(npc.npcId);
            if (name == SpeakerKey(npc.npcId) || (entry != null && name == SpeakerKey(entry.name)))
                return npc.GetComponent<StoryNPCActor>();
        }
        foreach (var actor in FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (actor.gameObject.scene == gameObject.scene && name == SpeakerKey(actor.ActorId)) return actor;
        return null;
    }

    private static string SpeakerKey(string value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var result = new System.Text.StringBuilder();
        foreach (char character in value)
            if (char.IsLetterOrDigit(character)) result.Append(char.ToLowerInvariant(character));
        return result.ToString();
    }

    private static void SetActorBusy(StoryNPCActor actor, bool busy)
    {
        if (actor == null) return;
        if (!busy) actor.StopMovement();
        actor.SetCutsceneBusy(busy);
    }

    private void UpdatePlayerMoveAnimation(
        Vector3 direction,
        float animatorSpeed
    )
    {
        /*
         * Animator memakai arah layar, bukan arah dunia, supaya sprite
         * tetap menghadap dengan benar ketika kamera pindah sisi.
         */
        Vector3 view = PlayerView(direction);

        SetPlayerAnimatorFloat(moveXParameter, view.x);
        SetPlayerAnimatorFloat(moveYParameter, view.z);
        SetPlayerAnimatorFloat(speedParameter, animatorSpeed);

        if (
            playerSpriteRenderer != null &&
            Mathf.Abs(view.x) > 0.001f
        )
        {
            playerSpriteRenderer.flipX = view.x > 0f;
        }
    }

    // Same 4-way snap as PlayerWalk, so diagonal cutscene walks do not flicker.
    private Vector3 PlayerView(Vector3 worldDirection)
    {
        playerViewCardinal = NPCSpriteFacing.StableCardinal(
            OctopathCamera.WorldToView(worldDirection),
            playerViewCardinal
        );

        return playerViewCardinal;
    }

    private void SetPlayerIdleAnimation()
    {
        Vector3 view = PlayerView(playerLastDirection);

        SetPlayerAnimatorFloat(
            moveXParameter,
            view.x
        );

        SetPlayerAnimatorFloat(
            moveYParameter,
            view.z
        );

        SetPlayerAnimatorFloat(speedParameter, 0f);
    }

    private void SetPlayerAnimatorFloat(
        string parameterName,
        float value
    )
    {
        if (
            playerAnimator == null ||
            string.IsNullOrWhiteSpace(parameterName) ||
            !HasPlayerAnimatorParameter(
                parameterName,
                AnimatorControllerParameterType.Float
            )
        )
        {
            return;
        }

        playerAnimator.SetFloat(parameterName, value);
    }

    private void SetPlayerAnimatorTrigger(string triggerName)
    {
        if (
            playerAnimator == null ||
            string.IsNullOrWhiteSpace(triggerName) ||
            !HasPlayerAnimatorParameter(
                triggerName,
                AnimatorControllerParameterType.Trigger
            )
        )
        {
            return;
        }

        playerAnimator.SetTrigger(triggerName);
    }

    private bool HasPlayerAnimatorParameter(
        string parameterName,
        AnimatorControllerParameterType parameterType
    )
    {
        if (playerAnimator == null)
        {
            return false;
        }

        AnimatorControllerParameter[] parameters =
            playerAnimator.parameters;

        for (int i = 0; i < parameters.Length; i++)
        {
            if (
                parameters[i].name == parameterName &&
                parameters[i].type == parameterType
            )
            {
                return true;
            }
        }

        return false;
    }

    private bool AdvancePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        if (Keyboard.current != null)
        {
            return
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.fKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0)) return true;

        return
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.F);
#else
        return false;
#endif
    }

    private void SetFinishCollidersEnabled(bool enabled)
    {
        if (collidersEnabledAfterCutscene == null)
        {
            return;
        }

        for (
            int i = 0;
            i < collidersEnabledAfterCutscene.Length;
            i++
        )
        {
            if (collidersEnabledAfterCutscene[i] != null)
            {
                collidersEnabledAfterCutscene[i].enabled =
                    enabled;
            }
        }
    }

    private void SetSkipPromptVisible(bool visible)
    {
        if (skipPromptText != null)
        {
            skipPromptText.gameObject.SetActive(visible);
        }
    }

    private void FinishCutscene(bool completedNormally)
    {
        if (dialoguePresenter != null)
        {
            dialoguePresenter.HideLine();
        }

        SetPlayerIdleAnimation();
        RestoreCamera();
        RestorePlayerControls();
        SetNPCsCutsceneBusy(false);
        SetFinishCollidersEnabled(true);
        SetSkipPromptVisible(false);

        IsPlaying = false;
        cutsceneRoutine = null;

        if (ActiveDirector == this)
        {
            ActiveDirector = null;
        }

        if (!completedNormally)
        {
            return;
        }

        if (playOnlyOncePerNewGame)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        if (setStoryStageWhenFinished)
        {
            StoryProgressManager.SetStageAtLeast(
                storyStageAfterCutscene
            );
        }

        if (returnPartyToTownWhenFinished) PartyTravelController.Instance?.ReturnToTown();
        else if (partyJoinWhenFinished != PartyJoinAfterCutscene.None) JoinPartyAfterCutscene();
        CutsceneCompleted?.Invoke(cutsceneId?.Trim());
        onCutsceneFinished?.Invoke();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private void JoinPartyAfterCutscene()
    {
        var party = PartyTravelController.EnsureExists();
        if (party == null)
        {
            Debug.LogError("[Party] Sistem party tidak ditemukan. Bangun melalui Tools/Party/Party Builder.", this);
            return;
        }

        foreach (var slot in CompanionsJoiningAfterCutscene())
        {
            party.JoinFromCutscene(slot, GetNPCActor(slot));
        }
    }

    private List<StoryCutsceneActorSlot> CompanionsJoiningAfterCutscene()
    {
        const StoryCutsceneActorSlot female = StoryCutsceneActorSlot.FemaleFriend;
        const StoryCutsceneActorSlot male = StoryCutsceneActorSlot.MaleFriend;
        var result = new List<StoryCutsceneActorSlot>();

        switch (partyJoinWhenFinished)
        {
            case PartyJoinAfterCutscene.FemaleFriend: result.Add(female); break;
            case PartyJoinAfterCutscene.MaleFriend: result.Add(male); break;
            case PartyJoinAfterCutscene.Both: result.Add(female); result.Add(male); break;
            case PartyJoinAfterCutscene.ActorsInCutscene:
                // Urut sesuai kemunculan pertama, supaya yang tampil lebih dulu berdiri paling dekat MC.
                var femaleActor = GetNPCActor(female);
                var maleActor = GetNPCActor(male);
                foreach (var step in steps)
                {
                    if (step == null) continue;
                    var speaker = ResolveSpeakerActor(step);
                    if (!result.Contains(female) && (step.actor == female || (speaker != null && speaker == femaleActor))) result.Add(female);
                    if (!result.Contains(male) && (step.actor == male || (speaker != null && speaker == maleActor))) result.Add(male);
                }
                break;
        }

        return result;
    }

    private void OnDisable()
    {
        if (delayedPlayRoutine != null)
        {
            StopCoroutine(delayedPlayRoutine);
            delayedPlayRoutine = null;
        }

        if (IsPlaying)
        {
            FinishCutscene(false);
        }
    }

    [ContextMenu("Play Cutscene")]
    private void PlayFromContextMenu()
    {
        PlayCutscene();
    }

    [ContextMenu("Reset Cutscene untuk Testing")]
    private void ResetCutsceneForTesting()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        Debug.Log(
            $"[StoryCutsceneDirector] Reset: {SaveKey}",
            this
        );
    }

    [ContextMenu("Debug Syarat Cutscene")]
    private void DebugCutsceneRequirement()
    {
        bool canStart = CanStartCutscene(out string reason);
        PlayerWalk playerWalk = FindPersistentPlayerWalk();

        Debug.Log(
            $"[StoryCutsceneDirector] CutsceneId={cutsceneId}, " +
            $"CurrentStage={StoryProgressManager.CurrentStage}, " +
            $"MinimumStage={playAtOrAfterStoryStage}, " +
            $"BlockedFromStage={doNotPlayAtOrAfterStoryStage}, " +
            $"HasCompleted={HasCompleted}, IsPlaying={IsPlaying}, " +
            $"PopupOpen={(ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen)}, " +
            $"PlayerWalk={(playerWalk != null ? playerWalk.name : "NULL")}, " +
            $"PlayerWalkEnabled={(playerWalk != null && playerWalk.enabled)}, " +
            $"LockedBehaviourCount={disabledStates.Count}, " +
            $"CanStart={canStart}, Reason={(canStart ? "OK" : reason)}",
            this
        );
    }

    [ContextMenu("Pulihkan PlayerWalk untuk Testing")]
    private void ForceEnablePlayerWalkForTesting()
    {
        if (IsPlaying)
        {
            Debug.LogWarning(
                $"[StoryCutsceneDirector] Cutscene '{cutsceneId}' masih " +
                "berjalan. Selesaikan cutscene sebelum memulihkan PlayerWalk.",
                this
            );

            return;
        }

        EnablePersistentPlayerWalk();

        PlayerWalk playerWalk = FindPersistentPlayerWalk();

        Debug.Log(
            $"[StoryCutsceneDirector] PlayerWalk dipulihkan. " +
            $"Object={(playerWalk != null ? playerWalk.name : "NULL")}, " +
            $"Enabled={(playerWalk != null && playerWalk.enabled)}",
            this
        );
    }
}

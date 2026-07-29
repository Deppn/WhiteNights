using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum StoryCutsceneActorSlot
{
    None = 0,
    MC = 1,
    FemaleFriend = 2,
    MaleFriend = 3
}

public enum StoryActorVisibilityAction
{
    NoChange = 0,
    Show = 1,
    Hide = 2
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

    [Header("Gerakan Opsional")]
    [Tooltip("GameObject/Transform titik tujuan. Kosongkan jika tidak bergerak.")]
    public Transform destinationPoint;

    [Tooltip("OFF = jalan, ON = lari.")]
    public bool run;

    [Tooltip("Trigger Animator setelah sampai. Boleh kosong.")]
    public string animationTriggerOnArrival;

    [Header("Dialog Setelah Gerakan")]
    public string speaker;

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

    [SerializeField]
    private bool keepPlayerCurrentY = true;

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

    [Header("Urutan Cutscene")]
    [SerializeField]
    private List<StoryCutsceneStep> steps =
        new List<StoryCutsceneStep>();

    [Header("Setelah Cutscene")]
    [SerializeField]
    private bool setStoryStageWhenFinished;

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

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onCutsceneStarted;

    [SerializeField]
    private UnityEvent onCutsceneFinished;

    private readonly Dictionary<MonoBehaviour, bool> disabledStates =
        new Dictionary<MonoBehaviour, bool>();

    private CharacterController playerCharacterController;
    private Coroutine cutsceneRoutine;
    private Coroutine delayedPlayRoutine;
    private Vector3 playerLastDirection = Vector3.back;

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

        if (HasCompleted)
        {
            SetFinishCollidersEnabled(true);
            yield break;
        }

        if (
            playAutomaticallyOnSceneStart &&
            MeetsStoryStageRequirement()
        )
        {
            PlayCutscene();
        }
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
        onCutsceneStarted?.Invoke();

        for (int i = 0; i < steps.Count; i++)
        {
            StoryCutsceneStep step = steps[i];

            if (step == null)
            {
                continue;
            }

            StoryNPCActor npcActor =
                GetNPCActor(step.actor);

            ApplyVisibilityStep(
                npcActor,
                step.visibility
            );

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
            }

            PlayArrivalTrigger(
                step.actor,
                npcActor,
                step.animationTriggerOnArrival
            );

            if (!string.IsNullOrWhiteSpace(step.dialogue))
            {
                yield return ShowDialogueAndWait(
                    step.speaker,
                    step.dialogue
                );
            }

            if (step.waitAfterStep > 0f)
            {
                yield return new WaitForSecondsRealtime(
                    step.waitAfterStep
                );
            }
        }

        FinishCutscene(true);
    }

    private bool MeetsStoryStageRequirement()
    {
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

    private IEnumerator MovePlayerToPoint(
        Transform target,
        bool run,
        string stepName
    )
    {
        if (target == null || playerRoot == null)
        {
            yield break;
        }

        float elapsed = 0f;
        float selectedSpeed = run
            ? playerRunSpeed
            : playerWalkSpeed;

        float animatorSpeed = run
            ? runAnimatorValue
            : walkAnimatorValue;

        bool arrived = false;

        while (elapsed < playerMaximumMoveDuration)
        {
            Vector3 targetPosition = target.position;

            if (keepPlayerCurrentY)
            {
                targetPosition.y = playerRoot.position.y;
            }

            Vector3 difference =
                targetPosition - playerRoot.position;

            float distance = difference.magnitude;

            if (distance <= playerStoppingDistance)
            {
                arrived = true;
                break;
            }

            Vector3 direction = difference.normalized;
            playerLastDirection = direction;

            UpdatePlayerMoveAnimation(
                direction,
                animatorSpeed
            );

            float stepDistance = Mathf.Min(
                distance,
                selectedSpeed * Time.unscaledDeltaTime
            );

            Vector3 movement = direction * stepDistance;

            if (
                playerCharacterController != null &&
                playerCharacterController.enabled
            )
            {
                playerCharacterController.Move(movement);
            }
            else
            {
                playerRoot.position += movement;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetPlayerIdleAnimation();

        if (!arrived)
        {
            Debug.LogWarning(
                $"[StoryCutsceneDirector] MC tidak mencapai " +
                $"'{stepName}'. Periksa posisi point dan collider.",
                this
            );
        }
    }

    private StoryNPCActor GetNPCActor(
        StoryCutsceneActorSlot actorSlot
    )
    {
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
        if (femaleFriend != null)
        {
            femaleFriend.SetCutsceneBusy(busy);
        }

        if (maleFriend != null)
        {
            maleFriend.SetCutsceneBusy(busy);
        }
    }

    private void UpdatePlayerMoveAnimation(
        Vector3 direction,
        float animatorSpeed
    )
    {
        SetPlayerAnimatorFloat(moveXParameter, direction.x);
        SetPlayerAnimatorFloat(moveYParameter, direction.z);
        SetPlayerAnimatorFloat(speedParameter, animatorSpeed);

        if (
            playerSpriteRenderer != null &&
            Mathf.Abs(direction.x) > 0.001f
        )
        {
            playerSpriteRenderer.flipX = direction.x > 0f;
        }
    }

    private void SetPlayerIdleAnimation()
    {
        SetPlayerAnimatorFloat(
            moveXParameter,
            playerLastDirection.x
        );

        SetPlayerAnimatorFloat(
            moveYParameter,
            playerLastDirection.z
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
        if (Keyboard.current != null)
        {
            return
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame ||
                Keyboard.current.eKey.wasPressedThisFrame;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        return
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return) ||
            Input.GetKeyDown(KeyCode.E);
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

    private void FinishCutscene(bool completedNormally)
    {
        if (dialoguePresenter != null)
        {
            dialoguePresenter.HideLine();
        }

        SetPlayerIdleAnimation();
        RestorePlayerControls();
        SetNPCsCutsceneBusy(false);
        SetFinishCollidersEnabled(true);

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

        onCutsceneFinished?.Invoke();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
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

using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

[System.Serializable]
public class SimpleCutsceneStep
{
    public string stepName = "Cutscene Step";

    [Tooltip(
        "GameObject titik tujuan MC. Boleh kosong jika langkah ini " +
        "hanya menampilkan dialog atau animasi."
    )]
    public GameObject point;

    [Tooltip("OFF = berjalan, ON = berlari.")]
    public bool run;

    [Tooltip("Trigger Animator setelah MC sampai. Boleh kosong.")]
    public string animationTriggerOnArrival;

    [Header("Dialog Setelah Sampai")]
    public string speaker = "MC";

    [TextArea(2, 6)]
    public string dialogue;

    [Min(0f)]
    public float waitAfterStep = 0.15f;
}

[DefaultExecutionOrder(500)]
[DisallowMultipleComponent]
public class SimplePersistentPlayerCutscene : MonoBehaviour
{
    [Header("Identitas")]
    [Tooltip("Harus unik untuk setiap cutscene.")]
    [SerializeField]
    private string cutsceneId = "Tavern_FirstArrival_Simple";

    [SerializeField]
    private bool playAutomaticallyOnSceneStart = true;

    [SerializeField]
    private bool playOnlyOncePerNewGame = true;

    [Min(0f)]
    [SerializeField]
    private float sceneReadyDelay = 0.35f;

    [Header("Player Persistent — Boleh Kosong")]
    [SerializeField]
    private Transform playerRoot;

    [SerializeField]
    private Animator playerAnimator;

    [SerializeField]
    private SpriteRenderer playerSpriteRenderer;

    [Header("Kecepatan")]
    [Min(0.1f)]
    [SerializeField]
    private float walkSpeed = 2.5f;

    [Min(0.1f)]
    [SerializeField]
    private float runSpeed = 4.5f;

    [Min(0.01f)]
    [SerializeField]
    private float stoppingDistance = 0.08f;

    [Min(0.5f)]
    [SerializeField]
    private float maximumMoveDuration = 15f;

    [SerializeField]
    private bool keepCurrentY = true;

    [Header("Parameter Animator")]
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

    [Header("Canvas Dialog Persistent")]
    [Tooltip("Boleh kosong. Dicari otomatis dari Canvas persistent.")]
    [SerializeField]
    private CutsceneSubtitlePresenter dialoguePresenter;

    [Header("Urutan Titik dan Dialog")]
    [SerializeField]
    private List<SimpleCutsceneStep> steps =
        new List<SimpleCutsceneStep>();

    [Header("Interaksi yang Dikunci")]
    [Tooltip(
        "Contoh: Collider buku. Collider dimatikan selama cutscene " +
        "dan diaktifkan setelah selesai."
    )]
    [SerializeField]
    private Collider[] collidersEnabledAfterCutscene;

    [Tooltip(
        "PlayerWalk dimatikan otomatis. Masukkan kontrol tambahan jika ada."
    )]
    [SerializeField]
    private MonoBehaviour[] additionalBehavioursToDisable;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onCutsceneStarted;

    [SerializeField]
    private UnityEvent onCutsceneFinished;

    private readonly Dictionary<MonoBehaviour, bool> disabledStates =
        new Dictionary<MonoBehaviour, bool>();

    private CharacterController characterController;
    private Coroutine cutsceneRoutine;
    private Vector3 lastDirection = Vector3.back;

    public bool IsPlaying { get; private set; }

    private string SaveKey
    {
        get
        {
            string finalId = string.IsNullOrWhiteSpace(cutsceneId)
                ? gameObject.scene.name + "_" + gameObject.name
                : cutsceneId.Trim();

            return "CompletedSimpleCutscene_" + finalId;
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

    private void Awake()
    {
        SetCutsceneCollidersEnabled(HasCompleted);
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
            SetCutsceneCollidersEnabled(true);
            yield break;
        }

        if (playAutomaticallyOnSceneStart)
        {
            PlayCutscene();
        }
    }

    public void PlayCutscene()
    {
        if (IsPlaying || HasCompleted)
        {
            return;
        }

        ResolveRuntimeReferences();

        if (playerRoot == null)
        {
            Debug.LogError(
                "[SimplePersistentPlayerCutscene] Player persistent belum ditemukan.",
                this
            );

            SetCutsceneCollidersEnabled(true);
            return;
        }

        cutsceneRoutine = StartCoroutine(
            PlayCutsceneRoutine()
        );
    }

    private IEnumerator PlayCutsceneRoutine()
    {
        IsPlaying = true;
        SetCutsceneCollidersEnabled(false);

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
            SimpleCutsceneStep step = steps[i];

            if (step == null)
            {
                continue;
            }

            if (step.point != null)
            {
                yield return MovePlayerToPoint(
                    step.point.transform,
                    step.run,
                    step.stepName
                );
            }

            SetIdleAnimation();

            if (
                !string.IsNullOrWhiteSpace(
                    step.animationTriggerOnArrival
                )
            )
            {
                PlayAnimatorTrigger(
                    step.animationTriggerOnArrival
                );
            }

            if (!string.IsNullOrWhiteSpace(step.dialogue))
            {
                yield return ShowDialogueAndWaitForSpace(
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
        float selectedMoveSpeed = run ? runSpeed : walkSpeed;
        float selectedAnimatorSpeed = run
            ? runAnimatorValue
            : walkAnimatorValue;

        bool arrived = false;

        while (elapsed < maximumMoveDuration)
        {
            Vector3 targetPosition = target.position;

            if (keepCurrentY)
            {
                targetPosition.y = playerRoot.position.y;
            }

            Vector3 difference =
                targetPosition - playerRoot.position;

            float distance = difference.magnitude;

            if (distance <= stoppingDistance)
            {
                arrived = true;
                break;
            }

            Vector3 direction = difference.normalized;
            lastDirection = direction;

            UpdateMoveAnimation(
                direction,
                selectedAnimatorSpeed
            );

            float distanceThisFrame = Mathf.Min(
                distance,
                selectedMoveSpeed * Time.unscaledDeltaTime
            );

            Vector3 displacement =
                direction * distanceThisFrame;

            if (
                characterController != null &&
                characterController.enabled
            )
            {
                characterController.Move(displacement);
            }
            else
            {
                playerRoot.position += displacement;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!arrived)
        {
            Debug.LogWarning(
                $"[SimplePersistentPlayerCutscene] MC tidak mencapai " +
                $"'{stepName}'. Periksa apakah titik terhalang collider.",
                this
            );
        }
    }

    private IEnumerator ShowDialogueAndWaitForSpace(
        string speaker,
        string dialogue
    )
    {
        ResolveDialoguePresenter();

        if (dialoguePresenter == null)
        {
            Debug.LogWarning(
                "[SimplePersistentPlayerCutscene] Dialogue Presenter tidak ditemukan.",
                this
            );

            yield break;
        }

        dialoguePresenter.ShowLine(speaker, dialogue);

        bool lineAccepted = false;

        while (!lineAccepted)
        {
            if (SpacePressedThisFrame())
            {
                if (dialoguePresenter.IsTyping)
                {
                    dialoguePresenter.CompleteCurrentLine();
                }
                else
                {
                    lineAccepted = true;
                }
            }

            yield return null;
        }

        dialoguePresenter.HideLine();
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
            characterController =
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
            playerSpriteRenderer =
                playerWalk.spriteRenderer;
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

    private void ResolveDialoguePresenter()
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

        disabledStates.Add(
            behaviour,
            behaviour.enabled
        );

        behaviour.enabled = false;
    }

    private void RestorePlayerControls()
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

    private void UpdateMoveAnimation(
        Vector3 direction,
        float animatorSpeed
    )
    {
        SetAnimatorFloat(moveXParameter, direction.x);
        SetAnimatorFloat(moveYParameter, direction.z);
        SetAnimatorFloat(speedParameter, animatorSpeed);

        if (
            playerSpriteRenderer != null &&
            Mathf.Abs(direction.x) > 0.001f
        )
        {
            playerSpriteRenderer.flipX = direction.x > 0f;
        }
    }

    private void SetIdleAnimation()
    {
        SetAnimatorFloat(moveXParameter, lastDirection.x);
        SetAnimatorFloat(moveYParameter, lastDirection.z);
        SetAnimatorFloat(speedParameter, 0f);
    }

    private void SetAnimatorFloat(
        string parameterName,
        float value
    )
    {
        if (
            playerAnimator == null ||
            string.IsNullOrWhiteSpace(parameterName) ||
            !HasAnimatorParameter(
                parameterName,
                AnimatorControllerParameterType.Float
            )
        )
        {
            return;
        }

        playerAnimator.SetFloat(parameterName, value);
    }

    private void PlayAnimatorTrigger(string triggerName)
    {
        if (
            playerAnimator == null ||
            string.IsNullOrWhiteSpace(triggerName) ||
            !HasAnimatorParameter(
                triggerName,
                AnimatorControllerParameterType.Trigger
            )
        )
        {
            return;
        }

        playerAnimator.SetTrigger(triggerName);
    }

    private bool HasAnimatorParameter(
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

    private bool SpacePressedThisFrame()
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

    private void SetCutsceneCollidersEnabled(bool enabled)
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

        SetIdleAnimation();
        RestorePlayerControls();

        IsPlaying = false;
        cutsceneRoutine = null;

        SetCutsceneCollidersEnabled(true);

        if (!completedNormally)
        {
            return;
        }

        if (playOnlyOncePerNewGame)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        onCutsceneFinished?.Invoke();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    private void OnDisable()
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

        FinishCutscene(false);
    }

    [ContextMenu("Reset Cutscene Ini untuk Testing")]
    public void ResetCutsceneForTesting()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();
        SetCutsceneCollidersEnabled(false);

        Debug.Log(
            "Status Simple Cutscene berhasil dihapus.",
            this
        );
    }
}

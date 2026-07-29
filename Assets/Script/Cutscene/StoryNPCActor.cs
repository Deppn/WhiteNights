using System.Collections;
using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public sealed class StoryNPCActor : MonoBehaviour
{
    [Header("Identitas")]
    [SerializeField]
    private string actorId = "Female_Room3";

    [Header("Visual NPC")]
    [Tooltip(
        "Isi child yang berisi SpriteRenderer dan Animator. " +
        "Jangan isi dengan root NPC karena root harus tetap aktif."
    )]
    [SerializeField]
    private GameObject visualRoot;

    [SerializeField]
    private Animator animator;

    [SerializeField]
    private SpriteRenderer spriteRenderer;

    [Tooltip(
        "Collider fisik dan trigger dialog yang ikut dimatikan saat NPC hilang."
    )]
    [SerializeField]
    private Collider[] npcColliders;

    [Header("Kemunculan Berdasarkan Story Stage")]
    [SerializeField]
    private bool useStoryStageVisibility;

    [Min(0)]
    [SerializeField]
    private int visibleFromStage;

    [Tooltip("-1 berarti NPC tidak memiliki batas stage untuk menghilang.")]
    [SerializeField]
    private int hiddenFromStage = -1;

    [SerializeField]
    private bool defaultVisible = true;

    [Header("Gerakan")]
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

    private readonly Dictionary<Collider, bool> colliderDefaultStates =
        new Dictionary<Collider, bool>();

    private CharacterController characterController;
    private Vector3 lastDirection = Vector3.back;
    private bool cutsceneBusy;
    private bool hasWarnedAboutInactiveParent;

    public bool IsMoving { get; private set; }
    public bool IsVisible { get; private set; }
    public bool IsBusy => cutsceneBusy || IsMoving;
    public bool CanTalk => IsVisible && !IsBusy;
    public string ActorId => actorId;

    private void Reset()
    {
        animator = GetComponentInChildren<Animator>(true);
        spriteRenderer =
            GetComponentInChildren<SpriteRenderer>(true);
        npcColliders = GetComponentsInChildren<Collider>(true);

        if (animator != null)
        {
            visualRoot = animator.gameObject;
        }
        else if (spriteRenderer != null)
        {
            visualRoot = spriteRenderer.gameObject;
        }
    }

    private void Awake()
    {
        ResolveReferences();
        RememberColliderStates();
        ApplyVisibilityFromStoryStage();
    }

    private void OnEnable()
    {
        StoryProgressManager.StoryStageChanged +=
            HandleStoryStageChanged;
    }

    private void OnDisable()
    {
        StoryProgressManager.StoryStageChanged -=
            HandleStoryStageChanged;

        StopMovement();
    }

    private void ResolveReferences()
    {
        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>(true);
        }

        if (spriteRenderer == null)
        {
            spriteRenderer =
                GetComponentInChildren<SpriteRenderer>(true);
        }

        if (visualRoot == null)
        {
            if (animator != null)
            {
                visualRoot = animator.gameObject;
            }
            else if (spriteRenderer != null)
            {
                visualRoot = spriteRenderer.gameObject;
            }
        }

        if (visualRoot == gameObject)
        {
            Debug.LogWarning(
                $"[StoryNPCActor] Visual Root '{actorId}' menunjuk ke root NPC. " +
                "Root tidak akan dinonaktifkan supaya script tetap dapat " +
                "memunculkan NPC. Sebaiknya buat child bernama VisualRoot.",
                this
            );
        }

        if (
            npcColliders == null ||
            npcColliders.Length == 0
        )
        {
            npcColliders =
                GetComponentsInChildren<Collider>(true);
        }

        characterController =
            GetComponent<CharacterController>();
    }

    private void RememberColliderStates()
    {
        colliderDefaultStates.Clear();

        if (npcColliders == null)
        {
            return;
        }

        for (int i = 0; i < npcColliders.Length; i++)
        {
            Collider current = npcColliders[i];

            if (
                current != null &&
                !colliderDefaultStates.ContainsKey(current)
            )
            {
                colliderDefaultStates.Add(
                    current,
                    current.enabled
                );
            }
        }
    }

    private void HandleStoryStageChanged(int newStage)
    {
        if (useStoryStageVisibility)
        {
            SetVisible(IsVisibleAtStage(newStage));
        }
    }

    private void ApplyVisibilityFromStoryStage()
    {
        bool shouldBeVisible = useStoryStageVisibility
            ? IsVisibleAtStage(StoryProgressManager.CurrentStage)
            : defaultVisible;

        SetVisible(shouldBeVisible);
    }

    private bool IsVisibleAtStage(int stage)
    {
        if (stage < visibleFromStage)
        {
            return false;
        }

        return hiddenFromStage < 0 || stage < hiddenFromStage;
    }

    public void SetCutsceneBusy(bool busy)
    {
        cutsceneBusy = busy;

        if (!busy && !IsMoving)
        {
            SetIdleAnimation();
        }
    }

    public void ShowActor()
    {
        /*
         * Component masih dapat dipanggil melalui referensi Inspector ketika
         * root GameObject sedang inactive. Aktifkan root lebih dahulu agar
         * VisualRoot benar-benar terlihat di Hierarchy.
         */
        if (!gameObject.activeSelf)
        {
            gameObject.SetActive(true);
        }

        SetVisible(true);
    }

    public void HideActor()
    {
        SetVisible(false);
    }

    public void SetVisible(bool visible)
    {
        ResolveReferences();

        IsVisible = visible;

        if (visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.SetActive(visible);
        }
        else
        {
            SpriteRenderer[] renderers =
                GetComponentsInChildren<SpriteRenderer>(true);

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    renderers[i].enabled = visible;
                }
            }

            if (animator != null)
            {
                animator.enabled = visible;
            }
        }

        /*
         * VisualRoot yang aktif belum cukup jika komponen SpriteRenderer atau
         * Animator sebelumnya dimatikan lewat Inspector. Aktifkan komponen
         * utama secara eksplisit saat Show dipanggil.
         */
        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = visible;
        }

        if (animator != null)
        {
            animator.enabled = visible;
        }

        foreach (
            KeyValuePair<Collider, bool> pair
            in colliderDefaultStates
        )
        {
            if (pair.Key != null)
            {
                pair.Key.enabled = visible && pair.Value;
            }
        }

        if (!visible)
        {
            StopMovement();
        }

        if (
            visible &&
            !gameObject.activeInHierarchy &&
            !hasWarnedAboutInactiveParent
        )
        {
            hasWarnedAboutInactiveParent = true;

            Debug.LogWarning(
                $"[StoryNPCActor] '{actorId}' sudah di-Show tetapi parent " +
                "GameObject masih inactive. Aktifkan seluruh parent NPC di Hierarchy.",
                this
            );
        }
    }

    public IEnumerator MoveToPoint(
        Transform target,
        bool run
    )
    {
        if (target == null || !IsVisible)
        {
            yield break;
        }

        ResolveReferences();

        IsMoving = true;

        float elapsed = 0f;
        float selectedSpeed = run ? runSpeed : walkSpeed;
        float animatorSpeed = run
            ? runAnimatorValue
            : walkAnimatorValue;

        bool arrived = false;

        while (
            elapsed < maximumMoveDuration &&
            IsVisible &&
            isActiveAndEnabled
        )
        {
            Vector3 targetPosition = target.position;

            if (keepCurrentY)
            {
                targetPosition.y = transform.position.y;
            }

            Vector3 difference =
                targetPosition - transform.position;

            float distance = difference.magnitude;

            if (distance <= stoppingDistance)
            {
                arrived = true;
                break;
            }

            Vector3 direction = difference.normalized;
            lastDirection = direction;

            UpdateMoveAnimation(direction, animatorSpeed);

            float stepDistance = Mathf.Min(
                distance,
                selectedSpeed * Time.unscaledDeltaTime
            );

            Vector3 movement = direction * stepDistance;

            if (
                characterController != null &&
                characterController.enabled
            )
            {
                characterController.Move(movement);
            }
            else
            {
                transform.position += movement;
            }

            elapsed += Time.unscaledDeltaTime;
            yield return null;
        }

        SetIdleAnimation();
        IsMoving = false;

        if (!arrived)
        {
            Debug.LogWarning(
                $"[StoryNPCActor] '{actorId}' tidak mencapai " +
                $"point '{target.name}'. Periksa collider atau posisi point.",
                this
            );
        }
    }

    public void StopMovement()
    {
        IsMoving = false;
        SetIdleAnimation();
    }

    public void FaceTowards(Vector3 worldPosition)
    {
        Vector3 direction = worldPosition - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude <= 0.0001f)
        {
            return;
        }

        lastDirection = direction.normalized;
        SetIdleAnimation();
    }

    public void PlayTrigger(string triggerName)
    {
        if (
            animator == null ||
            string.IsNullOrWhiteSpace(triggerName) ||
            !HasAnimatorParameter(
                triggerName,
                AnimatorControllerParameterType.Trigger
            )
        )
        {
            return;
        }

        animator.SetTrigger(triggerName);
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
            spriteRenderer != null &&
            Mathf.Abs(direction.x) > 0.001f
        )
        {
            spriteRenderer.flipX = direction.x > 0f;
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
            animator == null ||
            string.IsNullOrWhiteSpace(parameterName) ||
            !HasAnimatorParameter(
                parameterName,
                AnimatorControllerParameterType.Float
            )
        )
        {
            return;
        }

        animator.SetFloat(parameterName, value);
    }

    private bool HasAnimatorParameter(
        string parameterName,
        AnimatorControllerParameterType parameterType
    )
    {
        if (animator == null)
        {
            return false;
        }

        AnimatorControllerParameter[] parameters =
            animator.parameters;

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

    [ContextMenu("Show NPC")]
    private void ShowForTesting()
    {
        ShowActor();
    }

    [ContextMenu("Hide NPC")]
    private void HideForTesting()
    {
        HideActor();
    }

    [ContextMenu("Debug Kondisi Visual NPC")]
    private void DebugVisualState()
    {
        Debug.Log(
            $"[StoryNPCActor] ActorId={actorId}, " +
            $"StoryStage={StoryProgressManager.CurrentStage}, " +
            $"RootActiveSelf={gameObject.activeSelf}, " +
            $"RootActiveHierarchy={gameObject.activeInHierarchy}, " +
            $"VisualRoot={(visualRoot != null ? visualRoot.name : "NULL")}, " +
            $"VisualActive={(visualRoot != null && visualRoot.activeInHierarchy)}, " +
            $"Sprite={(spriteRenderer != null ? spriteRenderer.name : "NULL")}, " +
            $"SpriteEnabled={(spriteRenderer != null && spriteRenderer.enabled)}, " +
            $"SpriteAssigned={(spriteRenderer != null && spriteRenderer.sprite != null)}, " +
            $"AnimatorEnabled={(animator != null && animator.enabled)}, " +
            $"IsVisible={IsVisible}, IsBusy={IsBusy}",
            this
        );
    }
}

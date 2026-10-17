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

    [HideInInspector, SerializeField]
    private bool keepCurrentY = true; // Retained only for old scene serialization.

    [Header("Navigasi Cutscene dan Lantai")]
    public CutsceneNavigationSettings navigation = new CutsceneNavigationSettings();
    public bool LastMoveSucceeded { get; private set; }
    [Tooltip("Datang ke tujuan cutscene lewat jaringan jalan desa bila tersedia. Jika OFF, gunakan Route Points/NavMesh lama.")]
    public bool useSharedVillagePaths = true;

    [Tooltip("Arah asli sprite samping. Jika ada TownNPC, gunakan pengaturan milik TownNPC.")]
    public bool sideSpriteFacesLeft = true;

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
    private Vector3 lastViewCardinal;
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
        var townNpc = GetComponent<TownNPC>();
        if (townNpc != null && townNpc.enabled) townNpc.RefreshPresence();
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

    public void ConfigureTravelActor(string id)
    {
        actorId = id; useStoryStageVisibility = false; defaultVisible = true; keepCurrentY = false;
    }

    public void SetTravelAnimation(Vector3 direction, float speed)
    {
        if (IsBusy) return;
        if (direction.sqrMagnitude > 0.000001f) lastDirection = direction.normalized;
        UpdateMoveAnimation(lastDirection, speed > 0.03f ? (speed > walkSpeed + 0.3f ? runAnimatorValue : walkAnimatorValue) : 0f);
    }

    public void SetCutsceneBusy(bool busy)
    {
        if (busy && !cutsceneBusy) GetComponent<WanderingNPC>()?.ReclaimForCutscene();
        bool released = cutsceneBusy && !busy;
        cutsceneBusy = busy;
        if (busy && IsVisible && CutsceneNavigation.TryPosition(transform, transform.position, navigation, out var grounded))
            CutsceneNavigation.Place(transform, characterController, grounded);

        if (!busy && !IsMoving)
        {
            SetIdleAnimation();
        }
        if (released) GetComponent<WanderingNPC>()?.ReturnToWanderingArea();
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

    public IEnumerator MoveToPoint(Transform target, bool run)
    {
        LastMoveSucceeded = false;
        if (target == null || !IsVisible) yield break;
        ResolveReferences();
        IsMoving = true;
        var result = new CutsceneNavigation.Result();
        float speed = run ? runSpeed : walkSpeed;
        float animationSpeed = run ? runAnimatorValue : walkAnimatorValue;
        System.Action<Vector3> animate = direction =>
        {
            if (direction.sqrMagnitude > 0f) lastDirection = direction;
            UpdateMoveAnimation(lastDirection, direction.sqrMagnitude > 0f ? animationSpeed : 0f);
        };
        System.Func<bool> canContinue = () => target != null && IsVisible && isActiveAndEnabled && IsMoving;
        TownPathNetwork network = null;
        if (useSharedVillagePaths)
        {
            var wander = GetComponent<WanderingNPC>();
            network = wander != null ? wander.sharedPaths : null;
            if (network == null || !network.isActiveAndEnabled || network.gameObject.scene != gameObject.scene)
                network = TownPathNetwork.FindFor(gameObject);
        }
        if (network != null)
            yield return network.MoveAlongPath(transform, characterController, target.position, navigation,
                speed, stoppingDistance, maximumMoveDuration, animate, canContinue, result);
        else
            yield return CutsceneNavigation.Move(transform, characterController, target, navigation,
                speed, stoppingDistance, maximumMoveDuration, animate, canContinue, result);
        LastMoveSucceeded = result.arrived;
        StopMovement();
        if (!LastMoveSucceeded) Debug.LogWarning($"[StoryNPCActor] '{actorId}' menuju '{target?.name}': {result.reason}", this);
    }

    public void StopMovement()
    {
        IsMoving = false;
        SetIdleAnimation();
    }

    // Dipakai saat cutscene di-skip: langsung pindahkan NPC ke titik
    // tujuan tanpa animasi jalan, bukan MoveToPoint yang berjalan
    // bertahap lewat coroutine.
    public bool SnapToPoint(Transform target)
    {
        if (target == null || !IsVisible) return false;
        ResolveReferences();
        bool placed = CutsceneNavigation.Snap(transform, characterController, target.position, navigation);
        StopMovement();
        return placed;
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
        Vector3 view = StableView(direction);

        SetAnimatorFloat(moveXParameter, view.x);
        SetAnimatorFloat(moveYParameter, view.z);
        SetAnimatorFloat(speedParameter, animatorSpeed);

        ApplySpriteFlip(view);
    }

    // Diagonal walking (e.g. following Ivo down-left) must not alternate between
    // the left and down clips every frame.
    private Vector3 StableView(Vector3 worldDirection)
    {
        lastViewCardinal = NPCSpriteFacing.StableCardinal(
            NPCSpriteFacing.WorldToView(worldDirection),
            lastViewCardinal
        );

        return lastViewCardinal;
    }

    private void SetIdleAnimation()
    {
        Vector3 view = StableView(lastDirection);

        SetAnimatorFloat(moveXParameter, view.x);
        SetAnimatorFloat(moveYParameter, view.z);
        SetAnimatorFloat(speedParameter, 0f);
        ApplySpriteFlip(view);
    }

    private void ApplySpriteFlip(Vector3 view)
    {
        var town = GetComponent<TownNPC>();
        NPCSpriteFacing.ApplyFlip(spriteRenderer, view, town != null ? town.sideSpriteFacesLeft : sideSpriteFacesLeft);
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

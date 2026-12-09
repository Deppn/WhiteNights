
using UnityEngine;

public class PlayerWalk : MonoBehaviour
{
    public float walkSpeed = 2.5f;
    public float runSpeed = 4.5f;

    public Animator animator;
    public SpriteRenderer spriteRenderer;

    [Header("Root yang Digerakkan")]
    [Tooltip(
        "Isi dengan root Player yang memiliki collider/CharacterController. " +
        "Jika kosong, otomatis memakai Player Root dari PersistentPlayerRig."
    )]
    [SerializeField]
    private Transform movementRoot;

    [Header("Character Controller")]
    [Tooltip(
        "ON: bila root belum punya CharacterController, dibuat otomatis " +
        "dari ukuran CapsuleCollider karakter. CharacterController yang " +
        "terlanjur dipasang di child (mis. Mc) dipindahkan ke root, " +
        "karena rig selalu menggerakkan root."
    )]
    [SerializeField]
    private bool autoSetupCharacterController = true;

    [Tooltip(
        "Tinggi anak tangga maksimum yang bisa dinaiki langsung. " +
        "Anak tangga yang lebih tinggi butuh collider ramp tak terlihat."
    )]
    [Min(0f)]
    [SerializeField]
    private float stepOffset = 0.3f;

    [Tooltip("Kemiringan maksimum yang bisa didaki, dalam derajat.")]
    [Range(0f, 89f)]
    [SerializeField]
    private float slopeLimit = 50f;

    [Header("Gravitasi")]
    [SerializeField]
    private float gravity = -20f;

    [Tooltip(
        "Dorongan ke bawah saat menapak supaya karakter menempel ke " +
        "tangga dan turunan, bukan melayang lalu jatuh per anak tangga."
    )]
    [Min(0f)]
    [SerializeField]
    private float groundStickSpeed = 4f;

    private CharacterController movementController;
    private float verticalVelocity;
    private bool physicsPrepared;

    Vector3 moveDir;
    Vector3 lastDir = Vector3.down;

    /// <summary>ON: input gerak diabaikan (dipakai selama gerakan serangan field).</summary>
    public bool LockMovement { get; set; }

    /// <summary>Arah hadap MC di dunia (dari arah gerak terakhir, mengikuti sisi kamera).</summary>
    public Vector3 FacingWorld
    {
        get
        {
            var view = new Vector3(lastDir.x, 0f, lastDir.z);
            if (view.sqrMagnitude < 0.01f) view = Vector3.back;
            Vector3 world = OctopathCamera.ViewToWorld(view.normalized);
            world.y = 0f;
            return world.sqrMagnitude > 0.0001f ? world.normalized : Vector3.back;
        }
    }

    /// <summary>
    /// Menghadapkan MC ke arah dunia tertentu, dibulatkan ke 4 arah animasi
    /// (dipakai serangan field yang membidik simbol musuh).
    /// </summary>
    public void FaceWorld(Vector3 worldDirection)
    {
        worldDirection.y = 0f;
        if (worldDirection.sqrMagnitude < 0.0001f) return;

        Vector3 view = OctopathCamera.WorldToView(worldDirection.normalized);
        lastDir = Mathf.Abs(view.x) > Mathf.Abs(view.z)
            ? new Vector3(Mathf.Sign(view.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(view.z));

        if (animator != null)
        {
            animator.SetFloat("MoveX", lastDir.x);
            animator.SetFloat("MoveY", lastDir.z);
        }

        if (spriteRenderer != null && lastDir.x != 0f) spriteRenderer.flipX = lastDir.x > 0f;
    }

    private void Awake()
    {
        ResolveMovementRoot();
    }

    private void Start()
    {
        ResolveMovementRoot();
    }

    private void ResolveMovementRoot()
    {
        if (movementRoot == null)
        {
            PersistentPlayerRig rig =
                GetComponentInParent<PersistentPlayerRig>();

            if (
                rig != null &&
                rig.PlayerTransform != null
            )
            {
                movementRoot = rig.PlayerTransform;
            }
            else
            {
                movementRoot = transform;
            }
        }

        movementController =
            movementRoot.GetComponent<CharacterController>();

        if (physicsPrepared)
        {
            return;
        }

        if (
            movementController == null &&
            autoSetupCharacterController
        )
        {
            movementController = CreateRootController();
        }

        PreparePhysicsForController();
        physicsPrepared = true;
    }

    /// <summary>
    /// Membuat CharacterController di root. Ukurannya diambil dari
    /// CharacterController yang terlanjur ada di child, atau dari
    /// CapsuleCollider karakter.
    /// </summary>
    private CharacterController CreateRootController()
    {
        CharacterController childController =
            movementRoot.GetComponentInChildren<CharacterController>(true);

        CapsuleCollider capsule =
            movementRoot.GetComponentInChildren<CapsuleCollider>(true);

        CharacterController controller =
            movementRoot.gameObject.AddComponent<CharacterController>();

        Vector3 rootScale = movementRoot.lossyScale;

        float rootScaleXZ = Mathf.Max(
            Mathf.Abs(rootScale.x),
            Mathf.Abs(rootScale.z),
            0.0001f
        );

        float rootScaleY = Mathf.Max(Mathf.Abs(rootScale.y), 0.0001f);

        if (childController != null)
        {
            Transform source = childController.transform;
            Vector3 scale = source.lossyScale;

            controller.center = movementRoot.InverseTransformPoint(
                source.TransformPoint(childController.center)
            );

            controller.radius =
                childController.radius *
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) /
                rootScaleXZ;

            controller.height =
                childController.height * Mathf.Abs(scale.y) /
                rootScaleY;

            childController.enabled = false;

            Debug.LogWarning(
                "[PlayerWalk] CharacterController ada di " + source.name +
                ", padahal yang digerakkan rig adalah " +
                movementRoot.name + ". Controller dipindahkan ke root.",
                this
            );
        }
        else if (capsule != null)
        {
            Transform source = capsule.transform;
            Vector3 scale = source.lossyScale;

            controller.center = movementRoot.InverseTransformPoint(
                source.TransformPoint(capsule.center)
            );

            controller.radius =
                capsule.radius *
                Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) /
                rootScaleXZ;

            controller.height =
                capsule.height * Mathf.Abs(scale.y) / rootScaleY;
        }

        controller.height = Mathf.Max(
            controller.height,
            controller.radius * 2f
        );

        controller.stepOffset = Mathf.Min(
            stepOffset,
            controller.height
        );

        controller.slopeLimit = slopeLimit;
        controller.skinWidth = Mathf.Max(0.01f, controller.radius * 0.1f);
        controller.minMoveDistance = 0f;

        return controller;
    }

    /// <summary>
    /// CharacterController tidak boleh berdampingan dengan Rigidbody
    /// dinamis. Rigidbody bergravitasi di child menarik karakter turun di
    /// permukaan miring, itulah yang membuatnya meluncur di tangga.
    /// </summary>
    private void PreparePhysicsForController()
    {
        if (movementController == null)
        {
            return;
        }

        movementController.stepOffset = Mathf.Min(
            stepOffset,
            movementController.height
        );

        movementController.slopeLimit = slopeLimit;

        Rigidbody[] bodies =
            movementRoot.GetComponentsInChildren<Rigidbody>(true);

        for (int i = 0; i < bodies.Length; i++)
        {
            if (!bodies[i].isKinematic)
            {
                bodies[i].linearVelocity = Vector3.zero;
                bodies[i].angularVelocity = Vector3.zero;
            }

            bodies[i].useGravity = false;
            bodies[i].isKinematic = true;
        }

        Collider[] colliders =
            movementRoot.GetComponentsInChildren<Collider>(true);

        for (int i = 0; i < colliders.Length; i++)
        {
            Collider other = colliders[i];

            if (
                other == null ||
                other == movementController ||
                other.isTrigger
            )
            {
                continue;
            }

            Physics.IgnoreCollision(movementController, other, true);
        }
    }

    void Update()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");

        /*
         * Input dibaca sebagai arah layar, lalu diputar mengikuti sisi
         * kamera yang sedang aktif. Tekan atas selalu berarti menjauh dari
         * kamera, jadi kontrol ikut berubah saat kamera pindah sisi.
         */
        moveDir = new Vector3(x, 0, z).normalized;
        // Serangan field (FieldStrike) menahan langkah sebentar; gravitasi tetap jalan.
        if (LockMovement) moveDir = Vector3.zero;
        // Shift berlari; dengan Always Run (menu Pause > Settings) Shift berjalan.
        bool isRunning = Input.GetKey(KeyCode.LeftShift) != GameSettings.AlwaysRun;

        float speedParam = 0f;

        if (moveDir.sqrMagnitude > 0.01f)
        {
            /*
             * Animator 4 arah: diagonal persis membuat klip kiri dan bawah
             * sama berat sehingga sprite berkedip di antara keduanya. Arah
             * animasi dikunci ke 4 arah dan diagonal mempertahankan sumbu
             * sebelumnya; gerakannya sendiri tetap diagonal.
             */
            lastDir = NPCSpriteFacing.StableCardinal(moveDir, lastDir);

            animator.SetFloat("MoveX", lastDir.x);
            animator.SetFloat("MoveY", lastDir.z);

            speedParam = isRunning ? 1f : 0.5f;

            if (lastDir.x != 0)
                spriteRenderer.flipX = lastDir.x > 0;
        }
        else
        {
            animator.SetFloat("MoveX", lastDir.x);
            animator.SetFloat("MoveY", lastDir.z);
        }

        animator.SetFloat("Speed", speedParam);

        float moveSpeed = isRunning ? runSpeed : walkSpeed;

        Vector3 worldDirection =
            OctopathCamera.ViewToWorld(moveDir);

        Vector3 movement =
            worldDirection * moveSpeed * Time.deltaTime;

        if (
            movementController != null &&
            movementController.enabled
        )
        {
            if (
                movementController.isGrounded &&
                verticalVelocity < 0f
            )
            {
                verticalVelocity = -groundStickSpeed;
            }
            else
            {
                verticalVelocity += gravity * Time.deltaTime;
            }

            movement.y = verticalVelocity * Time.deltaTime;
            movementController.Move(movement);
        }
        else
        {
            movementRoot.position += movement;
        }
    }

    private void OnDisable()
    {
        moveDir = Vector3.zero;
        verticalVelocity = 0f;

        // Conversations disable movement before showing their first line.
        // Clear locomotion too, so the sprite cannot keep running in place.
        if (animator != null)
        {
            animator.SetFloat("Speed", 0f);
        }
    }
}

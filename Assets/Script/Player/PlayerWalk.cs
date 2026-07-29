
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

    private CharacterController movementController;

    Vector3 moveDir;
    Vector3 lastDir = Vector3.down;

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
    }

    void Update()
    {
        float x = Input.GetAxisRaw("Horizontal");
        float z = Input.GetAxisRaw("Vertical");

        moveDir = new Vector3(x, 0, z).normalized;
        bool isRunning = Input.GetKey(KeyCode.LeftShift);

        float speedParam = 0f;

        if (moveDir.sqrMagnitude > 0.01f)
        {
            lastDir = moveDir;

            animator.SetFloat("MoveX", moveDir.x);
            animator.SetFloat("MoveY", moveDir.z);

            speedParam = isRunning ? 1f : 0.5f;

            if (moveDir.x != 0)
                spriteRenderer.flipX = moveDir.x > 0;
        }
        else
        {
            animator.SetFloat("MoveX", lastDir.x);
            animator.SetFloat("MoveY", lastDir.z);
        }

        animator.SetFloat("Speed", speedParam);

        float moveSpeed = isRunning ? runSpeed : walkSpeed;
        Vector3 movement =
            moveDir * moveSpeed * Time.deltaTime;

        if (
            movementController != null &&
            movementController.enabled
        )
        {
            movementController.Move(movement);
        }
        else
        {
            movementRoot.position += movement;
        }
    }
}

using UnityEngine;

[DisallowMultipleComponent]
public class OctopathCamera : MonoBehaviour
{
    [Header("Target")]
    public Transform target;

    [Tooltip(
        "Mencari GameObject yang memiliki PlayerWalk aktif. " +
        "Aktifkan agar kamera tidak mengikuti root persistent yang diam."
    )]
    [SerializeField]
    private bool autoFindActivePlayer = true;

    [Min(0.05f)]
    [SerializeField]
    private float targetSearchInterval = 0.25f;

    [Header("Offset")]
    public Vector3 offset = new Vector3(0f, 8f, -8f);

    [Header("Follow")]
    [Min(0f)]
    public float followSpeed = 8f;

    [Header("Look Ahead")]
    [Min(0f)]
    public float lookAheadDistance = 0.8f;

    [Min(0f)]
    public float lookAheadLerp = 6f;

    private Vector3 lookAhead;
    private Vector3 lastTargetPosition;
    private float nextTargetSearchTime;
    private PlayerWalk trackedMovement;

    private void OnEnable()
    {
        RefreshTarget(true);
    }

    private void Start()
    {
        RefreshTarget(true);
    }

    public void SetTarget(
        Transform newTarget,
        bool snapImmediately = true
    )
    {
        trackedMovement = FindMovementOnTarget(newTarget);

        target =
            trackedMovement != null &&
            trackedMovement.isActiveAndEnabled
                ? trackedMovement.transform
                : newTarget;

        if (target != null)
        {
            lastTargetPosition = target.position;
        }

        if (snapImmediately)
        {
            SnapToTarget();
        }
    }

    public void RefreshTarget(bool snapImmediately = true)
    {
        nextTargetSearchTime =
            Time.unscaledTime + targetSearchInterval;

        /*
         * Target yang sudah diberikan PersistentPlayerRig/Inspector harus
         * dipertahankan. Pada proyek ini target tersebut adalah child Mc.
         */
        if (
            target != null &&
            target.gameObject.activeInHierarchy
        )
        {
            lastTargetPosition = target.position;

            if (snapImmediately)
            {
                SnapToTarget();
            }

            return;
        }

        PlayerWalk activeMovement =
            FindActivePlayerMovement();

        if (activeMovement != null)
        {
            if (
                target != activeMovement.transform ||
                trackedMovement != activeMovement
            )
            {
                SetTarget(
                    activeMovement.transform,
                    snapImmediately
                );
            }

            return;
        }

        if (target != null)
        {
            trackedMovement = FindMovementOnTarget(target);
            lastTargetPosition = target.position;

            if (snapImmediately)
            {
                SnapToTarget();
            }

            return;
        }

        GameObject taggedPlayer = FindTaggedPlayer();

        if (taggedPlayer != null)
        {
            SetTarget(
                taggedPlayer.transform,
                snapImmediately
            );
        }
    }

    public void SnapToTarget()
    {
        if (target == null)
        {
            return;
        }

        lookAhead = Vector3.zero;
        lastTargetPosition = target.position;
        transform.position = target.position + offset;
    }

    private void LateUpdate()
    {
        if (
            autoFindActivePlayer &&
            (
                Time.unscaledTime >= nextTargetSearchTime ||
                target == null ||
                !target.gameObject.activeInHierarchy
            )
        )
        {
            RefreshTarget(false);
        }

        if (target == null)
        {
            return;
        }

        Vector3 targetMovement =
            target.position - lastTargetPosition;

        lastTargetPosition = target.position;
        targetMovement.y = 0f;

        Vector3 desiredLookAhead = Vector3.zero;

        if (targetMovement.sqrMagnitude > 0.000001f)
        {
            desiredLookAhead =
                targetMovement.normalized *
                lookAheadDistance;
        }

        float lookAheadFactor =
            1f - Mathf.Exp(
                -lookAheadLerp * Time.deltaTime
            );

        lookAhead = Vector3.Lerp(
            lookAhead,
            desiredLookAhead,
            lookAheadFactor
        );

        Vector3 desiredPosition =
            target.position + offset + lookAhead;

        float followFactor =
            followSpeed <= 0f
                ? 1f
                : 1f - Mathf.Exp(
                    -followSpeed * Time.deltaTime
                );

        transform.position = Vector3.Lerp(
            transform.position,
            desiredPosition,
            followFactor
        );
    }

    private static PlayerWalk FindMovementOnTarget(
        Transform targetTransform
    )
    {
        if (targetTransform == null)
        {
            return null;
        }

        PlayerWalk movement =
            targetTransform.GetComponent<PlayerWalk>();

        if (movement == null)
        {
            movement =
                targetTransform.GetComponentInChildren<PlayerWalk>(true);
        }

        return movement;
    }

    private static PlayerWalk FindActivePlayerMovement()
    {
        PlayerWalk[] movements =
            Object.FindObjectsByType<PlayerWalk>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < movements.Length; i++)
        {
            PlayerWalk movement = movements[i];

            if (
                movement != null &&
                movement.isActiveAndEnabled &&
                movement.gameObject.activeInHierarchy
            )
            {
                return movement;
            }
        }

        return null;
    }

    private static GameObject FindTaggedPlayer()
    {
        try
        {
            return GameObject.FindGameObjectWithTag("Player");
        }
        catch (UnityException)
        {
            return null;
        }
    }
}

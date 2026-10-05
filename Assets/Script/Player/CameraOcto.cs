using UnityEngine;

/// <summary>
/// Empat sisi sudut pandang kamera yang mengelilingi karakter.
/// Front adalah sudut awal yang diatur di scene, sisanya berputar 90 derajat.
/// </summary>
public enum CameraSide
{
    Front = 0,
    Right = 1,
    Back = 2,
    Left = 3
}

[DisallowMultipleComponent]
public class OctopathCamera : MonoBehaviour
{
    private static OctopathCamera instance;

    public static OctopathCamera Instance
    {
        get
        {
            if (instance == null)
            {
                instance =
                    FindAnyObjectByType<OctopathCamera>(
                        FindObjectsInactive.Exclude
                    );
            }

            return instance;
        }
    }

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

    [Header("Sudut Pandang (4 Sisi)")]
    [Tooltip(
        "Sisi awal saat scene dimulai. Front memakai sudut kamera yang " +
        "sudah diatur di scene, sisi lain berputar kelipatan 90 derajat."
    )]
    public CameraSide startSide = CameraSide.Front;

    [Tooltip("OFF: pemain tidak bisa memutar kamera sendiri.")]
    public bool allowPlayerRotation = true;

    public KeyCode rotateLeftKey = KeyCode.Q;

    public KeyCode rotateRightKey = KeyCode.E;

    [Tooltip("Makin besar makin cepat perpindahan sudutnya.")]
    [Min(0.5f)]
    public float rotationSpeed = 7f;

    [Tooltip(
        "OFF: kamera tetap memakai rotasi yang diatur di scene dan hanya " +
        "posisinya yang berputar. ON: rotasi kamera ikut berputar."
    )]
    public bool rotateCameraTransform = true;

    [Header("Billboard Otomatis")]
    [Tooltip(
        "ON: setiap sprite berdiri di scene diberi CameraFacingBillboard " +
        "saat scene dimuat, supaya karakter dan NPC selalu menghadap " +
        "kamera di keempat sisi. Sprite yang rebah di lantai dilewati."
    )]
    public bool autoBillboardSprites = true;

    private Vector3 lookAhead;
    private Vector3 lastTargetPosition;
    private float nextTargetSearchTime;
    private PlayerWalk trackedMovement;

    private Transform focusOverride;
    private CameraSide side;
    private float baseYaw;
    private float basePitch;
    private float baseRoll;
    private float currentYaw;
    private bool initialised;

    /// <summary>Sisi kamera yang sedang aktif.</summary>
    public CameraSide Side => side;

    /// <summary>
    /// Rotasi untuk mengubah arah input pemain menjadi arah dunia.
    /// Dipakai PlayerWalk supaya kontrol ikut berputar bersama kamera.
    /// </summary>
    public Quaternion ViewRotation =>
        Quaternion.Euler(0f, currentYaw - baseYaw, 0f);

    public static Quaternion MovementRotation
    {
        get
        {
            OctopathCamera camera = Instance;

            return camera != null
                ? camera.ViewRotation
                : Quaternion.identity;
        }
    }

    /// <summary>
    /// Selisih derajat antara sudut kamera sekarang dan sudut awal scene.
    /// Dipakai billboard sprite supaya tetap menghadap kamera.
    /// </summary>
    public float YawOffset => currentYaw - baseYaw;

    public static float ViewYawOffset
    {
        get
        {
            OctopathCamera camera = Instance;

            return camera != null ? camera.YawOffset : 0f;
        }
    }

    /// <summary>Arah layar menjadi arah dunia.</summary>
    public static Vector3 ViewToWorld(Vector3 viewDirection)
    {
        return MovementRotation * viewDirection;
    }

    /// <summary>Arah dunia menjadi arah layar.</summary>
    public static Vector3 WorldToView(Vector3 worldDirection)
    {
        return Quaternion.Inverse(MovementRotation) *
            worldDirection;
    }

    private void Awake()
    {
        instance = this;
        CacheBaseRotation();
    }

    private void OnEnable()
    {
        instance = this;
        CacheBaseRotation();
        SetSide(startSide, true);
        RefreshTarget(true);

        UnityEngine.SceneManagement.SceneManager.sceneLoaded +=
            OnSceneLoaded;

        InstallBillboards();
    }

    private void OnDisable()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded -=
            OnSceneLoaded;
    }

    private void OnSceneLoaded(
        UnityEngine.SceneManagement.Scene scene,
        UnityEngine.SceneManagement.LoadSceneMode mode
    )
    {
        InstallBillboards();
    }

    /// <summary>
    /// Memasang CameraFacingBillboard pada sprite yang berdiri. Tanpa ini,
    /// sprite datar terlihat terbalik dari sisi Back dan terlihat tipis
    /// dari sisi Left atau Right.
    /// </summary>
    public void InstallBillboards()
    {
        if (!autoBillboardSprites)
        {
            return;
        }

        SpriteRenderer[] renderers =
            FindObjectsByType<SpriteRenderer>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None
            );

        for (int i = 0; i < renderers.Length; i++)
        {
            SpriteRenderer renderer = renderers[i];

            if (
                renderer == null ||
                renderer.GetComponent<CameraFacingBillboard>() != null ||
                renderer.GetComponentInParent<Canvas>(true) != null
            )
            {
                continue;
            }

            // Sprite yang rebah di lantai tidak perlu menghadap kamera.
            if (Mathf.Abs(renderer.transform.forward.y) > 0.7f)
            {
                continue;
            }

            renderer.gameObject.AddComponent<CameraFacingBillboard>();
        }
    }

    private void Start()
    {
        RefreshTarget(true);
    }

    private void CacheBaseRotation()
    {
        if (initialised)
        {
            return;
        }

        Vector3 euler = transform.rotation.eulerAngles;

        basePitch = euler.x;
        baseYaw = euler.y;
        baseRoll = euler.z;
        currentYaw = baseYaw;
        side = startSide;
        initialised = true;
    }

    /// <summary>Pindah ke sisi tertentu.</summary>
    public void SetSide(CameraSide newSide, bool instant = false)
    {
        CacheBaseRotation();

        side = newSide;

        if (instant)
        {
            currentYaw = TargetYaw();
            ApplyRotation();
            SnapToTarget();
        }
    }

    /// <summary>
    /// Putar satu langkah. Nilai positif memutar searah jarum jam.
    /// </summary>
    public void RotateSide(int steps)
    {
        int next = ((int)side + steps) % 4;

        if (next < 0)
        {
            next += 4;
        }

        SetSide((CameraSide)next);
    }

    /// <summary>
    /// Kunci kamera pada objek lain, misalnya saat cutscene menyorot NPC
    /// atau benda. Panggil ClearFocus untuk kembali ke pemain.
    /// </summary>
    public void SetFocus(Transform focus, bool instant = false)
    {
        focusOverride = focus;

        if (instant)
        {
            SnapToTarget();
        }
    }

    public void ClearFocus(bool instant = false)
    {
        focusOverride = null;

        if (instant)
        {
            SnapToTarget();
        }
    }

    public Transform ActiveTarget =>
        focusOverride != null ? focusOverride : target;

    private float TargetYaw()
    {
        return baseYaw + (int)side * 90f;
    }

    private void ApplyRotation()
    {
        if (!rotateCameraTransform)
        {
            return;
        }

        transform.rotation = Quaternion.Euler(
            basePitch,
            currentYaw,
            baseRoll
        );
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
        Transform active = ActiveTarget;

        if (active == null)
        {
            return;
        }

        CacheBaseRotation();

        lookAhead = Vector3.zero;
        lastTargetPosition = active.position;

        transform.position =
            active.position + RotatedOffset();

        ApplyRotation();
    }

    private Vector3 RotatedOffset()
    {
        return Quaternion.Euler(0f, currentYaw - baseYaw, 0f) *
            offset;
    }

    private void HandleRotationInput()
    {
        if (!allowPlayerRotation)
        {
            return;
        }

        if (StoryCutsceneDirector.IsAnyCutscenePlaying)
        {
            return;
        }

        if (Input.GetKeyDown(rotateLeftKey))
        {
            RotateSide(-1);
        }
        else if (Input.GetKeyDown(rotateRightKey))
        {
            RotateSide(1);
        }
    }

    private void UpdateYaw()
    {
        float wanted = TargetYaw();

        if (Mathf.Abs(Mathf.DeltaAngle(currentYaw, wanted)) < 0.05f)
        {
            currentYaw = wanted;
        }
        else
        {
            float factor =
                1f - Mathf.Exp(-rotationSpeed * Time.deltaTime);

            currentYaw = Mathf.LerpAngle(
                currentYaw,
                wanted,
                factor
            );
        }

        ApplyRotation();
    }

    private void LateUpdate()
    {
        HandleRotationInput();
        UpdateYaw();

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

        Transform active = ActiveTarget;

        if (active == null)
        {
            return;
        }

        Vector3 targetMovement =
            active.position - lastTargetPosition;

        lastTargetPosition = active.position;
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
            active.position + RotatedOffset() + lookAhead;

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

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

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
    [Tooltip(
        "ON: titik tumpu kamera selalu tepat di MC. Tidak ada look-ahead dan " +
        "tidak ada kamera yang tertinggal ke kiri/kanan lalu memantul balik, " +
        "termasuk saat kamera diputar mouse. Hanya naik-turun (tangga) yang " +
        "dihaluskan sedikit. OFF: kamera mengikuti dengan Follow Speed dan Look Ahead."
    )]
    public bool lockOnTarget = true;

    [Tooltip("Kehalusan naik-turun saat Lock On Target (tangga, lereng). Makin besar makin cepat.")]
    [Min(1f)] public float verticalSmoothing = 14f;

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

    [Header("Free View (kamera bebas)")]
    [Tooltip(
        "ON: kamera bisa diputar bebas (tahan klik kanan lalu geser mouse, " +
        "tahan Q/E, atau stik kanan gamepad), dimiringkan naik-turun, dan " +
        "di-zoom dengan scroll. Klik tengah mengembalikan sudut awal. " +
        "OFF: 4 sisi tetap (Q/E memutar 90 derajat). Bisa dimatikan " +
        "pemain di Pause > Settings > Free Camera."
    )]
    public bool freeView = true;

    [Tooltip("Derajat putaran per piksel geseran mouse (klik kanan + geser).")]
    [Min(0.01f)] public float mouseOrbitSensitivity = 0.2f;

    [Tooltip("Derajat putaran per piksel gerakan mouse saat kursor dikunci (gaya Genshin, FieldCursor). Dikali Camera Sensitivity di Settings.")]
    [Min(0.01f)] public float mouseLookSensitivity = 0.12f;

    [Tooltip("Kecepatan putar saat Q/E ditahan (derajat per detik).")]
    [Min(1f)] public float keyOrbitSpeed = 120f;

    [Tooltip("Kecepatan putar stik kanan gamepad (derajat per detik).")]
    [Min(1f)] public float stickOrbitSpeed = 150f;

    [Tooltip(
        "Batas miring kamera relatif sudut scene (derajat): x = paling datar, y = paling menunduk. " +
        "Dibatasi supaya sprite karakter (billboard tegak) tetap menyatu dengan dunia 3D: " +
        "terlalu datar menembus lantai, terlalu menunduk membuat sprite terlihat seperti kartu."
    )]
    public Vector2 pitchLimits = new Vector2(-9f, 16f);

    [Tooltip("Batas zoom: x = paling dekat, y = paling jauh (1 = jarak scene).")]
    public Vector2 zoomLimits = new Vector2(0.5f, 1.5f);

    [Tooltip("Perubahan zoom per takik roda mouse. 0,1 dulu terlalu halus sehingga zoom tidak terasa.")]
    [Min(0.01f)] public float scrollZoomStep = 0.2f;

    [Tooltip("Kehalusan kamera mengikuti putaran bebas. Makin besar makin cepat.")]
    [Min(1f)] public float freeRotationSharpness = 14f;

    [Header("Billboard Otomatis")]
    [Tooltip(
        "ON: setiap sprite berdiri di scene diberi CameraFacingBillboard " +
        "saat scene dimuat, supaya karakter dan NPC selalu menghadap " +
        "kamera di keempat sisi. Sprite yang rebah di lantai dilewati."
    )]
    public bool autoBillboardSprites = true;

    [Header("Transisi Fokus Cutscene")]
    [Tooltip(
        "Lama kamera berpindah saat fokus cutscene berganti, ke objek lain " +
        "atau kembali ke MC. Gerakannya pelan di awal dan akhir. " +
        "0 = langsung mengikuti dengan Follow Speed seperti biasa. " +
        "Step dengan Camera Instant tetap langsung pindah."
    )]
    [Min(0f)]
    public float focusTransitionDuration = 1.2f;

    [Header("Developer: Camera Wall Clipping Prevention")]
    [Tooltip(
        "ON: saat kamera menabrak atau masuk ke objek pada Collision " +
        "Layers, kamera maju mendekati karakter sampai keluar dari objek " +
        "tersebut, supaya tidak ada tembok yang terpotong di layar."
    )]
    public bool wallClippingPrevention = true;

    [Tooltip(
        "OFF: kamera hanya maju saat kamera sendiri menyentuh objek. " +
        "Objek yang sekadar menghalangi pandangan dibiarkan dan " +
        "ditangani CameraObstacleConeFade.\n" +
        "ON: kamera juga maju saat ada objek di antara karakter dan " +
        "kamera walau kamera tidak menyentuhnya."
    )]
    public bool pullInWhenBlocked = false;

    [Tooltip(
        "Layer yang dianggap tembok kamera. Default: Default + Obs " +
        "(pohon, batu, dan terrain ada di layer Default)."
    )]
    public LayerMask collisionLayers;

    [Tooltip(
        "Tombol untuk menyalakan/mematikan Wall Clipping Prevention saat " +
        "Play. Hanya berfungsi di Editor dan Development Build."
    )]
    public KeyCode wallClippingToggleKey = KeyCode.F8;

    [Tooltip(
        "Titik pusat cek tabrakan, relatif dari posisi target. Ikut " +
        "berputar bersama sisi kamera: Z = arah pandang kamera."
    )]
    public Vector3 collisionPivotOffset = new Vector3(0f, 1.2f, 0f);

    [Tooltip(
        "Posisi bola kamera relatif dari kamera, dalam arah lokal kamera " +
        "sehingga ikut berputar bersama kamera."
    )]
    public Vector3 collisionSphereOffset = Vector3.zero;

    [Tooltip(
        "Ukuran bola kamera saat cek tabrakan. Naikkan bila kamera masih " +
        "sedikit menembus objek."
    )]
    [Min(0.01f)]
    public float collisionRadius = 0.35f;

    [Tooltip("Jarak terdekat kamera ke titik pusat saat zoom.")]
    [Min(0f)]
    public float minCollisionDistance = 1.5f;

    [Tooltip(
        "Kecepatan kamera mundur kembali setelah lepas dari objek. " +
        "Saat menabrak, kamera langsung maju supaya tidak ada frame " +
        "yang menembus objek."
    )]
    [Min(0.5f)]
    public float collisionZoomOutSpeed = 5f;

    [Tooltip(
        "Matikan pencegah tembus tembok selama cutscene supaya gerak kamera " +
        "dan transisi cutscene mulus, tanpa kamera maju-mundur karena tembok."
    )]
    public bool disableClippingInCutscene = true;

    [Tooltip(
        "Setelah cutscene selesai, kamera maju ke jarak aman secara perlahan " +
        "selama sekian detik (bukan loncat)."
    )]
    [Min(0f)]
    public float cutsceneClipBlendTime = 0.8f;

    private float clipBlendUntil = -1f;

    private Vector3 lookAhead;
    private Vector3 lockedPivot;
    private bool lockedPivotReady;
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

    // Free view: putaran relatif terhadap sisi Front scene, kemiringan, dan zoom
    // pilihan pemain; applied* adalah nilai yang sedang dipakai (dihaluskan, dan
    // kembali ke sudut scene selama cutscene supaya framing adegan tetap benar).
    private float freeYaw;
    private float pitchOffset;
    private float zoom = 1f;
    private float appliedPitch;
    private float appliedZoom = 1f;
    private bool freeInputThisFrame;
    private bool orbitDragging;
    private Transform cameraChild;
    private Vector3 cameraChildBase;
    private bool recacheCameraChild = true;

    private const float TeleportSnapDistance = 3f;

    // Transisi fokus: posisi awal dan waktu berjalan. -1 berarti tidak transisi.
    private Vector3 transitionFrom;
    private float transitionElapsed = -1f;

    // Geseran wall clipping yang sedang dipakai. Dilepas di awal
    // LateUpdate supaya follow tetap dihitung dari posisi aslinya.
    private Vector3 collisionPull;
    // Jarak kamera ke titik pusat saat zoom. -1 berarti tidak zoom.
    private float collisionDistance = -1f;
    private readonly RaycastHit[] collisionHits = new RaycastHit[32];
    private readonly RaycastHit[] cameraSideHits = new RaycastHit[32];

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private float collisionToastUntil;
#endif

    /// <summary>Sisi kamera yang sedang aktif (free view: sisi terdekat).</summary>
    public CameraSide Side => IsFree
        ? (CameraSide)(Mathf.RoundToInt(Mathf.Repeat(freeYaw, 360f) / 90f) % 4)
        : side;

    /// <summary>Free view aktif: komponen mengizinkan dan pemain tidak mematikannya.</summary>
    public bool IsFree => freeView && GameSettings.FreeCamera;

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

    private Camera viewCamera;

    /// <summary>Kamera yang merender rig ini (anak rig). Dipakai billboard sprite.</summary>
    public Camera ViewCamera =>
        viewCamera != null ? viewCamera : viewCamera = GetComponentInChildren<Camera>(true);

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

    private void Reset()
    {
        collisionLayers = LayerMask.GetMask("Default", "Obs");
    }

    private void Awake()
    {
        instance = this;
        DetachFromMovingPlayer();
        CacheBaseRotation();

        if (collisionLayers.value == 0)
        {
            collisionLayers = LayerMask.GetMask("Default", "Obs");
        }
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

    /// <summary>
    /// Prefab PersistentPlayerRig menaruh CameraRig di bawah root Player yang
    /// digerakkan CharacterController. Setiap langkah MC ikut menyeret kamera,
    /// sehingga saat fokus cutscene ke objek lain kamera tetap bergeser selama
    /// MC berjalan. Pindahkan ke root rig yang diam; posisi dunia tidak berubah.
    /// </summary>
    private void DetachFromMovingPlayer()
    {
        PersistentPlayerRig rig = GetComponentInParent<PersistentPlayerRig>(true);

        if (
            rig != null &&
            rig.PlayerTransform != null &&
            transform.IsChildOf(rig.PlayerTransform)
        )
        {
            transform.SetParent(rig.transform, true);
        }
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

    /// <summary>
    /// Pakai konfigurasi kamera scene pada rig persistent. Target tetap milik
    /// player yang bertahan; state fokus, putaran, dan clipping lama direset.
    /// Dipanggil sebelum rig scene duplikat menjalankan Awake/OnEnable.
    /// </summary>
    public void ApplySceneSettings(OctopathCamera source)
    {
        if (source == null || source == this)
        {
            return;
        }

        autoFindActivePlayer = source.autoFindActivePlayer;
        targetSearchInterval = source.targetSearchInterval;
        offset = source.offset;
        followSpeed = source.followSpeed;
        lookAheadDistance = source.lookAheadDistance;
        lookAheadLerp = source.lookAheadLerp;
        startSide = source.startSide;
        allowPlayerRotation = source.allowPlayerRotation;
        rotateLeftKey = source.rotateLeftKey;
        rotateRightKey = source.rotateRightKey;
        rotationSpeed = source.rotationSpeed;
        rotateCameraTransform = source.rotateCameraTransform;
        autoBillboardSprites = source.autoBillboardSprites;
        focusTransitionDuration = source.focusTransitionDuration;
        wallClippingPrevention = source.wallClippingPrevention;
        pullInWhenBlocked = source.pullInWhenBlocked;
        collisionLayers = source.collisionLayers.value != 0
            ? source.collisionLayers
            : LayerMask.GetMask("Default", "Obs");
        wallClippingToggleKey = source.wallClippingToggleKey;
        collisionPivotOffset = source.collisionPivotOffset;
        collisionSphereOffset = source.collisionSphereOffset;
        collisionRadius = source.collisionRadius;
        minCollisionDistance = source.minCollisionDistance;
        collisionZoomOutSpeed = source.collisionZoomOutSpeed;
        disableClippingInCutscene = source.disableClippingInCutscene;
        cutsceneClipBlendTime = source.cutsceneClipBlendTime;

        source.CacheBaseRotation();
        basePitch = source.basePitch;
        baseYaw = source.baseYaw;
        baseRoll = source.baseRoll;
        initialised = true;
        transform.rotation = Quaternion.Euler(basePitch, baseYaw, baseRoll);
        focusOverride = null;
        // PersistentPlayerRig menyalin posisi Main Camera scene setelah ini;
        // posisi itu menjadi jarak dasar zoom yang baru.
        recacheCameraChild = true;
        SetSide(startSide, true);
    }

    /// <summary>Pindah ke sisi tertentu.</summary>
    public void SetSide(CameraSide newSide, bool instant = false)
    {
        CacheBaseRotation();

        side = newSide;
        // Free view: sudut dihitung dari putaran sekarang supaya kamera memilih
        // jalan terpendek ke sisi tujuan.
        freeYaw = freeYaw + Mathf.DeltaAngle(freeYaw, (int)newSide * 90f);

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
        int next = ((int)Side + steps) % 4;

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
        bool changed = focusOverride != focus;
        focusOverride = focus;

        if (instant)
        {
            SnapToTarget();
        }
        else if (changed)
        {
            BeginFocusTransition();
        }
    }

    public void ClearFocus(bool instant = false)
    {
        bool changed = focusOverride != null;
        focusOverride = null;

        if (instant)
        {
            SnapToTarget();
        }
        else if (changed)
        {
            BeginFocusTransition();
        }
    }

    /// <summary>Kamera sedang bergerak menuju fokus baru.</summary>
    public bool IsFocusTransitioning => transitionElapsed >= 0f;

    private void BeginFocusTransition()
    {
        // Switching to another target is not movement of that target.
        ResetMotionTracking();

        if (focusTransitionDuration <= 0f)
        {
            return;
        }

        // Start from the follow position, without this frame's wall-clipping pull.
        transitionFrom = transform.position - collisionPull;
        transitionElapsed = 0f;
    }

    private void ResetMotionTracking()
    {
        Transform active = ActiveTarget;

        if (active != null)
        {
            lastTargetPosition = active.position;
        }
    }

    public Transform ActiveTarget =>
        focusOverride != null ? focusOverride : target;

    /// <summary>
    /// Rotasi arah pandang kamera di bidang datar. Saat belum Play,
    /// memakai rotasi transform supaya gizmo tetap benar di editor.
    /// </summary>
    public Quaternion CollisionPivotRotation => Quaternion.Euler(
        0f,
        initialised ? currentYaw : transform.eulerAngles.y,
        0f
    );

    /// <summary>Titik pusat cek wall clipping untuk target tertentu.</summary>
    public Vector3 CollisionPivot(Transform pivotTarget)
    {
        return pivotTarget.position +
            CollisionPivotRotation * collisionPivotOffset;
    }

    /// <summary>Pusat bola kamera, ikut berputar bersama kamera.</summary>
    public Vector3 CollisionSphereCenter =>
        transform.position + transform.rotation * collisionSphereOffset;

    private float TargetYaw()
    {
        return baseYaw + (IsFree ? freeYaw : (int)side * 90f);
    }

    private void ApplyRotation()
    {
        if (!rotateCameraTransform)
        {
            return;
        }

        transform.rotation = Quaternion.Euler(
            basePitch + appliedPitch,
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

        ResetMotionTracking();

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
            /*
             * Jangan menimpa lastTargetPosition di sini. Fungsi ini jalan
             * setiap 0.25 detik; saat kamera fokus ke objek lain, menimpanya
             * dengan posisi MC membuat selisih fokus-MC terbaca sebagai
             * gerakan dan kamera tersentak sampai MC tiba di dekat fokus.
             */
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
            ResetMotionTracking();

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
        collisionPull = Vector3.zero;
        collisionDistance = -1f;
        transitionElapsed = -1f;

        transform.position =
            active.position + RotatedOffset();
        lockedPivot = active.position;
        lockedPivotReady = true;

        ApplyRotation();
    }

    private Vector3 RotatedOffset()
    {
        // Miring dan zoom berputar di sekitar target, jadi kamera mengorbit MC.
        return Quaternion.Euler(0f, currentYaw - baseYaw, 0f) *
            (Quaternion.Euler(appliedPitch, 0f, 0f) * (offset * appliedZoom));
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

        // Loading, layar hitam, dan pindah scene: sudut kamera tidak ikut gerakan
        // mouse, jadi cutscene saat tiba mulai dari sudut awal scene.
        if (FieldCursor.InTransition)
        {
            orbitDragging = false;
            return;
        }

        // Saat MC tidak bisa berjalan (minigame, dialog, panel konfirmasi),
        // sudut kamera juga dikunci. Lock Picking memakai tombol E untuk Pick.
        PlayerWalk walker = trackedMovement != null ? trackedMovement : FindMovementOnTarget(target);
        if (walker != null && !walker.enabled)
        {
            return;
        }

        // Menu pause / jurnal menghentikan waktu: kamera ikut diam.
        if (Time.timeScale <= 0f)
        {
            orbitDragging = false;
            return;
        }

        if (IsFree)
        {
            HandleFreeInput();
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

    /// <summary>Mouse (kursor terkunci) atau klik kanan + geser, Q/E ditahan, stik kanan, scroll, klik tengah.</summary>
    private void HandleFreeInput()
    {
        float dt = Time.unscaledDeltaTime;
        Vector2 drag = Vector2.zero;
        Vector2 stick = Vector2.zero;
        float scroll = 0f;
        bool rightHeld, rightPressed, middlePressed;

#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        rightHeld = mouse != null && mouse.rightButton.isPressed;
        rightPressed = mouse != null && mouse.rightButton.wasPressedThisFrame;
        middlePressed = mouse != null && mouse.middleButton.wasPressedThisFrame;
        if (mouse != null)
        {
            drag = mouse.delta.ReadValue();
            float wheel = mouse.scroll.ReadValue().y;
            scroll = Mathf.Abs(wheel) <= 3f ? wheel : Mathf.Clamp(wheel / 120f, -3f, 3f);
        }

        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad != null)
        {
            stick = pad.rightStick.ReadValue();
            if (pad.rightStickButton.wasPressedThisFrame) middlePressed = true;
        }
#else
        rightHeld = Input.GetMouseButton(1);
        rightPressed = Input.GetMouseButtonDown(1);
        middlePressed = Input.GetMouseButtonDown(2);
        drag = new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")) * 10f;
        scroll = Input.mouseScrollDelta.y;
#endif

        bool overUi = !FieldCursor.IsLocked && PointerOverInteractiveUi();
        if (rightPressed) orbitDragging = !overUi;
        if (!rightHeld) orbitDragging = false;

        float yawInput = 0f;
        float pitchInput = 0f;
        float sensitivity = GameSettings.CameraSensitivity;

        if (FieldCursor.IsLocked)
        {
            // Gaya Genshin: kursor tersembunyi, mouse langsung memutar kamera.
            // Frame pertama setelah kursor dikunci diabaikan (lompatan kursor ke tengah).
            if (FieldCursor.LookReady)
            {
                yawInput += drag.x * mouseLookSensitivity * sensitivity;
                pitchInput -= drag.y * mouseLookSensitivity * sensitivity;
            }
        }
        else if (orbitDragging)
        {
            yawInput += drag.x * mouseOrbitSensitivity;
            pitchInput -= drag.y * mouseOrbitSensitivity;
        }

        if (Input.GetKey(rotateLeftKey)) yawInput -= keyOrbitSpeed * dt;
        if (Input.GetKey(rotateRightKey)) yawInput += keyOrbitSpeed * dt;

        if (stick.sqrMagnitude > 0.04f)
        {
            yawInput += stick.x * stickOrbitSpeed * dt;
            pitchInput -= stick.y * stickOrbitSpeed * 0.6f * dt;
        }

        if (Mathf.Abs(yawInput) > 0.0001f || Mathf.Abs(pitchInput) > 0.0001f)
        {
            freeYaw = Mathf.Repeat(freeYaw + yawInput + 180f, 360f) - 180f;
            pitchOffset = Mathf.Clamp(pitchOffset + pitchInput, pitchLimits.x, pitchLimits.y);
            freeInputThisFrame = true;
        }

        if (!overUi && Mathf.Abs(scroll) > 0.0001f)
        {
            zoom = Mathf.Clamp(zoom - scroll * scrollZoomStep, zoomLimits.x, zoomLimits.y);
        }

        if (middlePressed)
        {
            ResetView();
        }
    }

    // Hanya tombol/daftar gulir yang menahan klik kanan dan scroll; panel HUD biasa
    // (minimap, tracker) tidak, supaya zoom tetap jalan saat kursor terlihat.
    private static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    private static bool PointerOverInteractiveUi()
    {
        EventSystem events = EventSystem.current;
        if (events == null || !events.IsPointerOverGameObject()) return false;
        var pointer = new PointerEventData(events) { position = Input.mousePosition };
#if ENABLE_INPUT_SYSTEM
        if (UnityEngine.InputSystem.Mouse.current != null) pointer.position = UnityEngine.InputSystem.Mouse.current.position.ReadValue();
#endif
        uiHits.Clear();
        events.RaycastAll(pointer, uiHits);
        foreach (RaycastResult hit in uiHits)
        {
            if (hit.gameObject == null) continue;
            if (hit.gameObject.GetComponentInParent<UnityEngine.UI.Selectable>() != null ||
                hit.gameObject.GetComponentInParent<UnityEngine.UI.ScrollRect>() != null) return true;
        }

        return false;
    }

    /// <summary>Putaran bebas relatif sisi Front (derajat), untuk disimpan/dipulihkan cutscene.</summary>
    public float FreeYaw => freeYaw;

    public void SetFreeYaw(float yaw, bool instant = false)
    {
        freeYaw = yaw;
        side = Side;
        if (instant)
        {
            currentYaw = TargetYaw();
            ApplyRotation();
            SnapToTarget();
        }
    }

    /// <summary>Sudut, kemiringan, dan zoom pilihan pemain (disimpan sebelum battle).</summary>
    public struct View
    {
        public float freeYaw;
        public float pitch;
        public float zoom;
        public CameraSide side;
    }

    public View CaptureView() =>
        new View { freeYaw = freeYaw, pitch = pitchOffset, zoom = zoom, side = side };

    /// <summary>
    /// Pulihkan sudut pemain tanpa transisi. Dipanggil setelah scene asal battle
    /// dimuat ulang, karena ApplySceneSettings mengembalikan kamera ke sisi awal scene.
    /// </summary>
    public void RestoreView(View view)
    {
        freeYaw = view.freeYaw;
        side = view.side;
        pitchOffset = appliedPitch = Mathf.Clamp(view.pitch, pitchLimits.x, pitchLimits.y);
        zoom = appliedZoom = Mathf.Clamp(view.zoom, zoomLimits.x, zoomLimits.y);
        currentYaw = TargetYaw();
        ApplyRotation();
        SnapToTarget();
    }

    /// <summary>Kembali ke sudut, kemiringan, dan jarak awal scene.</summary>
    public void ResetView()
    {
        freeYaw = freeYaw + Mathf.DeltaAngle(freeYaw, (int)startSide * 90f);
        side = startSide;
        pitchOffset = 0f;
        zoom = 1f;
    }

    // Kemiringan dan zoom pemain; selama cutscene kembali ke sudut scene.
    private void UpdatePitchAndZoom()
    {
        bool cutscene = StoryCutsceneDirector.IsAnyCutscenePlaying || !IsFree;
        float wantedPitch = cutscene ? 0f : pitchOffset;
        float wantedZoom = cutscene ? 1f : zoom;
        float factor = 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        appliedPitch = Mathf.Abs(appliedPitch - wantedPitch) < 0.01f ? wantedPitch : Mathf.Lerp(appliedPitch, wantedPitch, factor);
        appliedZoom = Mathf.Abs(appliedZoom - wantedZoom) < 0.001f ? wantedZoom : Mathf.Lerp(appliedZoom, wantedZoom, factor);

        if (cameraChild == null)
        {
            Camera childCamera = GetComponentInChildren<Camera>(true);
            cameraChild = childCamera != null && childCamera.transform != transform ? childCamera.transform : null;
            recacheCameraChild = true;
        }

        if (cameraChild == null) return;

        if (recacheCameraChild)
        {
            cameraChildBase = cameraChild.localPosition;
            recacheCameraChild = false;
        }

        cameraChild.localPosition = cameraChildBase * appliedZoom;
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
            // Putaran bebas pemain lebih responsif daripada perpindahan sisi.
            float speed = freeInputThisFrame ? freeRotationSharpness : rotationSpeed;
            float factor =
                1f - Mathf.Exp(-speed * Time.deltaTime);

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
        transform.position -= collisionPull;
        collisionPull = Vector3.zero;

        freeInputThisFrame = false;
        HandleRotationInput();
        HandleWallClippingToggle();
        UpdatePitchAndZoom();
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

        // A jump this large is a spawn or teleport, not walking. The camera is
        // no longer dragged along by the Player root, so cut to the new spot.
        if (targetMovement.sqrMagnitude > TeleportSnapDistance * TeleportSnapDistance)
        {
            SnapToTarget();
            return;
        }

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

        if (lockOnTarget)
        {
            lookAhead = Vector3.zero;
        }

        Vector3 desiredPosition =
            active.position + RotatedOffset() + lookAhead;

        if (transitionElapsed >= 0f)
        {
            // Timed, eased move to the new focus. The end point keeps
            // updating, so a focus that walks is still tracked.
            transitionElapsed += Time.deltaTime;

            float t = Mathf.Clamp01(
                transitionElapsed / Mathf.Max(0.01f, focusTransitionDuration)
            );

            transform.position = Vector3.Lerp(
                transitionFrom,
                desiredPosition,
                t * t * (3f - 2f * t)
            );

            if (t >= 1f)
            {
                transitionElapsed = -1f;
                lockedPivot = active.position;
                lockedPivotReady = true;
            }
        }
        else if (lockOnTarget)
        {
            // Titik tumpu tepat di MC (X/Z dikunci, Y sedikit dihaluskan), lalu
            // offset putaran ditambahkan sesudahnya: putaran dan posisi selalu
            // satu frame yang sama, jadi MC tetap di tengah tanpa efek memantul.
            Vector3 goal = active.position;
            if (!lockedPivotReady || Mathf.Abs(goal.y - lockedPivot.y) > 2.5f)
            {
                lockedPivot = goal;
                lockedPivotReady = true;
            }

            float verticalFactor = 1f - Mathf.Exp(-verticalSmoothing * Time.deltaTime);
            lockedPivot = new Vector3(goal.x, Mathf.Lerp(lockedPivot.y, goal.y, verticalFactor), goal.z);
            transform.position = lockedPivot + RotatedOffset();
        }
        else
        {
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

        ApplyWallClippingPrevention(active);
    }

    private void HandleWallClippingToggle()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (
            wallClippingToggleKey == KeyCode.None ||
            !Input.GetKeyDown(wallClippingToggleKey)
        )
        {
            return;
        }

        wallClippingPrevention = !wallClippingPrevention;
        collisionToastUntil = Time.unscaledTime + 1.5f;

        Debug.Log(
            "[OctopathCamera] Wall Clipping Prevention " +
            (wallClippingPrevention ? "ON" : "OFF"),
            this
        );
#endif
    }

    /// <summary>
    /// Memajukan kamera ke arah karakter bila kamera menabrak atau masuk
    /// ke objek pada collisionLayers. Saat fitur dimatikan atau kamera
    /// sudah lepas dari objek, kamera mundur perlahan ke jarak semula.
    /// </summary>
    private void ApplyWallClippingPrevention(Transform active)
    {
        // Selama cutscene pencegah tembus tembok tidak dipakai; kamera kembali
        // pelan ke jarak penuh dan, setelah cutscene, maju lagi secara halus.
        bool cutscene = disableClippingInCutscene && StoryCutsceneDirector.IsAnyCutscenePlaying;
        if (cutscene)
        {
            clipBlendUntil = Time.time + cutsceneClipBlendTime;
        }

        bool clipping = wallClippingPrevention && !cutscene;

        if (!clipping && collisionDistance < 0f)
        {
            return;
        }

        // Yang dicek adalah bola kamera. Kamera digeser dengan vektor yang
        // sama dengan bola, jadi offset bola tetap terjaga saat berputar.
        Vector3 pivot = CollisionPivot(active);
        Vector3 toSphere = CollisionSphereCenter - pivot;
        float fullDistance = toSphere.magnitude;

        if (fullDistance < 0.001f)
        {
            collisionDistance = -1f;
            return;
        }

        Vector3 direction = toSphere / fullDistance;

        float wanted = clipping
            ? FindCollisionDistance(pivot, direction, fullDistance, active)
            : fullDistance;

        float current = collisionDistance < 0f
            ? fullDistance
            : Mathf.Min(collisionDistance, fullDistance);

        if (wanted <= current)
        {
            if (Time.time < clipBlendUntil && cutsceneClipBlendTime > 0f)
            {
                // Baru keluar dari cutscene: maju ke jarak aman dengan halus.
                float inFactor = 1f - Mathf.Exp(-6f * Time.deltaTime);
                current = Mathf.Lerp(current, wanted, inFactor);
            }
            else
            {
                current = wanted;
            }
        }
        else
        {
            float factor =
                1f - Mathf.Exp(-collisionZoomOutSpeed * Time.deltaTime);

            float eased = Mathf.Lerp(current, wanted, factor);

            // Bila jalan mundur menembus objek (misalnya kamera sudah
            // lewat ke balik tembok tipis), langsung loncat ke jarak
            // tujuan supaya tidak ada frame yang berada di dalam tembok.
            bool pathBlocked =
                clipping &&
                Physics.SphereCast(
                    pivot + direction * current,
                    collisionRadius,
                    direction,
                    out _,
                    eased - current,
                    collisionLayers,
                    QueryTriggerInteraction.Ignore
                );

            current = pathBlocked ? wanted : eased;
        }

        if (fullDistance - current < 0.001f)
        {
            collisionDistance = -1f;
            return;
        }

        collisionDistance = current;
        collisionPull = direction * (current - fullDistance);
        transform.position += collisionPull;
    }

    /// <summary>
    /// Jarak aman kamera dari titik pusat. Sapuan pertama (pusat ke
    /// kamera) mencari permukaan depan setiap objek. Sapuan kedua (kamera
    /// ke pusat) menentukan apakah kamera menyentuh atau berada di dalam
    /// objek itu, bukan sekadar terhalang olehnya.
    /// </summary>
    private float FindCollisionDistance(
        Vector3 pivot,
        Vector3 direction,
        float fullDistance,
        Transform active
    )
    {
        int count = Physics.SphereCastNonAlloc(
            pivot,
            collisionRadius,
            direction,
            collisionHits,
            fullDistance,
            collisionLayers,
            QueryTriggerInteraction.Ignore
        );

        if (count == 0)
        {
            return fullDistance;
        }

        int cameraSideCount = pullInWhenBlocked
            ? 0
            : Physics.SphereCastNonAlloc(
                pivot + direction * fullDistance,
                collisionRadius,
                -direction,
                cameraSideHits,
                fullDistance,
                collisionLayers,
                QueryTriggerInteraction.Ignore
            );

        float nearest = fullDistance;
        Ray ray = new Ray(pivot, direction);

        for (int i = 0; i < count; i++)
        {
            RaycastHit hit = collisionHits[i];

            if (IsPartOfTarget(hit.transform, active))
            {
                continue;
            }

            if (
                !pullInWhenBlocked &&
                !IsCameraClipping(hit.collider, cameraSideCount)
            )
            {
                continue;
            }

            float distance = hit.distance;

            // Jarak 0 berarti bola cek sudah menempel objek di titik pusat,
            // misalnya karakter berdiri mepet batang pohon. Cek ulang dengan
            // garis tipis; bila titik pusat sendiri di dalam objek, lewati.
            if (distance <= 0f)
            {
                if (!hit.collider.Raycast(ray, out RaycastHit thin, fullDistance))
                {
                    continue;
                }

                distance = Mathf.Max(0f, thin.distance - collisionRadius);
            }

            nearest = Mathf.Min(nearest, distance);
        }

        return Mathf.Max(
            nearest,
            Mathf.Min(minCollisionDistance, fullDistance)
        );
    }

    /// <summary>
    /// Kamera dianggap menembus objek bila sapuan dari kamera sudah
    /// menempel objek itu sejak awal (jarak 0), atau tidak menemukannya
    /// sama sekali karena kamera berada di dalam mesh objek tersebut.
    /// Bila ditemukan agak jauh dari kamera, objek itu hanya menghalangi.
    /// </summary>
    private bool IsCameraClipping(Collider collider, int cameraSideCount)
    {
        for (int i = 0; i < cameraSideCount; i++)
        {
            if (cameraSideHits[i].collider == collider)
            {
                return cameraSideHits[i].distance <= 0f;
            }
        }

        return true;
    }

    private bool IsPartOfTarget(Transform hit, Transform active)
    {
        return hit.IsChildOf(active) ||
            (
                trackedMovement != null &&
                hit.IsChildOf(trackedMovement.transform)
            );
    }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private void OnGUI()
    {
        if (Time.unscaledTime > collisionToastUntil)
        {
            return;
        }

        GUI.Label(
            new Rect(16f, 16f, 360f, 24f),
            "[Dev] Wall Clipping Prevention: " +
            (wallClippingPrevention ? "ON" : "OFF")
        );
    }
#endif

    private void OnDrawGizmosSelected()
    {
        if (!wallClippingPrevention)
        {
            return;
        }

        Vector3 sphereCenter = CollisionSphereCenter;

        Gizmos.color = collisionDistance >= 0f ? Color.red : Color.green;
        Gizmos.DrawWireSphere(sphereCenter, collisionRadius);

        Transform active = ActiveTarget;

        if (active == null)
        {
            return;
        }

        Vector3 pivot = CollisionPivot(active);

        Gizmos.DrawLine(pivot, sphereCenter);
        Gizmos.DrawSphere(pivot, 0.08f);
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

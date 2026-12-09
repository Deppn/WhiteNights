using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Kamera battle ala Octopath Traveler. Pose awal kamera di scene menjadi "rumah";
/// dari sana kamera mengorbit titik fokus di lantai:
///   - diam      : bergoyang pelan (yaw/pitch/geser kecil), tidak pernah benar-benar statis
///   - perintah  : sedikit mendekat ke anggota party yang sedang memilih aksi
///   - aksi      : maju ke penyerang (skill spesial lebih dekat sambil berputar)
///   - benturan  : pindah ke sasaran, zoom menghentak, getar, hit-stop singkat
///   - menang    : berputar pelan mengelilingi party
/// Semua perpindahan dihaluskan (pegas teredam), getar memakai noise Perlin.
/// Dipasang otomatis oleh BattleSetup pada Battle Camera; nilai bisa disetel di Inspector.
/// </summary>
[DefaultExecutionOrder(1000)]
[DisallowMultipleComponent]
public sealed class BattleCameraDirector : MonoBehaviour
{
    public static BattleCameraDirector Instance { get; private set; }

    [Header("Gerak diam")]
    [Tooltip("Ayunan yaw (derajat) saat diam.")]
    public float idleYaw = 1.6f;
    public float idlePitch = 0.6f;
    [Tooltip("Geser titik fokus (meter) saat diam.")]
    public float idleDrift = 0.35f;
    [Tooltip("Kecepatan ayunan diam (siklus per detik).")]
    public float idleSpeed = 0.07f;

    [Header("Memilih perintah")]
    [Range(0f, 1f)] public float commandFocus = 0.62f;
    [Range(0.4f, 1.2f)] public float commandZoom = 0.64f;
    public float commandYaw = -7f;

    [Header("Aksi (penyerang)")]
    [Range(0f, 1f)] public float actorFocus = 0.5f;
    [Range(0.4f, 1.2f)] public float actorZoom = 0.8f;
    public float actorYaw = -5f;

    [Header("Skill spesial")]
    [Range(0.3f, 1.2f)] public float specialZoom = 0.62f;
    public float specialYaw = -16f;
    public float specialPitch = -4f;

    [Header("Benturan (sasaran)")]
    [Range(0f, 1f)] public float impactFocus = 0.55f;
    [Range(0.4f, 1.2f)] public float impactZoom = 0.76f;
    public float impactYaw = 5f;
    [Tooltip("Hentakan FOV saat benturan (derajat, dikurangi lalu kembali).")]
    public float impactPunch = 3.5f;
    [Tooltip("Hit-stop (detik nyata) saat benturan berat; 0 = mati.")]
    [Range(0f, 0.2f)] public float hitStop = 0.06f;

    [Header("Menang")]
    public float victoryOrbitSpeed = 6f;
    [Range(0.3f, 1.2f)] public float victoryZoom = 0.55f;

    [Header("Kehalusan & getar")]
    [Tooltip("Waktu menyusul pose baru (detik).")]
    public float smoothTime = 0.38f;
    public float fastSmoothTime = 0.16f;
    public float shakeAmplitude = 0.28f;
    public float shakeFrequency = 18f;

    [Header("Tampilan HD-2D")]
    [Tooltip("Bloom + vignette + sedikit color grading pada kamera battle.")]
    public bool hd2dLook = true;
    public float bloomIntensity = 0.65f;
    [Range(0f, 0.6f)] public float vignette = 0.28f;

    private enum Shot { Home, Command, Action, Impact, Victory }

    private Camera cam;
    private Vector3 homePivot;
    private float homeDistance, homeYaw, homePitch, homeFov;

    private Shot shot = Shot.Home;
    private Transform subject;
    private bool special;
    private float shotTime;

    private Vector3 pivot, pivotVelocity;
    private float distance, distanceVelocity, yaw, yawVelocity, pitch, pitchVelocity;
    private float punch, trauma, victoryAngle;
    private bool initialized, hitStopping;

    private void Awake()
    {
        Instance = this;
        cam = GetComponent<Camera>();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
        if (hitStopping) Time.timeScale = 1f;
    }

    private void Start()
    {
        CaptureHome();
        if (hd2dLook) ApplyLook();
    }

    /// <summary>Untuk simulasi di editor (tanpa Play mode): ambil pose rumah sekarang.</summary>
    public void InitForPreview()
    {
        cam = GetComponent<Camera>();
        Instance = this;
        CaptureHome();
    }

    // Pose scene = rumah. Titik fokus = tempat sumbu pandang mengenai lantai.
    private void CaptureHome()
    {
        Vector3 forward = transform.forward;
        if (gameObject.scene.GetPhysicsScene().Raycast(transform.position, forward, out RaycastHit hit, 200f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            homePivot = hit.point;
        else
            homePivot = transform.position + forward * 15f;

        homeDistance = Vector3.Distance(transform.position, homePivot);
        Vector3 euler = Quaternion.LookRotation(forward).eulerAngles;
        homeYaw = euler.y;
        homePitch = euler.x > 180f ? euler.x - 360f : euler.x;
        homeFov = cam != null ? cam.fieldOfView : 60f;

        pivot = homePivot;
        distance = homeDistance;
        yaw = homeYaw;
        pitch = homePitch;
        initialized = true;
    }

    // -------------------
    // API (lewat BattleCamera)
    // -------------------
    public void Home()
    {
        if (shot != Shot.Victory) SetShot(Shot.Home, null, false);
    }

    public void Command(Component member) => SetShot(Shot.Command, member != null ? member.transform : null, false);

    public void Action(Component actor, bool isSpecial) => SetShot(Shot.Action, actor != null ? actor.transform : null, isSpecial);

    public void Impact(Component target, float strength)
    {
        if (target != null && shot != Shot.Victory) SetShot(Shot.Impact, target.transform, special);
        if (strength <= 0f) return;

        trauma = Mathf.Clamp01(trauma + 0.35f + 0.45f * strength);
        punch = impactPunch * (0.6f + 0.4f * strength);
        if (strength >= 0.9f && hitStop > 0f && !hitStopping && Application.isPlaying) StartCoroutine(HitStop());
    }

    public void Shake(float amount) => trauma = Mathf.Clamp01(trauma + amount);

    public void Victory(Vector3 center)
    {
        SetShot(Shot.Victory, null, false);
        victoryCenter = center;
        victoryAngle = 0f;
    }

    private Vector3 victoryCenter;

    private void SetShot(Shot next, Transform target, bool isSpecial)
    {
        shot = next;
        subject = target;
        special = isSpecial;
        shotTime = 0f;
    }

    private IEnumerator HitStop()
    {
        hitStopping = true;
        Time.timeScale = 0.05f;
        yield return new WaitForSecondsRealtime(hitStop);
        // Kembali ke kecepatan battle pilihan pemain (x1 / x2).
        Time.timeScale = BattleSpeed.Active;
        hitStopping = false;
    }

    // -------------------
    // Gerak
    // -------------------
    private void LateUpdate()
    {
        if (initialized) Step(Time.unscaledDeltaTime, Time.unscaledTime);
    }

    /// <summary>Satu langkah gerak kamera (dt dan waktu nyata; dipanggil LateUpdate atau simulasi editor).</summary>
    public void Step(float dt, float now)
    {
        shotTime += dt;

        Vector3 focus = homePivot;
        float weight = 0f, zoom = 1f, yawOffset = 0f, pitchOffset = 0f;
        bool fast = false;

        switch (shot)
        {
            case Shot.Command:
                weight = commandFocus; zoom = commandZoom; yawOffset = commandYaw;
                break;
            case Shot.Action:
                weight = actorFocus; zoom = special ? specialZoom : actorZoom;
                // Skill spesial: berputar perlahan selama merapal.
                yawOffset = special ? Mathf.Lerp(0f, specialYaw, Mathf.Clamp01(shotTime / 1.6f)) : actorYaw;
                pitchOffset = special ? specialPitch : 0f;
                break;
            case Shot.Impact:
                weight = impactFocus; zoom = impactZoom; yawOffset = impactYaw;
                fast = shotTime < 0.25f;
                break;
            case Shot.Victory:
                victoryAngle += victoryOrbitSpeed * dt;
                focus = victoryCenter;
                weight = 1f; zoom = victoryZoom; yawOffset = victoryAngle; pitchOffset = -3f;
                break;
        }

        if (subject != null && shot != Shot.Victory) focus = SubjectPoint(subject);

        // Ayunan diam selalu berjalan (lebih kecil saat aksi supaya tidak mengganggu).
        float idle = shot == Shot.Home || shot == Shot.Command ? 1f : 0.4f;
        float t = now * idleSpeed * Mathf.PI * 2f;
        yawOffset += Mathf.Sin(t) * idleYaw * idle;
        pitchOffset += Mathf.Sin(t * 0.73f + 1.3f) * idlePitch * idle;
        Vector3 drift = new Vector3(Mathf.Sin(t * 0.61f), 0f, Mathf.Cos(t * 0.47f)) * idleDrift * idle;

        Vector3 targetPivot = Vector3.Lerp(homePivot, focus, weight) + drift;
        float targetDistance = homeDistance * zoom;
        float targetYaw = homeYaw + yawOffset;
        float targetPitch = homePitch + pitchOffset;

        float smooth = fast ? fastSmoothTime : smoothTime;
        pivot = Vector3.SmoothDamp(pivot, targetPivot, ref pivotVelocity, smooth, Mathf.Infinity, dt);
        distance = Mathf.SmoothDamp(distance, targetDistance, ref distanceVelocity, smooth, Mathf.Infinity, dt);
        yaw = Mathf.SmoothDampAngle(yaw, targetYaw, ref yawVelocity, smooth * 1.4f, Mathf.Infinity, dt);
        pitch = Mathf.SmoothDampAngle(pitch, targetPitch, ref pitchVelocity, smooth * 1.4f, Mathf.Infinity, dt);

        // Getar (trauma^2) dan hentakan FOV.
        trauma = Mathf.Max(0f, trauma - dt * 1.5f);
        punch = Mathf.MoveTowards(punch, 0f, dt * impactPunch * 4f);
        float shake = trauma * trauma;
        float n = now * shakeFrequency;
        Vector3 shakeOffset = new Vector3(Mathf.PerlinNoise(n, 0.1f) - 0.5f, Mathf.PerlinNoise(0.7f, n) - 0.5f, 0f) * (2f * shakeAmplitude * shake);
        float roll = (Mathf.PerlinNoise(n * 0.8f, 3.3f) - 0.5f) * 3f * shake;

        Quaternion rotation = Quaternion.Euler(pitch, yaw, roll);
        transform.SetPositionAndRotation(pivot - rotation * Vector3.forward * distance + rotation * shakeOffset, rotation);
        if (cam != null) cam.fieldOfView = homeFov - punch;
    }

    // Titik tengah badan karakter (sprite), diturunkan sedikit ke arah lantai.
    private static Vector3 SubjectPoint(Transform target)
    {
        var reaction = target.GetComponent<BattleHitReaction>();
        if (reaction == null || !reaction.TryGetSpriteBounds(out Bounds bounds))
        {
            bounds = new Bounds(target.position, Vector3.zero);
            bool any = false;
            foreach (SpriteRenderer sprite in target.GetComponentsInChildren<SpriteRenderer>())
            {
                if (sprite.sprite == null) continue;
                if (!any) { bounds = sprite.bounds; any = true; }
                else bounds.Encapsulate(sprite.bounds);
            }

            if (!any) return target.position;
        }

        return new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.center.y, 0.5f), bounds.center.z);
    }

    // -------------------
    // Tampilan HD-2D: bloom, vignette, sedikit kontras/saturasi
    // -------------------
    public void ApplyLookForPreview() => ApplyLook();

    private void ApplyLook()
    {
        if (cam == null) return;

        var data = cam.GetUniversalAdditionalCameraData();
        if (data != null) data.renderPostProcessing = true;

        var volumeObject = new GameObject("Battle HD-2D Volume");
        volumeObject.transform.SetParent(transform, false);
        var volume = volumeObject.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 50f;

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        profile.name = "Battle HD-2D (runtime)";

        Bloom bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.95f);
        bloom.intensity.Override(bloomIntensity);
        bloom.scatter.Override(0.65f);

        Vignette vignetteEffect = profile.Add<Vignette>(true);
        vignetteEffect.intensity.Override(vignette);
        vignetteEffect.smoothness.Override(0.45f);

        ColorAdjustments color = profile.Add<ColorAdjustments>(true);
        color.contrast.Override(8f);
        color.saturation.Override(8f);

        volume.sharedProfile = profile;
    }
}

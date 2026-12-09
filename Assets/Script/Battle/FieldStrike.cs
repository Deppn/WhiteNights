using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Serangan MC di field (ala Persona/Genshin). Klik kiri, R, atau tombol X
/// gamepad: MC menoleh ke simbol musuh terdekat dalam Hit Range (FieldAttackSet,
/// default 2 m ke segala arah; yang di depan didahulukan), menerjang
/// sedikit, dan menyerang dengan gerakan Attack battle-nya (hanya frame
/// serangan, tanpa pose berdoa, diputar cepat; FieldAttackSet) beserta VFX
/// serangan dasar Ivo dari BattleVfxLibrary. Simbol yang terkena (RoamingEnemy) langsung masuk
/// battle dengan First Strike: party jalan duluan di ronde 1, +1 Glow, dan
/// musuh biasa kena pukulan pembuka (BattleManager). Tertangkap saat dikejar
/// atau tersentuh dari belakang = Ambushed, jadi menyerang duluan selalu lebih
/// untung. Dipasang otomatis oleh RoamingEnemy pada objek PlayerWalk, jadi
/// hanya aktif di scene yang punya simbol musuh.
/// </summary>
[DisallowMultipleComponent]
public sealed class FieldStrike : MonoBehaviour
{
    [Tooltip("Tombol serang di keyboard (klik kiri juga bisa). Q/E dipakai kamera, F untuk interaksi.")]
    public KeyCode strikeKey = KeyCode.R;

    [Tooltip("Klik kiri mouse juga menyerang (diabaikan saat kursor di atas UI).")]
    public bool mouseAttack = true;

    [Tooltip("Jarak terjangan MC ke arah simbol (meter).")]
    [Min(0f)] public float lungeDistance = 0.55f;

    [Min(0.1f)] public float cooldown = 0.45f;

    public Color slashColor = new Color(1f, 1f, 1f, 0.95f);

    [Tooltip("Animasi dan VFX serangan (default Resources/FieldAttack_MC). Posisi, ukuran, dan prefab VFX tebasan diatur di aset ini.")]
    public FieldAttackSet attackSet;

    private const string HintKey = "Hint_FieldStrike_Shown";

    private PlayerWalk walk;
    private CharacterController controller;
    private float readyAt;
    private bool attacking;
    private static Sprite slashSprite;

    private void Awake()
    {
        walk = GetComponent<PlayerWalk>();
        if (attackSet == null) attackSet = Resources.Load<FieldAttackSet>("FieldAttack_MC");
    }

    private void Start()
    {
        // Petunjuk sekali per save, saat pertama bertemu simbol musuh.
        if (PlayerPrefs.GetInt(HintKey, 0) == 1) return;
        PlayerPrefs.SetInt(HintKey, 1);
        PlayerPrefs.Save();
        StartCoroutine(ShowHint());
    }

    private IEnumerator ShowHint()
    {
        yield return new WaitForSeconds(1.5f);
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowNotification("Left Click / R: hit an enemy symbol first for a First Strike. Don't get ambushed from behind!");
    }

    // Serangan field hanya di dungeon; Village dan Forest tanpa tebasan (permintaan 23 Okt).
    public static bool AllowedHere =>
        UnityEngine.SceneManagement.SceneManager.GetActiveScene().name.StartsWith("Dungeon");

    private void Update()
    {
        if (attacking || !AllowedHere || !Pressed() || Time.time < readyAt) return;
        if (walk == null || !walk.enabled || BattleState.battleStarting || IsBlockedByGame() || Time.timeScale <= 0f) return;

        float duration = attackSet != null && attackSet.frames.Length > 0 ? attackSet.Duration : 0f;
        readyAt = Time.time + Mathf.Max(cooldown, duration + 0.05f);
        StartCoroutine(AttackRoutine());
    }

    private IEnumerator AttackRoutine()
    {
        attacking = true;
        Transform body = walk.spriteRenderer != null ? walk.spriteRenderer.transform : transform;
        RoamingEnemy aimed = FindAimTarget(body.position);
        Vector3 facing = walk.FacingWorld;
        if (aimed != null)
        {
            Vector3 toEnemy = Flat(aimed.transform.position - body.position);
            if (toEnemy.sqrMagnitude > 0.0001f)
            {
                facing = toEnemy.normalized;
                walk.FaceWorld(facing);
            }
        }

        AudioDirector.Play(attackSet != null && !string.IsNullOrEmpty(attackSet.swingSound) ? attackSet.swingSound : "skill");
        StartCoroutine(Lunge(facing, aimed != null ? Mathf.Max(0f, Flat(aimed.transform.position - body.position).magnitude - 0.9f) : lungeDistance * 0.5f));

        BattleVfxEntry vfx = FieldVfx.Entry(attackSet != null ? attackSet.vfxSkillId : "Attack");
        if (vfx != null) FieldVfx.Play(vfx.cast, walk.spriteRenderer);

        // Gerakan Attack battle: animator dimatikan sebentar dan sprite diganti per frame.
        Animator animator = walk.spriteRenderer != null ? walk.spriteRenderer.GetComponent<Animator>() : null;
        if (animator == null) animator = walk.GetComponentInChildren<Animator>();
        bool animatorWasEnabled = animator != null && animator.enabled;
        Sprite restore = walk.spriteRenderer != null ? walk.spriteRenderer.sprite : null;
        bool flipRestore = walk.spriteRenderer != null && walk.spriteRenderer.flipX;
        bool useFrames = attackSet != null && attackSet.frames.Length > 0 && walk.spriteRenderer != null;
        walk.LockMovement = true;

        if (useFrames)
        {
            if (animator != null) animator.enabled = false;
            Camera view = Camera.main;
            // Sprite battle menghadap kiri: dibalik bila sasaran ada di kanan layar.
            // Menghadap maju/ke kamera: sisi hadap sprite sekarang dipertahankan.
            float side = view != null ? Vector3.Dot(facing, view.transform.right) : 0f;
            if (Mathf.Abs(side) > 0.3f) walk.spriteRenderer.flipX = side > 0f;
        }

        int frames = useFrames ? attackSet.frames.Length : 1;
        int hitFrame = useFrames ? Mathf.Clamp(attackSet.hitFrame, 0, frames - 1) : 0;
        float frameTime = useFrames ? attackSet.frameTime : 0f;

        for (int i = 0; i < frames; i++)
        {
            if (useFrames && walk.spriteRenderer != null) walk.spriteRenderer.sprite = attackSet.frames[i];
            if (i == hitFrame) Strike(body, facing, aimed, vfx);
            if (frameTime > 0f) yield return new WaitForSeconds(frameTime);
        }

        if (useFrames && walk != null && walk.spriteRenderer != null)
        {
            walk.spriteRenderer.sprite = restore;
            walk.spriteRenderer.flipX = flipRestore;
            if (animator != null) animator.enabled = animatorWasEnabled;
        }

        if (walk != null) walk.LockMovement = false;
        attacking = false;
    }

    private void Strike(Transform body, Vector3 facing, RoamingEnemy aimed, BattleVfxEntry vfx)
    {
        Bounds sprite = walk.spriteRenderer != null
            ? walk.spriteRenderer.bounds
            : new Bounds(body.position, new Vector3(0.6f, 1.7f, 0.6f));
        Vector3 visual = SwingPoint(sprite, facing, Camera.main, attackSet);
        BattleVfxEffect[] effects = attackSet != null ? attackSet.HitVfx(vfx) : vfx?.hit;
        bool hasEffects = effects != null && effects.Length > 0;
        float vfxScale = attackSet != null ? attackSet.vfxScale : 1f;
        if (!hasEffects) StartCoroutine(SlashEffect(visual, facing));

        // Simbol yang dibidik saat mulai menyerang tetap kena bila masih dalam jangkauan
        // (sedikit kelonggaran untuk terjangan); selain itu dicari ulang dari posisi MC.
        bool aimedStillNear = aimed != null && aimed.isActiveAndEnabled &&
            Flat(aimed.transform.position - body.position).magnitude <= HitRange + 0.3f;
        RoamingEnemy target = aimedStillNear ? aimed : FindAimTarget(body.position);

        if (target != null)
        {
            AudioDirector.Play("hit");
            if (hasEffects && (attackSet == null || attackSet.vfxOnEnemy)) FieldVfx.Play(effects, target.GetComponentInChildren<SpriteRenderer>(), vfxScale);
            else if (hasEffects) FieldVfx.PlayAt(effects, visual, vfxScale);
            target.TakeFieldHit();
        }
        else if (hasEffects && (attackSet == null || attackSet.vfxOnMiss))
        {
            FieldVfx.PlayAt(effects, visual, vfxScale);
        }
    }

    /// <summary>
    /// 0 = menyamping di layar, 1 = maju menjauhi kamera atau mendekati kamera.
    /// </summary>
    private static float DepthFactor(Vector3 facing, Camera view)
    {
        if (view == null) return 0f;
        Vector3 forward = view.transform.forward;
        forward.y = 0f;
        return forward.sqrMagnitude < 0.0001f ? 0f : Mathf.Abs(Vector3.Dot(facing, forward.normalized));
    }

    /// <summary>
    /// Titik efek tebasan, dihitung dari batas sprite MC dan pengaturan VFX Tebasan di
    /// FieldAttackSet (dipakai juga pratinjau editor). Default: setengah tinggi badan,
    /// 1 m di sisi MC saat menyamping, 0,3 m ke depan saat maju atau ke arah kamera;
    /// BattleVfx.Placement lalu menggeser efek 0,4 m ke kamera, jadi efek tergambar di
    /// depan sprite, tidak tertutup badan atau mencuat di atas kepala. Simbol yang
    /// kena ditentukan Hit Range, bukan titik ini.
    /// </summary>
    public static Vector3 SwingPoint(Bounds body, Vector3 facing, Camera view, FieldAttackSet set)
    {
        float height = set != null ? set.vfxHeight : 0.5f;
        float side = set != null ? set.vfxSideDistance : 1f;
        float ahead = set != null ? set.vfxForwardDistance : 0.3f;
        Vector3 offset = set != null ? set.vfxScreenOffset : Vector3.zero;

        float depth = DepthFactor(facing, view);
        Vector3 point = new Vector3(body.center.x, body.min.y + body.size.y * height, body.center.z) + facing * Mathf.Lerp(side, ahead, depth);
        if (view != null && offset != Vector3.zero)
        {
            Vector3 right = Flat(view.transform.right).normalized;
            Vector3 toCamera = -Flat(view.transform.forward).normalized;
            point += right * offset.x + Vector3.up * offset.y + toCamera * offset.z;
        }

        return point;
    }

    private bool Pressed()
    {
        if (Input.GetKeyDown(strikeKey)) return true;

#if ENABLE_INPUT_SYSTEM
        var pad = UnityEngine.InputSystem.Gamepad.current;
        if (pad != null && pad.buttonWest.wasPressedThisFrame) return true;
        var mouse = UnityEngine.InputSystem.Mouse.current;
        bool click = mouse != null && mouse.leftButton.wasPressedThisFrame && !mouse.rightButton.isPressed;
#else
        bool click = Input.GetMouseButtonDown(0) && !Input.GetMouseButton(1);
#endif
        if (!mouseAttack || !click) return false;
        return EventSystem.current == null || !EventSystem.current.IsPointerOverGameObject();
    }

    // Jangkauan kena tebasan, sama ke segala arah (FieldAttackSet.hitRange, default 2 m).
    private float HitRange => attackSet != null ? attackSet.hitRange : 2f;

    // Simbol terdekat dalam Hit Range dari arah mana pun; pada jarak yang hampir sama,
    // yang di depan MC didahulukan.
    private RoamingEnemy FindAimTarget(Vector3 origin)
    {
        RoamingEnemy best = null;
        float bestScore = float.MaxValue;
        Vector3 facing = walk.FacingWorld;
        float range = HitRange;

        foreach (RoamingEnemy enemy in FindObjectsByType<RoamingEnemy>(FindObjectsInactive.Exclude))
        {
            if (!enemy.isActiveAndEnabled) continue;
            Vector3 to = Flat(enemy.transform.position - origin);
            float distance = to.magnitude;
            if (distance > range) continue;
            if (Mathf.Abs(enemy.transform.position.y - origin.y) > 2f) continue;

            float angle = distance > 0.001f ? Vector3.Angle(facing, to) : 0f;
            float score = distance + angle * 0.01f;
            if (score < bestScore)
            {
                bestScore = score;
                best = enemy;
            }
        }

        return best;
    }

    // Terjangan pendek lewat CharacterController (tidak menembus tembok).
    private IEnumerator Lunge(Vector3 direction, float distance)
    {
        distance = Mathf.Min(distance, lungeDistance);
        if (distance <= 0.01f) yield break;
        if (controller == null) controller = GetComponentInParent<CharacterController>();
        if (controller == null || !controller.enabled) yield break;

        const float duration = 0.08f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            if (controller == null || !controller.enabled) yield break;
            controller.Move(direction * (distance * Time.deltaTime / duration));
            yield return null;
        }
    }

    private static Vector3 Flat(Vector3 value)
    {
        value.y = 0f;
        return value;
    }

    public static bool IsBlockedByGame() => GameUiState.BlocksField;

    // Busur putih singkat di depan MC, menghadap kamera.
    private IEnumerator SlashEffect(Vector3 center, Vector3 facing)
    {
        var slash = new GameObject("Field Slash");
        slash.transform.position = center;
        var renderer = slash.AddComponent<SpriteRenderer>();
        renderer.sprite = SlashSprite();
        renderer.color = slashColor;
        if (walk.spriteRenderer != null)
        {
            renderer.sharedMaterial = walk.spriteRenderer.sharedMaterial;
            renderer.sortingOrder = walk.spriteRenderer.sortingOrder + 1;
        }

        Camera view = Camera.main;
        bool toLeft = view != null && Vector3.Dot(facing, view.transform.right) < 0f;
        renderer.flipX = toLeft;

        const float duration = 0.18f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            if (view != null) slash.transform.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, (toLeft ? 1f : -1f) * Mathf.Lerp(-40f, 50f, k));
            slash.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.5f, k);
            renderer.color = new Color(slashColor.r, slashColor.g, slashColor.b, slashColor.a * (1f - k * k));
            yield return null;
        }

        Destroy(slash);
    }

    // Tekstur bulan sabit dibuat sekali saat dibutuhkan, tanpa aset tambahan.
    private static Sprite SlashSprite()
    {
        if (slashSprite != null) return slashSprite;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var center = new Vector2(size * 0.5f, size * 0.35f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 offset = new Vector2(x, y) - center;
                float distance = offset.magnitude / (size * 0.5f);
                float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                float ring = Mathf.InverseLerp(0.62f, 0.78f, distance) * Mathf.InverseLerp(0.98f, 0.82f, distance);
                float arc = Mathf.Clamp01(Mathf.Min(angle - 10f, 170f - angle) / 40f);
                float alpha = angle > 0f ? Mathf.Clamp01(ring * arc * 1.6f) : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        slashSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.35f), size);
        return slashSprite;
    }
}

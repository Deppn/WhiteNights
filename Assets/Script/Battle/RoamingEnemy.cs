using System.Collections;
using UnityEngine;

/// <summary>
/// Simbol musuh di field ala Persona. Berkeliling di sekitar posisi awal,
/// mengejar pemain yang mendekat, lalu memulai battle saat bersentuhan. Di
/// scene Battle yang muncul adalah musuh asli dari Encounter, bukan simbol ini.
///
/// Setelah battle dimenangkan simbol biasa hilang sampai pemain pindah area
/// (AreaVisit), lalu muncul lagi saat area itu dimasuki kembali. Simbol cerita
/// (encounter yang menaikkan Story Stage, memutar cutscene, bos, simbol yang
/// tidak berkeliling, atau yang punya Disable When Cleared) hilang permanen.
///
/// Bisa juga jadi aktor cutscene (StoryNPCActor di objek yang sama): panggil
/// ShowAlert / StrikePlayer dari On Step Reached, lalu StartBattleNow dari
/// On Cutscene Finished.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class RoamingEnemy : MonoBehaviour
{
    public string battleSceneName = "Battle";

    [Tooltip("Musuh yang muncul di battle. Kosong = musuh default BattleSetup.")]
    public BattleEncounterData encounter;

    [Header("Mode")]
    [Tooltip("OFF: diam di tempat (untuk musuh cutscene). ON: berkeliling dan mengejar pemain.")]
    public bool roam = true;
    [Tooltip("ON: battle dimulai saat pemain menyentuh simbol ini.")]
    public bool battleOnTouch = true;

    [Header("Berkeliling")]
    [Min(0.5f)] public float wanderRadius = 4f;
    [Min(0.1f)] public float wanderSpeed = 1.2f;
    [Min(0f)] public float idleTimeMin = 0.8f;
    [Min(0f)] public float idleTimeMax = 2.2f;

    [Header("Mengejar")]
    [Tooltip("Pemain sedekat ini (meter) akan dikejar.")]
    [Min(0f)] public float detectRadius = 4.5f;
    [Min(0.1f)] public float chaseSpeed = 3.2f;
    [Tooltip("Berhenti mengejar dan pulang bila sejauh ini dari posisi awal.")]
    [Min(1f)] public float leashRadius = 10f;
    [Tooltip("Animasi diputar lebih cepat saat mengejar.")]
    [Min(0.1f)] public float chaseAnimationSpeed = 1.6f;
    [Tooltip("Tanda '!' yang muncul saat simbol melihat pemain (opsional).")]
    public GameObject alertMarker;

    [Header("Serangan di Cutscene")]
    [Tooltip("Jarak terjangan saat StrikePlayer dipanggil.")]
    [Min(0f)] public float lungeDistance = 0.7f;
    [Tooltip("Warna kilatan pada sprite MC saat terkena.")]
    public Color hitColor = new Color(1f, 0.3f, 0.3f, 1f);

    [Header("Setelah Battle")]
    [Tooltip("ON: simbol muncul lagi walau sudah dikalahkan, bahkan tanpa pindah area (untuk area grinding).")]
    public bool respawnAfterVictory = false;
    [Tooltip(
        "ON: simbol biasa yang sudah dikalahkan muncul lagi setiap kali pemain " +
        "pindah area lalu kembali. Tidak berlaku untuk simbol cerita (lihat " +
        "keterangan kelas), yang tetap hilang permanen."
    )]
    public bool respawnOnAreaReentry = true;
    [Tooltip("Tambahan level musuh battle ini (diisi EnemySpawnZone untuk simbol elite).")]
    [Min(0)] public int levelBonus = 0;
    [Tooltip("Detik pertama setelah scene dimuat saat sentuhan diabaikan, supaya pemain yang baru kembali dari battle tidak langsung masuk battle lagi.")]
    [Min(0f)] public float startGrace = 2f;
    [Tooltip("Ikut dimatikan saat simbol sudah dikalahkan, misalnya cutscene dan area pemicunya.")]
    public GameObject disableWhenCleared;

    [Header("Rintangan dan Tanah")]
    public LayerMask obstacleLayers = ~0;
    [Min(0.05f)] public float obstacleCheckRadius = 0.3f;
    public LayerMask groundLayers = ~0;
    [Min(0.1f)] public float groundProbeHeight = 1.5f;

    [Header("Tampilan")]
    public Animator animator;
    public SpriteRenderer spriteRenderer;
    [Tooltip("ON bila gambar asli sprite menghadap kanan.")]
    public bool spriteFacesRight = true;

    private string triggerID;
    private Vector3 homePosition;
    private Vector3 target;
    private bool hasTarget;
    private bool chasing;
    private bool striking;
    private bool beingHit;
    private float lastStrikeTime = float.NegativeInfinity;
    private float idleUntil;
    private float graceUntil;
    private float nextPlayerSearch;
    private Transform player;

    public string TriggerID => triggerID;

    // Diisi EnemySpawnZone sebelum simbol diaktifkan (posisi acak tidak bisa
    // dipakai sebagai ID).
    [System.NonSerialized] public string idOverride;

    // Simbol cerita hilang permanen setelah menang dan tidak bisa ditinggal kabur.
    public bool IsUnique =>
        !roam || !battleOnTouch || disableWhenCleared != null ||
        (encounter != null && encounter.IsStoryBattle);

    private void Awake()
    {
        homePosition = transform.position;
        triggerID = !string.IsNullOrEmpty(idOverride)
            ? idOverride
            : gameObject.scene.name + "_Roam_" + homePosition.ToString("F2");

        bool cleared =
            respawnAfterVictory ? false :
            respawnOnAreaReentry && !IsUnique ? AreaVisit.IsDefeated(triggerID) :
            BattleState.IsTriggerCleared(triggerID);

        if (cleared)
        {
            if (disableWhenCleared != null) disableWhenCleared.SetActive(false);
            Destroy(gameObject);
            return;
        }

        var body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;

        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (spriteRenderer == null) spriteRenderer = GetComponentInChildren<SpriteRenderer>();
    }

    // Makin malam, simbol makin agresif: melihat lebih jauh, mengejar lebih
    // cepat (Malam VI hampir secepat MC berlari), dan tidak cepat menyerah.
    // Elite lebih cepat dari MC berlari: tebas duluan (R) atau siap disergap.
    private void ApplyNightAggression()
    {
        if (!roam) return;

        int night = QuestManager.CurrentDay;
        detectRadius = Mathf.Max(detectRadius, 5f + 0.4f * (night - 1));
        chaseSpeed = Mathf.Max(chaseSpeed, 3.4f + 0.15f * (night - 1));
        leashRadius = Mathf.Max(leashRadius, 12f + night);

        if (levelBonus > 0)
        {
            detectRadius += 1.5f;
            chaseSpeed += 0.5f;
        }
    }

    private void Start()
    {
        ApplyNightAggression();

        // Party baru saja kabur dari simbol ini: beri waktu untuk menjauh.
        graceUntil = Time.time + startGrace + (AreaVisit.ConsumeFled(triggerID) ? FleeGrace : 0f);
        idleUntil = Time.time + Random.Range(0f, idleTimeMax);
        SetAlert(false);
        EnsureFieldStrike();
    }

    // MC baru bisa menebas di scene yang punya simbol musuh.
    private static void EnsureFieldStrike()
    {
        PlayerWalk walk = FindFirstObjectByType<PlayerWalk>();
        if (walk != null && walk.GetComponent<FieldStrike>() == null) walk.gameObject.AddComponent<FieldStrike>();
    }

    private void Update()
    {
        if (striking || beingHit) return;

        if (!roam || IsBlockedByGame())
        {
            if (animator != null) animator.speed = 1f;
            return;
        }

        Transform currentPlayer = FindPlayer();
        bool sees = currentPlayer != null && Time.time >= graceUntil &&
            Flat(currentPlayer.position - transform.position).magnitude <= detectRadius &&
            Flat(currentPlayer.position - homePosition).magnitude <= leashRadius;

        if (sees != chasing)
        {
            chasing = sees;
            SetAlert(chasing);
            hasTarget = false;
        }

        if (animator != null) animator.speed = chasing ? chaseAnimationSpeed : 1f;

        if (chasing)
        {
            MoveTowards(currentPlayer.position, chaseSpeed);
            return;
        }

        if (Flat(transform.position - homePosition).magnitude > wanderRadius + 0.5f)
        {
            // Habis mengejar: pulang dulu ke area kelilingnya.
            MoveTowards(homePosition, wanderSpeed * 1.5f);
            return;
        }

        if (Time.time < idleUntil) return;

        if (!hasTarget)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            target = homePosition + new Vector3(offset.x, 0f, offset.y);
            hasTarget = true;
        }

        if (!MoveTowards(target, wanderSpeed)) Rest();
    }

    // ------------------------------------------------------------ dipanggil dari cutscene

    /// <summary>Tanda "!" muncul sebentar dan simbol menoleh ke MC.</summary>
    public void ShowAlert()
    {
        Transform currentPlayer = FindPlayer(true);
        if (currentPlayer != null) Face(Flat(currentPlayer.position - transform.position));
        if (alertMarker != null && isActiveAndEnabled) StartCoroutine(AlertRoutine());
    }

    /// <summary>Menerjang MC lalu mundur; sprite MC berkilat merah.</summary>
    public void StrikePlayer()
    {
        if (isActiveAndEnabled && !striking) StartCoroutine(StrikeRoutine());
    }

    /// <summary>
    /// Langsung masuk battle dengan Encounter simbol ini. Dipanggil dari
    /// cutscene: bila simbol baru saja menerjang MC (StrikePlayer), party
    /// berstatus Disergap.
    /// </summary>
    public void StartBattleNow()
    {
        StartBattle(Time.time - lastStrikeTime < 5f ? BattleAdvantage.EnemyFirst : BattleAdvantage.Normal);
    }

    /// <summary>Dipanggil FieldStrike saat tebasan MC mengenai simbol ini.</summary>
    public void TakeFieldHit()
    {
        if (BattleState.battleStarting || striking || beingHit || IsBlockedByGame()) return;
        StartCoroutine(FieldHitRoutine());
    }

    private IEnumerator FieldHitRoutine()
    {
        beingHit = true;
        SetAlert(false);

        if (spriteRenderer != null)
        {
            Color original = spriteRenderer.color;
            spriteRenderer.color = hitColor;
            yield return new WaitForSeconds(0.08f);
            spriteRenderer.color = original;
        }

        yield return new WaitForSeconds(0.15f);
        StartBattle(BattleAdvantage.PlayerFirst);
    }

    private void StartBattle(BattleAdvantage advantage)
    {
        if (BattleState.battleStarting) return;

        Transform currentPlayer = FindPlayer(true);
        Vector3 position = currentPlayer != null ? currentPlayer.position : transform.position;
        Quaternion rotation = currentPlayer != null ? currentPlayer.rotation : Quaternion.identity;
        // Titik kembali digeser sedikit menjauhi simbol, tapi hanya bila di sana ada lantai
        // (bukan lubang tangga atau tepi jurang), supaya pemain tidak jatuh setelah battle.
        Vector3 away = Flat(position - transform.position);
        if (away.sqrMagnitude > 0.0001f)
        {
            Vector3 pushed = position + away.normalized * 0.75f;
            float groundHere = SampleGroundHeight(position);
            float groundThere = SampleGroundHeight(pushed);
            bool sameFloor = !float.IsNegativeInfinity(groundHere) && !float.IsNegativeInfinity(groundThere) &&
                Mathf.Abs(groundThere - groundHere) < 0.5f;
            if (sameFloor) position = pushed;
        }

        BattleState.BeginBattle(battleSceneName, triggerID, position, rotation, encounter, advantage, !IsUnique, levelBonus);
    }

    private const float FleeGrace = 4f;

    private IEnumerator AlertRoutine()
    {
        alertMarker.SetActive(true);
        yield return new WaitForSeconds(1f);
        if (!chasing) alertMarker.SetActive(false);
    }

    private IEnumerator StrikeRoutine()
    {
        Transform currentPlayer = FindPlayer(true);
        if (currentPlayer == null) yield break;

        striking = true;
        lastStrikeTime = Time.time;
        Vector3 start = transform.position;
        Vector3 direction = Flat(currentPlayer.position - start);
        if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
        direction.Normalize();
        Face(direction);
        Vector3 hit = start + direction * lungeDistance;

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.1f)
        {
            transform.position = Vector3.Lerp(start, hit, t * t);
            yield return null;
        }

        transform.position = hit;
        StartCoroutine(HitFlash(currentPlayer));
        yield return new WaitForSeconds(0.08f);

        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.25f)
        {
            transform.position = Vector3.Lerp(hit, start, 1f - (1f - t) * (1f - t));
            yield return null;
        }

        transform.position = start;
        striking = false;
    }

    // Hanya warna yang diubah: objek sprite MC membawa CharacterController.
    private IEnumerator HitFlash(Transform target)
    {
        PlayerWalk walk = target.GetComponentInParent<PlayerWalk>();
        SpriteRenderer sprite = walk != null && walk.spriteRenderer != null
            ? walk.spriteRenderer
            : target.GetComponentInChildren<SpriteRenderer>();
        if (sprite == null) yield break;

        Color original = sprite.color;
        for (int pulse = 0; pulse < 2; pulse++)
        {
            sprite.color = hitColor;
            yield return new WaitForSeconds(0.07f);
            sprite.color = original;
            yield return new WaitForSeconds(0.06f);
        }
    }

    // ------------------------------------------------------------ gerak

    // Mengembalikan false bila sudah sampai atau terhalang.
    private bool MoveTowards(Vector3 destination, float speed)
    {
        Vector3 toTarget = Flat(destination - transform.position);
        float distance = toTarget.magnitude;
        if (distance < 0.1f) return false;

        Vector3 direction = toTarget / distance;
        if (IsPathBlocked(direction)) return false;

        Vector3 next = transform.position + direction * Mathf.Min(speed * Time.deltaTime, distance);
        float ground = SampleGroundHeight(next);

        // Tidak ada lantai di depan (tepi jurang/void): jangan melangkah.
        if (float.IsNegativeInfinity(ground)) return false;

        next.y = ground;
        transform.position = next;
        Face(direction);
        return true;
    }

    private void Rest()
    {
        hasTarget = false;
        idleUntil = Time.time + Random.Range(idleTimeMin, Mathf.Max(idleTimeMin, idleTimeMax));
    }

    private void Face(Vector3 direction)
    {
        if (spriteRenderer == null) return;
        Camera view = Camera.main;
        if (view == null) return;

        float side = Vector3.Dot(direction, view.transform.right);
        if (Mathf.Abs(side) < 0.15f) return;
        spriteRenderer.flipX = spriteFacesRight ? side < 0f : side > 0f;
    }

    // Simbol menabrak MC: Disergap bila MC membelakangi/menyamping (atau tidak
    // menghadapnya saat dikejar), selain itu battle biasa. Tebasan MC
    // ditangani TakeFieldHit (First Strike).
    private void OnTriggerEnter(Collider other)
    {
        if (!battleOnTouch || striking || beingHit) return;
        if (Time.time < graceUntil || BattleState.battleStarting || IsBlockedByGame()) return;
        if (!other.CompareTag("Player")) return;

        PlayerWalk walk = other.GetComponentInParent<PlayerWalk>();
        if (walk == null) walk = FindFirstObjectByType<PlayerWalk>();
        Vector3 toEnemy = Flat(transform.position - other.transform.position);

        // Tertangkap saat dikejar = disergap, kecuali MC sedang menghadapnya.
        // Menabrak simbol yang tidak mengejar: hanya disergap dari belakang.
        float facing = walk != null && toEnemy.sqrMagnitude > 0.0001f
            ? Vector3.Dot(walk.FacingWorld, toEnemy.normalized)
            : 1f;
        bool fromBehind = chasing ? facing < 0.5f : facing < -0.25f;

        StartBattle(fromBehind ? BattleAdvantage.EnemyFirst : BattleAdvantage.Normal);
    }

    // Sprite MC yang terlihat (PlayerWalk.spriteRenderer), bukan root rig.
    private Transform FindPlayer(bool force = false)
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        if (!force && Time.time < nextPlayerSearch) return null;
        nextPlayerSearch = Time.time + 1f;

        PlayerWalk walk = FindFirstObjectByType<PlayerWalk>();
        if (walk != null) player = walk.spriteRenderer != null ? walk.spriteRenderer.transform : walk.transform;
        return player;
    }

    private void SetAlert(bool visible)
    {
        if (alertMarker != null) alertMarker.SetActive(visible);
    }

    // Simbol berhenti dan tidak bisa menyerang selama ada menu (tas, jurnal, pilihan
    // lantai), dialog, minigame, cutscene, atau perpindahan scene.
    private static bool IsBlockedByGame() => GameUiState.BlocksField;

    private bool IsPathBlocked(Vector3 direction)
    {
        RaycastHit[] hits = Physics.SphereCastAll(
            transform.position + Vector3.up * 0.5f, obstacleCheckRadius, direction, 0.5f,
            obstacleLayers, QueryTriggerInteraction.Ignore);

        foreach (RaycastHit hit in hits)
        {
            if (!IsIgnored(hit.transform)) return true;
        }

        return false;
    }

    private float SampleGroundHeight(Vector3 position)
    {
        RaycastHit[] hits = Physics.RaycastAll(
            position + Vector3.up * groundProbeHeight, Vector3.down, groundProbeHeight * 2f,
            groundLayers, QueryTriggerInteraction.Ignore);

        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.normal.y < 0.55f || IsIgnored(hit.transform)) continue;
            best = Mathf.Max(best, hit.point.y);
        }

        return best;
    }

    // Collider sendiri, pemain, dan NPC tidak dianggap rintangan atau lantai.
    private bool IsIgnored(Transform hit)
    {
        return hit == transform || hit.IsChildOf(transform) ||
            hit.GetComponentInParent<PlayerWalk>() != null ||
            hit.GetComponentInParent<PersistentPlayerRig>() != null ||
            hit.GetComponentInParent<TownNPC>() != null ||
            hit.GetComponentInParent<StoryNPCActor>() != null;
    }

    private static Vector3 Flat(Vector3 value)
    {
        value.y = 0f;
        return value;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        if (!roam) return;
        Vector3 center = Application.isPlaying ? homePosition : transform.position;
        UnityEditor.Handles.color = new Color(0.9f, 0.4f, 0.6f, 0.9f);
        UnityEditor.Handles.DrawWireDisc(center, Vector3.up, wanderRadius);
        UnityEditor.Handles.color = new Color(1f, 0.8f, 0.2f, 0.6f);
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, detectRadius);
        UnityEditor.Handles.color = new Color(1f, 0.3f, 0.2f, 0.4f);
        UnityEditor.Handles.DrawWireDisc(center, Vector3.up, leashRadius);
    }
#endif
}

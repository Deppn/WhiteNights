using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum WanderMode
{
    [Tooltip("Berjalan mengikuti titik secara berurutan lalu kembali ke awal.")]
    WaypointsLoop = 0,

    [Tooltip("Berjalan ke titik terakhir lalu balik lagi ke titik pertama.")]
    WaypointsPingPong = 1,

    [Tooltip("Memilih titik secara acak dari daftar.")]
    WaypointsRandom = 2,

    [Tooltip("Berjalan ke posisi acak di sekitar posisi awal.")]
    RandomInRadius = 3
}

/// <summary>
/// NPC yang mondar-mandir di kota. Berhenti sendiri saat diajak bicara,
/// saat cutscene berjalan, atau saat dialog lain terbuka, lalu melanjutkan
/// jalan setelahnya. Arah animasi dihitung dari sisi kamera yang aktif.
/// </summary>
[DisallowMultipleComponent]
public sealed class WanderingNPC : MonoBehaviour
{
    [Header("Rute")]
    public WanderMode mode = WanderMode.RandomInRadius;

    [Tooltip("Titik rute untuk mode Waypoints. Boleh diletakkan di mana saja.")]
    public List<Transform> waypoints = new List<Transform>();

    [Tooltip("Jarak maksimum dari posisi awal untuk mode RandomInRadius.")]
    [Min(0.5f)]
    public float wanderRadius = 4f;

    [Header("Pulang Setelah Cutscene / Dialog")]
    public bool returnAfterCutscene = true;
    [Tooltip("Kosong = cari jaringan jalan di scene yang sama.")]
    public TownPathNetwork sharedPaths;
    [Tooltip("Opsional. Jika kosong, gunakan Day Spot aktif atau posisi awal NPC.")]
    public Transform wanderingHome;
    public bool IsReturning => returnPending || returnRunning;
    private bool returnPending, returnRunning, warnedReturn;
    private StoryCutsceneDirector releasedByCutscene;

    // Sedang pulang setelah dilepas cutscene. Cutscene lain yang langsung menyusul
    // tidak menahannya (dulu aktor cutscene pertama yang tidak dipakai cutscene
    // kedua berdiri diam sampai cutscene kedua selesai).
    private bool returningFromCutscene;
    private float retryReturnAt;
    private Coroutine returnRoutine;

    [Header("Gerak")]
    [Min(0.1f)]
    public float walkSpeed = 1.4f;

    [Min(0.01f)]
    public float arriveDistance = 0.15f;

    [Tooltip("Jeda diam minimum setelah sampai di satu titik, dalam detik.")]
    [Min(0f)]
    public float idleTimeMin = 1.5f;

    [Tooltip("Jeda diam maksimum setelah sampai di satu titik, dalam detik.")]
    [Min(0f)]
    public float idleTimeMax = 4f;

    [Tooltip("Pindah tujuan bila tidak ada kemajuan selama sekian detik.")]
    [Min(0.5f)]
    public float stuckTimeout = 3f;

    [Header("Rintangan")]
    [Tooltip("Layer yang dianggap menghalangi jalan NPC.")]
    public LayerMask obstacleLayers = ~0;

    [Min(0.05f)]
    public float obstacleCheckRadius = 0.25f;

    [Min(0.1f)]
    public float obstacleCheckDistance = 0.6f;

    [Header("Tanah")]
    [Tooltip(
        "ON: posisi Y mengikuti tanah di bawah NPC lewat raycast, " +
        "supaya bisa naik turun tangga dan jalan miring."
    )]
    public bool snapToGround = true;

    public LayerMask groundLayers = ~0;

    [Min(0.1f)]
    public float groundProbeHeight = 1.5f;

    [Header("Tampilan")]
    public Animator animator;
    public SpriteRenderer spriteRenderer;

    public string moveXParameter = "MoveX";
    public string moveYParameter = "MoveY";
    public string speedParameter = "Speed";

    [Tooltip("Nilai parameter Speed saat berjalan.")]
    public float walkAnimatorValue = 0.5f;

    [Tooltip(
        "ON bila gambar animasi samping menghadap kiri (seperti sprite NPC " +
        "dan MC saat ini). Sprite dibalik saat NPC berjalan ke kanan."
    )]
    public bool sideSpriteFacesLeft = true;

    private readonly HashSet<object> pauseRequests = new HashSet<object>();

    private CharacterController controller;
    private Vector3 homePosition;
    private Vector3 currentTarget;
    private Vector3 lastDirection = Vector3.back;
    private bool hasTarget;
    private bool wasBlocked;
    private int waypointIndex = -1;
    private readonly Queue<Transform> arrivalTargets = new Queue<Transform>();
    private Transform activePoint;
    private bool usingArrivalRoute;

    public void SetDailyRoute(List<Transform> patrol, WanderMode routeMode, List<Transform> arrival, Transform destination)
    {
        CancelReturn();
        waypoints = patrol != null ? new List<Transform>(patrol) : new List<Transform>();
        // Titik harian tanpa titik patroli: jalan-jalan di sekitar titik itu,
        // bukan menunggu waypoint selamanya (sebelumnya NPC roam tidak pernah bergerak).
        mode = waypoints.Count > 0 ? routeMode : WanderMode.RandomInRadius;
        waypointIndex = -1; pingPongStep = 1; hasTarget = false;
        arrivalTargets.Clear();
        if (arrival != null) foreach (var p in arrival) if (p != null) arrivalTargets.Enqueue(p);
        if (destination != null) arrivalTargets.Enqueue(destination);
        usingArrivalRoute = arrivalTargets.Count > 0; idleUntil = Time.time;
    }

    private int pingPongStep = 1;
    private float idleUntil;
    private float lastProgressTime;
    private float lastDistance;

    public bool HasArrivalRoute => usingArrivalRoute;
    public bool allowPatrol = true;
    public bool IsPaused => pauseRequests.Count > 0 || IsBlockedByGame();

    private void Awake()
    {
        homePosition = transform.position - Vector3.up * CutsceneNavigation.RootToFeetOffset(transform);
        controller = GetComponent<CharacterController>();

        if (animator == null)
        {
            animator = GetComponentInChildren<Animator>();
        }

        if (spriteRenderer == null)
        {
            spriteRenderer = GetComponentInChildren<SpriteRenderer>();
        }
    }

    private void OnEnable()
    {
        hasTarget = false;
        idleUntil = Time.time + Random.Range(0f, idleTimeMax);
    }

    /// <summary>
    /// Menghentikan NPC. Setiap pemanggil memakai kuncinya sendiri, jadi
    /// NPC baru jalan lagi setelah semua pemanggil memanggil Resume.
    /// </summary>
    public void Pause(object requester)
    {
        pauseRequests.Add(requester ?? this);
        SetIdleAnimation();
    }

    public void Resume(object requester)
    {
        pauseRequests.Remove(requester ?? this);
        lastProgressTime = Time.time;
    }

    /// <summary>
    /// Mengganti pusat area mondar-mandir, dipakai TownNPC saat NPC
    /// dipindah ke titik hari tertentu.
    /// </summary>
    public void SetHome(Vector3 position)
    {
        homePosition = position;
        hasTarget = false;
        idleUntil = Time.time + Random.Range(0f, idleTimeMax);
    }

    // Arah hadap titik harian; dipakai setelah NPC sampai kembali di titiknya.
    private Vector3 homeFacing;

    /// <summary>Arah hadap saat tiba kembali di titik rumah (nol = arah jalan terakhir).</summary>
    public void SetHomeFacing(Vector3 direction)
    {
        direction.y = 0f;
        homeFacing = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.zero;
    }

    /// <summary>Menghadap ke posisi tertentu tanpa berpindah.</summary>
    public void FaceTowards(Vector3 worldPosition)
    {
        Vector3 direction = worldPosition - transform.position;
        direction.y = 0f;

        if (direction.sqrMagnitude < 0.0001f)
        {
            return;
        }

        lastDirection = direction.normalized;
        SetIdleAnimation();
    }

    private void Update()
    {
        // Saat berhenti, Animator tidak disentuh. Selama cutscene, animasi
        // NPC diatur StoryNPCActor, dan menulis idle di sini akan membuat
        // NPC meluncur tanpa animasi jalan. Idle sudah dipasang sekali saat
        // Pause dipanggil atau saat tiba di titik tujuan.
        if (returnRunning) return;
        if (IsPaused)
        {
            if (!wasBlocked && !StoryCutsceneDirector.IsAnyCutscenePlaying) SetIdleAnimation();
            wasBlocked = true;
            return;
        }

        if (wasBlocked)
        {
            // Continue toward the same waypoint after dialogue/cutscene.
            wasBlocked = false;
            lastProgressTime = Time.time;
            lastDistance = float.MaxValue;
        }

        if (returnPending)
        {
            if (Time.time >= retryReturnAt) { returnRunning = true; returnRoutine = StartCoroutine(ReturnRoutine()); }
            return;
        }

        // Stationary town NPCs need the same foot alignment as walking NPCs.
        // Never compete with the cutscene director or an active controller.
        if (snapToGround && (controller == null || !controller.enabled))
        {
            Vector3 grounded = transform.position;
            grounded.y = SampleGroundHeight(grounded, grounded.y);
            transform.position = grounded;
        }

        if (Time.time < idleUntil)
        {
            return;
        }

        if (!hasTarget)
        {
            PickNextTarget();
            return;
        }

        MoveTowardsTarget();
    }

    public void ReturnToWanderingArea()
    {
        if (!returnAfterCutscene || returnPending || returnRunning) return;
        var town = GetComponent<TownNPC>();
        if (town != null && !town.IsPresent) return;
        if (sharedPaths == null) sharedPaths = TownPathNetwork.FindFor(gameObject);
        // Existing scenes keep their old patrol behaviour until a network is installed.
        if (sharedPaths == null) return;
        returnPending = true; warnedReturn = false; retryReturnAt = Time.time;
        hasTarget = false; arrivalTargets.Clear(); usingArrivalRoute = false;
        returningFromCutscene = true;
    }

    public void ReleaseFromCutscene(StoryCutsceneDirector director)
    {
        releasedByCutscene = director;
        ReturnToWanderingArea();
    }

    public void ReclaimForCutscene()
    {
        // Stop the independent mover before a new director takes ownership.
        bool wasReturning = IsReturning;
        CancelReturn();
        returnPending = wasReturning;
        releasedByCutscene = null;
        returningFromCutscene = false;
    }

    private void OnDisable() { CancelReturn(); releasedByCutscene = null; }
    private void CancelReturn()
    {
        if (returnRoutine != null) StopCoroutine(returnRoutine);
        returnRoutine = null; returnRunning = false; returnPending = false;
    }

    private IEnumerator ReturnRoutine()
    {
        // Request only; the cutscene director never waits for this coroutine.
        try
        {
            if (sharedPaths == null || !sharedPaths.isActiveAndEnabled || sharedPaths.gameObject.scene != gameObject.scene)
                sharedPaths = TownPathNetwork.FindFor(gameObject);
            var actor = GetComponent<StoryNPCActor>();
            var source = actor != null ? actor.navigation : new CutsceneNavigationSettings();
            var settings = new CutsceneNavigationSettings {
                useNavigation = false, groundLayers = groundLayers, obstacleLayers = obstacleLayers,
                footOffset = source.footOffset, autoControllerFootOffset = source.autoControllerFootOffset,
                autoSpriteFootOffset = source.autoSpriteFootOffset, maxFloorDifference = source.maxFloorDifference,
                groundProbeUp = Mathf.Max(groundProbeHeight, source.groundProbeUp), groundProbeDown = source.groundProbeDown,
                bodyRadius = source.bodyRadius, bodyHeight = source.bodyHeight, stuckTimeout = stuckTimeout
            };
            Vector3 destination = wanderingHome != null ? wanderingHome.position : homePosition;
            if (sharedPaths == null)
            { WarnReturn("Jaringan jalan belum ada."); yield break; }
            var result = new CutsceneNavigation.Result();
            yield return sharedPaths.MoveAlongPath(transform, controller, destination, settings,
                walkSpeed, arriveDistance, 10f,
                direction => { if (direction.sqrMagnitude > 0.0001f) lastDirection = direction; UpdateAnimation(lastDirection, direction.sqrMagnitude > 0.0001f ? walkAnimatorValue : 0f); },
                () => isActiveAndEnabled && !IsPaused, result);
            if (!result.arrived)
            { if (!IsPaused) WarnReturn(result.reason); yield break; }
            returnPending = false; waypointIndex = -1; hasTarget = false;
            returningFromCutscene = false;
            if (homeFacing != Vector3.zero) lastDirection = homeFacing;
            idleUntil = Time.time; // Resume patrol, or stay home when today's schedule is stationary.
        }
        finally
        {
            returnRunning = false; returnRoutine = null;
            retryReturnAt = Time.time + 2f;
            if (!IsPaused) SetIdleAnimation();
        }
    }

    private void WarnReturn(string reason)
    {
        if (warnedReturn) return;
        warnedReturn = true;
        Debug.LogWarning("[NPC Return] " + name + ": " + reason + " NPC menunggu; kontrol pemain tidak dikunci.", this);
    }

    private bool IsBlockedByGame()
    {
        return
            PartyDepartureInteraction.Active != null ||
            (StoryCutsceneDirector.IsAnyCutscenePlaying && StoryCutsceneDirector.ActiveDirector != releasedByCutscene &&
             !(returningFromCutscene && (returnPending || returnRunning))) ||
            NPCDialogueInteractable.ActiveConversation != null ||
            TownNPC.ActiveConversation != null;
    }

    private void PickNextTarget()
    {
        if (arrivalTargets.Count > 0)
        {
            activePoint = arrivalTargets.Dequeue(); currentTarget = activePoint.position;
            hasTarget = true; lastDistance = float.MaxValue; lastProgressTime = Time.time; return;
        }
        usingArrivalRoute = false;
        if (!allowPatrol || !GameSettings.NpcRoaming) { SetIdleAnimation(); return; }
        switch (mode)
        {
            case WanderMode.RandomInRadius:
                if (!TryRandomTarget(out currentTarget)) { WaitForWaypoints(); return; }
                break;

            case WanderMode.WaypointsRandom:
                if (!HasWaypoints()) { WaitForWaypoints(); return; }
                waypointIndex = Random.Range(0, waypoints.Count);
                currentTarget = waypoints[waypointIndex].position;
                break;

            case WanderMode.WaypointsPingPong:
                if (!HasWaypoints()) { WaitForWaypoints(); return; }
                if (waypointIndex < 0) waypointIndex = 0;
                else if (waypoints.Count > 1)
                {
                    if (waypointIndex + pingPongStep >= waypoints.Count ||
                        waypointIndex + pingPongStep < 0)
                    {
                        pingPongStep = -pingPongStep;
                    }

                    waypointIndex += pingPongStep;
                }
                currentTarget = waypoints[waypointIndex].position;
                break;

            default:
                if (!HasWaypoints()) { WaitForWaypoints(); return; }
                waypointIndex = (waypointIndex + 1) % waypoints.Count;
                currentTarget = waypoints[waypointIndex].position;
                break;
        }

        activePoint = mode == WanderMode.RandomInRadius ? null : waypoints[waypointIndex];
        hasTarget = true;
        lastDistance = float.MaxValue;
        lastProgressTime = Time.time;
    }

    private bool HasWaypoints()
    {
        if (waypoints == null || waypoints.Count == 0)
        {
            return false;
        }

        waypoints.RemoveAll(point => point == null);
        return waypoints.Count > 0;
    }

    private void WaitForWaypoints()
    {
        hasTarget = false; SetIdleAnimation(); idleUntil = Time.time + 1f;
    }

    private void MoveTowardsTarget()
    {
        Vector3 toTarget = currentTarget - transform.position;
        toTarget.y = 0f;

        float distance = toTarget.magnitude;

        if (distance <= arriveDistance)
        {
            ArriveAndIdle();
            return;
        }

        if (distance < lastDistance - 0.01f)
        {
            lastDistance = distance;
            lastProgressTime = Time.time;
        }
        else if (Time.time - lastProgressTime > stuckTimeout)
        {
            WaitForClearPath();
            return;
        }

        Vector3 direction = toTarget / distance;

        if (IsPathBlocked(direction))
        {
            WaitForClearPath();
            return;
        }

        lastDirection = direction;

        Vector3 step = direction * Mathf.Min(walkSpeed * Time.deltaTime, distance);

        if (controller != null && controller.enabled)
        {
            step.y = -2f * Time.deltaTime;
            controller.Move(step);
        }
        else
        {
            Vector3 next = transform.position + step;

            if (snapToGround)
            {
                next.y = SampleGroundHeight(next, transform.position.y);
            }

            transform.position = next;
        }

        UpdateAnimation(direction, walkAnimatorValue);
    }

    private void WaitForClearPath()
    {
        // Do not fire arrival events or skip the point when blocked by a wall/player.
        // A random roam target is simply replaced by another one.
        if (mode == WanderMode.RandomInRadius && activePoint == null && !usingArrivalRoute) hasTarget = false;
        idleUntil = Time.time + 0.5f;
        lastProgressTime = Time.time;
        SetIdleAnimation();
    }

    private void ArriveAndIdle()
    {
        hasTarget = false;
        idleUntil = Time.time + Random.Range(idleTimeMin, Mathf.Max(idleTimeMin, idleTimeMax));
        var stop = activePoint != null ? activePoint.GetComponent<TownRoutePoint>() : null;
        if (stop != null)
        {
            idleUntil = Time.time + stop.waitSeconds;
            if (stop.useFacing) lastDirection = activePoint.forward;
            stop.onArrived?.Invoke();
        }
        else if (usingArrivalRoute) idleUntil = Time.time;
        SetIdleAnimation();
    }

    // Titik acak di sekitar rumah yang berlantai sama (tidak naik/turun tangga)
    // dan bisa dicapai lurus tanpa menabrak dinding; desa tidak punya NavMesh.
    private bool TryRandomTarget(out Vector3 target)
    {
        for (int attempt = 0; attempt < 8; attempt++)
        {
            Vector2 offset = Random.insideUnitCircle * wanderRadius;
            if (offset.magnitude < 0.6f) continue;
            target = homePosition + new Vector3(offset.x, 0f, offset.y);
            float ground = SampleGroundHeight(target, float.NaN);
            if (float.IsNaN(ground) || Mathf.Abs(ground - homePosition.y) > 0.6f) continue;
            target.y = ground;

            Vector3 from = transform.position + Vector3.up * 0.5f, to = target + Vector3.up * 0.5f;
            bool blocked = false;
            foreach (RaycastHit hit in Physics.SphereCastAll(from, obstacleCheckRadius, (to - from).normalized, Vector3.Distance(from, to), obstacleLayers, QueryTriggerInteraction.Ignore))
                if (hit.transform != transform && !hit.transform.IsChildOf(transform)) { blocked = true; break; }
            if (!blocked) return true;
        }

        target = homePosition;
        return false;
    }

    private bool IsPathBlocked(Vector3 direction)
    {
        Vector3 origin = transform.position + Vector3.up * 0.5f;

        RaycastHit[] hits = Physics.SphereCastAll(
            origin,
            obstacleCheckRadius,
            direction,
            obstacleCheckDistance,
            obstacleLayers,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;

            // Collider milik NPC sendiri tidak dihitung.
            if (hit == transform || hit.IsChildOf(transform))
            {
                continue;
            }

            return true;
        }

        return false;
    }

    private float SampleGroundHeight(Vector3 position, float fallback)
    {
        Vector3 origin = position + Vector3.up * groundProbeHeight;

        RaycastHit[] hits = Physics.RaycastAll(
            origin,
            Vector3.down,
            groundProbeHeight * 2f,
            groundLayers,
            QueryTriggerInteraction.Ignore
        );

        float best = float.NegativeInfinity;

        for (int i = 0; i < hits.Length; i++)
        {
            Transform hit = hits[i].transform;

            if (hit == transform || hit.IsChildOf(transform) || hits[i].normal.y < 0.55f ||
                hit.GetComponentInParent<TownNPC>() != null || hit.GetComponentInParent<StoryNPCActor>() != null ||
                hit.GetComponentInParent<PlayerWalk>() != null || hit.GetComponentInParent<PersistentPlayerRig>() != null)
            {
                continue;
            }

            if (hits[i].point.y > best)
            {
                best = hits[i].point.y;
            }
        }

        return float.IsNegativeInfinity(best) ? fallback : best + CutsceneNavigation.RootToFeetOffset(transform, controller, spriteRenderer);
    }

    private void UpdateAnimation(Vector3 worldDirection, float speed)
    {
        Vector3 view = NPCSpriteFacing.WorldToView(worldDirection, speed == 0f);

        SetAnimatorFloat(moveXParameter, view.x);
        SetAnimatorFloat(moveYParameter, view.z);
        SetAnimatorFloat(speedParameter, speed);

        var town = GetComponent<TownNPC>();
        NPCSpriteFacing.ApplyFlip(spriteRenderer, view, town != null ? town.sideSpriteFacesLeft : sideSpriteFacesLeft);
    }

    private void SetIdleAnimation()
    {
        UpdateAnimation(lastDirection, 0f);
    }

    private HashSet<string> floatParameters;

    private void SetAnimatorFloat(string parameter, float value)
    {
        if (animator == null || string.IsNullOrEmpty(parameter))
        {
            return;
        }

        if (floatParameters == null)
        {
            floatParameters = new HashSet<string>();

            if (animator.runtimeAnimatorController != null)
            {
                foreach (AnimatorControllerParameter item in animator.parameters)
                {
                    if (item.type == AnimatorControllerParameterType.Float)
                    {
                        floatParameters.Add(item.name);
                    }
                }
            }
        }

        if (floatParameters.Contains(parameter))
        {
            animator.SetFloat(parameter, value);
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.4f, 0.9f, 0.6f, 0.8f);

        if (mode == WanderMode.RandomInRadius)
        {
            Vector3 center = Application.isPlaying ? homePosition : transform.position;
            UnityEditor.Handles.color = Gizmos.color;
            UnityEditor.Handles.DrawWireDisc(center, Vector3.up, wanderRadius);
            return;
        }

        if (waypoints == null)
        {
            return;
        }

        for (int i = 0; i < waypoints.Count; i++)
        {
            if (waypoints[i] == null)
            {
                continue;
            }

            Gizmos.DrawSphere(waypoints[i].position, 0.15f);

            int next = i + 1;

            if (next < waypoints.Count && waypoints[next] != null)
            {
                Gizmos.DrawLine(waypoints[i].position, waypoints[next].position);
            }
            else if (mode == WanderMode.WaypointsLoop && waypoints[0] != null)
            {
                Gizmos.DrawLine(waypoints[i].position, waypoints[0].position);
            }
        }
    }
#endif
}

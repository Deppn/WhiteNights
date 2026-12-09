using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Records the route already walked, including stairs and corners.</summary>
public sealed class PartyTrail
{
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<float> distances = new List<float>();
    public float Distance { get; private set; }
    public void Reset(Vector3 position) { points.Clear(); distances.Clear(); Distance = 0; points.Add(position); distances.Add(0); }
    public void Record(Vector3 position, float retainedDistance)
    {
        if (points.Count == 0) { Reset(position); return; }
        float delta = Vector3.Distance(points[points.Count - 1], position);
        if (delta < 0.001f) return;
        Distance += delta; points.Add(position); distances.Add(Distance);
        while (points.Count > 2 && distances[1] < Distance - retainedDistance) { points.RemoveAt(0); distances.RemoveAt(0); }
    }
    public Vector3 Sample(float distance)
    {
        if (points.Count == 0) return Vector3.zero;
        for (int i = 1; i < points.Count; i++)
            if (distances[i] >= distance)
                return Vector3.Lerp(points[i - 1], points[i], Mathf.InverseLerp(distances[i - 1], distances[i], distance));
        return points[points.Count - 1];
    }
}

[DefaultExecutionOrder(700)]
[DisallowMultipleComponent]
public sealed class PartyTravelController : MonoBehaviour
{
    public static PartyTravelController Instance { get; private set; }
    [Header("Prefab eksplorasi, bukan prefab Battle")]
    public GameObject wrenPrefab;
    public GameObject corinPrefab;
    [Tooltip("Skala pendamping yang ikut MC, disamakan dengan versi kota (NPC_Wren/NPC_Corin = 1.4). Saat bergabung dari cutscene, skala versi scene-nya yang dipakai.")]
    [Min(0.1f)] public float companionScale = 1.4f;
    [Tooltip("Jarak antar anggota barisan (MC -> pendamping pertama -> pendamping kedua), diukur dari tengah sprite ke tengah sprite. Collider pendamping perjalanan dimatikan, jadi jarak kecil pun tidak membuat mereka menabrak MC.")]
    [Min(0.3f)] public float spacing = 0.85f;
    [Min(2f)] public float teleportDistance = 6f;
    [Tooltip("Kecepatan pendamping berjalan/lari menyusul ke belakang MC setelah cutscene. Lebih jauh dari Teleport Distance = langsung dipindah.")]
    [Min(1f)] public float catchUpSpeed = 6f;
    [Tooltip("Jeda setelah cutscene selesai sebelum pendamping mulai berjalan ke belakang MC. Bila MC langsung bergerak, jeda dilewati.")]
    [Min(0f)] public float regroupDelay = 0.5f;
    [Tooltip("Kecepatan jalan pendamping saat berkumpul setelah cutscene selama MC diam. Begitu MC bergerak, mereka menyusul dengan Catch Up Speed.")]
    [Min(0.5f)] public float regroupWalkSpeed = 2.2f;
    public string[] hiddenScenes = { "Battle", "Mainmenu", "MainMenu" };
    /// <summary>Minimal satu pendamping sedang ikut MC.</summary>
    public bool IsTravelling => members.Count > 0;
    public bool IsMember(StoryCutsceneActorSlot slot) => members.Contains(slot);
    public bool IsMemberId(string npcId) => IsMember(SlotForId(npcId));
    public bool IsInHiddenScene => System.Array.Exists(hiddenScenes, s => string.Equals(s, SceneManager.GetActiveScene().name, System.StringComparison.OrdinalIgnoreCase));
    private readonly PartyTrail trail = new PartyTrail();
    // Join order is line order: whoever joined first walks right behind Ivo.
    private readonly List<StoryCutsceneActorSlot> members = new List<StoryCutsceneActorSlot>();
    private StoryNPCActor wren, corin;
    private Transform leader;
    // The rig moves the outer Player root, but Ivo's sprite and collider sit on the Mc child
    // about two units to the side. Line up behind what the player actually sees.
    private Transform leaderBody;
    private Animator leaderAnimator;
    private Vector3 lastLeader;
    private bool resetTrail = true;
    private bool regroup;
    private float regroupAt = -1f;
    private bool regroupWalking;
    [Tooltip("Koreksi tambahan tinggi pendamping. Posisi kaki dihitung otomatis; biasanya 0.")]
    public float heightOffset;
    private int day, generation;
    private const string JoinedDayKey = "TravelParty_JoinedDay";
    private const string GenerationKey = "TravelParty_Generation";
    private const string MembersKey = "TravelParty_Members";
    private static readonly CutsceneNavigationSettings GroundCheck = new CutsceneNavigationSettings();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics() { Instance = null; }
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap() { EnsureExists(); }
    public static PartyTravelController EnsureExists()
    {
        if (Instance != null) return Instance;
        var existing = FindAnyObjectByType<PartyTravelController>();
        if (existing != null) return existing;
        GameObject prefab = Resources.Load<GameObject>("Story/TravelParty");
        return prefab != null ? Instantiate(prefab).GetComponent<PartyTravelController>() : null;
    }
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this; transform.SetParent(null); DontDestroyOnLoad(gameObject);
        day = QuestManager.CurrentDay; generation = QuestManager.Generation;
        if (PlayerPrefs.GetInt(JoinedDayKey, -1) == day && PlayerPrefs.GetInt(GenerationKey, -1) == generation)
            // Saves from before per-member joining had no list: both were travelling.
            foreach (string id in PlayerPrefs.GetString(MembersKey, "wren,corin").Split(','))
            {
                var slot = SlotForId(id);
                if (slot != StoryCutsceneActorSlot.None && !members.Contains(slot)) members.Add(slot);
            }
        SceneManager.sceneLoaded += SceneLoaded;
    }
    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (Instance == this) Instance = null; }
    private void SceneLoaded(Scene scene, LoadSceneMode mode) { standIns.Clear(); resetTrail = true; leader = null; leaderBody = null; leaderAnimator = null; RefreshTownActors(); }
    private static StoryCutsceneActorSlot SlotForId(string id)
    {
        id = id != null ? id.Trim().ToLowerInvariant() : "";
        return id == "wren" ? StoryCutsceneActorSlot.FemaleFriend : id == "corin" ? StoryCutsceneActorSlot.MaleFriend : StoryCutsceneActorSlot.None;
    }
    private static string IdFor(StoryCutsceneActorSlot slot) => slot == StoryCutsceneActorSlot.FemaleFriend ? "wren" : "corin";
    private GameObject PrefabFor(StoryCutsceneActorSlot slot) => slot == StoryCutsceneActorSlot.FemaleFriend ? wrenPrefab : slot == StoryCutsceneActorSlot.MaleFriend ? corinPrefab : null;
    private StoryNPCActor ActorFor(StoryCutsceneActorSlot slot) => slot == StoryCutsceneActorSlot.FemaleFriend ? wren : slot == StoryCutsceneActorSlot.MaleFriend ? corin : null;

    /// <summary>
    /// Prepare to leave. Bila sudah ada yang ikut (mis. Wren dari cutscene ajakan), party
    /// berangkat apa adanya; bila belum ada, semua pendamping bergabung seperti dulu.
    /// </summary>
    public bool ConfirmDeparture()
    {
        if (wrenPrefab == null || corinPrefab == null) { Debug.LogError("[Party] Pilih prefab Female/Wren dan Male/Corin melalui Party Builder.", this); return false; }
        if (!IsTravelling) { AddMember(StoryCutsceneActorSlot.FemaleFriend); AddMember(StoryCutsceneActorSlot.MaleFriend); }
        // Fresh departures appear in line at once; only cutscene take-overs walk in.
        regroup = false;
        foreach (var slot in members) SnapToTrail(slot);
        return true;
    }
    /// <summary>
    /// Dipanggil director untuk satu pendamping: bergabung tanpa konfirmasi, mulai dari
    /// tempat versi kota/scene-nya berdiri di akhir cutscene, lalu menyusul ke belakang MC.
    /// </summary>
    public bool JoinFromCutscene(StoryCutsceneActorSlot slot, StoryNPCActor source)
    {
        if (PrefabFor(slot) == null) { Debug.LogError("[Party] Prefab " + IdFor(slot) + " belum diisi. Gunakan Party Builder.", this); return false; }
        if (AddMember(slot)) { SnapToTrail(slot); TakeOverFrom(ActorFor(slot), source); }
        regroup = true; return true;
    }
    private bool AddMember(StoryCutsceneActorSlot slot)
    {
        if (PrefabFor(slot) == null || members.Contains(slot)) return false;
        members.Add(slot); day = QuestManager.CurrentDay; generation = QuestManager.Generation;
        var ids = new List<string>(); foreach (var member in members) ids.Add(IdFor(member));
        PlayerPrefs.SetInt(JoinedDayKey, day); PlayerPrefs.SetInt(GenerationKey, generation);
        PlayerPrefs.SetString(MembersKey, string.Join(",", ids)); PlayerPrefs.Save();
        EnsureActor(slot); RefreshTownActors(); return true;
    }
    private void SnapToTrail(StoryCutsceneActorSlot slot)
    {
        if (HasStandIn(slot)) return;
        var actor = ActorFor(slot); int place = members.IndexOf(slot) + 1;
        if (leader == null || actor == null || place == 0) return;
        // Baru diaktifkan: sprite animator belum diganti di frame ini, jadi tinggi kaki
        // dihitung dari sprite yang salah dan pendamping tampak muncul dari bawah lantai.
        // Animator dievaluasi dulu, lalu kaki ditempelkan ke lantai sungguhan.
        if (actor.gameObject.activeInHierarchy)
            foreach (var animator in actor.GetComponentsInChildren<Animator>()) if (animator.isActiveAndEnabled) animator.Update(0f);
        var settings = actor.navigation.ForActor(actor.transform);
        Vector3 position = TrailTarget(place) + Vector3.up * settings.footOffset;
        if (CutsceneNavigation.TryGround(actor.transform, position, settings, out var grounded)) position = grounded;
        actor.transform.position = position;
    }

    // Pendamping yang baru muncul disembunyikan sebentar sampai posisinya tetap.
    private int settleFrames;
    private void SetVisible(bool visible)
    {
        foreach (var actor in new[] { wren, corin })
        {
            if (actor == null) continue;
            foreach (var sprite in actor.GetComponentsInChildren<SpriteRenderer>(true)) sprite.forceRenderingOff = !visible;
        }
    }
    private Vector3 TrailTarget(int place) => trail.Sample(Mathf.Max(0, trail.Distance - spacing * place)) + Vector3.up * heightOffset;
    private void TakeOverFrom(StoryNPCActor actor, StoryNPCActor source)
    {
        if (actor == null || source == null || source == actor || !source.IsVisible || !source.gameObject.activeInHierarchy) return;
        actor.transform.localScale = source.transform.lossyScale; // Same size as the scene version.
        actor.transform.position = FeetOf(source) + Vector3.up * (heightOffset + actor.navigation.ForActor(actor.transform).footOffset);
        source.HideActor(); // Versi kota/scene diganti versi perjalanan; jangan sampai kembar.
    }
    private static Vector3 FeetOf(StoryNPCActor actor) => actor.transform.position - Vector3.up * actor.navigation.ForActor(actor.transform).footOffset;
    public void ReturnToTown()
    {
        members.Clear(); PlayerPrefs.DeleteKey(JoinedDayKey); PlayerPrefs.DeleteKey(MembersKey); PlayerPrefs.Save();
        if (wren != null) wren.gameObject.SetActive(false);
        if (corin != null) corin.gameObject.SetActive(false);
        RefreshTownActors();
    }
    private static void RefreshTownActors()
    {
        foreach (var town in FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None)) town.RefreshPresence();
    }
    public StoryNPCActor GetActor(StoryCutsceneActorSlot slot)
    {
        if (!IsMember(slot) || IsInHiddenScene) return null;
        // Versi yang ditaruh di scene memerankan pendamping sampai cutscene kedatangan selesai.
        if (standIns.TryGetValue(slot, out var standIn) && standIn != null) return standIn;
        EnsureActor(slot);
        return ActorFor(slot);
    }

    // -------------------
    // Stand-in: Wren/Corin yang sudah ditaruh di scene (mis. di Forest saat gerobak tiba)
    // -------------------
    private readonly Dictionary<StoryCutsceneActorSlot, StoryNPCActor> standIns = new Dictionary<StoryCutsceneActorSlot, StoryNPCActor>();

    public bool HasStandIn(StoryCutsceneActorSlot slot) => standIns.ContainsKey(slot);

    /// <summary>Versi perjalanan disembunyikan; versi scene ini yang dipakai cutscene.</summary>
    public void RegisterStandIn(StoryCutsceneActorSlot slot, StoryNPCActor standIn)
    {
        if (standIn == null || !IsMember(slot)) return;
        standIns[slot] = standIn;
        SetActive(ActorFor(slot), false);
    }

    /// <summary>Versi perjalanan mengambil alih dari tempat versi scene berdiri, lalu menyusul ke belakang MC.</summary>
    public void ReleaseStandIn(StoryCutsceneActorSlot slot)
    {
        if (!standIns.TryGetValue(slot, out var standIn)) return;
        standIns.Remove(slot);
        if (!IsMember(slot) || IsInHiddenScene) return;

        EnsureActor(slot);
        var actor = ActorFor(slot);
        SetActive(actor, true);
        TakeOverFrom(actor, standIn);
        actor?.SetTravelAnimation(Vector3.zero, 0f);
        SetVisible(true);
        regroup = true; regroupAt = -1f;
    }
    private void EnsureActor(StoryCutsceneActorSlot slot)
    {
        if (slot == StoryCutsceneActorSlot.FemaleFriend && wren == null && wrenPrefab != null) wren = CreateActor(wrenPrefab, "Wren");
        if (slot == StoryCutsceneActorSlot.MaleFriend && corin == null && corinPrefab != null) corin = CreateActor(corinPrefab, "Corin");
    }
    private StoryNPCActor CreateActor(GameObject prefab, string id)
    {
        // Inactive staging prevents prefab dialogue/physics from running during creation.
        var staging = new GameObject(id + "_Travel"); staging.transform.SetParent(transform); staging.SetActive(false);
        var visual = Instantiate(prefab, staging.transform); visual.name = id;
        visual.transform.localPosition = Vector3.zero;
        // The exploration prefabs are authored at 1; the town versions are scaled up in the scene.
        visual.transform.localScale = prefab.transform.localScale * companionScale;
        foreach (var t in visual.GetComponentsInChildren<Transform>(true)) t.gameObject.tag = "Untagged";
        foreach (var behaviour in visual.GetComponentsInChildren<MonoBehaviour>(true))
            if (!(behaviour is StoryNPCActor) && !(behaviour is CameraFacingBillboard)) behaviour.enabled = false;
        foreach (var collider in visual.GetComponentsInChildren<Collider>(true)) collider.enabled = false;
        foreach (var rb in visual.GetComponentsInChildren<Rigidbody>(true)) { rb.isKinematic = true; rb.useGravity = false; }
        var actor = visual.GetComponent<StoryNPCActor>() ?? visual.AddComponent<StoryNPCActor>();
        actor.ConfigureTravelActor(id);
        foreach (var sprite in visual.GetComponentsInChildren<SpriteRenderer>(true))
            if (sprite.GetComponent<CameraFacingBillboard>() == null) sprite.gameObject.AddComponent<CameraFacingBillboard>();
        staging.SetActive(true); actor.ShowActor(); return actor;
    }
    private static void SetActive(StoryNPCActor actor, bool active)
    {
        if (actor != null && actor.gameObject.activeSelf != active) actor.gameObject.SetActive(active);
    }
    private void LateUpdate()
    {
        if (day != QuestManager.CurrentDay || generation != QuestManager.Generation || (IsTravelling && PlayerPrefs.GetInt(JoinedDayKey, -1) != day))
        { ReturnToTown(); day = QuestManager.CurrentDay; generation = QuestManager.Generation; }
        var rig = PersistentPlayerRig.Instance;
        bool hidden = IsInHiddenScene || (rig != null && (rig.IsFrozenForBattle || rig.IsSpawning));
        if (hidden)
        {
            SetActive(wren, false); SetActive(corin, false);
            resetTrail = true; return;
        }
        if (leader == null)
        {
            leader = PersistentPlayerRig.Instance != null ? PersistentPlayerRig.Instance.PlayerTransform : null;
            if (leader == null) { var walk = FindAnyObjectByType<PlayerWalk>(); if (walk != null) leader = walk.transform; }
            if (leader != null) FindLeaderParts(leader);
        }
        if (leader == null) return;
        Vector3 leaderFeet = leader.position - Vector3.up * CutsceneNavigation.RootToFeetOffset(leader);
        if (leaderBody != null) { leaderFeet.x = leaderBody.position.x; leaderFeet.z = leaderBody.position.z; }
        // Spawn offsets/controller skin can leave Ivo's feet above the floor until
        // the next movement tick. Never preserve that height in the party trail.
        if (CutsceneNavigation.TryGround(null, leaderFeet, GroundCheck, out var groundedFeet)) leaderFeet = groundedFeet;
        bool repositionParty = resetTrail || Vector3.Distance(lastLeader, leader.position) > teleportDistance;
        if (repositionParty)
        { if (!TryLineUpBehind(leaderFeet)) trail.Reset(leaderFeet); resetTrail = false; }
        Vector3 leaderStep = leader.position - lastLeader; leaderStep.y = 0f;
        bool leaderMoving = Time.deltaTime > 0f && leaderStep.magnitude / Time.deltaTime > 0.3f;
        // Record before recruiting too, so companions can join behind Ivo on known safe ground.
        trail.Record(leaderFeet, spacing * 3f + 2f); lastLeader = leader.position;
        SetActive(wren, IsMember(StoryCutsceneActorSlot.FemaleFriend) && !HasStandIn(StoryCutsceneActorSlot.FemaleFriend));
        SetActive(corin, IsMember(StoryCutsceneActorSlot.MaleFriend) && !HasStandIn(StoryCutsceneActorSlot.MaleFriend));
        if (!IsTravelling) return;
        foreach (var slot in members) EnsureActor(slot);
        // The director has exclusive control of the actors while staging the scene.
        if (StoryCutsceneDirector.IsAnyCutscenePlaying) { regroup = true; regroupAt = -1f; return; }
        if (repositionParty)
        {
            // A scene change is a teleport, not a catch-up walk from the old scene.
            regroup = false; regroupAt = -1f; regroupWalking = false;
            foreach (var slot in members)
            {
                ActorFor(slot)?.SetTravelAnimation(Vector3.zero, 0f);
                SnapToTrail(slot);
            }
            settleFrames = 2;
            SetVisible(false);
            return;
        }

        if (settleFrames > 0)
        {
            foreach (var slot in members) SnapToTrail(slot);
            if (--settleFrames == 0) SetVisible(true);
            return;
        }
        if (regroup)
        {
            // A short breath after the scene, then they walk into line behind Ivo.
            if (regroupAt < 0f) regroupAt = Time.time + regroupDelay;
            if (Time.time < regroupAt && !leaderMoving)
            {
                foreach (var slot in members) { var idle = ActorFor(slot); if (idle != null) idle.SetTravelAnimation(Vector3.zero, 0f); }
                return;
            }
            regroup = false; regroupAt = -1f; regroupWalking = true;
            RegroupTrail(leaderFeet);
        }
        // Walk while Ivo waits; once he sets off they must keep up with him.
        if (leaderMoving) regroupWalking = false;
        float step = (regroupWalking ? regroupWalkSpeed : catchUpSpeed) * Time.deltaTime;
        bool allInLine = true;
        for (int i = 0; i < members.Count; i++)
        {
            if (HasStandIn(members[i])) continue;
            var actor = ActorFor(members[i]);
            if (actor != null && MoveFollower(actor, TrailTarget(i + 1), step, teleportDistance) > 0.05f) allInLine = false;
        }
        if (allInLine) regroupWalking = false;
    }
    // After a cutscene the companions stand wherever the director left them. Line them up
    // right behind Ivo when that ground is clear; otherwise rebuild the trail as farthest
    // companion -> nearer companion -> Ivo, so they still walk in from where they are.
    private void RegroupTrail(Vector3 leaderFeet)
    {
        if (TryLineUpBehind(leaderFeet)) return;
        var feet = new List<Vector3>();
        foreach (var slot in members) { var actor = ActorFor(slot); if (actor != null) feet.Add(FeetOf(actor) - Vector3.up * heightOffset); }
        feet.Sort((a, b) => (b - leaderFeet).sqrMagnitude.CompareTo((a - leaderFeet).sqrMagnitude));
        if (feet.Count == 0) { trail.Reset(leaderFeet); return; }
        trail.Reset(feet[0]);
        for (int i = 1; i < feet.Count; i++) trail.Record(feet[i], float.MaxValue);
        trail.Record(leaderFeet, float.MaxValue);
    }
    /// <summary>
    /// Seeds the trail with two places straight behind the way Ivo faces, so standing
    /// companions are exactly behind him instead of on top of him or beside him.
    /// </summary>
    private bool TryLineUpBehind(Vector3 leaderFeet)
    {
        Vector3 back = -LeaderFacing();
        if (!TryStandPoint(leaderFeet, leaderFeet + back * spacing, out Vector3 first)) return false;
        if (!TryStandPoint(first, leaderFeet + back * spacing * 2f, out Vector3 second)) return false;
        trail.Reset(second); trail.Record(first, float.MaxValue); trail.Record(leaderFeet, float.MaxValue);
        return true;
    }
    private Vector3 LeaderFacing()
    {
        // PlayerWalk and the cutscene director both store facing as screen-space MoveX/MoveY.
        Vector3 view = Vector3.back;
        if (leaderAnimator != null && leaderAnimator.isActiveAndEnabled)
        {
            Vector3 stored = new Vector3(leaderAnimator.GetFloat("MoveX"), 0f, leaderAnimator.GetFloat("MoveY"));
            if (stored.sqrMagnitude > 0.0001f) view = stored;
        }
        Vector3 world = OctopathCamera.ViewToWorld(view); world.y = 0f;
        return world.sqrMagnitude > 0.0001f ? world.normalized : Vector3.back;
    }
    private void FindLeaderParts(Transform player)
    {
        var walk = player.GetComponentInParent<PlayerWalk>();
        if (walk == null) walk = player.GetComponentInChildren<PlayerWalk>(true);
        var sprite = walk != null && walk.spriteRenderer != null ? walk.spriteRenderer : player.GetComponentInChildren<SpriteRenderer>(true);
        leaderBody = sprite != null ? sprite.transform : null;
        Animator animator = walk != null && walk.animator != null ? walk.animator : player.GetComponentInChildren<Animator>(true);
        leaderAnimator = null;
        if (animator == null) return;
        bool hasX = false, hasY = false;
        foreach (var parameter in animator.parameters)
        {
            if (parameter.type != AnimatorControllerParameterType.Float) continue;
            hasX |= parameter.name == "MoveX"; hasY |= parameter.name == "MoveY";
        }
        if (hasX && hasY) leaderAnimator = animator;
    }
    // A stand point needs floor within a step of Ivo's height and no wall between.
    private static bool TryStandPoint(Vector3 from, Vector3 feet, out Vector3 ground)
    {
        if (!CutsceneNavigation.TryGround(null, feet, GroundCheck, out ground)) return false;
        Vector3 a = from + Vector3.up * 0.5f, b = ground + Vector3.up * 0.5f;
        foreach (var hit in Physics.RaycastAll(a, b - a, Vector3.Distance(a, b), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            if (hit.collider.GetComponentInParent<StoryNPCActor>() == null &&
                hit.collider.GetComponentInParent<TownNPC>() == null &&
                hit.collider.GetComponentInParent<PlayerWalk>() == null &&
                hit.collider.GetComponentInParent<PersistentPlayerRig>() == null) return false;
        return true;
    }
    /// <summary>Moves one companion toward its place in line; returns the distance still left.</summary>
    private static float MoveFollower(StoryNPCActor actor, Vector3 position, float maxStep, float snapDistance)
    {
        // The trail stores feet, not Ivo's root. Each companion has its own pivot.
        position.y += actor.navigation.ForActor(actor.transform).footOffset;
        Vector3 current = actor.transform.position;
        // While walking the trail target moves slower than maxStep, so they stay glued to it.
        // After a cutscene they catch up at maxStep; too far away means teleport.
        Vector3 next = Vector3.Distance(current, position) > snapDistance ? position : Vector3.MoveTowards(current, position, maxStep);
        // Keep feet planted even at zero delta time or when an idle frame changes
        // sprite bounds; interpolate the follow distance, never the foot correction.
        next.y = position.y;
        Vector3 movement = next - current;
        actor.transform.position = next;
        movement.y = 0f; // Sprite-height corrections must not trigger a walking animation.
        actor.SetTravelAnimation(movement, Time.deltaTime > 0 ? movement.magnitude / Time.deltaTime : 0);
        return Vector3.Distance(next, position);
    }
}

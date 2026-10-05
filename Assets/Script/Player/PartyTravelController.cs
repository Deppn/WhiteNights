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
    [Min(0.3f)] public float spacing = 0.85f;
    [Min(2f)] public float teleportDistance = 6f;
    public string[] hiddenScenes = { "Battle", "Mainmenu", "MainMenu" };
    public bool IsTravelling { get; private set; }
    public bool IsInHiddenScene => System.Array.Exists(hiddenScenes, s => string.Equals(s, SceneManager.GetActiveScene().name, System.StringComparison.OrdinalIgnoreCase));
    private readonly PartyTrail trail = new PartyTrail();
    private StoryNPCActor wren, corin;
    private Transform leader;
    private Vector3 lastLeader;
    private bool resetTrail = true;
    [Tooltip("Koreksi tambahan tinggi pendamping. Posisi kaki dihitung otomatis; biasanya 0.")]
    public float heightOffset;
    private int day, generation;
    private const string JoinedDayKey = "TravelParty_JoinedDay";
    private const string GenerationKey = "TravelParty_Generation";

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
        IsTravelling = PlayerPrefs.GetInt(JoinedDayKey, -1) == day && PlayerPrefs.GetInt(GenerationKey, -1) == generation;
        SceneManager.sceneLoaded += SceneLoaded;
    }
    private void OnDestroy() { SceneManager.sceneLoaded -= SceneLoaded; if (Instance == this) Instance = null; }
    private void SceneLoaded(Scene scene, LoadSceneMode mode) { resetTrail = true; leader = null; RefreshTownActors(); }
    public bool ConfirmDeparture()
    {
        if (wrenPrefab == null || corinPrefab == null) { Debug.LogError("[Party] Pilih prefab Female/Wren dan Male/Corin melalui Party Builder.", this); return false; }
        IsTravelling = true; day = QuestManager.CurrentDay; generation = QuestManager.Generation;
        PlayerPrefs.SetInt(JoinedDayKey, day); PlayerPrefs.SetInt(GenerationKey, generation); PlayerPrefs.Save();
        EnsureActors(); RefreshTownActors(); return true;
    }
    public void ReturnToTown()
    {
        IsTravelling = false; PlayerPrefs.DeleteKey(JoinedDayKey); PlayerPrefs.Save();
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
        if (!IsTravelling || IsInHiddenScene) return null;
        EnsureActors();
        return slot == StoryCutsceneActorSlot.FemaleFriend ? wren : slot == StoryCutsceneActorSlot.MaleFriend ? corin : null;
    }
    private void EnsureActors()
    {
        if (wren == null && wrenPrefab != null) wren = CreateActor(wrenPrefab, "Wren");
        if (corin == null && corinPrefab != null) corin = CreateActor(corinPrefab, "Corin");
    }
    private StoryNPCActor CreateActor(GameObject prefab, string id)
    {
        // Inactive staging prevents prefab dialogue/physics from running during creation.
        var staging = new GameObject(id + "_Travel"); staging.transform.SetParent(transform); staging.SetActive(false);
        var visual = Instantiate(prefab, staging.transform); visual.name = id;
        visual.transform.localPosition = Vector3.zero;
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
    private void LateUpdate()
    {
        if (day != QuestManager.CurrentDay || generation != QuestManager.Generation || (IsTravelling && PlayerPrefs.GetInt(JoinedDayKey, -1) != day))
        { ReturnToTown(); day = QuestManager.CurrentDay; generation = QuestManager.Generation; }
        bool hidden = IsInHiddenScene || (PersistentPlayerRig.Instance != null && PersistentPlayerRig.Instance.IsFrozenForBattle);
        if (hidden)
        {
            if (wren != null) wren.gameObject.SetActive(false);
            if (corin != null) corin.gameObject.SetActive(false);
            resetTrail = true; return;
        }
        if (leader == null)
        {
            leader = PersistentPlayerRig.Instance != null ? PersistentPlayerRig.Instance.PlayerTransform : null;
            if (leader == null) { var walk = FindAnyObjectByType<PlayerWalk>(); if (walk != null) leader = walk.transform; }
        }
        if (leader == null) return;
        Vector3 leaderFeet = leader.position - Vector3.up * CutsceneNavigation.RootToFeetOffset(leader);
        if (resetTrail || Vector3.Distance(lastLeader, leader.position) > teleportDistance)
        { trail.Reset(leaderFeet); resetTrail = false; }
        // Record before recruiting too, so companions can join behind Ivo on known safe ground.
        trail.Record(leaderFeet, spacing * 3f + 2f); lastLeader = leader.position;
        if (!IsTravelling) return;
        EnsureActors(); if (wren == null || corin == null) return;
        wren.gameObject.SetActive(true); corin.gameObject.SetActive(true);
        // The director has exclusive control of the actors while staging the scene.
        if (StoryCutsceneDirector.IsAnyCutscenePlaying) return;
        MoveFollower(wren, trail.Sample(Mathf.Max(0, trail.Distance - spacing)) + Vector3.up * heightOffset);
        MoveFollower(corin, trail.Sample(Mathf.Max(0, trail.Distance - spacing * 2f)) + Vector3.up * heightOffset);
    }
    private static void MoveFollower(StoryNPCActor actor, Vector3 position)
    {
        // The trail stores feet, not Ivo's root. Each companion has its own pivot.
        position.y += actor.navigation.ForActor(actor.transform).footOffset;
        Vector3 movement = position - actor.transform.position;
        actor.transform.position = position;
        movement.y = 0f; // Sprite-height corrections must not trigger a walking animation.
        actor.SetTravelAnimation(movement, Time.deltaTime > 0 ? movement.magnitude / Time.deltaTime : 0);
    }
}

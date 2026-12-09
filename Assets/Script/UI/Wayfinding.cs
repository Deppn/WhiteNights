using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Wayfinding ala Genshin: aliran cahaya dan kilau yang mengalir dari Ivo ke tujuan,
/// lingkaran cahaya di kaki tujuan (efek PolygonParticles, lihat WayfindingTrail),
/// plus penanda tujuan di layar dengan jarak (di tepi layar bila di luar pandangan).
/// Tujuan = quest sampingan yang di-Track di jurnal (NPC tujuan, titik objektif
/// terdekat, atau pemberi quest saat siap dilaporkan) atau Main Story (StoryObjective).
/// Hanya tampil untuk quest yang di-Track; tidak ada yang di-Track = tidak tampil.
/// Quest pencarian (TownQuest.IsSearch, mis. cari 5 bendera) tidak menunjuk objektifnya.
/// Di desa jalurnya mengikuti jaringan jalan (TownPathNetwork); di tempat lain hanya
/// garis lurus yang tidak terhalang.
/// V menyalakan/mematikan jalur. Dibuat lewat kode di semua scene gameplay.
/// </summary>
public sealed class Wayfinding : MonoBehaviour
{
    private const string EnabledKey = "Wayfinding_PathOn";
    // Pengaturan jalur ada di aset Resources/WayfindingFx (Inspector).
    private static WayfindingFx fallbackFx;
    private static WayfindingFx Fx => WayfindingFx.Current != null ? WayfindingFx.Current : fallbackFx != null ? fallbackFx : fallbackFx = ScriptableObject.CreateInstance<WayfindingFx>();
    public static float SampleSpacing => Fx.sampleSpacing;
    public static float FirstSample => Fx.firstSample;
    private static float MaxTrailLength => Fx.maxTrailLength;
    // Sudah sampai di target: semua penanda hilang supaya wajah/objeknya terlihat jelas.
    private static float ArriveDistance => Fx.arriveDistance;
    private static Color Gold => Fx.markerColor;

    private static Wayfinding instance;

    /// <summary>Tujuan yang sedang ditunjuk (dipakai minimap). Null bila tidak ada.</summary>
    public static Vector3? CurrentTarget => instance != null && instance.hasTarget ? instance.target : (Vector3?)null;

    public static bool PathEnabled
    {
        get => PlayerPrefs.GetInt(EnabledKey, 1) == 1;
        set { PlayerPrefs.SetInt(EnabledKey, value ? 1 : 0); PlayerPrefs.Save(); }
    }

    private WayfindingTrail trail;
    private RectTransform canvasRect;
    private RectTransform marker;
    private RectTransform markerArrow;
    private TMP_Text markerDistance;
    private CanvasGroup markerGroup;

    private bool hasTarget;
    private Vector3 target;
    private float targetTop;
    private float nextTargetAt;
    private float nextRouteAt;
    private Vector3 routeFrom;
    private Vector3 routeTo;
    private readonly List<Vector3> route = new List<Vector3>();
    private readonly List<Vector3> samples = new List<Vector3>();
    private bool trailShown;
    private bool routeFromGrid;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var host = new GameObject("Wayfinding");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<Wayfinding>();
    }

    private void Awake()
    {
        trail = new WayfindingTrail(transform, WayfindingFx.Current);
        BuildMarker();
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        hasTarget = false;
        nextTargetAt = 0f;
        route.Clear();
        SetVisible(false);
    }

    private void Update()
    {
        // Script dikompilasi ulang saat Play: field non-serial hilang, bangun ulang.
        if (trail == null) trail = new WayfindingTrail(transform, WayfindingFx.Current);
        if (markerGroup == null) BuildMarker();

        Transform body = PlayerBody();
        if (body == null || !CanShow())
        {
            SetVisible(false);
            return;
        }

        if (TogglePressed())
        {
            PathEnabled = !PathEnabled;
            if (GameHUD.Instance != null)
            {
                string message = PathEnabled ? "Wayfinding on" : "Wayfinding off";
                // Jalur hanya muncul untuk quest yang di-Track dan tujuannya ada di area ini.
                if (PathEnabled && Target() == null)
                {
                    message = QuestJournal.TrackedQuestId == QuestJournal.NoneId
                        ? "Wayfinding on. Track a quest in the Journal [J] to show the path."
                        : "Wayfinding on. The tracked goal is not in this area.";
                }

                GameHUD.Instance.ShowNotification(message);
            }
            nextRouteAt = 0f;
        }

        if (Time.unscaledTime >= nextTargetAt)
        {
            nextTargetAt = Time.unscaledTime + 0.5f;
            Transform found = Target();
            hasTarget = found != null;
            if (hasTarget)
            {
                target = found.position;
                targetTop = TopOf(found, Feet(target));
            }
        }

        if (!hasTarget)
        {
            SetVisible(false);
            return;
        }

        Vector3 from = Feet(body.position);
        float distance = Vector3.Distance(Flat(from), Flat(target));
        if (distance <= ArriveDistance)
        {
            SetVisible(false);
            return;
        }

        bool showPath = PathEnabled;
        if (!showPath)
        {
            trail.Hide();
        }
        else if (!trailShown || Time.unscaledTime >= nextRouteAt || target != routeTo ||
                 Vector3.Distance(from, routeFrom) > (routeFromGrid ? 3f : 1.5f))
        {
            nextRouteAt = Time.unscaledTime + 0.75f;
            routeFrom = from;
            routeTo = target;
            Vector3 goal = Feet(target);
            samples.Clear();
            bool found = BuildRoute(from, goal, Network(), route);
            routeFromGrid = false;
            if (!found)
            {
                // Tanpa jaringan jalan (Vault) atau tujuan di balik dinding: cari jalan
                // sendiri di atas lantai. Lebih mahal, jadi dihitung ulang lebih jarang.
                found = BuildGridRoute(from, goal, route);
                routeFromGrid = true;
                // Tidak ketemu (tujuan terlalu jauh/terpisah): jangan diulang tiap detik.
                nextRouteAt = Time.unscaledTime + (found ? 1.5f : 4f);
            }

            if (found) SampleTrail(route, samples);
            trail.Show(samples, goal);
        }

        trailShown = showPath;
        trail.Tick(Time.deltaTime);
        SetVisible(true);
        PlaceMarker(distance);
    }

    // -------------------
    // Tujuan
    // -------------------
    /// <summary>
    /// Hanya quest yang di-Track di jurnal: Main Story atau quest sampingan. Tidak ada yang
    /// di-Track, atau tujuannya tidak ada di scene ini = Wayfinding tidak tampil.
    /// </summary>
    public static bool TryGetTarget(out Vector3 position)
    {
        Transform found = Target();
        position = found != null ? found.position : Vector3.zero;
        return found != null;
    }

    public static Transform Target()
    {
        string id = QuestJournal.TrackedQuestId;
        return id == QuestJournal.MainStoryId ? StoryObjective.Target() : SideQuestTarget(id);
    }

    /// <summary>
    /// Puncak tujuan: kepala NPC beserta label namanya, atau puncak bendanya. Kilau dan
    /// penanda layar diletakkan di atasnya, bukan di wajah. Tanpa renderer: setinggi orang.
    /// </summary>
    public static float TopOf(Transform target, Vector3 feet)
    {
        float top = float.MinValue;
        foreach (Renderer renderer in target.GetComponentsInChildren<Renderer>())
        {
            if (!renderer.enabled || renderer is ParticleSystemRenderer || renderer is LineRenderer) continue;
            top = Mathf.Max(top, renderer.bounds.max.y);
        }

        float height = top == float.MinValue ? 1.8f : top - feet.y;
        return feet.y + Mathf.Clamp(height, 1.2f, 4f);
    }

    private static Transform SideQuestTarget(string id)
    {
        if (id == QuestJournal.NoneId || QuestManager.Catalog == null) return null;
        TownQuest quest = QuestManager.Catalog.FindQuest(id, out TownNPCEntry giver);
        if (quest == null) return null;

        TownQuestState state = QuestManager.GetState(id);
        if (state == TownQuestState.ReadyToTurnIn) return StoryObjective.Npc(giver != null ? giver.id : null);
        if (state != TownQuestState.Active) return null;
        if (quest.type == "talk") return StoryObjective.Npc(quest.target);
        // Quest pencarian (5 bendera, kacamata Fenn, ...): objektifnya dicari sendiri.
        if (quest.IsSearch) return null;

        // collect / event: titik objektif terdekat yang belum dipakai.
        Transform body = PlayerBody();
        Vector3 from = body != null ? body.position : Vector3.zero;
        Transform best = null;
        float bestDistance = float.MaxValue;
        foreach (QuestObjectiveTrigger trigger in FindObjectsByType<QuestObjectiveTrigger>(FindObjectsSortMode.None))
        {
            if (trigger.questId != id || trigger.IsUsed || !trigger.isActiveAndEnabled) continue;
            float d = Vector3.Distance(from, trigger.transform.position);
            if (d < bestDistance) { bestDistance = d; best = trigger.transform; }
        }

        return best;
    }

    private static bool CanShow()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "Mainmenu" || scene == "MainMenu" || BattleManager.instance != null) return false;
        if (StoryCutsceneDirector.IsAnyCutscenePlaying || FieldCursor.InTransition) return false;
        if (QuestJournal.IsOpen || PauseMenu.IsOpen || FloorChoiceMenu.IsOpen || PartyDepartureInteraction.Active != null) return false;
        if (TownNPC.ActiveConversation != null || NPCDialogueInteractable.ActiveConversation != null) return false;
        return InventoryUIController.Instance == null || !InventoryUIController.Instance.IsOpen;
    }

    private static Transform PlayerBody()
    {
        PersistentPlayerRig rig = PersistentPlayerRig.Instance;
        Transform root = rig != null ? rig.PlayerTransform : null;
        PlayerWalk walk = root != null ? root.GetComponentInChildren<PlayerWalk>() : FindAnyObjectByType<PlayerWalk>();
        if (walk == null) return root;
        // Sprite dan collider Ivo ada di child Mc, bergeser dari root Player.
        return walk.spriteRenderer != null ? walk.spriteRenderer.transform : walk.transform;
    }

    private static TownPathNetwork Network()
    {
        Scene active = SceneManager.GetActiveScene();
        foreach (TownPathNetwork network in FindObjectsByType<TownPathNetwork>(FindObjectsSortMode.None))
            if (network.isActiveAndEnabled && network.gameObject.scene == active) return network;
        return null;
    }

    // -------------------
    // Jalur
    // -------------------
    /// <summary>
    /// Rute dari kaki pemain ke tujuan: langsung bila dekat dan tidak terhalang, selain
    /// itu lewat titik jalan TownPathNetwork (Dijkstra). Tanpa jaringan hanya garis lurus.
    /// </summary>
    public static bool BuildRoute(Vector3 from, Vector3 to, TownPathNetwork network, List<Vector3> result)
    {
        result.Clear();
        float direct = Vector3.Distance(from, to);
        bool directClear = Clear(from, to);
        List<TownPathNode> nodes = network != null ? network.ActiveNodes() : null;

        if (nodes == null || nodes.Count == 0 || (directClear && direct <= 15f))
        {
            if (!directClear) return false;
            result.Add(from);
            result.Add(to);
            return true;
        }

        int count = nodes.Count, start = count, goal = count + 1;
        var positions = new Vector3[count];
        for (int i = 0; i < count; i++) positions[i] = Feet(nodes[i].transform.position);

        var costs = new float[count + 2, count + 2];
        for (int i = 0; i < count + 2; i++)
            for (int j = 0; j < count + 2; j++) costs[i, j] = float.PositiveInfinity;
        if (directClear) costs[start, goal] = direct;

        for (int i = 0; i < count; i++)
        {
            float enter = Vector3.Distance(from, positions[i]);
            float leave = Vector3.Distance(positions[i], to);
            if (enter <= 30f && Clear(from, positions[i])) costs[start, i] = enter;
            if (leave <= 30f && Clear(positions[i], to)) costs[i, goal] = leave;
            foreach (TownPathNode linked in nodes[i].links)
            {
                int j = nodes.IndexOf(linked);
                if (j >= 0 && j != i) costs[i, j] = costs[j, i] = Vector3.Distance(positions[i], positions[j]);
            }
        }

        var indices = new List<int>();
        if (!TownPathSearch.Find(costs, start, goal, indices)) return false;

        result.Add(from);
        foreach (int index in indices) if (index < count) result.Add(positions[index]);
        result.Add(to);
        return true;
    }

    // -------------------
    // Jalur cadangan: A* di atas petak lantai
    // -------------------
    private const float GridCell = 1f;
    private const int GridMaxExpand = 1800;
    private const float GridMaxStep = 0.7f;

    private static readonly Vector2Int[] GridSteps =
    {
        new Vector2Int(1, 0), new Vector2Int(-1, 0), new Vector2Int(0, 1), new Vector2Int(0, -1),
        new Vector2Int(1, 1), new Vector2Int(1, -1), new Vector2Int(-1, 1), new Vector2Int(-1, -1)
    };

    /// <summary>
    /// Rute lewat petak 1 m: setiap petak harus punya lantai (beda tinggi dengan petak
    /// sebelumnya paling banyak satu anak tangga) dan tidak terhalang dinding setinggi dada.
    /// Dipakai bila jaringan jalan kota tidak ada atau tidak menemukan rute.
    /// </summary>
    public static bool BuildGridRoute(Vector3 from, Vector3 to, List<Vector3> result)
    {
        result.Clear();
        Vector2Int start = GridCellOf(from);
        Vector2Int goal = GridCellOf(to);

        var floor = new Dictionary<Vector2Int, float> { [start] = from.y };
        var cost = new Dictionary<Vector2Int, float> { [start] = 0f };
        var parent = new Dictionary<Vector2Int, Vector2Int>();
        var closed = new HashSet<Vector2Int>();
        var noFloor = new HashSet<Vector2Int>();
        var open = new GridHeap();
        open.Push(start, GridDistance(start, goal));
        Vector2Int reached = start;
        bool found = false;
        int expanded = 0;

        while (open.Count > 0 && expanded < GridMaxExpand)
        {
            Vector2Int current = open.Pop();
            if (!closed.Add(current)) continue;
            expanded++;

            Vector3 here = GridPoint(current, floor[current]);
            if (GridDistance(current, goal) <= 1.5f && Mathf.Abs(here.y - to.y) < 1.5f)
            {
                reached = current;
                found = true;
                break;
            }

            foreach (Vector2Int step in GridSteps)
            {
                Vector2Int next = current + step;
                if (closed.Contains(next) || noFloor.Contains(next)) continue;

                Vector3 ground;
                if (floor.TryGetValue(next, out float knownY))
                {
                    ground = GridPoint(next, knownY);
                }
                else if (!Ground(GridPoint(next, here.y), out ground))
                {
                    noFloor.Add(next);
                    continue;
                }

                if (Mathf.Abs(ground.y - here.y) > GridMaxStep || !Clear(here, ground)) continue;

                float nextCost = cost[current] + step.magnitude * GridCell;
                if (cost.TryGetValue(next, out float known) && known <= nextCost) continue;
                cost[next] = nextCost;
                parent[next] = current;
                floor[next] = ground.y;
                open.Push(next, nextCost + GridDistance(next, goal));
            }
        }

        if (!found) return false;

        var cells = new List<Vector3>();
        for (Vector2Int cell = reached; ; cell = parent[cell])
        {
            cells.Add(GridPoint(cell, floor[cell]));
            if (cell == start) break;
        }

        cells.Reverse();
        cells[0] = from;
        if (Clear(cells[cells.Count - 1], to)) cells.Add(to);

        // Rapikan: lompati titik di tengah selama garis lurus masih bebas dan lantainya rata.
        result.Add(cells[0]);
        int anchor = 0;
        for (int i = 2; i < cells.Count; i++)
        {
            bool straight = Clear(cells[anchor], cells[i]) && Mathf.Abs(cells[i].y - cells[anchor].y) <= GridMaxStep;
            if (straight) continue;
            result.Add(cells[i - 1]);
            anchor = i - 1;
        }

        result.Add(cells[cells.Count - 1]);
        return result.Count >= 2;
    }

    // Antrean prioritas kecil (skor terendah dulu) untuk A*.
    private sealed class GridHeap
    {
        private readonly List<(float score, Vector2Int cell)> items = new List<(float, Vector2Int)>();

        public int Count => items.Count;

        public void Push(Vector2Int cell, float score)
        {
            items.Add((score, cell));
            int i = items.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (items[up].score <= items[i].score) break;
                (items[up], items[i]) = (items[i], items[up]);
                i = up;
            }
        }

        public Vector2Int Pop()
        {
            Vector2Int top = items[0].cell;
            int last = items.Count - 1;
            items[0] = items[last];
            items.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < items.Count && items[left].score < items[smallest].score) smallest = left;
                if (right < items.Count && items[right].score < items[smallest].score) smallest = right;
                if (smallest == i) break;
                (items[smallest], items[i]) = (items[i], items[smallest]);
                i = smallest;
            }

            return top;
        }
    }

    private static Vector2Int GridCellOf(Vector3 position) =>
        new Vector2Int(Mathf.RoundToInt(position.x / GridCell), Mathf.RoundToInt(position.z / GridCell));

    private static Vector3 GridPoint(Vector2Int cell, float y) => new Vector3(cell.x * GridCell, y, cell.y * GridCell);

    private static float GridDistance(Vector2Int a, Vector2Int b) => Vector2Int.Distance(a, b) * GridCell;

    // Garis setinggi dada tidak menabrak dinding/benda (karakter, trigger, dan lantai diabaikan).
    private static bool Clear(Vector3 a, Vector3 b)
    {
        if (Mathf.Abs(a.y - b.y) > 2.5f) return false;
        Vector3 up = Vector3.up * 0.9f;
        Vector3 delta = b - a;
        float length = delta.magnitude;
        if (length < 0.01f) return true;
        foreach (RaycastHit hit in Physics.RaycastAll(a + up, delta / length, length, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y > 0.6f || CutsceneNavigation.IsCharacter(hit.collider)) continue;
            if (hit.collider.GetComponentInParent<RoamingEnemy>() != null) continue;
            return false;
        }

        return true;
    }

    private static Vector3 Feet(Vector3 position) => Ground(position, out Vector3 ground) ? ground : position;

    private static bool Ground(Vector3 at, out Vector3 ground)
    {
        ground = at;
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 1.6f, Vector3.down, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y < 0.5f || CutsceneNavigation.IsCharacter(hit.collider) || hit.distance >= best) continue;
            best = hit.distance;
            ground = hit.point;
            found = true;
        }

        return found;
    }

    // Titik pita di permukaan tanah, mulai sedikit di depan Ivo, sepanjang MaxTrailLength.
    public static void SampleTrail(List<Vector3> path, List<Vector3> output)
    {
        output.Clear();
        if (path.Count < 2) return;
        int segment = 1;
        float segmentStart = 0f;
        float segmentLength = Vector3.Distance(Flat(path[0]), Flat(path[1]));
        float lastY = path[0].y;
        for (float d = FirstSample; d <= MaxTrailLength; d += SampleSpacing)
        {
            while (d > segmentStart + segmentLength && segment < path.Count - 1)
            {
                segmentStart += segmentLength;
                segment++;
                segmentLength = Vector3.Distance(Flat(path[segment - 1]), Flat(path[segment]));
            }

            if (d > segmentStart + segmentLength) break;
            float t = segmentLength > 0.001f ? (d - segmentStart) / segmentLength : 1f;
            Vector3 point = Vector3.Lerp(path[segment - 1], path[segment], t);
            // Dari ketinggian sebelumnya supaya tangga turun tetap menemukan anak tangga.
            point.y = Ground(new Vector3(point.x, Mathf.Max(lastY, point.y), point.z), out Vector3 ground) ? ground.y : point.y;
            lastY = point.y;
            output.Add(point + Vector3.up * 0.06f);
        }
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

    // -------------------
    // Tampilan
    // -------------------
    private void SetVisible(bool shown)
    {
        if (!shown)
        {
            trail.Hide();
            trailShown = false;
        }

        markerGroup.alpha = shown ? 1f : 0f;
    }

    private void BuildMarker()
    {
        var canvasObject = new GameObject("WayfindingCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 40;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        markerGroup = canvasObject.GetComponent<CanvasGroup>();
        markerGroup.interactable = false;
        markerGroup.blocksRaycasts = false;
        markerGroup.alpha = 0f;
        canvasRect = (RectTransform)canvasObject.transform;

        FieldHudTheme theme = FieldHudTheme.Current;
        marker = new GameObject("Marker", typeof(RectTransform)).GetComponent<RectTransform>();
        marker.SetParent(canvasRect, false);
        marker.sizeDelta = new Vector2(44f, 44f);

        Image icon = new GameObject("Icon", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        icon.rectTransform.SetParent(marker, false);
        icon.rectTransform.sizeDelta = new Vector2(44f, 44f);
        icon.sprite = theme != null ? theme.markerGoal : null;
        icon.color = Gold;
        icon.preserveAspect = true;
        icon.raycastTarget = false;

        Image arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        markerArrow = arrow.rectTransform;
        markerArrow.SetParent(marker, false);
        markerArrow.sizeDelta = new Vector2(26f, 26f);
        arrow.sprite = theme != null ? theme.playerArrow : null;
        arrow.color = Gold;
        arrow.preserveAspect = true;
        arrow.raycastTarget = false;

        markerDistance = new GameObject("Distance", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        markerDistance.rectTransform.SetParent(marker, false);
        markerDistance.rectTransform.anchoredPosition = new Vector2(0f, -36f);
        markerDistance.rectTransform.sizeDelta = new Vector2(120f, 30f);
        markerDistance.fontSize = 22f;
        markerDistance.alignment = TextAlignmentOptions.Center;
        markerDistance.color = Gold;
        markerDistance.raycastTarget = false;
        MedievalUITheme.StyleText(markerDistance);
        markerDistance.outlineWidth = 0.2f;
        markerDistance.outlineColor = new Color32(30, 20, 10, 220);
    }

    private void PlaceMarker(float distance)
    {
        Camera camera = Camera.main;
        if (camera == null) { markerGroup.alpha = 0f; return; }

        Vector3 screen = camera.WorldToScreenPoint(new Vector3(target.x, targetTop + 0.7f, target.z));
        var size = new Vector2(Screen.width, Screen.height);
        var center = size * 0.5f;
        bool behind = screen.z < 0f;
        var point = new Vector2(screen.x, screen.y);
        if (behind) point = center - (point - center);

        float margin = Mathf.Min(size.x, size.y) * 0.07f;
        bool inside = !behind && point.x > margin && point.x < size.x - margin && point.y > margin && point.y < size.y - margin;
        Vector2 direction = point - center;
        if (!inside)
        {
            if (direction.sqrMagnitude < 0.01f) direction = Vector2.down;
            // Tempel di tepi layar ke arah tujuan.
            Vector2 half = center - Vector2.one * margin;
            float scale = Mathf.Min(half.x / Mathf.Max(0.001f, Mathf.Abs(direction.x)), half.y / Mathf.Max(0.001f, Mathf.Abs(direction.y)));
            point = center + direction * scale;
        }

        RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, point, null, out Vector2 local);
        marker.anchoredPosition = local;
        markerArrow.gameObject.SetActive(!inside);
        if (!inside)
        {
            Vector2 dir = direction.normalized;
            markerArrow.anchoredPosition = dir * 38f;
            markerArrow.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f);
        }

        markerDistance.text = Mathf.RoundToInt(distance) + " m";
    }

    private static bool TogglePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.V)) return true;
#endif
        return false;
    }
}

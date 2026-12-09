using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// HUD saat menjelajah (village, Forest, dungeon), gaya Genshin:
/// - kiri atas: minimap bundar (kamera atas, ikut arah kamera) dengan penanda
///   quest NPC, simbol musuh, pintu keluar, api unggun, dan tujuan malam;
///   di bawahnya nama tempat dan hari/malam;
/// - kanan atas: tujuan cerita dan quest yang di-Track (jurnal J);
/// - kanan tengah: party (potret, Lv, HP);
/// - kanan bawah: petunjuk tombol.
/// Disembunyikan saat cutscene, dialog, menu, minigame, dan battle.
/// Dibuat otomatis tanpa objek di scene; gambar dari Resources/FieldHudTheme.
/// </summary>
[DefaultExecutionOrder(650)]
public sealed class FieldHUD : MonoBehaviour
{
    public static FieldHUD Instance { get; private set; }

    /// <summary>HUD field sedang tampil (GameHUD lalu tidak menulis tujuan dobel).</summary>
    public static bool Showing => Instance != null && Instance.visible;

    // Pengaturan minimap dan warna ada di aset Resources/FieldHudTheme (Inspector).
    private static FieldHudTheme fallbackTheme;
    private static FieldHudTheme Theme => FieldHudTheme.Current != null ? FieldHudTheme.Current : fallbackTheme != null ? fallbackTheme : fallbackTheme = ScriptableObject.CreateInstance<FieldHudTheme>();
    private static float MapRange => Theme.mapRange;
    private static float MapSize => Theme.mapSize;
    private static int MapTexture => Theme.mapTexture;
    private static float MapRenderInterval => 1f / Theme.mapRendersPerSecond;
    private float nextMapRender;

    private static Color Gold => Theme.gold;
    private static Color Parchment => Theme.parchment;
    private static Color Muted => Theme.muted;

    private Canvas canvas;
    private CanvasGroup group;
    private bool visible;
    private PlayerWalk walk;
    private float nextSearch;
    private float nextRefresh;

    private Camera mapCamera;
    private RenderTexture mapTarget;
    private RectTransform mapRoot;
    private RectTransform markerLayer;
    private RectTransform playerArrow;
    private RectTransform northMarker;
    private readonly List<Image> markerPool = new List<Image>();
    private RawImage mapView;
    private RectTransform roomLayer;
    private readonly List<(Image image, Bounds bounds)> rooms = new List<(Image, Bounds)>();
    private string roomsScene;
    private readonly List<(Vector3 position, Sprite sprite, Color color, float size, bool pinned)> markers =
        new List<(Vector3, Sprite, Color, float, bool)>();
    private bool fogBefore;

    private TMP_Text locationText;
    private TMP_Text dayText;
    private TMP_Text trackerTitle;
    private TMP_Text trackerMain;
    private TMP_Text trackerSide;
    private TMP_Text hintText;

    private sealed class PartyRow
    {
        public PartyMemberId id;
        public CanvasGroup group;
        public TMP_Text name;
        public TMP_Text level;
        public Image fill;
        public TMP_Text hp;
    }

    private readonly List<PartyRow> partyRows = new List<PartyRow>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (Instance != null) return;
        var go = new GameObject("FieldHUD");
        DontDestroyOnLoad(go);
        go.AddComponent<FieldHUD>();
    }

    private void Awake()
    {
        Instance = this;
        Build(transform, false);
        RenderPipelineManager.beginCameraRendering += BeginCamera;
        RenderPipelineManager.endCameraRendering += EndCamera;
    }

    private void OnDestroy()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCamera;
        RenderPipelineManager.endCameraRendering -= EndCamera;
        if (mapTarget != null) mapTarget.Release();
        if (Instance == this) Instance = null;
    }

    // Kamera minimap melihat dari atas: kabut scene dimatikan khusus kamera ini.
    private void BeginCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != mapCamera) return;
        fogBefore = RenderSettings.fog;
        RenderSettings.fog = false;
    }

    private void EndCamera(ScriptableRenderContext context, Camera camera)
    {
        if (camera != mapCamera) return;
        RenderSettings.fog = fogBefore;
    }

    // -------------------
    // Tampil / sembunyi
    // -------------------
    private void LateUpdate()
    {
        visible = ShouldShow();
        float target = visible ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, target, Time.unscaledDeltaTime * 6f);
        bool active = group.alpha > 0.01f;
        if (!active) return;

        RefreshRooms();
        UpdateMap();
        if (Time.unscaledTime >= nextRefresh)
        {
            nextRefresh = Time.unscaledTime + 0.25f;
            CollectMarkers();
            RefreshTexts();
            RefreshParty();
        }
    }

    private bool ShouldShow()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == "Mainmenu" || scene == "Battle") return false;
        if (Time.timeScale <= 0f || BattleState.battleStarting || EndingCredits.IsRolling) return false;
        if (StoryCutsceneDirector.IsAnyCutscenePlaying || FieldStrike.IsBlockedByGame()) return false;

        if ((walk == null || !walk.gameObject.activeInHierarchy) && Time.unscaledTime >= nextSearch)
        {
            nextSearch = Time.unscaledTime + 0.5f;
            walk = FindAnyObjectByType<PlayerWalk>();
        }

        return walk != null && walk.enabled && walk.gameObject.activeInHierarchy;
    }

    // -------------------
    // Minimap
    // -------------------
    private float ViewYaw()
    {
        Camera main = Camera.main;
        return main != null ? main.transform.eulerAngles.y : 0f;
    }

    private Vector3 PlayerPosition()
    {
        if (walk == null) return Vector3.zero;
        return walk.spriteRenderer != null ? walk.spriteRenderer.transform.position : walk.transform.position;
    }

    // Dungeon: denah ruangan dari FloorCollider (lebih jelas daripada kamera atas
    // di ruangan gelap). Village/Forest: gambar kamera atas.
    private void RefreshRooms()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (roomsScene == scene.path) return;
        roomsScene = scene.path;

        foreach (var room in rooms) if (room.image != null) Destroy(room.image.gameObject);
        rooms.Clear();

        FieldHudTheme theme = FieldHudTheme.Current;
        foreach (BoxCollider floor in FindObjectsByType<BoxCollider>(FindObjectsInactive.Exclude))
        {
            if (floor.name != "FloorCollider" || floor.gameObject.scene != scene) continue;
            Image image = NewImage("Room", roomLayer, null);
            image.color = new Color(0.62f, 0.66f, 0.74f, 0.55f);
            rooms.Add((image, floor.bounds));
        }

        bool schematic = rooms.Count >= 3;
        if (mapView != null) mapView.enabled = !schematic;
        roomLayer.gameObject.SetActive(schematic);
    }

    private void UpdateMap()
    {
        if (walk == null) return;
        float yaw = ViewYaw();
        Vector3 player = PlayerPosition();
        bool schematic = rooms.Count >= 3;
        // Kamera minimap dirender manual 12 kali per detik (bukan setiap frame) supaya
        // scene tidak digambar dua kali penuh tiap frame.
        if (mapCamera != null && !schematic && Time.unscaledTime >= nextMapRender)
        {
            nextMapRender = Time.unscaledTime + MapRenderInterval;
            mapCamera.transform.SetPositionAndRotation(player + Vector3.up * 60f, Quaternion.Euler(90f, yaw, 0f));
            mapCamera.Render();
        }

        float scale = MapSize * 0.5f / MapRange;
        Quaternion worldToMap = Quaternion.Euler(0f, -yaw, 0f);
        if (schematic)
        {
            foreach (var (image, bounds) in rooms)
            {
                Vector3 local = worldToMap * (bounds.center - player);
                image.rectTransform.anchoredPosition = new Vector2(local.x, local.z) * scale;
                image.rectTransform.sizeDelta = new Vector2(bounds.size.x, bounds.size.z) * scale;
                image.rectTransform.localEulerAngles = new Vector3(0f, 0f, yaw);
                // Ruangan di lantai lain (tangga) dibuat samar.
                float height = Mathf.Abs(bounds.max.y - player.y);
                image.color = new Color(0.62f, 0.66f, 0.74f, height < 2.5f ? 0.6f : 0.2f);
            }
        }

        Vector3 facing = walk.FacingWorld;
        float facingYaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
        playerArrow.localRotation = Quaternion.Euler(0f, 0f, -(facingYaw - yaw));

        float radius = MapSize * 0.5f;
        float north = -yaw * Mathf.Deg2Rad;
        northMarker.anchoredPosition = new Vector2(Mathf.Sin(north), Mathf.Cos(north)) * (radius + 6f);

        Quaternion toMap = Quaternion.Euler(0f, -yaw, 0f);
        int used = 0;
        foreach (var marker in markers)
        {
            Vector3 local = toMap * (marker.position - player);
            Vector2 point = new Vector2(local.x, local.z) / MapRange * radius;
            float limit = radius - marker.size * 0.5f - 4f;
            if (point.magnitude > limit)
            {
                if (!marker.pinned) continue;
                point = point.normalized * limit;
            }

            Image image = Marker(used++);
            image.sprite = marker.sprite;
            image.color = marker.color;
            image.rectTransform.sizeDelta = new Vector2(marker.size, marker.size);
            image.rectTransform.anchoredPosition = point;
        }

        for (int i = used; i < markerPool.Count; i++) markerPool[i].gameObject.SetActive(false);
    }

    private Image Marker(int index)
    {
        while (markerPool.Count <= index)
        {
            Image image = NewImage("Marker", markerLayer, null);
            image.preserveAspect = true;
            markerPool.Add(image);
        }

        Image marker = markerPool[index];
        marker.gameObject.SetActive(true);
        return marker;
    }

    private void CollectMarkers()
    {
        markers.Clear();
        FieldHudTheme theme = FieldHudTheme.Current;
        if (theme == null) return;
        Scene scene = SceneManager.GetActiveScene();

        foreach (RoamingEnemy enemy in FindObjectsByType<RoamingEnemy>(FindObjectsInactive.Exclude))
        {
            if (enemy.gameObject.scene != scene) continue;
            bool elite = enemy.levelBonus > 0;
            markers.Add((enemy.transform.position, elite ? theme.markerElite : theme.markerEnemy,
                elite ? new Color(1f, 0.5f, 0.4f) : Color.white, elite ? 20f : 13f, false));
        }

        foreach (TownNPC npc in FindObjectsByType<TownNPC>(FindObjectsInactive.Exclude))
        {
            if (npc.QuestReady) markers.Add((npc.transform.position, theme.markerReady, new Color(0.6f, 1f, 0.6f), 22f, true));
            else if (npc.QuestAvailable) markers.Add((npc.transform.position, theme.markerQuest, Gold, 22f, true));
        }

        foreach (ScenePortal portal in FindObjectsByType<ScenePortal>(FindObjectsInactive.Exclude))
            markers.Add((portal.transform.position, theme.markerExit, new Color(0.7f, 0.95f, 1f), 14f, false));
        foreach (ReturnToVillageInteraction exit in FindObjectsByType<ReturnToVillageInteraction>(FindObjectsInactive.Exclude))
            markers.Add((exit.transform.position, theme.markerExit, new Color(0.7f, 0.95f, 1f), 14f, false));
        foreach (PartyDepartureInteraction cart in FindObjectsByType<PartyDepartureInteraction>(FindObjectsInactive.Exclude))
            markers.Add((cart.transform.position, theme.markerExit, Gold, 16f, true));
        foreach (CampfireRestPoint fire in FindObjectsByType<CampfireRestPoint>(FindObjectsInactive.Exclude))
            markers.Add((fire.transform.position, theme.markerRest, new Color(1f, 0.7f, 0.35f), 14f, false));
        if (ExpeditionFlow.Phase == ExpeditionPhase.Exploring)
        {
            foreach (ExpeditionGoal goal in FindObjectsByType<ExpeditionGoal>(FindObjectsInactive.Exclude))
                markers.Add((goal.transform.position, theme.markerGoal, Gold, 24f, true));
        }

        // Tujuan Wayfinding (quest yang di-Track / Main Story), selalu di tepi peta bila jauh.
        if (Wayfinding.CurrentTarget is Vector3 wayfinding)
            markers.Add((wayfinding, theme.markerGoal, Gold, 24f, true));
    }

    // -------------------
    // Teks dan party
    // -------------------
    private void RefreshTexts()
    {
        string scene = SceneManager.GetActiveScene().name;
        locationText.text = LocationName(scene);
        if (hintText != null) hintText.text = HintLine();
        int stage = StoryProgressManager.CurrentStage;
        bool town = scene.StartsWith("Village", System.StringComparison.OrdinalIgnoreCase) && !scene.ToLowerInvariant().Contains("night");
        dayText.text = stage >= 7 ? "Epilogue" : town ? $"Day {QuestManager.CurrentDay}" : $"Night {Roman(QuestManager.CurrentDay)}";

        trackerTitle.text = stage >= 7 ? "EPILOGUE" : town ? $"DAY {QuestManager.CurrentDay}  ·  MAIN STORY" : $"NIGHT {Roman(QuestManager.CurrentDay)}  ·  MAIN STORY";
        string main = StoryObjective.Current;
        trackerMain.text = string.IsNullOrWhiteSpace(main) ? string.Empty : main;
        string side = QuestJournal.TrackedHudLine();
        trackerSide.text = side ?? string.Empty;
        trackerSide.gameObject.SetActive(!string.IsNullOrEmpty(side));
    }

    private void RefreshParty()
    {
        // Di desa party belum terbentuk: kartu party baru tampil saat Wren/Corin ikut berjalan.
        bool village = SceneManager.GetActiveScene().name.StartsWith("Village", System.StringComparison.OrdinalIgnoreCase);
        bool showParty = !village || (PartyTravelController.Instance != null && PartyTravelController.Instance.IsTravelling);
        foreach (PartyRow row in partyRows)
        {
            int max = Mathf.Max(1, PartyProgress.Stats(row.id).maxHp);
            int hp = Mathf.Clamp(PartyProgress.CurrentHp(row.id), 0, max);
            row.level.text = "Lv " + PartyProgress.Level(row.id);
            row.fill.fillAmount = (float)hp / max;
            row.fill.color = hp <= 0 ? new Color(0.4f, 0.4f, 0.4f) : Color.Lerp(new Color(0.95f, 0.35f, 0.3f), Color.white, Mathf.InverseLerp(0.15f, 0.5f, (float)hp / max));
            row.hp.text = hp <= 0 ? "Fallen" : $"{hp}/{max}";
            row.group.alpha = !showParty ? 0f : hp <= 0 ? 0.55f : 1f;
        }
    }

    public static string LocationName(string scene)
    {
        switch (scene)
        {
            case "Village Day": return "Windhaven Village";
            case "VIllage Night":
            case "Village Night": return "Windhaven Village";
            case "Forest": return "The Pass Road";
            case "Dungeon 1.1":
            case "Dungeon 1.2": return "The Vault · Receiving Room";
            case "Dungeon 2.1": return "The Vault · Shelf Junction";
            case "Dungeon 3.1": return "The Vault · Wet Hall";
            case "Dungeon 4.1": return "The Vault · Windhaven Stacks";
            case "Dungeon 5.1": return "The Vault · The Far End";
            default: return scene;
        }
    }

    private static string Roman(int value)
    {
        string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII" };
        return value >= 1 && value <= numerals.Length ? numerals[value - 1] : value.ToString();
    }

    // -------------------
    // Pembuatan UI (juga dipakai pratinjau editor)
    // -------------------
    public void Build(Transform parent, bool preview)
    {
        var canvasObject = new GameObject("FieldHudCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasObject.transform.SetParent(parent, false);
        canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 120;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasObject.GetComponent<CanvasGroup>();
        group.alpha = preview ? 1f : 0f;
        group.blocksRaycasts = false;
        group.interactable = false;

        FieldHudTheme theme = FieldHudTheme.Current;
        RectTransform root = (RectTransform)canvasObject.transform;

        BuildMinimap(root, theme, preview);
        BuildTracker(root);
        BuildParty(root, theme);
        BuildHints(root);
    }

    public Canvas HudCanvas => canvas;
    public RectTransform MapRoot => mapRoot;

    private void BuildMinimap(RectTransform root, FieldHudTheme theme, bool preview)
    {
        mapRoot = Rect("Minimap", root, new Vector2(0f, 1f), new Vector2(46f + MapSize * 0.5f, -40f - MapSize * 0.5f), new Vector2(MapSize, MapSize));

        Image back = NewImage("Back", mapRoot, theme != null ? theme.circleMask : null);
        Stretch(back.rectTransform, -6f);
        back.color = new Color(0.03f, 0.04f, 0.06f, 0.85f);

        Image mask = NewImage("Mask", mapRoot, theme != null ? theme.circleMask : null);
        Stretch(mask.rectTransform, 0f);
        mask.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        mapView = new GameObject("MapView", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        RawImage view = mapView;
        view.transform.SetParent(mask.transform, false);
        Stretch(view.rectTransform, 0f);
        view.raycastTarget = false;
        view.color = new Color(0.92f, 0.92f, 0.92f, 1f);

        if (!preview)
        {
            mapTarget = new RenderTexture(MapTexture, MapTexture, 16, RenderTextureFormat.ARGB32) { name = "FieldMinimap" };
            var cameraObject = new GameObject("FieldMinimapCamera");
            cameraObject.transform.SetParent(transform, false);
            mapCamera = cameraObject.AddComponent<Camera>();
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = MapRange;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(0.05f, 0.06f, 0.08f, 1f);
            mapCamera.cullingMask = ~(1 << 5);
            mapCamera.nearClipPlane = 0.3f;
            mapCamera.farClipPlane = 140f;
            mapCamera.depth = -20f;
            mapCamera.useOcclusionCulling = false;
            mapCamera.allowMSAA = false;
            mapCamera.allowHDR = false;
            mapCamera.targetTexture = mapTarget;
            mapCamera.enabled = false;
            UniversalAdditionalCameraData data = mapCamera.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = false;
            data.renderShadows = false;
            data.requiresDepthTexture = false;
            data.requiresColorTexture = false;
            view.texture = mapTarget;
        }

        roomLayer = Rect("Rooms", mask.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));
        roomLayer.gameObject.SetActive(false);
        markerLayer = Rect("Markers", mask.rectTransform, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(MapSize, MapSize));

        Image vignette = NewImage("Vignette", mapRoot, theme != null ? theme.ringThin : null);
        Stretch(vignette.rectTransform, 2f);
        vignette.color = new Color(0f, 0f, 0f, 0.55f);

        Image ring = NewImage("Ring", mapRoot, theme != null ? theme.ringGold : null);
        Stretch(ring.rectTransform, -16f);

        playerArrow = NewImage("Player", mapRoot, theme != null ? theme.playerArrow : null).rectTransform;
        playerArrow.sizeDelta = new Vector2(26f, 26f);
        playerArrow.GetComponent<Image>().color = Gold;

        Image north = NewImage("North", mapRoot, theme != null ? theme.northMarker : null);
        northMarker = north.rectTransform;
        northMarker.sizeDelta = new Vector2(28f, 28f);
        TMP_Text n = Text("N", northMarker, "N", 18f, Parchment, TextAlignmentOptions.Center);
        Stretch(n.rectTransform, 0f);
        n.fontStyle = FontStyles.Bold;
        northMarker.anchoredPosition = new Vector2(0f, MapSize * 0.5f + 6f);

        locationText = Text("LocationTitle", root, "Windhaven Village", 25f, Parchment, TextAlignmentOptions.TopLeft);
        PlaceCorner(locationText.rectTransform, new Vector2(0f, 1f), new Vector2(40f, -40f - MapSize - 24f), new Vector2(640f, 34f));
        dayText = Text("Day", root, "Day 1", 20f, Muted, TextAlignmentOptions.TopLeft);
        PlaceCorner(dayText.rectTransform, new Vector2(0f, 1f), new Vector2(42f, -40f - MapSize - 58f), new Vector2(640f, 28f));
    }

    private void BuildTracker(RectTransform root)
    {
        // Bayangan sudut lembut di belakang tujuan: teks tetap terbaca di atas dinding terang.
        Image shade = NewImage("TrackerShade", root, CornerShade());
        PlaceCorner(shade.rectTransform, new Vector2(1f, 1f), Vector2.zero, new Vector2(1040f, 280f));
        shade.color = new Color(0.02f, 0.02f, 0.03f, 0.66f);

        trackerTitle = Text("TrackerHeader", root, "NIGHT I  ·  MAIN STORY", 17f, Gold, TextAlignmentOptions.TopRight);
        PlaceCorner(trackerTitle.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -40f), new Vector2(520f, 24f));
        trackerTitle.characterSpacing = 4f;

        trackerMain = Text("TrackerMain", root, string.Empty, 24f, Parchment, TextAlignmentOptions.TopRight);
        PlaceCorner(trackerMain.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -70f), new Vector2(520f, 66f));
        trackerMain.textWrappingMode = TextWrappingModes.Normal;

        trackerSide = Text("TrackerSide", root, string.Empty, 19f, Muted, TextAlignmentOptions.TopRight);
        PlaceCorner(trackerSide.rectTransform, new Vector2(1f, 1f), new Vector2(-40f, -140f), new Vector2(520f, 56f));
        trackerSide.textWrappingMode = TextWrappingModes.Normal;
    }

    private void BuildParty(RectTransform root, FieldHudTheme theme)
    {
        string[] names = { "Ivo", "Wren", "Corin" };
        for (int i = 0; i < 3; i++)
        {
            var row = new PartyRow { id = (PartyMemberId)i };
            RectTransform rect = Rect("Party_" + names[i], root, new Vector2(1f, 0.5f), new Vector2(-170f, 110f - i * 104f), new Vector2(300f, 92f));
            row.group = rect.gameObject.AddComponent<CanvasGroup>();

            // Potret: kepala sprite karakter dalam lingkaran bercincin emas.
            RectTransform portrait = Rect("Portrait", rect, new Vector2(1f, 0.5f), new Vector2(-46f, 0f), new Vector2(76f, 76f));
            Image disc = NewImage("Back", portrait, theme != null ? theme.circleMask : null);
            Stretch(disc.rectTransform, 0f);
            disc.color = new Color(0.08f, 0.09f, 0.13f, 0.9f);
            disc.gameObject.AddComponent<Mask>().showMaskGraphic = true;
            Sprite face = theme != null && theme.portraits != null && i < theme.portraits.Length ? theme.portraits[i] : null;
            Image figure = NewImage("Figure", disc.rectTransform, face);
            figure.preserveAspect = true;
            figure.rectTransform.anchorMin = figure.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            figure.rectTransform.pivot = new Vector2(0.5f, 1f);
            figure.rectTransform.sizeDelta = new Vector2(150f, 170f);
            figure.rectTransform.anchoredPosition = new Vector2(0f, 8f);
            Image ring = NewImage("Ring", portrait, theme != null ? theme.ringGold : null);
            Stretch(ring.rectTransform, -7f);

            row.name = Text("Name", rect, names[i], 24f, Parchment, TextAlignmentOptions.BottomRight);
            Place(row.name.rectTransform, new Vector2(1f, 0.5f), new Vector2(-196f, 14f), new Vector2(170f, 30f));
            row.level = Text("Level", rect, "Lv 1", 18f, Gold, TextAlignmentOptions.BottomLeft);
            Place(row.level.rectTransform, new Vector2(1f, 0.5f), new Vector2(-312f, 14f), new Vector2(70f, 26f));

            RectTransform bar = Rect("HP", rect, new Vector2(1f, 0.5f), new Vector2(-196f, -12f), new Vector2(190f, 14f));
            Image back = NewImage("Back", bar, theme != null ? theme.barBack : null);
            Stretch(back.rectTransform, 0f);
            back.color = theme != null && theme.barBack != null ? Color.white : new Color(0f, 0f, 0f, 0.6f);
            row.fill = NewImage("Fill", bar, theme != null ? theme.barHealth : null);
            Stretch(row.fill.rectTransform, 0f);
            row.fill.type = Image.Type.Filled;
            row.fill.fillMethod = Image.FillMethod.Horizontal;
            row.fill.fillOrigin = 0;
            if (theme == null || theme.barHealth == null) row.fill.color = new Color(0.85f, 0.3f, 0.25f);
            row.hp = Text("HPText", rect, "0/0", 16f, Muted, TextAlignmentOptions.TopRight);
            Place(row.hp.rectTransform, new Vector2(1f, 0.5f), new Vector2(-196f, -38f), new Vector2(190f, 22f));
            partyRows.Add(row);
        }
    }

    private void BuildHints(RectTransform root)
    {
        // Pita gelap tipis di belakang petunjuk supaya terbaca di atas lantai terang.
        Image band = NewImage("HintBand", root, FieldHudTheme.Current != null ? FieldHudTheme.Current.barBack : null);
        PlaceCorner(band.rectTransform, new Vector2(1f, 0f), new Vector2(-20f, 22f), new Vector2(900f, 42f));
        band.color = new Color(0f, 0f, 0f, 0.45f);

        hintText = Text("Hints", root, HintLine(), 20f, Parchment, TextAlignmentOptions.BottomRight);
        PlaceCorner(hintText.rectTransform, new Vector2(1f, 0f), new Vector2(-40f, 30f), new Vector2(1100f, 30f));
        hintText.richText = true;
    }

    private static string HintLine()
    {
        var text = new StringBuilder();
        void Key(string key, string action) => text.Append($"<color=#F2D48A>[{key}]</color> {action}      ");
        if (FieldStrike.AllowedHere) Key("LMB", "Attack");
        Key("F", "Interact");
        Key("J", "Journal");
        Key("V", "Wayfinding");
        Key("Tab", "Bag");
        Key("Alt", "Cursor");
        Key("Esc", "Menu");
        return text.ToString().TrimEnd();
    }

    // -------------------
    // Utilitas
    // -------------------
    private static RectTransform Rect(string name, Transform parent, Vector2 anchor, Vector2 position, Vector2 size)
    {
        var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return rect;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    // Pivot di sudut yang sama dengan anchor (teks rata kiri/kanan tidak terpotong).
    private static void PlaceCorner(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = anchor;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect, float inset)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = new Vector2(inset, inset);
        rect.offsetMax = new Vector2(-inset, -inset);
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.raycastTarget = false;
        if (sprite == null) image.color = new Color(1f, 1f, 1f, 0.25f);
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        MedievalUITheme.StyleText(text);
        // Garis tepi tipis supaya terbaca di atas dunia yang terang maupun gelap.
        text.outlineWidth = 0.26f;
        text.outlineColor = new Color32(10, 8, 12, 230);
        return text;
    }

    private static Sprite cornerShade;

    // Gradasi: pekat di sudut kanan atas, memudar ke kiri dan ke bawah.
    private static Sprite CornerShade()
    {
        if (cornerShade != null) return cornerShade;
        const int w = 128, h = 64;
        var texture = new Texture2D(w, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                // Pekat di seluruh area teks (kanan ~58%, atas ~55%), memudar di tepi kiri dan bawah.
                float across = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x / (w - 1f) / 0.42f));
                float down = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(y / (h - 1f) / 0.45f));
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, across * down));
            }
        }

        texture.Apply();
        cornerShade = Sprite.Create(texture, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f));
        cornerShade.hideFlags = HideFlags.DontSave;
        return cornerShade;
    }
}

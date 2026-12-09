using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// Jurnal quest (tombol J), seperti menu quest Genshin/HSR:
/// - Main Story: satu entri per malam. Isinya objektif sekarang dan ringkasan
///   adegan yang sudah dilihat (tanpa spoiler adegan berikutnya).
/// - Side Quests: quest aktif, siap dilaporkan, dan yang tersedia hari ini.
/// - Completed: quest sampingan yang sudah selesai.
/// Detail kanan ditulis dengan tinta di halaman kertas (seperti jurnal
/// Octopath), memuat pemberi quest, objektif dan progres, kutipan, serta
/// hadiah (item, Lantern Charm, EXP, Lamp Oil); pita merah = quest di-Track. Quest yang di-Track tampil
/// di kiri atas layar (GameHUD). Dibuat lewat kode, aktif di semua scene
/// kecuali Mainmenu dan Battle.
/// </summary>
public sealed class QuestJournal : MonoBehaviour
{
    public const string MainStoryId = "__main";
    /// <summary>Tidak ada quest yang di-Track (bawaan): Wayfinding tidak tampil.</summary>
    public const string NoneId = "__none";
    private const string TrackedKey = "Journal_TrackedQuest";
    private const string MainMenuScene = "Mainmenu";

    public static bool IsOpen { get; private set; }

    private static int closedFrame = -1;
    private static QuestJournal instance;

    // Esc yang menutup jurnal tidak boleh sekaligus membuka menu Pause.
    public static bool BlocksPause => IsOpen || closedFrame == Time.frameCount;

    private enum Tab { Main, Side, Completed }

    private sealed class Entry
    {
        public string id;
        public string title;
        public string subtitle;
        public string state;
        public Color stateColor;
        public int night;
        public TownQuest quest;
        public TownNPCEntry giver;
    }

    private static readonly Color Gold = new Color32(236, 210, 150, 255);
    private static readonly Color Muted = new Color32(181, 172, 152, 255);
    private static readonly Color Green = new Color32(159, 217, 154, 255);
    private static readonly Color Blue = new Color32(150, 186, 230, 255);

    // Tinta di halaman kertas (Resources/UI/Journal_Page, fantasygui bg_01).
    private static readonly Color Ink = new Color32(58, 38, 22, 255);
    private static readonly Color InkBody = new Color32(72, 54, 36, 255);
    private static readonly Color InkFaded = new Color32(120, 98, 72, 255);
    private static readonly Color InkRed = new Color32(132, 44, 30, 255);
    private const string InkBullet = "#842C1E", InkDone = "#3E6E34", InkGrey = "#8A7A64", InkNew = "#2C4E7A", InkSoft = "#6A5640";

    private GameObject root;
    private readonly List<Button> tabButtons = new List<Button>();
    private RectTransform listContent;
    private RectTransform detailContent;
    private ScrollRect detailScroll;
    private Button trackButton;
    private TMP_Text trackLabel;
    private TMP_Text emptyText;
    private GameObject seal;
    private Tab tab = Tab.Main;
    private Entry selected;
    private float previousTimeScale = 1f;
    private CutsceneLog log;

    // -------------------
    // Quest yang dilacak (tampil di HUD)
    // -------------------
    public static string TrackedQuestId
    {
        get => PlayerPrefs.GetString(TrackedKey, NoneId);
        set
        {
            PlayerPrefs.SetString(TrackedKey, string.IsNullOrEmpty(value) ? NoneId : value);
            PlayerPrefs.Save();
        }
    }

    public static bool IsTracking => TrackedQuestId != NoneId;

    /// <summary>Baris HUD untuk quest sampingan yang dilacak (kosong bila Main Story).</summary>
    public static string TrackedHudLine()
    {
        string id = TrackedQuestId;
        if (id == MainStoryId || id == NoneId || QuestManager.Catalog == null) return string.Empty;

        TownQuest quest = QuestManager.Catalog.FindQuest(id, out TownNPCEntry giver);
        if (quest == null) return string.Empty;

        TownQuestState state = QuestManager.GetState(id);
        if (state == TownQuestState.Completed || state == TownQuestState.NotStarted) return string.Empty;

        string objective = state == TownQuestState.ReadyToTurnIn
            ? "Return to " + (giver != null ? giver.name : "the quest giver")
            : quest.objective + Progress(quest);
        return $"<color=#ECD296>{quest.title}</color>  ·  {objective}";
    }

    private static string Progress(TownQuest quest)
    {
        if (quest == null || quest.count <= 1) return string.Empty;
        return $" ({Mathf.Min(QuestManager.GetProgress(quest.id), quest.count)}/{quest.count})";
    }

    // -------------------
    // Siklus hidup
    // -------------------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var host = new GameObject("QuestJournal");
        DontDestroyOnLoad(host);
        instance = host.AddComponent<QuestJournal>();
    }

    private void Awake()
    {
        Build();
        root.SetActive(false);
        SceneManager.sceneLoaded += OnSceneLoaded;
        QuestManager.QuestChanged += OnQuestChanged;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        QuestManager.QuestChanged -= OnQuestChanged;
        if (instance == this) instance = null;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (IsOpen) Close();
    }

    /// <summary>Tutup jurnal bila sedang terbuka (mis. sebelum battle dimulai).</summary>
    public static void CloseIfOpen()
    {
        if (IsOpen && instance != null) instance.Close();
    }

    // Quest tidak lagi dilacak otomatis: pemain memilih sendiri lewat Track (Wayfinding
    // hanya tampil untuk quest yang di-Track). Quest yang selesai dilepas dari pelacakan.
    private static void OnQuestChanged(string questId)
    {
        if (QuestManager.GetState(questId) == TownQuestState.Completed && TrackedQuestId == questId) TrackedQuestId = NoneId;

        if (IsOpen && instance != null) instance.ShowTab(instance.tab, keepSelection: true);
    }

    private void Update()
    {
        if (IsOpen)
        {
            if (ClosePressed()) Close();
            return;
        }

        if (OpenPressed() && CanOpen()) Open();
    }

    private static bool CanOpen()
    {
        string scene = SceneManager.GetActiveScene().name;
        if (scene == MainMenuScene || BattleManager.instance != null) return false;
        if (PauseMenu.IsOpen || StoryCutsceneDirector.IsAnyCutscenePlaying) return false;
        if (NPCDialogueInteractable.ActiveConversation != null || TownNPC.ActiveConversation != null) return false;
        if (ProgressiveNPCDialogue.ActiveConversation != null || PartyDepartureInteraction.Active != null) return false;
        if (ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen) return false;

        if (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen)
            InventoryUIController.Instance.SetInventoryOpen(false);

        PlayerWalk walk = FindAnyObjectByType<PlayerWalk>();
        return walk == null || walk.enabled;
    }

    private void Open()
    {
        EnsureEventSystem();
        IsOpen = true;
        previousTimeScale = Time.timeScale > 0.06f ? Time.timeScale : 1f;
        Time.timeScale = 0f;
        root.SetActive(true);
        AudioDirector.PlayUi("journal_open");

        // Buka di tab quest yang dilacak.
        string tracked = TrackedQuestId;
        bool side = tracked != MainStoryId && tracked != NoneId && QuestManager.GetState(tracked) != TownQuestState.Completed;
        ShowTab(side ? Tab.Side : Tab.Main);
    }

    private void Close()
    {
        IsOpen = false;
        closedFrame = Time.frameCount;
        root.SetActive(false);
        Time.timeScale = previousTimeScale;
        AudioDirector.PlayUi("journal_close");
    }

    private static bool OpenPressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.jKey.wasPressedThisFrame) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.J)) return true;
#endif
        return false;
    }

    private static bool ClosePressed()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && (Keyboard.current.jKey.wasPressedThisFrame || Keyboard.current.escapeKey.wasPressedThisFrame)) return true;
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.J) || Input.GetKeyDown(KeyCode.Escape)) return true;
#endif
        return false;
    }

    // -------------------
    // Isi
    // -------------------
    private void ShowTab(Tab next, bool keepSelection = false)
    {
        if (next != tab && !keepSelection) AudioDirector.PlayUi("journal_tab");
        tab = next;
        for (int i = 0; i < tabButtons.Count; i++) Highlight(tabButtons[i], i == (int)tab);

        List<Entry> entries = tab == Tab.Main ? MainEntries() : tab == Tab.Side ? SideEntries(false) : SideEntries(true);
        Clear(listContent);

        Entry keep = null;
        foreach (Entry entry in entries)
        {
            BuildRow(entry);
            if (keepSelection && selected != null && entry.id == selected.id) keep = entry;
        }

        emptyText.gameObject.SetActive(entries.Count == 0);
        emptyText.text = tab == Tab.Completed
            ? "No side quests completed yet."
            : "No side quests yet. Check the Job Board or talk to the villagers.";

        Select(keep ?? (entries.Count > 0 ? PreferTracked(entries) : null));
    }

    private static Entry PreferTracked(List<Entry> entries)
    {
        string tracked = TrackedQuestId;
        foreach (Entry entry in entries)
        {
            if (entry.id == tracked) return entry;
        }

        return entries[0];
    }

    private List<Entry> MainEntries()
    {
        var entries = new List<Entry>();
        int current = QuestManager.CurrentDay;
        for (int night = current; night >= 1; night--)
        {
            entries.Add(new Entry
            {
                id = night == current ? MainStoryId : "night_" + night,
                night = night,
                title = "Night " + Roman(night),
                subtitle = night == current ? CurrentObjective() : "Done",
                state = night == current ? "Now" : "Done",
                stateColor = night == current ? Gold : Muted
            });
        }

        return entries;
    }

    private static List<Entry> SideEntries(bool completed)
    {
        var entries = new List<Entry>();
        TownNPCCatalog catalog = QuestManager.Catalog;
        if (catalog?.npcs == null) return entries;

        int day = QuestManager.CurrentDay;
        var available = new List<Entry>();
        foreach (TownNPCEntry npc in catalog.npcs)
        {
            if (npc?.quests == null) continue;
            foreach (TownQuest quest in npc.quests)
            {
                if (quest == null || string.IsNullOrEmpty(quest.id)) continue;
                TownQuestState state = QuestManager.GetState(quest.id);
                var entry = new Entry { id = quest.id, title = quest.title, quest = quest, giver = npc };

                if (completed)
                {
                    if (state != TownQuestState.Completed) continue;
                    entry.subtitle = npc.name;
                    entry.state = "Done";
                    entry.stateColor = Muted;
                    entries.Add(entry);
                    continue;
                }

                switch (state)
                {
                    case TownQuestState.Active:
                        entry.subtitle = quest.objective + Progress(quest);
                        entry.state = "Active";
                        entry.stateColor = Gold;
                        entries.Add(entry);
                        break;
                    case TownQuestState.ReadyToTurnIn:
                        entry.subtitle = "Return to " + npc.name;
                        entry.state = "Report";
                        entry.stateColor = Green;
                        entries.Add(entry);
                        break;
                    case TownQuestState.NotStarted when quest.day <= day:
                        entry.subtitle = "Talk to " + npc.name;
                        entry.state = "New";
                        entry.stateColor = Blue;
                        available.Add(entry);
                        break;
                }
            }
        }

        entries.AddRange(available);
        return entries;
    }

    private static string CurrentObjective()
    {
        string objective = StoryObjective.Current;
        if (!string.IsNullOrWhiteSpace(objective)) return objective;
        return QuestManager.CurrentDay >= 7
            ? "Enjoy the last festival night in the village."
            : "Explore the village and help the villagers. When ready, meet Wren and Corin to set out for the pass.";
    }

    private void Select(Entry entry)
    {
        selected = entry;
        foreach (Transform row in listContent)
        {
            var button = row.GetComponent<Button>();
            if (button != null) Highlight(button, entry != null && row.name == "Row_" + entry.id);
        }

        Clear(detailContent);
        seal.SetActive(entry != null && TrackedQuestId == entry.id);
        trackButton.gameObject.SetActive(entry != null && (entry.id == MainStoryId || entry.quest != null && QuestManager.GetState(entry.id) != TownQuestState.Completed));
        if (entry == null) return;

        if (entry.quest != null) BuildQuestDetail(entry);
        else BuildNightDetail(entry);

        RefreshTrackButton();
        detailScroll.verticalNormalizedPosition = 1f;
    }

    private void BuildQuestDetail(Entry entry)
    {
        TownQuest quest = entry.quest;
        TownQuestState state = QuestManager.GetState(quest.id);

        DetailText("Category", $"SIDE QUEST  ·  DAY {quest.day}" + (TrackedQuestId == quest.id ? "  ·  TRACKED" : string.Empty), 20, InkRed);
        DetailText("DetailTitle", quest.title, 46, Ink);
        if (entry.giver != null)
            DetailText("Giver", "From " + entry.giver.name + (string.IsNullOrWhiteSpace(entry.giver.role) ? string.Empty : "  ·  " + entry.giver.role), 22, InkFaded);
        Divider();

        DetailText("ObjectiveHeader", "Objective", 26, InkRed);
        bool done = state == TownQuestState.ReadyToTurnIn || state == TownQuestState.Completed;
        string objective = done
            ? $"<color={InkDone}>•</color>  <s><color={InkGrey}>{quest.objective}{Progress(quest)}</color></s>"
            : $"<color={InkBullet}>•</color>  {quest.objective}{Progress(quest)}";
        DetailText("Objective", objective, 25, InkBody);
        // Petunjuk tempat/cara menyelesaikan quest (JSON "hint").
        if (!done && !string.IsNullOrWhiteSpace(quest.hint))
            DetailText("Hint", $"<color={InkBullet}>•</color>  <i>Hint: {quest.hint}</i>", 22, InkFaded);
        if (state == TownQuestState.ReadyToTurnIn)
            DetailText("Report", $"<color={InkBullet}>•</color>  Return to {entry.giver?.name} to report.", 25, InkBody);
        if (state == TownQuestState.NotStarted)
            DetailText("Accept", $"<color={InkNew}>•</color>  Talk to {entry.giver?.name} to accept this quest.", 25, InkBody);

        if (quest.offer != null && quest.offer.Length > 0 && !string.IsNullOrWhiteSpace(quest.offer[0]))
            DetailText("Quote", $"<i>“{quest.offer[0]}”</i>", 22, InkFaded);

        Divider();
        DetailText("RewardHeader", "Rewards", 26, InkRed);
        BuildRewards(quest);
    }

    private void BuildRewards(TownQuest quest)
    {
        TownQuestReward reward = quest.reward;
        int count = 0;

        if (reward != null && !string.IsNullOrWhiteSpace(reward.itemId))
        {
            InventoryItemData item = InventoryManager.Instance != null ? InventoryManager.Instance.FindItemData(reward.itemId) : null;
            string itemName = item != null ? item.itemName : System.Text.RegularExpressions.Regex.Replace(reward.itemId, "(?<=[a-z])(?=[A-Z])", " ");
            RewardLine(item != null ? item.icon : null, itemName + (reward.itemAmount > 1 ? $"  ×{reward.itemAmount}" : string.Empty));
            count++;
        }

        foreach (LanternCharm charm in LanternCharmCatalog.All)
        {
            if (charm.questId != quest.id) continue;
            RewardLine(Resources.Load<Sprite>("CharmIcons/Charm_" + charm.id), $"Lantern Charm: {charm.name}  <color={InkGrey}>({charm.frame} Frame · {charm.power})</color>");
            count++;
        }

        if (reward != null && reward.exp > 0)
        {
            string who = string.IsNullOrWhiteSpace(reward.expTo) ? "party" : reward.expTo == "All" ? "everyone" : reward.expTo;
            RewardLine(MedievalUITheme.Resolve("icon_star"), $"+{reward.exp} EXP  <color={InkGrey}>for {who}</color>");
            count++;
        }

        if (reward != null && reward.oil > 0)
        {
            RewardLine(MedievalUITheme.Resolve("icon_brighten"), $"Lamp Oil  ×{reward.oil}");
            count++;
        }

        if (count == 0) DetailText("NoReward", "No item rewards.", 22, InkFaded);
    }

    private void BuildNightDetail(Entry entry)
    {
        bool current = entry.id == MainStoryId;
        DetailText("Category", "MAIN STORY" + (current && TrackedQuestId == MainStoryId ? "  ·  TRACKED" : string.Empty), 20, InkRed);
        DetailText("DetailTitle", entry.title, 46, Ink);
        DetailText("Giver", current ? "Tonight" : "A past night", 22, InkFaded);
        Divider();

        if (current)
        {
            DetailText("ObjectiveHeader", "Objective", 26, InkRed);
            DetailText("Objective", $"<color={InkBullet}>•</color>  {CurrentObjective()}", 25, InkBody);
            Divider();
        }

        DetailText("StoryHeader", "Story So Far", 26, InkRed);
        var seen = new List<string>();
        foreach (CutsceneLog.Scene scene in Log().cutscenes)
        {
            if (scene == null || NightOf(scene.night) != entry.night) continue;
            if (PlayerPrefs.GetInt("CompletedStoryCutscene_" + scene.id, 0) != 1) continue;
            seen.Add($"<color={InkBullet}>•</color>  <b>{scene.title}</b>\n<size=88%><color={InkSoft}>{scene.summary}</color></size>");
        }

        DetailText("Story", seen.Count > 0 ? string.Join("\n\n", seen) : $"<color={InkGrey}>Nothing recorded tonight yet.</color>", 23, InkBody);
    }

    private CutsceneLog Log()
    {
        if (log != null) return log;
        TextAsset source = Resources.Load<TextAsset>("Story/NoctisAlba_CutsceneLog");
        log = source != null ? JsonUtility.FromJson<CutsceneLog>(source.text) : null;
        log ??= new CutsceneLog { cutscenes = Array.Empty<CutsceneLog.Scene>() };
        return log;
    }

    private static int NightOf(string label)
    {
        string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII" };
        string roman = (label ?? string.Empty).Replace("Malam", string.Empty).Trim();
        return Array.IndexOf(numerals, roman) + 1;
    }

    private static string Roman(int night)
    {
        string[] numerals = { "I", "II", "III", "IV", "V", "VI", "VII" };
        return numerals[Mathf.Clamp(night, 1, numerals.Length) - 1];
    }

    private void ToggleTrack()
    {
        if (selected == null) return;
        TrackedQuestId = TrackedQuestId == selected.id ? NoneId : selected.id;
        ShowTab(tab, keepSelection: true);
    }

    private void RefreshTrackButton()
    {
        bool tracked = selected != null && TrackedQuestId == selected.id;
        trackLabel.text = tracked ? "Untrack" : "Track";
    }

    [Serializable]
    private sealed class CutsceneLog
    {
        [Serializable]
        public sealed class Scene
        {
            public string id;
            public string title;
            public string night;
            public string summary;
        }

        public Scene[] cutscenes;
    }

    // -------------------
    // Pembuatan UI
    // -------------------
    private void Build()
    {
        var canvasObject = new GameObject("JournalCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 450;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        root = canvasObject;
        RectTransform canvasRect = (RectTransform)canvasObject.transform;

        Image backdrop = NewImage("Backdrop", canvasRect, null);
        Stretch(backdrop.rectTransform);
        backdrop.color = new Color(0.02f, 0.02f, 0.05f, 0.82f);

        TMP_Text title = NewText("JournalTitle", canvasRect, "Journal", 54, MedievalUITheme.Parchment, TextAlignmentOptions.Left);
        Place(title.rectTransform, new Vector2(84f, -40f), new Vector2(420f, 72f));

        string[] labels = { "Main Story", "Side Quests", "Completed" };
        for (int i = 0; i < labels.Length; i++)
        {
            Tab target = (Tab)i;
            Button tabButton = NewButton(canvasRect, labels[i], new Vector2(520f + i * 250f, -48f), new Vector2(236f, 58f), () => ShowTab(target), 26, out _);
            tabButtons.Add(tabButton);
        }

        TMP_Text hint = NewText("Hint", canvasRect, "<color=#ECD296>J</color> / <color=#ECD296>Esc</color>  Close", 22, Muted, TextAlignmentOptions.Right);
        Place(hint.rectTransform, new Vector2(1440f, -56f), new Vector2(400f, 40f));

        // Daftar quest (kiri).
        Image listPanel = NewImage("ListPanel", canvasRect, MedievalUITheme.Resolve("ui_panel"));
        Place(listPanel.rectTransform, new Vector2(80f, -140f), new Vector2(620f, 860f));
        listContent = NewScroll(listPanel.rectTransform, new Vector4(16f, 16f, 16f, 16f), 10f, out _);
        emptyText = NewText("Empty", listPanel.rectTransform, string.Empty, 22, Muted, TextAlignmentOptions.Center);
        Place(emptyText.rectTransform, new Vector2(40f, -60f), new Vector2(540f, 140f));

        // Detail (kanan): halaman kertas dengan bayangan, pita penanda merah bila di-Track.
        Image pageShadow = NewImage("PageShadow", canvasRect, null);
        Place(pageShadow.rectTransform, new Vector2(742f, -154f), new Vector2(1104f, 856f));
        pageShadow.color = new Color(0f, 0f, 0f, 0.45f);
        Sprite paper = Resources.Load<Sprite>("UI/Journal_Page");
        Image detailPanel = NewImage("DetailPanel", canvasRect, paper != null ? paper : MedievalUITheme.Resolve("ui_panel"));
        if (paper != null)
        {
            // 9-slice (border 60): tepi sobek kertas tetap, tengahnya membentang.
            detailPanel.type = paper.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            detailPanel.pixelsPerUnitMultiplier = 1f;
        }
        Place(detailPanel.rectTransform, new Vector2(730f, -140f), new Vector2(1110f, 860f));
        detailContent = NewScroll(detailPanel.rectTransform, new Vector4(64f, 52f, 64f, 116f), 14f, out detailScroll);

        Image sealImage = NewImage("TrackedRibbon", detailPanel.rectTransform, Resources.Load<Sprite>("UI/Journal_Ribbon"));
        Place(sealImage.rectTransform, new Vector2(964f, 14f), new Vector2(92f, 100f));
        sealImage.type = Image.Type.Simple;
        sealImage.preserveAspect = true;
        sealImage.raycastTarget = false;
        seal = sealImage.gameObject;
        seal.SetActive(false);

        trackButton = NewButton(detailPanel.rectTransform, "Track", new Vector2(790f, -770f), new Vector2(260f, 60f), ToggleTrack, 26, out trackLabel);
        TMP_Text trackHint = NewText("TrackHint", detailPanel.rectTransform, "Track it to follow a golden trail there. V hides the trail.", 20, InkFaded, TextAlignmentOptions.Left);
        Place(trackHint.rectTransform, new Vector2(64f, -782f), new Vector2(700f, 40f));

    }

    // Hapus isi daftar/detail (aman juga saat dirender di editor).
    private static void Clear(Transform parent)
    {
        var children = new List<GameObject>();
        foreach (Transform child in parent) children.Add(child.gameObject);
        foreach (GameObject child in children)
        {
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }
    }

    private RectTransform NewScroll(RectTransform panel, Vector4 inset, float spacing, out ScrollRect scroll)
    {
        var viewportObject = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        var viewport = (RectTransform)viewportObject.transform;
        viewport.SetParent(panel, false);
        viewport.anchorMin = Vector2.zero;
        viewport.anchorMax = Vector2.one;
        viewport.offsetMin = new Vector2(inset.x, inset.w);
        viewport.offsetMax = new Vector2(-inset.z, -inset.y);

        var contentObject = new GameObject("Content", typeof(RectTransform));
        var content = (RectTransform)contentObject.transform;
        content.SetParent(viewport, false);
        content.anchorMin = new Vector2(0f, 1f);
        content.anchorMax = new Vector2(1f, 1f);
        content.pivot = new Vector2(0.5f, 1f);
        content.sizeDelta = Vector2.zero;
        var layout = contentObject.AddComponent<VerticalLayoutGroup>();
        layout.spacing = spacing;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;
        var fitter = contentObject.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll = panel.gameObject.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40f;
        return content;
    }

    private void BuildRow(Entry entry)
    {
        Button row = NewButton(listContent, null, Vector2.zero, Vector2.zero, () => Select(entry), 24, out _);
        row.name = "Row_" + entry.id;
        Highlight(row, false);
        var element = row.gameObject.AddComponent<LayoutElement>();
        element.minHeight = element.preferredHeight = 84f;

        RectTransform rect = (RectTransform)row.transform;
        TMP_Text name = NewText("RowName", rect, entry.title, 25, MedievalUITheme.Parchment, TextAlignmentOptions.TopLeft);
        Anchor(name.rectTransform, new Vector2(20f, -10f), new Vector2(-150f, 34f));
        TMP_Text sub = NewText("RowSub", rect, entry.subtitle, 18, Muted, TextAlignmentOptions.TopLeft);
        sub.textWrappingMode = TextWrappingModes.NoWrap;
        sub.overflowMode = TextOverflowModes.Ellipsis;
        Anchor(sub.rectTransform, new Vector2(20f, -46f), new Vector2(-40f, 28f));

        TMP_Text state = NewText("RowState", rect, entry.state, 18, entry.stateColor, TextAlignmentOptions.TopRight);
        state.rectTransform.anchorMin = state.rectTransform.anchorMax = state.rectTransform.pivot = new Vector2(1f, 1f);
        state.rectTransform.anchoredPosition = new Vector2(-18f, -12f);
        state.rectTransform.sizeDelta = new Vector2(120f, 28f);

        if (entry.id == TrackedQuestId)
        {
            Image star = NewImage("Tracked", rect, MedievalUITheme.Resolve("icon_star"));
            star.preserveAspect = true;
            star.rectTransform.anchorMin = star.rectTransform.anchorMax = star.rectTransform.pivot = new Vector2(1f, 1f);
            star.rectTransform.anchoredPosition = new Vector2(-142f, -14f);
            star.rectTransform.sizeDelta = new Vector2(22f, 22f);
        }
    }

    private TMP_Text DetailText(string name, string value, float size, Color color)
    {
        TMP_Text text = NewText(name, detailContent, value, size, color, TextAlignmentOptions.TopLeft);
        text.lineSpacing = 6f;
        return text;
    }

    private void Divider()
    {
        Image line = NewImage("Divider", detailContent, MedievalUITheme.Resolve("ui_divider"));
        line.type = Image.Type.Sliced;
        line.color = new Color(Ink.r, Ink.g, Ink.b, 0.55f);
        var element = line.gameObject.AddComponent<LayoutElement>();
        element.minHeight = element.preferredHeight = 12f;
    }

    private void RewardLine(Sprite icon, string label)
    {
        var lineObject = new GameObject("Reward", typeof(RectTransform));
        lineObject.transform.SetParent(detailContent, false);
        var layout = lineObject.AddComponent<HorizontalLayoutGroup>();
        layout.spacing = 16f;
        layout.childAlignment = TextAnchor.MiddleLeft;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = false;
        layout.childForceExpandHeight = false;

        Image slot = NewImage("Slot", lineObject.transform, MedievalUITheme.Resolve("ui_slot"));
        slot.type = Image.Type.Sliced;
        var slotElement = slot.gameObject.AddComponent<LayoutElement>();
        slotElement.minWidth = slotElement.preferredWidth = 60f;
        slotElement.minHeight = slotElement.preferredHeight = 60f;
        if (icon != null)
        {
            Image image = NewImage("Icon", slot.transform, icon);
            image.preserveAspect = true;
            Stretch(image.rectTransform);
            image.rectTransform.offsetMin = new Vector2(7f, 7f);
            image.rectTransform.offsetMax = new Vector2(-7f, -7f);
        }

        TMP_Text text = NewText("RewardText", lineObject.transform, label, 24, InkBody, TextAlignmentOptions.MidlineLeft);
        var textElement = text.gameObject.AddComponent<LayoutElement>();
        textElement.flexibleWidth = 1f;
    }

    private static void Highlight(Button button, bool on)
    {
        if (button == null || button.image == null) return;
        // Baris quest memakai pita (teks dan tag tidak menabrak ujung pelat tombol).
        bool row = button.name.StartsWith("Row_");
        string key = row ? (on ? "ui_plate_lit" : "ui_plate") : (on ? "ui_button_hover" : "ui_button");
        MedievalUITheme.SetImage(button.image, MedievalUITheme.Resolve(key) ?? MedievalUITheme.Resolve(on ? "ui_button_hover" : "ui_button"));
        button.image.type = Image.Type.Sliced;
        if (!row) return;
        // Hover baris: pita amber yang sama (bukan pelat tombol dari StyleButton).
        Sprite lit = MedievalUITheme.Resolve("ui_plate_lit");
        if (lit != null) button.spriteState = new SpriteState { highlightedSprite = lit, selectedSprite = lit, pressedSprite = lit };
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        if (sprite != null)
        {
            MedievalUITheme.SetImage(image, sprite);
            image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        return image;
    }

    private static TMP_Text NewText(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static Button NewButton(Transform parent, string label, Vector2 topLeft, Vector2 size, Action onClick, float fontSize, out TMP_Text text)
    {
        Image image = NewImage("Button_" + (label ?? "Row"), parent, MedievalUITheme.Resolve("ui_button"));
        if (size != Vector2.zero) Place(image.rectTransform, topLeft, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        text = null;
        if (label != null)
        {
            text = NewText("Label", image.transform, label, fontSize, MedievalUITheme.Parchment, TextAlignmentOptions.Center);
            Stretch(text.rectTransform);
        }

        MedievalUITheme.StyleButton(button);
        return button;
    }

    private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = size;
    }

    // Membentang mengikuti lebar induk (kiri/kanan), tinggi tetap dari atas.
    private static void Anchor(RectTransform rect, Vector2 topLeft, Vector2 widthOffsetHeight)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = new Vector2(widthOffsetHeight.x - topLeft.x, widthOffsetHeight.y);
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (EventSystem.current != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }
}

using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// NPC kota yang bisa diajak bicara. Dialog dan kehadirannya berganti
/// mengikuti hari (story stage + 1), dan NPC bisa memberi, menerima, atau
/// menjadi tujuan quest. Semua teks dibaca dari
/// Resources/Story/NoctisAlba_TownNPCs.json berdasarkan NPC Id.
/// Bila di GameObject yang sama ada WanderingNPC, NPC berhenti berjalan
/// dan menghadap pemain selama percakapan.
/// </summary>
[System.Serializable]
public sealed class TownNPCDaySpot
{
    [Tooltip("Titik ini dipakai mulai hari ini sampai ada titik hari berikutnya.")]
    [Range(1, 7)]
    public int fromDay = 1;

    public Transform point;

    [Tooltip("Keterangan tempat, disalin dari JSON oleh NPC Builder.")]
    public string note;
    [Tooltip("Opsional: berjalan dari pintu/titik masuk menuju Point saat hari dimulai.")]
    public Transform arrivalPoint;
    public List<Transform> arrivalRoute = new List<Transform>();
    public List<Transform> patrolPoints = new List<Transform>();
    public WanderMode patrolMode = WanderMode.WaypointsPingPong;
    public bool usePointFacing = true;
    [Tooltip("Opsional: titik ini hanya dipakai pada hari From Day, setelah cutscene ini selesai. NPC berjalan ke sini begitu cutscene selesai, mis. Wren dan Corin menunggu di gerobak setelah N1_08_Invite.")]
    public string afterCutscene;
}

[DefaultExecutionOrder(800)]
[DisallowMultipleComponent]
public sealed class TownNPC : MonoBehaviour
{
    public static TownNPC ActiveConversation { get; private set; }
    private static readonly List<TownNPC> enabledNPCs = new List<TownNPC>();
    private static TownNPC nearestNPC;
    private static TownNPC promptOwner;
    private static int nearestFrame = -1;

    [Header("Identitas")]
    [Tooltip("Harus sama dengan id NPC di JSON, mis. mara, pip, odell.")]
    public string npcId;

    [Tooltip("Opsional. Kosongkan untuk memakai Resources/Story/NoctisAlba_TownNPCs.")]
    public TextAsset catalogOverride;

    [Header("Interaksi")]
    [Min(0.5f)]
    public float talkRadius = 3f;
    [Tooltip("Trigger khusus ngobrol. Jika terpasang, ukuran collider menentukan jangkauan; Talk Radius menjadi fallback NPC lama.")]
    public Collider talkCollider;
    [Tooltip("Batas selisih tinggi supaya NPC di lantai lain tidak ikut terpilih.")]
    [Min(0f)] public float talkHeightTolerance = 1.6f;

    public string interactionPrompt = "[F] Talk";

    [Tooltip("OFF: setelah pulang dari ekspedisi (desa mode terbatas) NPC ini tidak bisa diajak bicara sampai MC tidur.")]
    public bool talkAfterExpedition;

    [Header("Mondar-mandir")]
    [Tooltip(
        "ON: WanderingNPC hanya aktif pada hari yang ditandai wander di " +
        "JSON. OFF: WanderingNPC selalu aktif selama NPC hadir."
    )]
    public bool useScheduleForWandering = true;

    [Tooltip("ON bila gambar animasi samping menghadap kiri.")]
    public bool sideSpriteFacesLeft = true;

    [Header("Posisi per Hari")]
    [Tooltip(
        "Opsional. NPC dipindah ke titik ini sesuai hari, mis. Nesta di " +
        "batu alun-alun lalu di kantor pos pada hari 7. Kosong berarti " +
        "NPC tetap di posisi yang diletakkan di scene."
    )]
    public List<TownNPCDaySpot> daySpots = new List<TownNPCDaySpot>();

    [Header("Kehadiran")]
    [Tooltip(
        "Objek yang disembunyikan saat NPC tidak hadir pada hari itu. " +
        "Kosongkan untuk menyembunyikan semua renderer dan collider anak."
    )]
    public GameObject visualRoot;

    [Header("Penanda Quest (Opsional)")]
    [Tooltip("Mis. tanda seru di atas kepala. Aktif saat ada quest baru.")]
    public GameObject questAvailableMarker;

    [Tooltip("Mis. tanda tanya. Aktif saat quest siap diserahkan.")]
    public GameObject questReadyMarker;

    [Header("Hadiah Item")]
    [Tooltip(
        "InventoryItemData yang bisa diberikan sebagai hadiah quest. " +
        "Dicocokkan lewat itemId. Item di folder Resources juga dicari."
    )]
    public InventoryItemData[] rewardItems;

    [Header("UI")]
    [Tooltip("Boleh kosong, otomatis memakai CutsceneSubtitlePresenter.Instance.")]
    public CutsceneSubtitlePresenter dialoguePresenter;

    [Header("Event")]
    public UnityEvent onConversationStarted;
    public UnityEvent onConversationFinished;

    private struct Line
    {
        public string speaker;
        public string text;
        public bool narration;
    }

    private enum PendingAction
    {
        None,
        StartQuest,
        CompleteQuest,
        TargetReached
    }

    private static readonly Regex SpeakerPattern =
        new Regex(@"^([A-Za-z][A-Za-z .,'&]{0,30}):\s+(.+)$");

    private readonly List<Line> lines = new List<Line>();
    private readonly List<PlayerWalk> lockedWalkers = new List<PlayerWalk>();

    private TownNPCEntry entry;
    private WanderingNPC wanderer;
    private Transform player;
    private bool present = true;
    public bool IsPresent => present && !IsTravelMember;
    private bool travelSuppressed;
    private TownNPCDaySpot appliedSpot;
    private bool IsTravelMember => PartyTravelController.Instance != null && PartyTravelController.Instance.IsMemberId(npcId);
    private bool promptShown;
    private bool talking;
    private int lineIndex;
    private int repeatIndex;
    private int startFrame;

    private PendingAction pendingAction;
    private string pendingQuestId;

    private string FirstTalkKey =>
        "TownNPC_FirstTalkDay_" + QuestManager.Generation + "_" + npcId;

    /// <summary>Nama tampilan dari JSON (mis. "Mara"), untuk label di atas kepala.</summary>
    public string DisplayName => entry != null && !string.IsNullOrWhiteSpace(entry.name) ? entry.name : name;

    private void Awake()
    {
        wanderer = GetComponent<WanderingNPC>();
        // Nama dan tanda !/? di atas kepala (menggantikan objek penanda lama).
        if (GetComponent<NPCOverhead>() == null) gameObject.AddComponent<NPCOverhead>();

        if (catalogOverride != null)
        {
            QuestManager.LoadCatalog(catalogOverride);
        }
    }

    private void OnEnable()
    {
        if (!enabledNPCs.Contains(this)) enabledNPCs.Add(this);
        nearestFrame = -1;
        StoryProgressManager.StoryStageChanged += OnStoryStageChanged;
        QuestManager.QuestChanged += OnQuestChanged;
        StoryCutsceneDirector.CutsceneCompleted += OnCutsceneCompleted;

        ResolveEntry();
        RefreshPresence();
        RefreshMarkers();
    }

    private void OnDisable()
    {
        enabledNPCs.Remove(this);
        nearestFrame = -1;
        StoryProgressManager.StoryStageChanged -= OnStoryStageChanged;
        QuestManager.QuestChanged -= OnQuestChanged;
        StoryCutsceneDirector.CutsceneCompleted -= OnCutsceneCompleted;

        if (talking)
        {
            EndConversation(false);
        }

        ClearPrompt();
    }

    private void OnStoryStageChanged(int stage)
    {
        RefreshPresence();
        RefreshMarkers();
    }

    private void OnQuestChanged(string questId)
    {
        RefreshMarkers();
    }

    // Titik harian yang menunggu cutscene ini: berjalan ke sana, bukan berpindah tiba-tiba.
    private void OnCutsceneCompleted(string cutsceneId)
    {
        if (!present) return;
        foreach (TownNPCDaySpot spot in daySpots)
        {
            if (spot != null && string.Equals(spot.afterCutscene?.Trim(), cutsceneId, System.StringComparison.Ordinal))
            {
                ApplyDaySpot(QuestManager.CurrentDay, true);
                return;
            }
        }
    }

    /// <summary>
    /// Titik harian yang berlaku: From Day tertinggi yang sudah tercapai. Titik dengan
    /// After Cutscene hanya berlaku pada hari From Day setelah cutscene itu selesai, dan
    /// mengalahkan titik biasa pada hari yang sama.
    /// </summary>
    public static TownNPCDaySpot PickDaySpot(List<TownNPCDaySpot> spots, int day, System.Func<string, bool> completed)
    {
        TownNPCDaySpot best = null;
        foreach (TownNPCDaySpot spot in spots)
        {
            if (spot?.point == null || spot.fromDay > day) continue;
            bool conditional = !string.IsNullOrWhiteSpace(spot.afterCutscene);
            if (conditional && (spot.fromDay != day || !completed(spot.afterCutscene.Trim()))) continue;
            if (best == null || spot.fromDay > best.fromDay ||
                (spot.fromDay == best.fromDay && conditional && string.IsNullOrWhiteSpace(best.afterCutscene)))
            {
                best = spot;
            }
        }

        return best;
    }

    private void ResolveEntry()
    {
        entry = QuestManager.Catalog.Find(npcId);

        if (entry == null)
        {
            Debug.LogWarning(
                "[TownNPC] NPC id '" + npcId + "' tidak ada di JSON.",
                this
            );
        }
    }

    private TownNPCDay GetDay(int day)
    {
        if (entry?.days == null)
        {
            return null;
        }

        TownNPCDay best = null;

        // Hari yang tidak ditulis memakai hari terakhir sebelumnya.
        for (int i = 0; i < entry.days.Length; i++)
        {
            TownNPCDay item = entry.days[i];

            if (item != null && item.day <= day && (best == null || item.day > best.day))
            {
                best = item;
            }
        }

        return best;
    }

    public void RefreshPresence()
    {
        if (entry == null) entry = QuestManager.Catalog.Find(npcId);
        if (wanderer == null) wanderer = GetComponent<WanderingNPC>();
        int day = QuestManager.CurrentDay;
        TownNPCDay today = GetDay(day);

        // NPC tanpa data JSON tetap ditampilkan. Sebelumnya NPC seperti ini
        // disembunyikan, sehingga prefab yang npcId-nya belum diisi jadi tak
        // terlihat saat Play.
        travelSuppressed = IsTravelMember;
        present = !travelSuppressed && (entry == null || (today != null && today.present));

        if (present)
        {
            ApplyDaySpot(day);
        }

        var storyActor = GetComponent<StoryNPCActor>();
        if (storyActor != null) storyActor.SetVisible(present);
        if (visualRoot != null && visualRoot != gameObject)
        {
            visualRoot.SetActive(present);
        }
        else
        {
            foreach (Renderer item in GetComponentsInChildren<Renderer>(true))
            {
                item.enabled = present;
            }

            foreach (Collider item in GetComponentsInChildren<Collider>(true))
            {
                item.enabled = present;
            }
        }

        if (talkCollider != null) talkCollider.enabled = present;
        var grounding = GetComponent<NPCGrounding>();
        if (grounding != null && grounding.bodyCollider != null) grounding.bodyCollider.enabled = present;

        if (wanderer != null)
        {
            bool wanderToday =
                !useScheduleForWandering || entry == null || (today != null && today.wander);

            wanderer.allowPatrol = wanderToday;
            wanderer.enabled = present;
        }

        if (!present)
        {
            ClearPrompt();
        }
    }

    private void ApplyDaySpot(int day, bool walk = false)
    {
        TownNPCDaySpot best = PickDaySpot(daySpots, day, StoryCutsceneDirector.HasCompletedId);

        if (best == null || best == appliedSpot) return;
        appliedSpot = best;

        // Masih di scene: jalan ke titik baru lewat jaringan jalan desa.
        if (walk && wanderer != null && wanderer.returnAfterCutscene)
        {
            wanderer.SetHome(best.point.position);
            wanderer.SetHomeFacing(best.usePointFacing ? best.point.forward : Vector3.zero);
            wanderer.SetDailyRoute(best.patrolPoints, best.patrolMode, null, null);
            wanderer.ReturnToWanderingArea();
            return;
        }

        CharacterController controller = GetComponent<CharacterController>();
        bool controllerWasEnabled = controller != null && controller.enabled;

        if (controllerWasEnabled) controller.enabled = false;

        transform.position = best.arrivalPoint != null ? best.arrivalPoint.position : best.point.position;

        if (controllerWasEnabled) controller.enabled = true;

        if (wanderer != null)
        {
            wanderer.SetHome(best.point.position);
            wanderer.SetHomeFacing(best.usePointFacing ? best.point.forward : Vector3.zero);
            wanderer.SetDailyRoute(best.patrolPoints, best.patrolMode, best.arrivalPoint != null ? best.arrivalRoute : null,
                best.arrivalPoint != null ? best.point : null);
            if (best.usePointFacing) wanderer.FaceTowards(transform.position + best.point.forward);
        }
    }

    private void Update()
    {
        if (travelSuppressed != IsTravelMember) { if (!IsTravelMember) appliedSpot = null; RefreshPresence(); RefreshMarkers(); }
        if (talking)
        {
            HandleAdvanceInput();
            return;
        }

        if (!present || entry == null)
        {
            ClearPrompt();
            return;
        }

        ResolvePlayer();

        if (player == null || !CanStartConversation())
        {
            ClearPrompt();
            return;
        }

        if (NearestTo(player) != this)
        {
            ClearPrompt();
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(interactionPrompt);
            promptOwner = this;
            promptShown = true;
        }

        if (InteractionChoice.Pressed(this, interactionPrompt, DisplayName))
        {
            StartConversation();
        }
    }

    private static TownNPC NearestTo(Transform player)
    {
        if (nearestFrame == Time.frameCount) return nearestNPC;
        nearestFrame = Time.frameCount; nearestNPC = null;
        float best = float.PositiveInfinity;
        Vector3 playerFeet = player.position - Vector3.up * CutsceneNavigation.RootToFeetOffset(player);
        foreach (var npc in enabledNPCs)
        {
            if (npc == null || !npc.isActiveAndEnabled || !npc.present || npc.IsTravelMember || npc.entry == null || !npc.CanStartConversation()) continue;
            Vector3 npcFeet = npc.transform.position - Vector3.up * CutsceneNavigation.RootToFeetOffset(npc.transform);
            Vector3 delta = playerFeet - npcFeet;
            if (Mathf.Abs(delta.y) > npc.talkHeightTolerance) continue;
            delta.y = 0f;
            float distance = delta.sqrMagnitude;
            if (distance > best) continue;
            if (npc.talkCollider != null)
            {
                if (!npc.talkCollider.enabled || !npc.talkCollider.gameObject.activeInHierarchy) continue;
                Vector3 probe = playerFeet + Vector3.up * 0.6f;
                if ((npc.talkCollider.ClosestPoint(probe) - probe).sqrMagnitude > 0.0025f) continue;
            }
            else if (distance > npc.talkRadius * npc.talkRadius) continue;
            if (distance == best && nearestNPC != null && npc.GetInstanceID() > nearestNPC.GetInstanceID()) continue;
            best = distance; nearestNPC = npc;
        }
        return nearestNPC;
    }

    private bool CanStartConversation()
    {
        if (ActiveConversation != null && ActiveConversation != this)
        {
            return false;
        }

        if (
            PartyDepartureInteraction.Active != null || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            NPCDialogueInteractable.ActiveConversation != null || ProgressiveNPCDialogue.ActiveConversation != null
        )
        {
            return false;
        }

        if (!talkAfterExpedition && ExpeditionFlow.IsResting)
        {
            return false;
        }

        CutsceneSubtitlePresenter presenter = Presenter;
        return presenter == null || !presenter.IsVisible;
    }

    private CutsceneSubtitlePresenter Presenter =>
        dialoguePresenter != null ? dialoguePresenter : CutsceneSubtitlePresenter.Instance;

    private void ResolvePlayer()
    {
        if (player != null && player.gameObject.activeInHierarchy)
        {
            return;
        }

        if (PersistentPlayerRig.Instance != null)
        {
            player = PersistentPlayerRig.Instance.PlayerTransform;
        }

        if (player == null)
        {
            GameObject tagged = GameObject.FindGameObjectWithTag("Player");
            player = tagged != null ? tagged.transform : null;
        }
    }

    public void StartConversation()
    {
        if (talking || entry == null || !present || !CanStartConversation())
        {
            return;
        }

        if (TryPlayDayCutscene())
        {
            return;
        }

        BuildConversation();

        if (lines.Count == 0)
        {
            return;
        }

        talking = true;
        ActiveConversation = this;
        lineIndex = 0;
        startFrame = Time.frameCount;

        ClearPrompt();
        LockPlayer();

        if (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen)
        {
            InventoryUIController.Instance.SetInventoryOpen(false);
        }

        if (wanderer != null) wanderer.Pause(this);
        ResolvePlayer();
        FaceConversationPartner();

        onConversationStarted?.Invoke();
        ShowCurrentLine();
    }

    /// <summary>
    /// Menyusun dialog berdasarkan urutan prioritas: menjadi tujuan quest
    /// orang lain, menyerahkan quest, mengingatkan quest yang berjalan,
    /// menawarkan quest baru, lalu obrolan harian.
    /// </summary>
    private void BuildConversation()
    {
        lines.Clear();
        pendingAction = PendingAction.None;
        pendingQuestId = null;

        int day = QuestManager.CurrentDay;
        TownNPCDay today = GetDay(day);

        if (TryBuildTargetConversation())
        {
            return;
        }

        if (entry.quests != null)
        {
            foreach (TownQuest quest in entry.quests)
            {
                if (quest == null) continue;

                TownQuestState state = QuestManager.GetState(quest.id);

                if (state == TownQuestState.ReadyToTurnIn)
                {
                    AddLines(quest.complete);
                    SetPending(PendingAction.CompleteQuest, quest.id);
                    return;
                }
            }

            foreach (TownQuest quest in entry.quests)
            {
                if (quest == null) continue;

                if (QuestManager.GetState(quest.id) == TownQuestState.Active)
                {
                    AddLines(quest.progress);

                    if (lines.Count > 0)
                    {
                        return;
                    }
                }
            }
        }

        bool firstTalkToday = PlayerPrefs.GetInt(FirstTalkKey, 0) != day;

        if (firstTalkToday && today != null)
        {
            AddLines(today.first);
            PlayerPrefs.SetInt(FirstTalkKey, day);
            PlayerPrefs.Save();
        }

        TownQuest offer = FindAvailableQuest(day);

        if (offer != null)
        {
            AddLines(offer.offer);
            SetPending(PendingAction.StartQuest, offer.id);
            return;
        }

        if (!firstTalkToday && today?.repeat != null && today.repeat.Length > 0)
        {
            AddLine(today.repeat[repeatIndex % today.repeat.Length]);
            repeatIndex++;
        }
        else if (lines.Count == 0 && today?.first != null)
        {
            AddLines(today.first);
        }
    }

    /// <summary>
    /// Pada hari yang punya cutscene (mis. Nesta di hari 1 dan 4), bicara
    /// pertama kali memutar cutscene itu. Obrolan harian dipakai setelahnya.
    /// </summary>
    private bool TryPlayDayCutscene()
    {
        int day = QuestManager.CurrentDay;
        TownNPCDay today = GetDay(day);

        if (today == null || today.day != day || string.IsNullOrWhiteSpace(today.cutscene))
        {
            return false;
        }

        if (!PlayCutsceneById(today.cutscene))
        {
            return false;
        }

        PlayerPrefs.SetInt(FirstTalkKey, day);
        PlayerPrefs.Save();
        return true;
    }

    private bool PlayCutsceneById(string cutsceneId)
    {
        StoryCutsceneDirector director = StoryCutsceneDirector.FindById(cutsceneId);

        if (director == null)
        {
            Debug.LogWarning(
                "[TownNPC] Cutscene '" + cutsceneId + "' belum dibangun di scene ini.",
                this
            );

            return false;
        }

        if (director.IsCompleted || director.IsPlaying || !director.CanPlayNow)
        {
            return false;
        }

        ClearPrompt();
        director.PlayCutscene();
        return true;
    }

    private bool TryBuildTargetConversation()
    {
        TownNPCCatalog catalog = QuestManager.Catalog;

        if (catalog.npcs == null)
        {
            return false;
        }

        foreach (TownNPCEntry giver in catalog.npcs)
        {
            if (giver?.quests == null) continue;

            foreach (TownQuest quest in giver.quests)
            {
                if (
                    quest == null ||
                    quest.type != "talk" ||
                    quest.target != npcId ||
                    QuestManager.GetState(quest.id) != TownQuestState.Active
                )
                {
                    continue;
                }

                AddLines(quest.targetLines);
                SetPending(PendingAction.TargetReached, quest.id);
                return true;
            }
        }

        return false;
    }

    private TownQuest FindAvailableQuest(int day)
    {
        if (entry.quests == null)
        {
            return null;
        }

        foreach (TownQuest quest in entry.quests)
        {
            if (
                quest != null &&
                quest.day <= day &&
                QuestManager.GetState(quest.id) == TownQuestState.NotStarted
            )
            {
                return quest;
            }
        }

        return null;
    }

    private void SetPending(PendingAction action, string questId)
    {
        pendingAction = action;
        pendingQuestId = questId;
    }

    private void AddLines(string[] source)
    {
        if (source == null) return;

        foreach (string item in source)
        {
            AddLine(item);
        }
    }

    private void AddLine(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return;

        string text = raw.Trim();

        if (text.StartsWith("*"))
        {
            lines.Add(new Line { narration = true, text = text.TrimStart('*', ' ') });
            return;
        }

        Match match = SpeakerPattern.Match(text);

        // Awalan hanya dianggap nama pembicara bila memang nama tokoh.
        // Tanpa ini, "Announcement: ..." akan terbaca sebagai pembicara.
        if (match.Success && KnownSpeakers.Contains(match.Groups[1].Value.Trim()))
        {
            lines.Add(new Line { speaker = match.Groups[1].Value.Trim(), text = match.Groups[2].Value });
            return;
        }

        lines.Add(new Line { speaker = entry.name, text = text });
    }

    private static HashSet<string> knownSpeakers;

    private static HashSet<string> KnownSpeakers
    {
        get
        {
            if (knownSpeakers != null)
            {
                return knownSpeakers;
            }

            knownSpeakers = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase) { "Ivo" };

            TownNPCCatalog catalog = QuestManager.Catalog;

            if (catalog.npcs != null)
            {
                foreach (TownNPCEntry npc in catalog.npcs)
                {
                    if (npc == null) continue;

                    if (!string.IsNullOrWhiteSpace(npc.name))
                    {
                        string name = npc.name.Trim();
                        knownSpeakers.Add(name);

                        // "Mrs. Lotte" juga dikenali sebagai "Lotte".
                        int lastSpace = name.LastIndexOf(' ');

                        if (lastSpace >= 0)
                        {
                            knownSpeakers.Add(name.Substring(lastSpace + 1));
                        }
                    }

                    if (!string.IsNullOrWhiteSpace(npc.id))
                    {
                        knownSpeakers.Add(npc.id.Trim());
                    }
                }
            }

            // Pembicara bersama, mis. "Wren, Corin, Ivo: No."
            knownSpeakers.Add("Wren, Corin, Ivo");

            return knownSpeakers;
        }
    }

    private void ShowCurrentLine()
    {
        CutsceneSubtitlePresenter presenter = Presenter;

        if (presenter == null)
        {
            Debug.LogWarning("[TownNPC] CutsceneSubtitlePresenter tidak ditemukan.", this);
            EndConversation(true);
            return;
        }

        Line line = lines[lineIndex];

        if (line.narration)
        {
            presenter.ShowNarration(line.text);
        }
        else if (line.speaker == "Ivo")
        {
            presenter.ShowMCLine(line.text);
        }
        else
        {
            presenter.ShowLine(line.speaker, line.text);
        }
    }

    private void HandleAdvanceInput()
    {
        if (Time.frameCount == startFrame || !AdvancePressedThisFrame())
        {
            return;
        }

        CutsceneSubtitlePresenter presenter = Presenter;

        if (presenter != null && presenter.IsTyping)
        {
            presenter.CompleteCurrentLine();
            return;
        }

        lineIndex++;

        if (lineIndex >= lines.Count)
        {
            EndConversation(true);
            return;
        }

        ShowCurrentLine();
    }

    private void EndConversation(bool completedNormally)
    {
        talking = false;

        if (ActiveConversation == this)
        {
            ActiveConversation = null;
        }

        Presenter?.HideLine();
        RestorePlayer();

        if (wanderer != null)
        {
            wanderer.Resume(this);
        }

        if (completedNormally)
        {
            RunPendingAction();
        }

        if (completedNormally && wanderer != null) wanderer.ReturnToWanderingArea();
        onConversationFinished?.Invoke();
        RefreshMarkers();
    }

    private void RunPendingAction()
    {
        if (string.IsNullOrEmpty(pendingQuestId))
        {
            return;
        }

        switch (pendingAction)
        {
            case PendingAction.StartQuest:
                QuestManager.StartQuest(pendingQuestId);

                TownQuest started = QuestManager.Catalog.FindQuest(pendingQuestId, out _);

                if (started != null && !string.IsNullOrWhiteSpace(started.cutscene))
                {
                    PlayCutsceneById(started.cutscene);
                }
                break;

            case PendingAction.CompleteQuest:
                QuestManager.CompleteQuest(pendingQuestId, ResolveItem);
                break;

            case PendingAction.TargetReached:
                TownQuest quest = QuestManager.Catalog.FindQuest(pendingQuestId, out _);

                if (quest != null && quest.returnToGiver)
                {
                    QuestManager.MarkReady(pendingQuestId);
                }
                else
                {
                    QuestManager.CompleteQuest(pendingQuestId, ResolveItem);
                }
                break;
        }

        pendingAction = PendingAction.None;
        pendingQuestId = null;
    }

    private InventoryItemData ResolveItem(string itemId)
    {
        if (rewardItems != null)
        {
            foreach (InventoryItemData item in rewardItems)
            {
                if (item != null && item.ItemId == itemId)
                {
                    return item;
                }
            }
        }

        foreach (InventoryItemData item in Resources.LoadAll<InventoryItemData>(string.Empty))
        {
            if (item != null && item.ItemId == itemId)
            {
                return item;
            }
        }

        return null;
    }

    /// <summary>Penanda quest untuk minimap (FieldHUD): ada quest baru / siap dilaporkan.</summary>
    public bool QuestAvailable { get; private set; }
    public bool QuestReady { get; private set; }

    public void RefreshMarkers()
    {
        bool available = false;
        bool ready = false;

        if (present && entry != null)
        {
            int day = QuestManager.CurrentDay;

            if (entry.quests != null)
            {
                foreach (TownQuest quest in entry.quests)
                {
                    if (quest == null) continue;

                    TownQuestState state = QuestManager.GetState(quest.id);

                    available |= state == TownQuestState.NotStarted && quest.day <= day;
                    ready |= state == TownQuestState.ReadyToTurnIn;
                }
            }

            ready |= IsTargetOfActiveQuest();
        }

        QuestReady = ready;
        QuestAvailable = available && !ready;

        // Tanda lama di scene tidak selalu menghadap kamera dan tidak ada di
        // semua NPC; NPCOverhead yang menampilkan tanda sekarang.
        if (questReadyMarker != null)
        {
            questReadyMarker.SetActive(false);
        }

        if (questAvailableMarker != null)
        {
            questAvailableMarker.SetActive(false);
        }
    }

    private bool IsTargetOfActiveQuest()
    {
        TownNPCCatalog catalog = QuestManager.Catalog;

        if (catalog.npcs == null) return false;

        foreach (TownNPCEntry giver in catalog.npcs)
        {
            if (giver?.quests == null) continue;

            foreach (TownQuest quest in giver.quests)
            {
                if (
                    quest != null &&
                    quest.type == "talk" &&
                    quest.target == npcId &&
                    QuestManager.GetState(quest.id) == TownQuestState.Active
                )
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void LateUpdate()
    {
        // Run after camera/billboard updates; Animator or camera changes cannot
        // leave the NPC looking away during the conversation.
        if (talking && !StoryCutsceneDirector.IsAnyCutscenePlaying) FaceConversationPartner();
    }

    private void FaceConversationPartner()
    {
        if (player == null) return;
        if (wanderer != null)
        {
            wanderer.sideSpriteFacesLeft = sideSpriteFacesLeft;
            wanderer.FaceTowards(player.position);
            return;
        }
        var actor = GetComponent<StoryNPCActor>();
        if (actor != null) { actor.FaceTowards(player.position); return; }
        var sprite = GetComponentInChildren<SpriteRenderer>();
        var animator = GetComponentInChildren<Animator>();
        Vector3 view = NPCSpriteFacing.WorldToView(player.position - transform.position, true);
        if (view.sqrMagnitude < 0.0001f) return;
        NPCSpriteFacing.SetFloat(animator, "MoveX", view.x);
        NPCSpriteFacing.SetFloat(animator, "MoveY", view.z);
        NPCSpriteFacing.SetFloat(animator, "Speed", 0f);
        NPCSpriteFacing.ApplyFlip(sprite, view, sideSpriteFacesLeft);
    }

    private void LockPlayer()
    {
        lockedWalkers.Clear();

        foreach (PlayerWalk walker in FindObjectsByType<PlayerWalk>(FindObjectsSortMode.None))
        {
            if (walker != null && walker.enabled)
            {
                walker.enabled = false;
                lockedWalkers.Add(walker);
            }
        }
    }

    private void RestorePlayer()
    {
        foreach (PlayerWalk walker in lockedWalkers)
        {
            if (walker != null)
            {
                walker.enabled = true;
            }
        }

        lockedWalkers.Clear();
    }

    private void ClearPrompt()
    {
        if (promptShown && promptOwner == this && GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }

        if (promptOwner == this) promptOwner = null;
        promptShown = false;
    }

    private static bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.F))
        {
            return true;
        }
#endif
        return false;
    }

    private static bool AdvancePressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) return true;

        if (
            Keyboard.current != null &&
            (
                Keyboard.current.fKey.wasPressedThisFrame ||
                Keyboard.current.spaceKey.wasPressedThisFrame ||
                Keyboard.current.enterKey.wasPressedThisFrame
            )
        )
        {
            return true;
        }
#endif
#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetMouseButtonDown(0)) return true;

        if (
            Input.GetKeyDown(KeyCode.F) ||
            Input.GetKeyDown(KeyCode.Space) ||
            Input.GetKeyDown(KeyCode.Return)
        )
        {
            return true;
        }
#endif
        return false;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        UnityEditor.Handles.color = new Color(1f, 0.85f, 0.3f, 0.9f);
        if (talkCollider == null) UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, talkRadius);
        else
        {
            Gizmos.color = new Color(1f, 0.85f, 0.3f, 0.7f);
            if (talkCollider is SphereCollider sphere)
            {
                Vector3 scale = sphere.transform.lossyScale;
                float radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                Gizmos.DrawWireSphere(sphere.transform.TransformPoint(sphere.center), radius);
            }
            else Gizmos.DrawWireCube(talkCollider.bounds.center, talkCollider.bounds.size);
        }

        foreach (TownNPCDaySpot spot in daySpots)
        {
            if (spot?.point == null) continue;

            UnityEditor.Handles.color = new Color(0.55f, 0.8f, 1f, 0.9f);
            UnityEditor.Handles.DrawDottedLine(transform.position, spot.point.position, 4f);
            UnityEditor.Handles.DrawWireDisc(spot.point.position, Vector3.up, 0.3f);
        }
    }
#endif
}

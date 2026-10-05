using UnityEngine;

// Memulai battle otomatis begitu Story Stage tertentu tercapai,
// tanpa perlu pemain menyentuh collider apa pun.
// Cocok untuk battle yang harus terjadi begitu masuk ruangan
// pada titik cerita tertentu (mis. boss di Room 5).
public class StoryBattleTrigger : MonoBehaviour
{
    public string battleSceneName = "BattleScene";

    [Tooltip(
        "Opsional. Skenario musuh untuk battle ini (battle1/2/3/boss, " +
        "dst). Kosongkan untuk pakai musuh default yang sudah diisi " +
        "langsung di BattleSetup pada scene battle-nya."
    )]
    public BattleEncounterData encounter;

    [Header("Syarat Story")]
    public int requiredStoryStage = 0;

    [Tooltip(
        "ON (default): battle otomatis mulai begitu scene dimuat kalau " +
        "Story Stage saat itu sudah >= Required Story Stage (cocok untuk " +
        "battle yang murni bergantung pada stage, tanpa cutscene). " +
        "OFF: battle TIDAK auto-mulai walau stage sudah tercapai -- " +
        "hanya bisa dimulai lewat TriggerNow() (mis. dari " +
        "onCutsceneFinished). Matikan ini kalau battle ini harus " +
        "menunggu cutscene dulu, supaya tidak nyelonong duluan sebelum " +
        "cutscene sempat main."
    )]
    public bool autoTriggerOnStageAlreadyReached = true;

    [Header("Posisi Kembali (Opsional)")]
    [Tooltip(
        "Kosongkan untuk otomatis memakai posisi Player saat ini " +
        "ketika battle dimulai."
    )]
    public Transform returnPositionOverride;

    [SerializeField]
    private string playerTag = "Player";

    private string triggerID;
    private bool used = false;

    void Awake()
    {
        triggerID =
            gameObject.scene.name + "_" + gameObject.name +
            "_Stage" + requiredStoryStage;

        if (BattleState.IsTriggerCleared(triggerID))
        {
            Destroy(gameObject);
        }
    }

    // Dipanggil manual, mis. dari UnityEvent onCutsceneFinished milik
    // StoryCutsceneDirector, supaya battle mulai persis setelah cutscene
    // selesai tanpa perlu pemain menyentuh collider apa pun.
    public void TriggerNow()
    {
        TryStartBattle();
    }

    public string TriggerID => triggerID;

    void OnEnable()
    {
        StoryProgressManager.StoryStageChanged += OnStoryStageChanged;
    }

    void OnDisable()
    {
        StoryProgressManager.StoryStageChanged -= OnStoryStageChanged;
    }

    void Start()
    {
        if (!autoTriggerOnStageAlreadyReached) return;

        // Jaga-jaga kalau scene ini dimuat saat story sudah melewati
        // syaratnya (bukan baru saja berubah selagi scene ini aktif).
        if (StoryProgressManager.HasReachedStage(requiredStoryStage))
        {
            TryStartBattle();
        }
    }

    private void OnStoryStageChanged(int newStage)
    {
        if (!autoTriggerOnStageAlreadyReached) return;

        if (newStage >= requiredStoryStage)
        {
            TryStartBattle();
        }
    }

    private void TryStartBattle()
    {
        if (used) return;
        if (BattleState.battleStarting) return;

        used = true;

        BattleState.BeginBattle(
            battleSceneName,
            triggerID,
            GetReturnPosition(),
            GetReturnRotation(),
            encounter
        );
    }

    private Vector3 GetReturnPosition()
    {
        if (returnPositionOverride != null)
        {
            return returnPositionOverride.position;
        }

        GameObject playerObject =
            GameObject.FindGameObjectWithTag(playerTag);

        if (playerObject != null)
        {
            return playerObject.transform.position;
        }

        return transform.position;
    }

    private Quaternion GetReturnRotation()
    {
        if (returnPositionOverride != null)
        {
            return returnPositionOverride.rotation;
        }

        GameObject playerObject =
            GameObject.FindGameObjectWithTag(playerTag);

        if (playerObject != null)
        {
            return playerObject.transform.rotation;
        }

        return transform.rotation;
    }

    // Klik kanan komponen ini di Inspector (boleh di Edit Mode, tidak
    // perlu Play) untuk melihat TriggerID persis yang harus dicocokkan
    // di MinigameUnlockGate (mode BattleTriggerCleared) kalau mau
    // memicu cutscene lanjutan setelah battle ini dimenangkan.
    [ContextMenu("Debug Trigger ID")]
    private void DebugTriggerID()
    {
        string computedId =
            gameObject.scene.name + "_" + gameObject.name +
            "_Stage" + requiredStoryStage;

        Debug.Log(
            $"[StoryBattleTrigger] TriggerID = '{computedId}'",
            this
        );
    }
}

using UnityEngine;

public class BattleTrigger : MonoBehaviour
{
    public string battleSceneName = "BattleScene";

    [Tooltip(
        "Opsional. Skenario musuh untuk battle ini (battle1/2/3/boss, " +
        "dst). Kosongkan untuk pakai musuh default yang sudah diisi " +
        "langsung di BattleSetup pada scene battle-nya."
    )]
    public BattleEncounterData encounter;

    [Header("Syarat Story (Opsional)")]
    [Tooltip(
        "Aktifkan jika trigger ini baru boleh memulai battle setelah " +
        "Story Stage tertentu tercapai. Kalau dimatikan, trigger aktif " +
        "sejak awal begitu pemain masuk collider ini."
    )]
    public bool requireStoryStage = false;
    public int requiredStoryStage = 0;

    private string triggerID;
    private bool used = false;

    void Awake()
    {
        triggerID = gameObject.scene.name + "_" + transform.position.ToString();

        if (BattleState.IsTriggerCleared(triggerID))
        {
            Destroy(gameObject);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (used) return;
        if (BattleState.battleStarting) return;
        if (!other.CompareTag("Player")) return;

        if (requireStoryStage && !StoryProgressManager.HasReachedStage(requiredStoryStage))
        {
            return;
        }

        used = true;

        // spawn sedikit mundur supaya tidak langsung trigger lagi
        Vector3 returnPosition = other.transform.position - other.transform.forward * 0.5f;
        Quaternion returnRotation = other.transform.rotation;

        BattleState.BeginBattle(
            battleSceneName, triggerID, returnPosition, returnRotation, encounter
        );
    }

    public string TriggerID => triggerID;

    // Klik kanan komponen ini di Inspector untuk melihat TriggerID persis
    // yang harus dicocokkan di MinigameUnlockGate (mode BattleTriggerCleared)
    // kalau mau memicu cutscene lanjutan setelah battle ini dimenangkan.
    [ContextMenu("Debug Trigger ID")]
    private void DebugTriggerID()
    {
        string computedId =
            gameObject.scene.name + "_" + transform.position.ToString();

        Debug.Log(
            $"[BattleTrigger] TriggerID = '{computedId}'",
            this
        );
    }
}
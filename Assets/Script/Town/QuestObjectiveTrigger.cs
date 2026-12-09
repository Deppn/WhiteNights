using UnityEngine;
using UnityEngine.Events;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public enum QuestTriggerMode
{
    [Tooltip("Pemain menekan E di dekat objek ini, mis. bendera yang dipungut.")]
    Interact = 0,

    [Tooltip("Pemain memasuki radius objek ini, mis. titik yang harus didatangi.")]
    EnterArea = 1,

    [Tooltip("Hanya lewat UnityEvent, mis. onMinigameCompleted memanggil Fire().")]
    Manual = 2
}

/// <summary>
/// Menambah progres quest kota. Dipakai untuk quest bertipe collect dan
/// event. Tiap objek hanya terhitung sekali per permainan, dan hanya saat
/// quest-nya sedang aktif.
/// </summary>
[DisallowMultipleComponent]
public sealed class QuestObjectiveTrigger : MonoBehaviour
{
    [Tooltip("Id quest di JSON, mis. Q_D2_PipFlags.")]
    public string questId;

    [Tooltip("Harus unik per objek, supaya tidak terhitung dua kali.")]
    public string objectiveId;

    public QuestTriggerMode mode = QuestTriggerMode.Interact;

    [Min(0.3f)]
    public float radius = 1.2f;

    public string interactionPrompt = "[F] Pick up";

    [Tooltip("ON: objek disembunyikan setelah terhitung.")]
    public bool hideAfterUse = true;

    [Tooltip("ON: objek disembunyikan selama quest-nya belum aktif.")]
    public bool hideWhenQuestInactive = true;

    public UnityEvent onObjectiveCounted;

    private Transform player;
    private bool promptShown;

    private string SaveKey =>
        "TownQuest_Objective_" + QuestManager.Generation + "_" + questId + "_" + objectiveId;

    private bool AlreadyUsed => PlayerPrefs.GetInt(SaveKey, 0) == 1;

    /// <summary>Objektif ini sudah dihitung (dipakai Wayfinding untuk mencari titik berikutnya).</summary>
    public bool IsUsed => AlreadyUsed;

    private void OnEnable()
    {
        QuestManager.QuestChanged += OnQuestChanged;
        RefreshVisibility();
    }

    private void OnDisable()
    {
        QuestManager.QuestChanged -= OnQuestChanged;
        ClearPrompt();
    }

    private void OnQuestChanged(string changedQuestId)
    {
        RefreshVisibility();
    }

    private void RefreshVisibility()
    {
        bool visible = !(hideAfterUse && AlreadyUsed);

        if (hideWhenQuestInactive && !QuestManager.IsActive(questId))
        {
            visible = false;
        }

        foreach (Renderer item in GetComponentsInChildren<Renderer>(true))
        {
            item.enabled = visible;
        }
    }

    private void Update()
    {
        if (mode == QuestTriggerMode.Manual || AlreadyUsed || !QuestManager.IsActive(questId))
        {
            ClearPrompt();
            return;
        }

        if (TownNPC.ActiveConversation != null || StoryCutsceneDirector.IsAnyCutscenePlaying)
        {
            ClearPrompt();
            return;
        }

        ResolvePlayer();

        if (player == null)
        {
            return;
        }

        Vector3 offset = player.position - transform.position;
        offset.y = 0f;

        bool inRange = offset.sqrMagnitude <= radius * radius;

        if (!inRange)
        {
            ClearPrompt();
            return;
        }

        if (mode == QuestTriggerMode.EnterArea)
        {
            Fire();
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.SetPrompt(interactionPrompt);
            promptShown = true;
        }

        if (InteractionChoice.Pressed(this, interactionPrompt, name))
        {
            Fire();
        }
    }

    /// <summary>
    /// Menghitung objektif ini. Bisa dipanggil dari UnityEvent, misalnya
    /// saat minigame selesai.
    /// </summary>
    public void Fire()
    {
        if (AlreadyUsed || !QuestManager.IsActive(questId))
        {
            return;
        }

        PlayerPrefs.SetInt(SaveKey, 1);
        PlayerPrefs.Save();

        ClearPrompt();
        QuestManager.AddProgress(questId);
        onObjectiveCounted?.Invoke();
        RefreshVisibility();
    }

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

    private void ClearPrompt()
    {
        if (promptShown && GameHUD.Instance != null)
        {
            GameHUD.Instance.ClearPrompt();
        }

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

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        UnityEditor.Handles.color = new Color(0.4f, 0.8f, 1f, 0.9f);
        UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.up, radius);
    }
#endif
}

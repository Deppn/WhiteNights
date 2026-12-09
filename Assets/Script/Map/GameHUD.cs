using System.Collections;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

public class GameHUD : MonoBehaviour
{
    public static GameHUD Instance { get; private set; }

    [Header("Prompt Interaksi")]
    [SerializeField] private TMP_Text promptText;

    [Tooltip(
        "Prompt otomatis hilang jika trigger tidak memperbaruinya lagi."
    )]
    [Min(0.1f)]
    [SerializeField]
    private float promptAutoHideDelay = 0.35f;

    [Header("Notifikasi")]
    [SerializeField] private TMP_Text notificationText;

    [SerializeField] private float notificationDuration = 2.5f;

    [Header("Inventori")]
    [SerializeField] private GameObject inventoryPanel;

    [SerializeField] private TMP_Text inventoryText;

    [Header("Objective Ekspedisi")]
    [Tooltip(
        "Opsional. Kosong = dibuat otomatis di kiri atas dengan gaya teks prompt."
    )]
    [SerializeField] private TMP_Text objectiveText;

    [SerializeField] private string objectivePrefix = "Objective: ";

    private Coroutine notificationCoroutine;
    private string shownObjective;
    private float nextObjectiveRefreshTime;
    private InventoryManager inventoryManager;
    private float lastPromptRefreshTime = -1f;
    private bool promptIsVisible;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        FindPromptTextAutomatically();
    }

    private void Start()
    {
        inventoryManager = InventoryManager.Instance;

        if (inventoryManager != null)
        {
            inventoryManager.InventoryChanged += RefreshInventory;
            inventoryManager.MessageRaised += ShowNotification;
        }

        ClearPrompt();

        // Pelat bingkai tema di belakang prompt dan notifikasi (ikut ke teks tujuan,
        // yang dibuat dari salinan prompt).
        UiTextPlate.Attach(promptText);
        UiTextPlate.Attach(notificationText);

        if (notificationText != null)
        {
            notificationText.text = string.Empty;
            notificationText.gameObject.SetActive(false);
        }

        if (inventoryPanel != null)
        {
            inventoryPanel.SetActive(false);
        }

        RefreshInventory();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        ClearPrompt();
    }

    private void OnSceneLoaded(
        Scene scene,
        LoadSceneMode loadMode
    )
    {
        ClearPrompt();
    }

    private void Update()
    {
        if (
            promptIsVisible &&
            Time.unscaledTime - lastPromptRefreshTime >
            promptAutoHideDelay
        )
        {
            ClearPrompt();
        }

        if (PressedInventoryButton())
        {
            ToggleInventory();
        }

        if (Time.unscaledTime >= nextObjectiveRefreshTime)
        {
            nextObjectiveRefreshTime = Time.unscaledTime + 0.2f;
            RefreshObjective();
        }
    }

    private void RefreshObjective()
    {
        // Objektif perjalanan, ditambah quest sampingan yang di-Track di jurnal (J).
        string objective = string.Empty;
        // HUD field (FieldHUD) sudah menampilkan tujuan dan quest di kanan atas.
        // Battle punya HUD sendiri; tujuan di kiri atas menimpa tombol Speed/Guide.
        if (!StoryCutsceneDirector.IsAnyCutscenePlaying && !FieldHUD.Showing && BattleManager.instance == null)
        {
            string main = StoryObjective.Current;
            string tracked = QuestJournal.TrackedHudLine();
            objective = string.IsNullOrEmpty(main) ? string.Empty : objectivePrefix + main;
            if (!string.IsNullOrEmpty(tracked))
            {
                objective += (objective.Length > 0 ? "\n" : string.Empty) + "<size=85%>" + tracked + "</size>";
            }
        }

        if (objective == shownObjective)
        {
            return;
        }

        shownObjective = objective;

        TMP_Text label = ObjectiveLabel(!string.IsNullOrEmpty(objective));

        if (label == null)
        {
            return;
        }

        label.text = objective;

        label.gameObject.SetActive(!string.IsNullOrEmpty(objective));
    }

    /// <summary>
    /// Teks objective. Bila belum dipasang, dibuat sekali dari salinan teks
    /// prompt supaya font dan gayanya sama, ditempel di kiri atas canvas.
    /// </summary>
    private TMP_Text ObjectiveLabel(bool create)
    {
        if (objectiveText != null || !create || promptText == null)
        {
            return objectiveText;
        }

        Canvas canvas = promptText.canvas;
        Transform parent = canvas != null
            ? canvas.rootCanvas.transform
            : promptText.transform.parent;

        GameObject copy = Instantiate(promptText.gameObject, parent);
        copy.name = "Objective Text";

        RectTransform rect = (RectTransform)copy.transform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(32f, -28f);
        rect.sizeDelta = new Vector2(720f, 80f);

        objectiveText = copy.GetComponent<TMP_Text>();
        objectiveText.alignment = TextAlignmentOptions.TopLeft;
        objectiveText.raycastTarget = false;
        return objectiveText;
    }

    private void OnDestroy()
    {
        if (inventoryManager != null)
        {
            inventoryManager.InventoryChanged -= RefreshInventory;
            inventoryManager.MessageRaised -= ShowNotification;
        }

        if (Instance == this)
        {
            Instance = null;
        }
    }

    // Tas dibuka dengan Tab (sama dengan InventoryUIController). Panel teks lama ini
    // hanya cadangan bila InventoryUIController tidak ada, supaya Tab tidak membuka dua panel.
    private bool PressedInventoryButton()
    {
        if (InventoryUIController.Instance != null)
        {
            return false;
        }

#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.tabKey.wasPressedThisFrame
        )
        {
            return true;
        }
#endif

#if ENABLE_LEGACY_INPUT_MANAGER
        if (Input.GetKeyDown(KeyCode.Tab))
        {
            return true;
        }
#endif

        return false;
    }

    public void ToggleInventory()
    {
        if (inventoryPanel == null)
        {
            return;
        }

        bool newState = !inventoryPanel.activeSelf;
        inventoryPanel.SetActive(newState);

        if (newState)
        {
            RefreshInventory();
        }
    }

    public void RefreshInventory()
    {
        if (inventoryText == null)
        {
            return;
        }

        InventoryManager inventory = InventoryManager.Instance;

        if (inventory == null || inventory.Items.Count == 0)
        {
            inventoryText.text = "Inventory is empty.";
            return;
        }

        StringBuilder builder = new StringBuilder();

        builder.AppendLine("<b>INVENTORI</b>");
        builder.AppendLine();

        for (int i = 0; i < inventory.Items.Count; i++)
        {
            InventoryManager.InventoryEntry entry =
                inventory.Items[i];

            if (entry.item == null)
            {
                continue;
            }

            builder.Append("• ");
            builder.Append(entry.item.ItemName);

            if (entry.amount > 1)
            {
                builder.Append(" x");
                builder.Append(entry.amount);
            }

            builder.AppendLine();
        }

        inventoryText.text = builder.ToString();
    }

    public void SetPrompt(string message)
    {
        if (promptText == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(message))
        {
            ClearPrompt();
            return;
        }

        promptText.gameObject.SetActive(true);
        promptText.text = message.Replace("[E]", "[F]");
        lastPromptRefreshTime = Time.unscaledTime;
        promptIsVisible = true;
    }

    public void ClearPrompt()
    {
        if (promptText == null)
        {
            return;
        }

        promptText.text = string.Empty;
        promptText.gameObject.SetActive(false);
        lastPromptRefreshTime = -1f;
        promptIsVisible = false;
    }

    private void FindPromptTextAutomatically()
    {
        if (promptText != null)
        {
            return;
        }

        PersistentGameSystems systems =
            GetComponentInParent<PersistentGameSystems>();

        TMP_Text[] texts =
            systems != null
                ? systems.GetComponentsInChildren<TMP_Text>(true)
                : GetComponentsInParent<TMP_Text>(true);

        for (int i = 0; i < texts.Length; i++)
        {
            TMP_Text candidate = texts[i];

            if (
                candidate != null &&
                string.Equals(
                    candidate.gameObject.name,
                    "Interaction Text",
                    System.StringComparison.OrdinalIgnoreCase
                )
            )
            {
                promptText = candidate;
                return;
            }
        }
    }

    public void ShowNotification(string message)
    {
        if (notificationText == null)
        {
            return;
        }

        if (notificationCoroutine != null)
        {
            StopCoroutine(notificationCoroutine);
        }

        notificationCoroutine =
            StartCoroutine(NotificationRoutine(message));
    }

    private IEnumerator NotificationRoutine(string message)
    {
        notificationText.gameObject.SetActive(true);
        notificationText.text = message;

        yield return new WaitForSeconds(notificationDuration);

        notificationText.text = string.Empty;
        notificationText.gameObject.SetActive(false);

        notificationCoroutine = null;
    }
}

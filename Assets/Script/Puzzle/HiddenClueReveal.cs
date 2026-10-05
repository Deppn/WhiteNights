using UnityEngine;

[DisallowMultipleComponent]
public class HiddenClueReveal : MonoBehaviour
{
    [Header("Identitas Clue")]
    [Tooltip("Harus unik untuk setiap clue tersembunyi.")]
    [SerializeField]
    private string clueId =
        "HiddenClue_Scene1_Room1";

    [SerializeField]
    private bool saveDiscoveredState = true;

    [Header("Sihir Penerangan")]
    [Tooltip(
        "Kosongkan untuk dicari otomatis lewat " +
        "FindFirstObjectByType saat Awake."
    )]
    [SerializeField]
    private IlluminationSpellController illuminationSpell;

    [Header("Deteksi Jarak")]
    [Tooltip(
        "Collider trigger di sekitar clue. Simbol hanya muncul " +
        "ketika pemain berada di dalam area ini sambil cahaya " +
        "penerangan menyala."
    )]
    [SerializeField]
    private Collider revealTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [Header("Visual Tersembunyi")]
    [Tooltip(
        "Opsional. Isi jika simbol berupa SpriteRenderer di dunia " +
        "3D (mis. ukiran/tinta di dinding)."
    )]
    [SerializeField]
    private SpriteRenderer hiddenSpriteRenderer;

    [Tooltip(
        "Opsional. Isi jika simbol berupa elemen UI World Space " +
        "(CanvasGroup)."
    )]
    [SerializeField]
    private CanvasGroup hiddenCanvasGroup;

    [Header("Pengaturan Kemunculan")]
    [Min(0.01f)]
    [SerializeField]
    private float fadeSpeed = 2.5f;

    [Range(0f, 1f)]
    [SerializeField]
    private float minAlpha = 0f;

    [Range(0f, 1f)]
    [SerializeField]
    private float maxAlpha = 1f;

    [Tooltip(
        "Jika aktif, simbol tetap terlihat permanen setelah " +
        "pertama kali ditemukan (tidak perlu menyalakan cahaya lagi)."
    )]
    [SerializeField]
    private bool stayRevealedAfterFirstReveal = false;

    [Header("Notifikasi Pertama Kali")]
    [TextArea(2, 3)]
    [SerializeField]
    private string firstRevealMessage =
        "Sebuah simbol tersembunyi muncul di bawah cahaya.";

    private bool playerInRange;
    private bool hasBeenRevealed;
    private float currentAlpha;

    public bool HasBeenRevealed => hasBeenRevealed;

    private string SaveKey
    {
        get
        {
            string finalId = clueId;

            if (string.IsNullOrWhiteSpace(finalId))
            {
                finalId =
                    gameObject.scene.name + "_" + gameObject.name;
            }

            return "RevealedClue_" + finalId;
        }
    }

    private void Awake()
    {
        if (revealTrigger == null)
        {
            revealTrigger = GetComponent<Collider>();
        }

        if (
            revealTrigger != null &&
            !revealTrigger.isTrigger
        )
        {
            revealTrigger.isTrigger = true;
        }

        if (illuminationSpell == null)
        {
            illuminationSpell =
                Object.FindFirstObjectByType<IlluminationSpellController>();
        }
    }

    private void Start()
    {
        hasBeenRevealed =
            saveDiscoveredState &&
            PlayerPrefs.GetInt(SaveKey, 0) == 1;

        currentAlpha =
            hasBeenRevealed && stayRevealedAfterFirstReveal
                ? maxAlpha
                : minAlpha;

        ApplyAlpha(currentAlpha);
    }

    private void Update()
    {
        bool lightOn =
            illuminationSpell != null &&
            illuminationSpell.LightIsOn;

        bool targetVisible =
            (playerInRange && lightOn) ||
            (stayRevealedAfterFirstReveal && hasBeenRevealed);

        float targetAlpha = targetVisible ? maxAlpha : minAlpha;

        currentAlpha = Mathf.MoveTowards(
            currentAlpha,
            targetAlpha,
            fadeSpeed * Time.deltaTime
        );

        ApplyAlpha(currentAlpha);

        if (targetVisible && !hasBeenRevealed)
        {
            MarkRevealed();
        }
    }

    private void MarkRevealed()
    {
        hasBeenRevealed = true;

        if (saveDiscoveredState)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        if (!string.IsNullOrWhiteSpace(firstRevealMessage))
        {
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(firstRevealMessage);
            }
            else
            {
                Debug.Log(firstRevealMessage, this);
            }
        }
    }

    private void ApplyAlpha(float alpha)
    {
        if (hiddenSpriteRenderer != null)
        {
            Color color = hiddenSpriteRenderer.color;
            color.a = alpha;
            hiddenSpriteRenderer.color = color;
        }

        if (hiddenCanvasGroup != null)
        {
            hiddenCanvasGroup.alpha = alpha;
        }
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
        {
            return false;
        }

        if (other.CompareTag(playerTag))
        {
            return true;
        }

        Transform root = other.transform.root;
        return root != null && root.CompareTag(playerTag);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
        {
            playerInRange = true;
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            playerInRange = false;
        }
    }

    [ContextMenu("Reset Clue Ini")]
    public void ResetClueState()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        hasBeenRevealed = false;
        currentAlpha = minAlpha;
        ApplyAlpha(currentAlpha);

        Debug.Log(
            $"Status clue direset: {SaveKey}",
            this
        );
    }
}

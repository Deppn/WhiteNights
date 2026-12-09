using System.Collections.Generic;
using TMPro;
using UnityEngine;

#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

// Tempel di objek dunia yang cuma perlu diberi teks deskripsi (skull,
// lukisan, rak buku, dst) -- tidak memicu dialog/minigame/item apa pun.
// Prompt-nya hanya muncul saat InteractionModeController sedang di mode
// Inspect (scroll mouse untuk ganti mode). Bisa berdampingan dengan
// komponen interactable lain (mis. ProgressiveNPCDialogue) di objek yang
// sama -- keduanya otomatis saling menyingkir sesuai mode yang aktif.
[DisallowMultipleComponent]
public class InspectableObject : MonoBehaviour, IInspectable
{
    [Header("Teks Amati")]
    [Tooltip(
        "Isi 1 atau lebih. Kalau lebih dari 1 dan Randomize Text OFF, " +
        "teks berikutnya ditampilkan tiap kali diamati ulang (berhenti " +
        "di teks terakhir). Kalau Randomize Text ON, dipilih acak."
    )]
    [TextArea(2, 4)]
    [SerializeField]
    private List<string> inspectTexts = new List<string> { "..." };

    [SerializeField]
    private bool randomizeText = false;

    [Header("Trigger")]
    [SerializeField]
    private Collider interactionTrigger;

    [SerializeField]
    private string playerTag = "Player";

    [SerializeField]
    private string inspectPrompt = "[F] Examine";

    [SerializeField]
    private TMP_Text worldPromptText;

    [SerializeField]
    private bool useGameHUDFallback = true;

    [Min(0.05f)]
    [SerializeField]
    private float triggerContactTimeout = 0.25f;

    private readonly HashSet<Collider> playerColliders =
        new HashSet<Collider>();

    private bool promptContactActive;
    private float lastPlayerContactTime = -1f;
    private int sequentialIndex;

    private void Awake()
    {
        if (interactionTrigger == null)
        {
            interactionTrigger = GetComponent<Collider>();
        }

        if (
            interactionTrigger != null &&
            !interactionTrigger.isTrigger
        )
        {
            interactionTrigger.isTrigger = true;
        }
    }

    private void OnDisable()
    {
        playerColliders.Clear();
        promptContactActive = false;
        HideWorldPrompt();
    }

    private void Update()
    {
        ValidatePlayerContact();

        if (!IsInspectModeActive() || playerColliders.Count == 0)
        {
            if (promptContactActive)
            {
                HideWorldPrompt();
            }

            return;
        }

        if (InteractionModeController.IsUIBlocking())
        {
            HideWorldPrompt();
            return;
        }

        ShowWorldPrompt();

        if (InteractionChoice.Pressed(this, inspectPrompt, name))
        {
            PerformInspect();
        }
    }

    public string GetInspectText()
    {
        if (inspectTexts == null || inspectTexts.Count == 0)
        {
            return string.Empty;
        }

        if (randomizeText)
        {
            return inspectTexts[Random.Range(0, inspectTexts.Count)];
        }

        int index = Mathf.Clamp(
            sequentialIndex,
            0,
            inspectTexts.Count - 1
        );

        if (sequentialIndex < inspectTexts.Count - 1)
        {
            sequentialIndex++;
        }

        return inspectTexts[index];
    }

    private void PerformInspect()
    {
        string text = GetInspectText();

        if (string.IsNullOrWhiteSpace(text))
        {
            return;
        }

        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(text);
        }
        else
        {
            Debug.Log(text, this);
        }
    }

    private bool IsInspectModeActive()
    {
        return
            InteractionModeController.Instance != null &&
            InteractionModeController.Instance.CurrentMode ==
                InteractionMode.Inspect;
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
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;
    }

    private void OnTriggerStay(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Add(other);
        lastPlayerContactTime = Time.unscaledTime;
        promptContactActive = true;
    }

    private void OnTriggerExit(Collider other)
    {
        if (!IsPlayer(other))
        {
            return;
        }

        playerColliders.Remove(other);
        RemoveInvalidPlayerColliders();

        if (playerColliders.Count == 0)
        {
            promptContactActive = false;
            HideWorldPrompt();
        }
    }

    private void ValidatePlayerContact()
    {
        if (!promptContactActive)
        {
            return;
        }

        RemoveInvalidPlayerColliders();

        bool contactExpired =
            playerColliders.Count > 0 &&
            lastPlayerContactTime >= 0f &&
            Time.unscaledTime - lastPlayerContactTime >
            triggerContactTimeout;

        if (contactExpired)
        {
            playerColliders.Clear();
        }

        if (playerColliders.Count == 0)
        {
            promptContactActive = false;
            HideWorldPrompt();
        }
    }

    private void RemoveInvalidPlayerColliders()
    {
        playerColliders.RemoveWhere(
            collider =>
                collider == null ||
                !collider.enabled ||
                !collider.gameObject.activeInHierarchy
        );
    }

    private void ShowWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.gameObject.SetActive(true);
            worldPromptText.text = inspectPrompt;
        }
        else if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.SetPrompt(inspectPrompt);
        }
    }

    private void HideWorldPrompt()
    {
        if (worldPromptText != null)
        {
            worldPromptText.text = string.Empty;
            worldPromptText.gameObject.SetActive(false);
        }

        if (
            useGameHUDFallback &&
            GameHUD.Instance != null
        )
        {
            GameHUD.Instance.ClearPrompt();
        }
    }

    private bool InteractPressedThisFrame()
    {
#if ENABLE_INPUT_SYSTEM
        if (
            Keyboard.current != null &&
            Keyboard.current.fKey.wasPressedThisFrame
        )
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
}

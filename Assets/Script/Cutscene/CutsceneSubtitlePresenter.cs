using System.Collections;
using TMPro;
using UnityEngine;

[DisallowMultipleComponent]
public class CutsceneSubtitlePresenter : MonoBehaviour
{
    public static CutsceneSubtitlePresenter Instance { get; private set; }

    [Header("UI")]
    [SerializeField]
    private CanvasGroup subtitleCanvasGroup;

    [SerializeField]
    private TMP_Text speakerText;

    [SerializeField]
    private TMP_Text dialogueText;

    [Tooltip("Teks kecil seperti SPACE di kanan bawah. Boleh kosong.")]
    [SerializeField]
    private TMP_Text continueIndicatorText;

    [Header("Efek Teks")]
    [SerializeField]
    private bool useTypewriter = true;

    [Min(1f)]
    [SerializeField]
    private float charactersPerSecond = 45f;

    private Coroutine typeRoutine;

    public bool IsVisible { get; private set; }
    public bool IsTyping { get; private set; }

    private void Reset()
    {
        subtitleCanvasGroup = GetComponent<CanvasGroup>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        if (subtitleCanvasGroup == null)
        {
            subtitleCanvasGroup = GetComponent<CanvasGroup>();
        }

        HideLine();
    }

    public void ShowLine(string speaker, string dialogue)
    {
        if (speakerText != null)
        {
            speakerText.text = speaker ?? string.Empty;
            speakerText.gameObject.SetActive(
                !string.IsNullOrWhiteSpace(speaker)
            );
        }

        if (dialogueText == null)
        {
            return;
        }

        if (typeRoutine != null)
        {
            StopCoroutine(typeRoutine);
            typeRoutine = null;
        }

        SetVisible(true);

        dialogueText.text = dialogue ?? string.Empty;
        dialogueText.ForceMeshUpdate();

        if (!useTypewriter)
        {
            dialogueText.maxVisibleCharacters = int.MaxValue;
            IsTyping = false;
            SetContinueIndicator(true);
            return;
        }

        IsTyping = true;
        SetContinueIndicator(false);
        typeRoutine = StartCoroutine(TypeTextRoutine());
    }

    public void ShowMCLine(string dialogue)
    {
        ShowLine("MC", dialogue);
    }

    public void ShowNarration(string dialogue)
    {
        ShowLine(string.Empty, dialogue);
    }

    public void HideLine()
    {
        if (typeRoutine != null)
        {
            StopCoroutine(typeRoutine);
            typeRoutine = null;
        }

        IsTyping = false;
        SetContinueIndicator(false);

        if (dialogueText != null)
        {
            dialogueText.text = string.Empty;
            dialogueText.maxVisibleCharacters = int.MaxValue;
        }

        if (speakerText != null)
        {
            speakerText.text = string.Empty;
        }

        SetVisible(false);
    }

    public void CompleteCurrentLine()
    {
        if (!IsTyping || dialogueText == null)
        {
            return;
        }

        if (typeRoutine != null)
        {
            StopCoroutine(typeRoutine);
            typeRoutine = null;
        }

        dialogueText.maxVisibleCharacters = int.MaxValue;
        IsTyping = false;
        SetContinueIndicator(true);
    }

    private IEnumerator TypeTextRoutine()
    {
        dialogueText.maxVisibleCharacters = 0;

        int totalCharacters =
            dialogueText.textInfo.characterCount;

        float visibleCharacters = 0f;

        while (
            dialogueText != null &&
            dialogueText.maxVisibleCharacters < totalCharacters
        )
        {
            visibleCharacters +=
                charactersPerSecond * Time.unscaledDeltaTime;

            dialogueText.maxVisibleCharacters =
                Mathf.Min(
                    totalCharacters,
                    Mathf.FloorToInt(visibleCharacters)
                );

            yield return null;
        }

        typeRoutine = null;
        IsTyping = false;
        SetContinueIndicator(true);
    }

    private void SetVisible(bool visible)
    {
        IsVisible = visible;

        if (subtitleCanvasGroup == null)
        {
            return;
        }

        subtitleCanvasGroup.alpha = visible ? 1f : 0f;
        subtitleCanvasGroup.interactable = false;
        subtitleCanvasGroup.blocksRaycasts = false;
    }

    private void SetContinueIndicator(bool visible)
    {
        if (continueIndicatorText == null)
        {
            return;
        }

        continueIndicatorText.gameObject.SetActive(
            visible && IsVisible
        );
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}

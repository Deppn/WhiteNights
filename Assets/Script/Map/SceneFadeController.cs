using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-4000)]
public sealed class SceneFadeController : MonoBehaviour
{
    public static SceneFadeController Instance { get; private set; }

    [Header("Pengaturan Setelah Scene Dimuat")]
    [Tooltip(
        "Waktu layar tetap hitam setelah scene baru dimuat. " +
        "Memberikan waktu agar Player selesai dipindahkan ke Spawn Point."
    )]
    [Min(0f)]
    [SerializeField] private float postLoadBlackDelay = 0.25f;

    [Header("Canvas")]
    // Di bawah layar loading (LoadingScreen, 32100) yang tampil saat layar hitam.
    [SerializeField] private int sortingOrder = 32000;

    private CanvasGroup fadeCanvasGroup;
    private Image fadeImage;

    private Coroutine fadeCoroutine;

    private bool fadeOutAfterNextSceneLoad;
    private float nextFadeFromBlackDuration = 1f;

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.SubsystemRegistration
    )]
    private static void ResetStaticInstance()
    {
        Instance = null;
    }

    [RuntimeInitializeOnLoadMethod(
        RuntimeInitializeLoadType.BeforeSceneLoad
    )]
    private static void CreateAutomatically()
    {
        EnsureExists();
    }

    /// <summary>Layar hitam (sebagian atau penuh) sedang menutupi scene.</summary>
    public bool IsCovering => fadeCanvasGroup != null && fadeCanvasGroup.alpha > 0.01f;

    public static SceneFadeController EnsureExists()
    {
        if (Instance != null)
        {
            return Instance;
        }

        GameObject fadeObject =
            new GameObject("[Scene Fade Controller]");

        return fadeObject.AddComponent<SceneFadeController>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;

        transform.SetParent(null);
        DontDestroyOnLoad(gameObject);

        CreateFadeCanvas();

        SceneManager.sceneLoaded += HandleSceneLoaded;
    }

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= HandleSceneLoaded;

        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void CreateFadeCanvas()
    {
        Canvas canvas = GetComponent<Canvas>();

        if (canvas == null)
        {
            canvas = gameObject.AddComponent<Canvas>();
        }

        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        CanvasScaler canvasScaler =
            GetComponent<CanvasScaler>();

        if (canvasScaler == null)
        {
            canvasScaler =
                gameObject.AddComponent<CanvasScaler>();
        }

        canvasScaler.uiScaleMode =
            CanvasScaler.ScaleMode.ScaleWithScreenSize;

        canvasScaler.referenceResolution =
            new Vector2(1920f, 1080f);

        canvasScaler.matchWidthOrHeight = 0.5f;

        fadeCanvasGroup = GetComponent<CanvasGroup>();

        if (fadeCanvasGroup == null)
        {
            fadeCanvasGroup =
                gameObject.AddComponent<CanvasGroup>();
        }

        fadeCanvasGroup.alpha = 0f;
        fadeCanvasGroup.interactable = false;
        fadeCanvasGroup.blocksRaycasts = false;

        GameObject imageObject =
            new GameObject(
                "Black Fade",
                typeof(RectTransform),
                typeof(Image)
            );

        imageObject.transform.SetParent(
            transform,
            false
        );

        RectTransform imageRect =
            imageObject.GetComponent<RectTransform>();

        imageRect.anchorMin = Vector2.zero;
        imageRect.anchorMax = Vector2.one;
        imageRect.offsetMin = Vector2.zero;
        imageRect.offsetMax = Vector2.zero;
        imageRect.localScale = Vector3.one;

        fadeImage = imageObject.GetComponent<Image>();

        fadeImage.color = Color.black;
        fadeImage.raycastTarget = false;
    }

    public Coroutine FadeToBlack(
        float duration,
        float fadeFromBlackDuration = 1f
    )
    {
        fadeOutAfterNextSceneLoad = true;

        nextFadeFromBlackDuration =
            Mathf.Max(0f, fadeFromBlackDuration);

        return StartFade(
            1f,
            duration
        );
    }

    public Coroutine FadeFromBlack(float duration)
    {
        fadeOutAfterNextSceneLoad = false;

        return StartFade(
            0f,
            duration
        );
    }

    private Coroutine StartFade(
        float targetAlpha,
        float duration
    )
    {
        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        fadeCoroutine = StartCoroutine(
            FadeRoutine(
                targetAlpha,
                duration
            )
        );

        return fadeCoroutine;
    }

    private IEnumerator FadeRoutine(
        float targetAlpha,
        float duration
    )
    {
        if (fadeCanvasGroup == null)
        {
            yield break;
        }

        float startingAlpha =
            fadeCanvasGroup.alpha;

        if (duration <= 0f)
        {
            fadeCanvasGroup.alpha =
                targetAlpha;

            fadeCoroutine = null;
            yield break;
        }

        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float progress =
                Mathf.Clamp01(
                    elapsedTime / duration
                );

            fadeCanvasGroup.alpha =
                Mathf.Lerp(
                    startingAlpha,
                    targetAlpha,
                    progress
                );

            yield return null;
        }

        fadeCanvasGroup.alpha =
            targetAlpha;

        fadeCoroutine = null;
    }

    private void HandleSceneLoaded(
        Scene loadedScene,
        LoadSceneMode loadMode
    )
    {
        if (!fadeOutAfterNextSceneLoad)
        {
            return;
        }

        fadeOutAfterNextSceneLoad = false;

        if (fadeCoroutine != null)
        {
            StopCoroutine(fadeCoroutine);
        }

        fadeCoroutine = StartCoroutine(
            FadeAfterSceneLoaded()
        );
    }

    private IEnumerator FadeAfterSceneLoaded()
    {
        if (fadeCanvasGroup == null)
        {
            fadeCoroutine = null;
            yield break;
        }

        // Pastikan scene baru tetap tertutup hitam.
        fadeCanvasGroup.alpha = 1f;

        // Tunggu object scene baru dan sistem spawn.
        yield return null;
        yield return new WaitForEndOfFrame();

        if (postLoadBlackDelay > 0f)
        {
            yield return new WaitForSecondsRealtime(
                postLoadBlackDelay
            );
        }

        float startingAlpha =
            fadeCanvasGroup.alpha;

        float duration =
            nextFadeFromBlackDuration;

        if (duration <= 0f)
        {
            fadeCanvasGroup.alpha = 0f;
            fadeCoroutine = null;
            yield break;
        }

        float elapsedTime = 0f;

        while (elapsedTime < duration)
        {
            elapsedTime +=
                Time.unscaledDeltaTime;

            float progress =
                Mathf.Clamp01(
                    elapsedTime / duration
                );

            fadeCanvasGroup.alpha =
                Mathf.Lerp(
                    startingAlpha,
                    0f,
                    progress
                );

            yield return null;
        }

        fadeCanvasGroup.alpha = 0f;
        fadeCoroutine = null;
    }
}
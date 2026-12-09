using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Layar loading saat pindah scene (ScenePortal.TravelTo: portal, gerobak,
/// pulang, tidur, senja ke Village Night). Muncul di atas layar hitam:
/// nama tempat tujuan dengan ornamen, petunjuk acak, dan garis progres
/// keemasan, lalu hilang setelah scene dan titik spawn siap.
/// </summary>
public sealed class LoadingScreen : MonoBehaviour
{
    private static LoadingScreen instance;

    private static readonly string[] Tips =
    {
        "In dungeons, hit an enemy symbol first (left click / R) for a First Strike: the party moves first and the enemy takes an opening blow.",
        "Getting caught from behind means Ambushed. Face enemy symbols before they touch you.",
        "The whole party shares Glow. Strong skills have cooldowns, so plan each round.",
        "HP does not recover after a win. Rest in Ivo's bed before you set out.",
        "Press J to open the journal and Track the quest you want to follow.",
        "Lost? A golden trail of light leads to your tracked quest. Press V to show or hide it.",
        "Vault charms won in battle always stay in your bag, on top of the 3 village charms.",
        "Lost in the Vault? Choose Retreat to Entrance to fall back to the Pass Road with full HP.",
        "Hold Alt to show the cursor. Scroll to zoom the camera."
    };

    private CanvasGroup group;
    private TMP_Text title;
    private TMP_Text tip;
    private TMP_Text status;
    private Image bar;
    private float target;
    private bool hiding;

    public static void Show(string sceneName)
    {
        if (instance == null)
        {
            var go = new GameObject("[Loading Screen]");
            DontDestroyOnLoad(go);
            instance = go.AddComponent<LoadingScreen>();
            instance.Build();
            // Pengaman: scene baru selesai dimuat = layar loading ditutup, siapa pun pemanggilnya.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += (scene, mode) => Hide();
        }

        instance.StopAllCoroutines();
        instance.hiding = false;
        instance.target = 0f;
        instance.bar.fillAmount = 0f;
        instance.title.text = FieldHUD.LocationName(sceneName);
        instance.tip.text = Tips[Random.Range(0, Tips.Length)];
        instance.gameObject.SetActive(true);
        instance.StartCoroutine(instance.Fade(1f, 0.25f));
    }

    public static void SetProgress(float progress)
    {
        if (instance != null) instance.target = Mathf.Clamp01(progress);
    }

    /// <summary>Sembunyikan setelah titik spawn selesai (maks. 4 detik menunggu).</summary>
    public static void Hide()
    {
        if (instance == null || instance.hiding || !instance.gameObject.activeSelf) return;
        instance.hiding = true;
        instance.StartCoroutine(instance.HideRoutine());
    }

    private IEnumerator HideRoutine()
    {
        target = 1f;
        float waited = 0f;
        while (waited < 4f && PersistentPlayerRig.Instance != null && PersistentPlayerRig.Instance.IsSpawning)
        {
            waited += Time.unscaledDeltaTime;
            yield return null;
        }

        yield return new WaitForSecondsRealtime(0.15f);
        yield return Fade(0f, 0.35f);
        gameObject.SetActive(false);
    }

    private IEnumerator Fade(float to, float duration)
    {
        float from = group.alpha;
        for (float t = 0f; t < duration; t += Time.unscaledDeltaTime)
        {
            group.alpha = Mathf.Lerp(from, to, t / duration);
            yield return null;
        }

        group.alpha = to;
    }

    private void Update()
    {
        bar.fillAmount = Mathf.MoveTowards(bar.fillAmount, target, Time.unscaledDeltaTime * 1.5f);
        int dots = (int)(Time.unscaledTime * 2.5f) % 4;
        status.text = "Loading" + new string('.', dots);
    }

    private void Build()
    {
        var canvasObject = new GameObject("LoadingCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32100;
        var scaler = canvasObject.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasObject.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;
        var root = (RectTransform)canvasObject.transform;

        Image black = NewImage("Black", root, null);
        Stretch(black.rectTransform);
        black.color = new Color(0.02f, 0.02f, 0.03f, 1f);

        Image divider = NewImage("Divider", root, MedievalUITheme.Resolve("ui_divider"));
        Place(divider.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -6f), new Vector2(620f, 22f));
        if (divider.sprite == null) divider.color = new Color(0.95f, 0.83f, 0.54f, 0.5f);

        title = Text("Title", root, string.Empty, 46f, new Color32(255, 243, 205, 255), TextAlignmentOptions.Center);
        Place(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 46f), new Vector2(1400f, 70f));
        title.characterSpacing = 6f;

        tip = Text("Tip", root, string.Empty, 22f, new Color32(201, 182, 138, 255), TextAlignmentOptions.Top);
        Place(tip.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, -70f), new Vector2(1100f, 80f));
        tip.textWrappingMode = TextWrappingModes.Normal;

        Image back = NewImage("BarBack", root, null);
        Place(back.rectTransform, new Vector2(1f, 0f), new Vector2(-260f, 60f), new Vector2(360f, 3f));
        back.color = new Color(1f, 1f, 1f, 0.12f);
        bar = NewImage("Bar", back.rectTransform, null);
        Stretch(bar.rectTransform);
        bar.color = new Color(0.95f, 0.83f, 0.54f, 0.9f);
        bar.type = Image.Type.Filled;
        bar.fillMethod = Image.FillMethod.Horizontal;
        bar.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));

        status = Text("Status", root, "Loading", 22f, new Color32(242, 212, 138, 255), TextAlignmentOptions.Right);
        Place(status.rectTransform, new Vector2(1f, 0f), new Vector2(-260f, 84f), new Vector2(360f, 30f));
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.raycastTarget = false;
        return image;
    }

    private static TMP_Text Text(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
    {
        var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        text.transform.SetParent(parent, false);
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static void Place(RectTransform rect, Vector2 anchor, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Kredit penutup setelah N7_05_Ending (Village Night). Layar memudar ke
/// hitam, judul muncul, daftar kredit bergulir, lalu permainan disimpan
/// sebagai tamat (stage 7 sudah diatur N7_05) dengan titik lanjut di pagi
/// hari Village Day, dan kembali ke Mainmenu.
/// Enter/Spasi/klik mempercepat gulir; tahan Esc untuk melewati.
/// Isi baris kredit bisa diubah di Inspector (Lines).
/// </summary>
[DisallowMultipleComponent]
public sealed class EndingCredits : MonoBehaviour
{
    public string title = "White Nights";
    public string subtitle = "The seventh night";

    [TextArea(2, 4)]
    public string[] lines =
    {
        "<size=70%><color=#C9B68A>STORY, DESIGN AND PROGRAMMING</color></size>\nDeven Yudinho  (535230035)",
        "<size=70%><color=#C9B68A>CAST</color></size>\nIvo, the lamplighter\nWren\nCorin\nNesta · Halm · Mara · Pip · Greta · Odell · Tobin · Lotte · Hilde · Aldric",
        "<size=70%><color=#C9B68A>ENVIRONMENT ART</color></size>\nWindHaven by PrinceCreates\nPOLYGON Dungeon by Synty Studios\nFantasy Forest Environment",
        "<size=70%><color=#C9B68A>USER INTERFACE</color></size>\nFantasy GUI pack\nWenrexa Big UI Minimalism icons\nTrajan Pro · Iowan Old Style",
        "<size=70%><color=#C9B68A>MUSIC AND SOUND</color></size>\nLocation, battle and theme music packs\nInventory and magic sound effect packs",
        "<size=70%><color=#C9B68A>MADE WITH</color></size>\nUnity 6",
        "Thank you for staying awake with us."
    };

    [Header("Waktu")]
    [Min(0.1f)] public float fadeIn = 2.5f;
    [Min(0f)] public float titleHold = 4f;
    [Min(1f)] public float scrollSpeed = 55f;
    [Min(0f)] public float endHold = 3f;

    [Header("Setelah kredit")]
    public string continueScene = "Village Day";
    public string continueSpawnId = "Home_Morning";
    public string mainMenuScene = "Mainmenu";

    public static bool IsRolling { get; private set; }

    private bool started;
    private CanvasGroup group;
    private RectTransform scroll;
    private TMP_Text titleText;
    private float skipHeld;

    public void Play()
    {
        if (started) return;
        started = true;
        StartCoroutine(Roll());
    }

    private IEnumerator Roll()
    {
        IsRolling = true;
        Build();

        for (float t = 0f; t < fadeIn; t += Time.unscaledDeltaTime)
        {
            group.alpha = t / fadeIn;
            yield return null;
        }

        group.alpha = 1f;
        AudioDirector.Play("victory");

        for (float t = 0f; t < titleHold && !Skipped(); t += Time.unscaledDeltaTime)
        {
            titleText.alpha = Mathf.Clamp01(t / 1.5f);
            yield return null;
        }

        titleText.alpha = 1f;
        float end = scroll.rect.height + 1200f;
        while (scroll.anchoredPosition.y < end && !Skipped())
        {
            float fast = Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0) ? 5f : 1f;
            scroll.anchoredPosition += Vector2.up * (scrollSpeed * fast * Time.unscaledDeltaTime);
            titleText.alpha = Mathf.Clamp01(1f - scroll.anchoredPosition.y / 500f);
            yield return null;
        }

        for (float t = 0f; t < endHold && !Skipped(); t += Time.unscaledDeltaTime) yield return null;

        Finish();
    }

    private bool Skipped()
    {
        skipHeld = Input.GetKey(KeyCode.Escape) ? skipHeld + Time.unscaledDeltaTime : 0f;
        return skipHeld > 0.8f;
    }

    private void Finish()
    {
        // Tamat: lanjutkan dari pagi hari di rumah Ivo (stage 7 = sesudah tamat).
        if (GameProgressManager.Instance != null)
            GameProgressManager.Instance.SaveDestination(continueScene, continueSpawnId);
        PlayerPrefs.SetInt("WhiteNights_GameCleared", 1);
        PlayerPrefs.Save();
        IsRolling = false;
        Time.timeScale = 1f;
        SceneManager.LoadScene(mainMenuScene);
    }

    private void OnDestroy()
    {
        IsRolling = false;
    }

    private void Build()
    {
        var root = new GameObject("EndingCreditsCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(CanvasGroup));
        root.transform.SetParent(transform, false);
        var canvas = root.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 950;
        var scaler = root.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        group = root.GetComponent<CanvasGroup>();
        group.alpha = 0f;
        group.blocksRaycasts = true;

        var black = new GameObject("Black", typeof(RectTransform), typeof(Image));
        black.transform.SetParent(root.transform, false);
        black.GetComponent<Image>().color = Color.black;
        Stretch((RectTransform)black.transform);

        titleText = Text("Title", root.transform, title.ToUpperInvariant() + "\n<size=40%><color=#C9B68A>" + subtitle + "</color></size>", 96);
        var titleRect = titleText.rectTransform;
        titleRect.anchorMin = titleRect.anchorMax = new Vector2(0.5f, 0.5f);
        titleRect.sizeDelta = new Vector2(1600f, 400f);
        titleText.alpha = 0f;

        var viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
        viewport.transform.SetParent(root.transform, false);
        Stretch((RectTransform)viewport.transform);

        scroll = new GameObject("Scroll", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter)).GetComponent<RectTransform>();
        scroll.SetParent(viewport.transform, false);
        scroll.anchorMin = scroll.anchorMax = new Vector2(0.5f, 0f);
        scroll.pivot = new Vector2(0.5f, 1f);
        scroll.sizeDelta = new Vector2(1400f, 0f);
        scroll.anchoredPosition = new Vector2(0f, -40f);
        var layout = scroll.GetComponent<VerticalLayoutGroup>();
        layout.spacing = 90f;
        layout.childAlignment = TextAnchor.UpperCenter;
        layout.childControlHeight = true;
        layout.childControlWidth = true;
        layout.childForceExpandHeight = false;
        scroll.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // Logo FTI UNTAR dan Game Development, lalu pengembang dan dosen pembimbing
        // (teks dan logo dari aset Resources/GameInfo).
        var logos = new GameObject("Logos", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
        logos.transform.SetParent(scroll, false);
        logos.GetComponent<LayoutElement>().preferredHeight = 260f;
        var row = logos.GetComponent<HorizontalLayoutGroup>();
        row.spacing = 60f;
        row.childAlignment = TextAnchor.MiddleCenter;
        row.childControlWidth = row.childControlHeight = true;
        row.childForceExpandWidth = row.childForceExpandHeight = false;
        GameInfo info = GameInfo.Current;
        Logo(logos.transform, info.FacultyLogo);
        Logo(logos.transform, info.GameDevLogo);

        foreach (string line in lines)
        {
            // Nama panggilan lama diganti nama asli.
            Text("Line", scroll, line.Replace("\nDeppn", "\n" + info.developer), 44);
            if (line.Contains("STORY, DESIGN AND PROGRAMMING"))
                Text("Supervisors", scroll, "<size=70%><color=#C9B68A>SUPERVISORS</color></size>\n" + info.supervisors, 44);
        }

        Canvas.ForceUpdateCanvases();
        LayoutRebuilder.ForceRebuildLayoutImmediate(scroll);
    }

    private static void Logo(Transform parent, Texture2D tex)
    {
        if (tex == null) return;
        var go = new GameObject(tex.name, typeof(RectTransform), typeof(RawImage), typeof(LayoutElement));
        go.transform.SetParent(parent, false);
        go.GetComponent<RawImage>().texture = tex;
        go.GetComponent<RawImage>().raycastTarget = false;
        var size = go.GetComponent<LayoutElement>();
        size.preferredHeight = 240f;
        size.preferredWidth = 240f * tex.width / tex.height;
    }

    private static TMP_Text Text(string name, Transform parent, string value, float size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = MedievalUITheme.Parchment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

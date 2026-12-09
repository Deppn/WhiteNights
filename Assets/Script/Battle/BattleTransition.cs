using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Transisi masuk battle: layar field difoto, retak dengan cahaya emas, lalu pecah menjadi
/// kepingan yang beterbangan bersama bara dan cincin cahaya. Scene battle dimuat di balik
/// layar hitam, lalu tampil dengan cincin cahaya yang melebar.
/// Angka dan warna diatur di Resources/BattleRules (bagian "Transisi masuk battle").
/// </summary>
public sealed class BattleTransition : MonoBehaviour
{
    public static bool IsPlaying { get; private set; }

    private static BattleTransition instance;
    private static Sprite dotSprite;
    private static Sprite ringSprite;

    private Canvas canvas;
    private RectTransform root;

    private sealed class Piece
    {
        public RectTransform rect;
        public Graphic graphic;
        public Vector2 velocity;
        public float spin;
        public float startScale;
        public float endScale;
        public Color color;
    }

    /// <summary>Mulai transisi lalu muat scene battle. False bila transisi dimatikan (pemanggil memuat sendiri).</summary>
    public static bool Play(string sceneName)
    {
        BattleRules rules = BattleRules.Current;
        if (rules == null || !rules.battleTransition || IsPlaying || string.IsNullOrWhiteSpace(sceneName)) return false;

        Ensure();
        instance.StartCoroutine(instance.Run(sceneName.Trim(), rules));
        return true;
    }

    private static void Ensure()
    {
        if (instance != null) return;

        var go = new GameObject("[Battle Transition]", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        DontDestroyOnLoad(go);
        instance = go.AddComponent<BattleTransition>();
        instance.canvas = go.GetComponent<Canvas>();
        instance.canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        instance.canvas.sortingOrder = 1250;
        instance.canvas.enabled = false;
        instance.root = (RectTransform)go.transform;
    }

    private IEnumerator Run(string sceneName, BattleRules rules)
    {
        IsPlaying = true;
        if (PersistentPlayerRig.Instance != null) PersistentPlayerRig.Instance.FreezeMovementForBattle();

        yield return new WaitForEndOfFrame();
        Texture2D shot = null;
        try { shot = ScreenCapture.CaptureScreenshotAsTexture(); } catch { shot = null; }

        var fx = new GameObject("Fx", typeof(RectTransform)).GetComponent<RectTransform>();
        fx.SetParent(root, false);
        Stretch(fx);
        canvas.enabled = true;

        Color glowColor = rules.transitionGlow;
        Image black = NewImage("Black", fx, null, Color.black);
        Stretch(black.rectTransform);
        SetAlpha(black, shot != null ? 0f : 1f);

        Image glow = NewImage("Glow", fx, DotSprite(), glowColor);
        Stretch(glow.rectTransform);
        glow.rectTransform.offsetMin = new Vector2(-Screen.width * 0.25f, -Screen.height * 0.25f);
        glow.rectTransform.offsetMax = new Vector2(Screen.width * 0.25f, Screen.height * 0.25f);
        SetAlpha(glow, 0f);

        // Kepingan foto layar.
        var tiles = new List<Piece>();
        var tileLayer = new GameObject("Tiles", typeof(RectTransform)).GetComponent<RectTransform>();
        tileLayer.SetParent(fx, false);
        Stretch(tileLayer);
        float width = Mathf.Max(1f, root.rect.width);
        float height = Mathf.Max(1f, root.rect.height);
        Vector2 center = new Vector2(width, height) * 0.5f;
        if (shot != null)
        {
            int cols = Mathf.Clamp(rules.transitionColumns, 4, 16);
            int rows = Mathf.Max(3, Mathf.RoundToInt(cols * height / width));
            Vector2 size = new Vector2(width / cols, height / rows);
            for (int r = 0; r < rows; r++)
            {
                for (int c = 0; c < cols; c++)
                {
                    var raw = new GameObject("Tile", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
                    raw.transform.SetParent(tileLayer, false);
                    raw.raycastTarget = false;
                    raw.texture = shot;
                    raw.uvRect = new Rect((float)c / cols, (float)r / rows, 1f / cols, 1f / rows);
                    RectTransform rect = raw.rectTransform;
                    rect.anchorMin = rect.anchorMax = Vector2.zero;
                    rect.pivot = new Vector2(0.5f, 0.5f);
                    rect.sizeDelta = size + Vector2.one;
                    rect.anchoredPosition = new Vector2((c + 0.5f) * size.x, (r + 0.5f) * size.y);

                    Vector2 away = rect.anchoredPosition - center;
                    float distance = away.magnitude / center.magnitude;
                    Vector2 dir = away.sqrMagnitude > 1f ? away.normalized : Random.insideUnitCircle.normalized;
                    tiles.Add(new Piece
                    {
                        rect = rect,
                        graphic = raw,
                        velocity = dir * Random.Range(500f, 1100f) * (0.6f + distance) + new Vector2(Random.Range(-120f, 120f), Random.Range(150f, 420f)),
                        spin = Random.Range(160f, 520f) * (Random.value < 0.5f ? -1f : 1f),
                        startScale = 1f,
                        endScale = Random.Range(0.35f, 0.7f),
                        color = Color.white
                    });
                }
            }
        }

        Image flash = NewImage("Flash", fx, null, new Color(1f, 0.97f, 0.88f, 0f));
        Stretch(flash.rectTransform);
        AudioDirector.Play("hit_heavy", 0.6f);

        // 1. Retak: kepingan menyusut sedikit sehingga celah emas terlihat, layar bergetar.
        float crack = Mathf.Max(0f, rules.transitionCrackTime);
        var tilt = new float[tiles.Count];
        for (int i = 0; i < tilt.Length; i++) tilt[i] = Random.Range(-2.5f, 2.5f);
        for (float t = 0f; t < crack; t += Time.unscaledDeltaTime)
        {
            float k = t / crack;
            float ease = 1f - (1f - k) * (1f - k);
            SetAlpha(flash, 0.65f * (1f - k) * (1f - k));
            SetAlpha(glow, ease);
            for (int i = 0; i < tiles.Count; i++)
            {
                tiles[i].rect.localScale = Vector3.one * (1f - 0.045f * ease);
                tiles[i].rect.localRotation = Quaternion.Euler(0f, 0f, tilt[i] * ease);
            }
            fx.anchoredPosition = Random.insideUnitCircle * 9f * (1f - k);
            yield return null;
        }
        fx.anchoredPosition = Vector2.zero;
        SetAlpha(flash, 0f);

        // Scene battle mulai dimuat di belakang selagi kepingan beterbangan.
        AsyncOperation load = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Single);
        if (load != null) load.allowSceneActivation = false;

        // 2. Pecah: kepingan terlempar, bara memercik, cincin cahaya melebar.
        AudioDirector.Play("brighten", 0.8f);
        List<Piece> embers = SpawnEmbers(fx, center, glowColor, 46, 900f);
        Image ring = NewImage("Ring", fx, RingSprite(), glowColor);
        ring.rectTransform.anchorMin = ring.rectTransform.anchorMax = Vector2.zero;
        ring.rectTransform.anchoredPosition = center;
        float shatter = Mathf.Max(0.1f, rules.transitionShatterTime);
        float ringSize = Mathf.Max(width, height) * 1.6f;
        for (float t = 0f; t < shatter; t += Time.unscaledDeltaTime)
        {
            float k = t / shatter;
            float dt = Time.unscaledDeltaTime;
            SetAlpha(black, Mathf.Clamp01(k * 2.2f));
            SetAlpha(glow, Mathf.Clamp01(1f - k * 1.4f));
            ring.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(80f, ringSize, 1f - (1f - k) * (1f - k));
            SetAlpha(ring, Mathf.Clamp01(1f - k * 1.3f));
            foreach (Piece p in tiles)
            {
                p.velocity += Vector2.down * 2400f * dt;
                p.rect.anchoredPosition += p.velocity * dt;
                p.rect.localRotation *= Quaternion.Euler(0f, 0f, p.spin * dt);
                p.rect.localScale = Vector3.one * Mathf.Lerp(p.startScale * 0.955f, p.endScale, k);
                SetAlpha(p.graphic, Mathf.Clamp01((1f - k) / 0.45f));
            }
            StepEmbers(embers, dt, k);
            yield return null;
        }
        Destroy(tileLayer.gameObject);
        Destroy(ring.gameObject);
        SetAlpha(black, 1f);
        SetAlpha(glow, 0f);
        foreach (Piece p in embers) if (p.rect != null) Destroy(p.rect.gameObject);

        if (load != null)
        {
            while (load.progress < 0.9f) yield return null;
            load.allowSceneActivation = true;
            while (!load.isDone) yield return null;
        }
        else
        {
            SceneManager.LoadScene(sceneName);
            yield return null;
        }
        if (shot != null) Destroy(shot);

        // Beri BattleSetup waktu menyiapkan party dan musuh.
        yield return new WaitForSecondsRealtime(0.2f);

        // 3. Tampil: layar hitam memudar dari cincin cahaya di tengah.
        Image ring2 = NewImage("Ring", fx, RingSprite(), glowColor);
        ring2.rectTransform.anchorMin = ring2.rectTransform.anchorMax = Vector2.zero;
        ring2.rectTransform.anchoredPosition = center;
        List<Piece> sparks = SpawnEmbers(fx, center, glowColor, 26, 600f);
        float reveal = Mathf.Max(0.1f, rules.transitionRevealTime);
        for (float t = 0f; t < reveal; t += Time.unscaledDeltaTime)
        {
            float k = t / reveal;
            SetAlpha(black, 1f - k * k);
            ring2.rectTransform.sizeDelta = Vector2.one * Mathf.Lerp(60f, ringSize, k);
            SetAlpha(ring2, 1f - k);
            StepEmbers(sparks, Time.unscaledDeltaTime, k);
            yield return null;
        }

        Destroy(fx.gameObject);
        canvas.enabled = false;
        IsPlaying = false;
    }

    private static List<Piece> SpawnEmbers(RectTransform parent, Vector2 center, Color color, int count, float speed)
    {
        var list = new List<Piece>(count);
        for (int i = 0; i < count; i++)
        {
            Color c = Color.Lerp(color, Color.white, Random.Range(0f, 0.5f));
            Image dot = NewImage("Ember", parent, DotSprite(), c);
            RectTransform rect = dot.rectTransform;
            rect.anchorMin = rect.anchorMax = Vector2.zero;
            rect.sizeDelta = Vector2.one * Random.Range(8f, 26f);
            rect.anchoredPosition = center + Random.insideUnitCircle * 40f;
            list.Add(new Piece
            {
                rect = rect,
                graphic = dot,
                velocity = Random.insideUnitCircle.normalized * Random.Range(speed * 0.3f, speed),
                spin = 0f,
                startScale = 1f,
                endScale = Random.Range(0.2f, 0.6f),
                color = c
            });
        }
        return list;
    }

    private static void StepEmbers(List<Piece> embers, float dt, float k)
    {
        foreach (Piece p in embers)
        {
            if (p.rect == null) continue;
            p.velocity *= Mathf.Max(0f, 1f - 2.2f * dt);
            p.velocity += Vector2.up * 90f * dt;
            p.rect.anchoredPosition += p.velocity * dt;
            p.rect.localScale = Vector3.one * Mathf.Lerp(p.startScale, p.endScale, k);
            SetAlpha(p.graphic, 1f - k);
        }
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.transform.SetParent(parent, false);
        image.sprite = sprite;
        image.color = color;
        image.raycastTarget = false;
        return image;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static void SetAlpha(Graphic graphic, float alpha)
    {
        if (graphic == null) return;
        Color c = graphic.color;
        c.a = alpha;
        graphic.color = c;
    }

    private static Sprite DotSprite()
    {
        if (dotSprite != null) return dotSprite;
        dotSprite = MakeSprite(64, d => Mathf.Pow(Mathf.Clamp01(1f - d), 2f));
        return dotSprite;
    }

    private static Sprite RingSprite()
    {
        if (ringSprite != null) return ringSprite;
        ringSprite = MakeSprite(256, d => Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.08f) + 0.25f * Mathf.Clamp01(1f - Mathf.Abs(d - 0.9f) / 0.3f));
        return ringSprite;
    }

    private static Sprite MakeSprite(int size, System.Func<float, float> alphaAtDistance)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        var pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Mathf.Sqrt((x - half) * (x - half) + (y - half) * (y - half)) / half;
                byte a = (byte)(Mathf.Clamp01(alphaAtDistance(d)) * 255f);
                pixels[y * size + x] = new Color32(255, 255, 255, a);
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}

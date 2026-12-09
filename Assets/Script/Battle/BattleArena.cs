using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Latar battle sesuai area asal (BattleState.returnScene): aula Vault untuk
/// Dungeon, lapangan hutan untuk Forest/Village. Arena dibangun editor
/// (BattleArenaBuilder, bridge setup-battle-arena); ruangan lama (Room 5)
/// hanya dipakai kalau tidak ada tema yang cocok. Warna kabut dan obor ikut
/// suasana area asal yang dicatat BattleState.fieldMood.
/// </summary>
[DefaultExecutionOrder(-200)]
public sealed class BattleArena : MonoBehaviour
{
    [System.Serializable]
    public struct FieldMood
    {
        public bool valid;
        public bool fog;
        public Color fogColor;
        public Color ambient;

        public static FieldMood Capture() => new FieldMood
        {
            valid = true,
            fog = RenderSettings.fog,
            fogColor = RenderSettings.fogColor,
            ambient = RenderSettings.ambientMode == AmbientMode.Flat ? RenderSettings.ambientLight : RenderSettings.ambientSkyColor
        };
    }

    [System.Serializable]
    public sealed class Theme
    {
        public string id;
        public GameObject root;
        public string[] scenePrefixes;
        public Material skybox;
        public Color fogColor = Color.black;
        public float fogStart = 16f;
        public float fogEnd = 60f;
        public Color ambientSky = Color.gray;
        public Color ambientEquator = Color.gray;
        public Color ambientGround = Color.black;
        public Color sunColor = Color.white;
        public float sunIntensity = 1f;
        public Vector3 sunEuler = new Vector3(45f, 0f, 0f);
        [Range(0f, 1f)] public float fieldTint = 0.5f;
        public Light[] accentLights;
    }

    public Theme[] themes;
    public string fallbackTheme = "vault";
    public GameObject[] legacyRoots;
    public Camera battleCamera;
    public Light sun;

    private Theme active;
    private Color[] accentBase;

    public Theme Active => active;

    private void Awake()
    {
        active = Pick(BattleState.returnScene);
        ShowOnly(active);
        ApplyMood(active);
    }

    // Scene aktif menerapkan RenderSettings-nya sendiri saat menjadi aktif,
    // jadi suasana dipasang lagi sebelum frame pertama.
    private void Start() => ApplyMood(active);

    public Theme Pick(string sceneName)
    {
        if (themes == null) return null;
        Theme fallback = null;
        foreach (Theme theme in themes)
        {
            if (theme == null || theme.root == null) continue;
            if (theme.id == fallbackTheme) fallback = theme;
            if (string.IsNullOrEmpty(sceneName) || theme.scenePrefixes == null) continue;
            foreach (string prefix in theme.scenePrefixes)
                if (!string.IsNullOrEmpty(prefix) && sceneName.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase))
                    return theme;
        }

        return fallback;
    }

    public void ShowOnly(Theme theme)
    {
        foreach (Theme other in themes)
            if (other != null && other.root != null) other.root.SetActive(other == theme);
        foreach (GameObject legacy in legacyRoots)
            if (legacy != null) legacy.SetActive(theme == null);
    }

    public void ApplyMood(Theme theme)
    {
        if (theme == null) return;
        FieldMood mood = BattleState.fieldMood;
        float tint = mood.valid ? theme.fieldTint : 0f;
        Color fog = Color.Lerp(theme.fogColor, mood.fogColor, tint);

        RenderSettings.skybox = theme.skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = fog;
        RenderSettings.fogStartDistance = theme.fogStart;
        RenderSettings.fogEndDistance = theme.fogEnd;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Color.Lerp(theme.ambientSky, Brighten(mood.ambient, theme.ambientSky.maxColorComponent), tint * 0.5f);
        RenderSettings.ambientEquatorColor = theme.ambientEquator;
        RenderSettings.ambientGroundColor = theme.ambientGround;

        if (battleCamera != null)
        {
            battleCamera.clearFlags = theme.skybox != null ? CameraClearFlags.Skybox : CameraClearFlags.SolidColor;
            battleCamera.backgroundColor = fog;
        }

        if (sun != null)
        {
            sun.color = theme.sunColor;
            sun.intensity = theme.sunIntensity;
            sun.transform.rotation = Quaternion.Euler(theme.sunEuler);
        }

        // Obor: hangat, sedikit ke warna kabut area (ungu di Dungeon 5.1, hijau-biru di 2.1).
        if (theme.accentLights == null) return;
        if (accentBase == null || accentBase.Length != theme.accentLights.Length)
        {
            accentBase = new Color[theme.accentLights.Length];
            for (int i = 0; i < accentBase.Length; i++)
                accentBase[i] = theme.accentLights[i] != null ? theme.accentLights[i].color : Color.white;
        }

        for (int i = 0; i < theme.accentLights.Length; i++)
            if (theme.accentLights[i] != null)
                theme.accentLights[i].color = Color.Lerp(accentBase[i], Brighten(mood.fogColor, 1f), tint * 0.45f);
    }

    private static Color Brighten(Color color, float peak)
    {
        float max = color.maxColorComponent;
        if (max <= 0.001f) return color;
        Color result = color * (peak / max);
        result.a = 1f;
        return result;
    }
}

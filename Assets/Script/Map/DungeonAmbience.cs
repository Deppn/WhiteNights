using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Suasana dungeon per scene, dipasang oleh Tools > Expedition > Dungeon >
/// Pasang Efek Suasana (bridge setup-ambience):
/// - Post-processing kamera dinyalakan selama di scene ini (vignette,
///   gradasi warna per area; tanpa bloom, depth of field, film
///   grain, atau chromatic aberration supaya gambar tetap tajam) lewat
///   Volume di bawah objek ini, lalu dikembalikan saat keluar.
/// - Partikel di Follow Root (tetes air, debu angin) mengikuti
///   pemain dan tetap rendah di dekat lantai, jauh dari kamera.
/// - Tanpa bara obor atau partikel bercahaya yang melayang ke kamera.
/// - Suara ambience dibuat prosedural (dengung ruangan, angin, tetes air),
///   karena proyek belum punya file audio; bisa diganti Custom Loop.
/// </summary>
[DisallowMultipleComponent]
public sealed class DungeonAmbience : MonoBehaviour
{
    public enum Area
    {
        Reception,
        Junction,
        Sluice,
        Windhaven,
        FarEnd
    }

    public Area area;

    [Header("Post-processing")]
    [Tooltip("Nyalakan post-processing kamera selama di scene ini.")]
    public bool enablePostProcessing = true;
    public Volume volume;

    [Header("Latar kamera")]
    [Tooltip("Selama di dungeon kamera dibersihkan dengan warna kabut yang digelapkan, bukan langit: celah kecil di sambungan dinding/atap tampak seperti bayangan.")]
    public bool darkBackground = true;

    [Header("Partikel yang mengikuti pemain")]
    public Transform followRoot;
    [Min(0.1f)] public float followSharpness = 4f;

    [Header("Suara (prosedural, tanpa file audio)")]
    public bool ambientSound = true;
    [Range(0f, 1f)] public float roomToneVolume = 0.18f;
    [Range(0f, 1f)] public float wind;
    [Range(0f, 1f)] public float drone;
    [Range(0f, 1f)] public float dripVolume = 0.25f;
    [Min(0f)] public float dripsPerMinute = 8f;
    [Tooltip("Opsional: loop ambience sendiri, menggantikan dengung prosedural.")]
    public AudioClip customLoop;

    private UniversalAdditionalCameraData cameraData;
    private bool previousPostProcessing;
    private bool previousDithering;
    private Camera darkened;
    private CameraClearFlags previousClear;
    private Color previousBackground;
    private Transform player;
    private AudioSource loopSource;
    private AudioSource dripSource;
    private readonly List<AudioClip> drips = new List<AudioClip>();
    private float nextDrip;

    private void Start()
    {
        if (enablePostProcessing) EnablePostProcessing();
        if (darkBackground) DarkenBackground();
        if (ambientSound) StartAudio();
        SnapFollowRoot();
    }

    private void OnDestroy()
    {
        if (cameraData != null)
        {
            cameraData.renderPostProcessing = previousPostProcessing;
            cameraData.dithering = previousDithering;
        }

        if (darkened != null)
        {
            darkened.clearFlags = previousClear;
            darkened.backgroundColor = previousBackground;
        }

        foreach (AudioClip clip in drips) Destroy(clip);
        if (loopSource != null && loopSource.clip != customLoop) Destroy(loopSource.clip);
    }

    // -------------------
    // Post-processing
    // -------------------
    private void EnablePostProcessing()
    {
        Camera view = PersistentPlayerRig.Instance != null && PersistentPlayerRig.Instance.MainCamera != null
            ? PersistentPlayerRig.Instance.MainCamera
            : Camera.main;
        if (view == null) return;

        cameraData = view.GetUniversalAdditionalCameraData();
        previousPostProcessing = cameraData.renderPostProcessing;
        previousDithering = cameraData.dithering;
        cameraData.renderPostProcessing = true;
        cameraData.dithering = true;
    }

    private void DarkenBackground()
    {
        Camera view = PersistentPlayerRig.Instance != null && PersistentPlayerRig.Instance.MainCamera != null
            ? PersistentPlayerRig.Instance.MainCamera
            : Camera.main;
        if (view == null) return;

        darkened = view;
        previousClear = view.clearFlags;
        previousBackground = view.backgroundColor;
        Color fog = RenderSettings.fogColor;
        view.clearFlags = CameraClearFlags.SolidColor;
        view.backgroundColor = new Color(fog.r * 0.3f, fog.g * 0.3f, fog.b * 0.3f, 1f);
    }

    // -------------------
    // Partikel
    // -------------------
    private void LateUpdate()
    {
        if (followRoot != null)
        {
            Transform target = Player();
            if (target != null)
            {
                float t = 1f - Mathf.Exp(-followSharpness * Time.deltaTime);
                followRoot.position = Vector3.Lerp(followRoot.position, target.position, t);
            }
        }

        if (dripSource != null && drips.Count > 0 && dripsPerMinute > 0f && Time.time >= nextDrip)
        {
            dripSource.pitch = Random.Range(0.8f, 1.25f);
            dripSource.panStereo = Random.Range(-0.7f, 0.7f);
            dripSource.PlayOneShot(drips[Random.Range(0, drips.Count)], dripVolume * Random.Range(0.45f, 1f));
            ScheduleDrip();
        }
    }

    private void SnapFollowRoot()
    {
        Transform target = Player();
        if (followRoot != null && target != null) followRoot.position = target.position;
    }

    private Transform Player()
    {
        if (player != null && player.gameObject.activeInHierarchy) return player;
        PlayerWalk walk = FindAnyObjectByType<PlayerWalk>();
        player = walk == null ? null : walk.spriteRenderer != null ? walk.spriteRenderer.transform : walk.transform;
        return player;
    }

    // -------------------
    // Suara
    // -------------------
    private void StartAudio()
    {
        int seed = (int)area * 7919 + 17;

        loopSource = gameObject.AddComponent<AudioSource>();
        loopSource.clip = customLoop != null ? customLoop : RoomTone(wind, drone, seed);
        loopSource.loop = true;
        loopSource.spatialBlend = 0f;
        loopSource.volume = roomToneVolume;
        loopSource.playOnAwake = false;
        loopSource.Play();

        if (dripVolume > 0f && dripsPerMinute > 0f)
        {
            for (int i = 0; i < 3; i++) drips.Add(Drip(seed + i * 31));
            dripSource = gameObject.AddComponent<AudioSource>();
            dripSource.spatialBlend = 0f;
            dripSource.playOnAwake = false;
            ScheduleDrip();
        }
    }

    private void ScheduleDrip()
    {
        float mean = 60f / Mathf.Max(0.1f, dripsPerMinute);
        nextDrip = Time.time + Mathf.Clamp(-Mathf.Log(Mathf.Max(0.001f, Random.value)) * mean, 0.6f, mean * 3f);
    }

    private const int Rate = 22050;

    // Dengung ruangan: noise cokelat yang diredam, ditambah angin (noise
    // pita dengan hembusan pelan) dan dengung rendah. Panjang 12 detik dengan
    // sambungan disilangkan supaya loop tidak terdengar patah.
    private static AudioClip RoomTone(float wind, float drone, int seed)
    {
        const float seconds = 12f;
        int length = (int)(Rate * seconds);
        int fade = Rate / 2;
        var random = new System.Random(seed);
        var raw = new float[length + fade];
        float brown = 0f, low = 0f, band = 0f, bandLow = 0f;

        for (int i = 0; i < raw.Length; i++)
        {
            float white = (float)(random.NextDouble() * 2.0 - 1.0);
            brown = (brown + 0.02f * white) / 1.02f;
            low += (brown - low) * 0.05f;
            float sample = low * 3.2f;

            float phase = (float)(i % length) / length;
            if (wind > 0f)
            {
                band += (white - band) * 0.16f;
                bandLow += (band - bandLow) * 0.08f;
                float gust = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * (phase * 3f + 0.15f * Mathf.Sin(2f * Mathf.PI * phase * 7f)));
                sample += (band - bandLow) * gust * gust * wind * 1.4f;
            }

            if (drone > 0f)
            {
                float time = (float)(i % length) / Rate;
                float swell = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * phase * 2f);
                sample += drone * 0.05f * swell * (Mathf.Sin(2f * Mathf.PI * 55f * time) + 0.6f * Mathf.Sin(2f * Mathf.PI * 82.5f * time));
            }

            raw[i] = sample;
        }

        var data = new float[length];
        float peak = 0.0001f;
        for (int i = 0; i < length; i++)
        {
            float value = raw[i];
            if (i < fade)
            {
                float k = (float)i / fade;
                value = raw[i] * k + raw[length + i] * (1f - k);
            }

            data[i] = value;
            peak = Mathf.Max(peak, Mathf.Abs(value));
        }

        float gain = 0.6f / peak;
        for (int i = 0; i < length; i++) data[i] *= gain;

        AudioClip clip = AudioClip.Create("DungeonRoomTone", length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    // Tetes air: nada turun yang cepat meredup, dengan dua pantulan gua.
    private static AudioClip Drip(int seed)
    {
        var random = new System.Random(seed);
        int length = (int)(Rate * 0.6f);
        var data = new float[length];
        float start = 900f + (float)random.NextDouble() * 700f;
        float phase = 0f;

        int dry = (int)(Rate * 0.16f);
        for (int i = 0; i < dry; i++)
        {
            float t = (float)i / Rate;
            float frequency = start * Mathf.Lerp(1f, 0.55f, Mathf.Clamp01(t / 0.05f));
            phase += 2f * Mathf.PI * frequency / Rate;
            float envelope = Mathf.Exp(-t * 26f) * Mathf.Clamp01(t * 2000f);
            data[i] = Mathf.Sin(phase) * envelope * 0.7f;
        }

        AddEcho(data, dry, (int)(Rate * 0.09f), 0.32f);
        AddEcho(data, dry, (int)(Rate * 0.19f), 0.16f);

        AudioClip clip = AudioClip.Create("DungeonDrip", length, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    private static void AddEcho(float[] data, int sourceLength, int delay, float gain)
    {
        for (int i = sourceLength - 1; i >= 0; i--)
        {
            int target = i + delay;
            if (target < data.Length) data[target] += data[i] * gain;
        }
    }
}

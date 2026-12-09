using System.Reflection;
using UnityEngine;

/// <summary>
/// Penanda cahaya untuk benda yang bisa diambil atau dipakai (gaya God of War):
/// bola cahaya lembut yang berdenyut di atas lantai, kilau bintang, butir cahaya
/// yang naik pelan, lingkar cahaya di lantai, dan lampu titik kecil. Item di lantai
/// (Pickup) juga mendapat tiang cahaya tipis supaya terlihat dari jauh.
/// Bahan partikel memakai WayfindingFx (PolygonParticles). Cahaya padam sendiri
/// saat item sudah diambil, puzzle selesai, atau minigame sudah dimenangkan.
/// </summary>
[DisallowMultipleComponent]
public sealed class LootGlow : MonoBehaviour
{
    public enum Kind { Pickup, Usable }

    [Tooltip("Pickup = item di lantai (dengan tiang cahaya). Usable = benda yang bisa dipakai (lebih tenang).")]
    public Kind kind = Kind.Pickup;
    public Color color = new Color(1f, 0.8f, 0.42f, 1f);
    [Tooltip("Pusat bola cahaya, relatif terhadap objek ini (meter).")]
    public Vector3 center = new Vector3(0f, 0.35f, 0f);
    [Tooltip("Tinggi lantai di bawah benda, relatif terhadap objek ini (lingkar cahaya dan butir cahaya mulai dari sini).")]
    public float groundOffset = 0f;
    [Min(0.2f)] public float scale = 1f;
    public bool pointLight = true;
    [Tooltip("Komponen yang menentukan cahaya tampil: WorldItemPickup, PuzzleItemSocket, atau minigame (IsCompleted). Kosong = selalu tampil.")]
    public Behaviour watch;

    private Transform root;
    private Light glowLight;
    private PropertyInfo completedProperty;
    private MinigameUnlockGate unlockGate;
    private bool shown = true;
    private float phase;

    private void Awake()
    {
        phase = Random.value * 10f;
        if (watch != null)
        {
            completedProperty = watch.GetType().GetProperty("IsCompleted", BindingFlags.Public | BindingFlags.Instance);
            unlockGate = watch.GetComponent<MinigameUnlockGate>();
        }

        Build();
    }

    private void Update()
    {
        bool wanted = Wanted();
        if (wanted != shown)
        {
            shown = wanted;
            if (root != null) root.gameObject.SetActive(wanted);
        }

        if (wanted && glowLight != null)
        {
            float pulse = 0.5f + 0.5f * Mathf.Sin((Time.time + phase) * 2.4f);
            glowLight.intensity = Mathf.Lerp(0.9f, 1.7f, pulse) * (kind == Kind.Pickup ? 1f : 0.7f);
        }
    }

    private bool Wanted()
    {
        if (watch == null) return true;
        if (!watch.isActiveAndEnabled) return false;
        if (watch is WorldItemPickup pickup) return pickup.IsAvailable;
        if (watch is PuzzleItemSocket socket) return !socket.IsSolved;
        // Minigame yang masih terkunci (belum waktunya) belum bersinar.
        if (unlockGate != null && !unlockGate.IsUnlocked) return false;
        return completedProperty == null || !(bool)completedProperty.GetValue(watch);
    }

    /// <summary>Bangun ulang partikel (juga dipakai pratinjau editor).</summary>
    public void Build()
    {
        if (root != null) DestroyImmediate(root.gameObject);
        WayfindingFx fx = WayfindingFx.Current;
        root = new GameObject("LootGlow_Fx").transform;
        root.SetParent(transform, false);
        // Pratinjau editor tidak ikut tersimpan ke scene; saat Play dibangun ulang di Awake.
        if (!Application.isPlaying) root.gameObject.hideFlags = HideFlags.DontSave;
        if (fx == null || fx.glowMaterial == null) return;

        bool pickup = kind == Kind.Pickup;
        float s = scale;
        Vector3 ground = new Vector3(center.x, groundOffset + 0.04f, center.z);
        Color soft = new Color(color.r, color.g, color.b, 0.9f);

        // Bola cahaya: beberapa titik lembut bertumpuk yang membesar-mengecil.
        ParticleSystem orb = Stream("Orb", fx.glowMaterial, ParticleSystemRenderMode.Billboard, center);
        Setup(orb, 2.6f, new Vector2(1.4f, 1.8f), new Vector2(0.55f, 0.75f) * s * (pickup ? 1f : 0.8f), soft);
        Pulse(orb, 0.75f, 1.1f);

        // Lingkar cahaya di lantai.
        ParticleSystem halo = Stream("Halo", fx.glowMaterial, ParticleSystemRenderMode.HorizontalBillboard, ground);
        Setup(halo, 1.4f, new Vector2(2f, 2.4f), new Vector2(1.3f, 1.5f) * s * (pickup ? 1f : 1.25f), new Color(color.r, color.g, color.b, 0.45f));

        // Kilau bintang yang berkedip di tengah bola.
        if (fx.sparkleMaterial != null)
        {
            ParticleSystem glint = Stream("Glint", fx.sparkleMaterial, ParticleSystemRenderMode.Billboard, center);
            Setup(glint, pickup ? 1.3f : 0.8f, new Vector2(0.6f, 0.8f), new Vector2(0.5f, 0.8f) * s, Color.Lerp(color, Color.white, 0.55f));
            ParticleSystem.MainModule main = glint.main;
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            ParticleSystem.RotationOverLifetimeModule spin = glint.rotationOverLifetime;
            spin.enabled = true;
            spin.z = new ParticleSystem.MinMaxCurve(1.2f, 2.2f);
            Pulse(glint, 0.3f, 1f);

            // Butir cahaya yang naik dari lantai.
            ParticleSystem motes = Stream("Motes", fx.sparkleMaterial, ParticleSystemRenderMode.Billboard, ground);
            Setup(motes, pickup ? 7f : 4f, new Vector2(1.6f, 2.4f), new Vector2(0.06f, 0.13f) * s, Color.Lerp(color, Color.white, 0.3f));
            ParticleSystem.ShapeModule shape = motes.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.32f * s;
            shape.rotation = new Vector3(90f, 0f, 0f);
            ParticleSystem.VelocityOverLifetimeModule rise = motes.velocityOverLifetime;
            rise.enabled = true;
            rise.space = ParticleSystemSimulationSpace.Local;
            rise.x = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
            rise.y = new ParticleSystem.MinMaxCurve(0.3f * s, 0.6f * s);
            rise.z = new ParticleSystem.MinMaxCurve(-0.05f, 0.05f);
        }

        // Tiang cahaya tipis (hanya item di lantai), terlihat dari seberang ruangan.
        if (pickup)
        {
            ParticleSystem beam = Stream("Beam", fx.glowMaterial, ParticleSystemRenderMode.VerticalBillboard, ground + Vector3.up * 1.1f * s);
            Setup(beam, 1.1f, new Vector2(2.2f, 2.6f), Vector2.one, new Color(color.r, color.g, color.b, 0.2f));
            ParticleSystem.MainModule main = beam.main;
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(0.32f * s, 0.4f * s);
            main.startSizeY = new ParticleSystem.MinMaxCurve(2.3f * s, 2.6f * s);
            main.startSizeZ = 1f;
        }

        if (pointLight)
        {
            var lightObject = new GameObject("LootGlow_Light");
            lightObject.transform.SetParent(root, false);
            lightObject.transform.localPosition = center + Vector3.up * 0.25f;
            glowLight = lightObject.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = color;
            glowLight.range = (pickup ? 2.8f : 2.2f) * s;
            glowLight.intensity = 1.3f;
            glowLight.shadows = LightShadows.None;
        }

        root.gameObject.SetActive(shown = Wanted());
    }

    /// <summary>Majukan partikel tanpa Play (pratinjau editor).</summary>
    public void Preview(float seconds)
    {
        if (root == null) return;
        foreach (ParticleSystem system in root.GetComponentsInChildren<ParticleSystem>(true)) system.Simulate(seconds, false, true);
    }

    private ParticleSystem Stream(string name, Material material, ParticleSystemRenderMode mode, Vector3 localPosition)
    {
        var holder = new GameObject("LootGlow_" + name);
        holder.transform.SetParent(root, false);
        holder.transform.localPosition = localPosition;
        var system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = true;
        main.prewarm = true;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 64;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = mode;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return system;
    }

    private static void Setup(ParticleSystem system, float rate, Vector2 life, Vector2 size, Color color)
    {
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
        main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
        main.startColor = color;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = true;
        emission.rateOverTime = rate;

        // Muncul pelan dan memudar di akhir umur.
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.6f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        system.Play();
    }

    // Ukuran membesar lalu mengecil sepanjang umur partikel.
    private static void Pulse(ParticleSystem system, float from, float peak)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        var curve = new AnimationCurve(new Keyframe(0f, from), new Keyframe(0.5f, peak), new Keyframe(1f, from));
        size.size = new ParticleSystem.MinMaxCurve(1f, curve);
    }
}

using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Tampilan jalur Wayfinding dari partikel PolygonParticles (lihat WayfindingFx):
/// - aliran cahaya lembut yang tebal, mengalir sepanjang jalur ke arah tujuan;
/// - kilau bintang di atas aliran itu;
/// - efek lingkaran di kaki tujuan dan kilau terang yang melayang di atasnya.
/// Dipakai Wayfinding saat Play dan alat capture editor.
/// </summary>
public sealed class WayfindingTrail
{
    private readonly Transform root;
    private readonly WayfindingFx fx;
    private readonly List<Vector3> path = new List<Vector3>();
    private GameObject destination;
    private GameObject destinationGlow;
    private ParticleSystem glow;
    private ParticleSystem sparkles;
    private float glowBudget;
    private float sparkleBudget;
    private bool visible;

    public WayfindingTrail(Transform parent, WayfindingFx fx)
    {
        this.fx = fx;
        root = new GameObject("WayfindingTrail").transform;
        root.SetParent(parent, false);
        if (fx == null) return;
        if (fx.glowMaterial != null) glow = BuildStream("WayfindingGlow", fx.glowMaterial, 700);
        if (fx.sparkleMaterial != null) sparkles = BuildStream("WayfindingSparkles", fx.sparkleMaterial, 400);
    }

    public void Destroy()
    {
        if (root != null) Object.DestroyImmediate(root.gameObject);
    }

    /// <summary>
    /// Tampilkan jalur. samples = titik tanah sepanjang rute (Wayfinding.SampleTrail);
    /// boleh kosong bila hanya tujuan yang ditandai.
    /// </summary>
    public void Show(List<Vector3> samples, Vector3 destinationFeet)
    {
        visible = true;
        path.Clear();
        path.AddRange(samples);

        if (fx != null && fx.destinationPrefab != null)
        {
            if (destination == null) destination = Spawn(fx.destinationPrefab, fx.destinationScale, fx.destinationTint);
            destination.transform.position = destinationFeet + Vector3.up * 0.03f;
            SetActive(destination, true);
        }

        if (fx != null && fx.destinationGlowPrefab != null)
        {
            if (destinationGlow == null) destinationGlow = Spawn(fx.destinationGlowPrefab, fx.destinationGlowScale, fx.destinationTint);
            destinationGlow.transform.position = destinationFeet + Vector3.up * 0.15f;
            SetActive(destinationGlow, true);
        }
    }

    public void Hide()
    {
        if (!visible) return;
        visible = false;
        path.Clear();
        if (destination != null) SetActive(destination, false);
        if (destinationGlow != null) SetActive(destinationGlow, false);
        if (glow != null) glow.Clear();
        if (sparkles != null) sparkles.Clear();
    }

    /// <summary>Partikel baru sepanjang jalur; dipanggil setiap frame selama tampil.</summary>
    public void Tick(float deltaTime)
    {
        if (!visible || path.Count < 2) return;
        float length = (path.Count - 1) * Vector3.Distance(path[0], path[1]);

        if (glow != null)
        {
            glowBudget += deltaTime * fx.glowPerMeter * length;
            Emit(glow, ref glowBudget, fx.streamHalfWidth, 0.08f, 0.22f, fx.glowSize, fx.glowColor, 1.6f, 2.2f);
        }

        if (sparkles != null)
        {
            sparkleBudget += deltaTime * fx.sparklesPerMeter * length;
            Emit(sparkles, ref sparkleBudget, fx.streamHalfWidth * 1.5f, 0.1f, 0.45f, fx.sparkleSize, fx.sparkleColor, 1.1f, 1.8f);
        }
    }

    /// <summary>Majukan semua partikel tanpa Play (pratinjau editor).</summary>
    public void Preview(float seconds)
    {
        foreach (GameObject marker in new[] { destination, destinationGlow })
            if (marker != null && marker.activeSelf) marker.GetComponentInChildren<ParticleSystem>().Simulate(seconds, true, true);
        foreach (ParticleSystem stream in new[] { glow, sparkles })
            if (stream != null) stream.Simulate(0f, true, true);
        for (float t = 0f; t < seconds; t += 0.05f)
        {
            Tick(0.05f);
            foreach (ParticleSystem stream in new[] { glow, sparkles })
                if (stream != null) stream.Simulate(0.05f, true, false);
        }
    }

    private void Emit(ParticleSystem system, ref float budget, float halfWidth, float minHeight, float maxHeight,
        Vector2 size, Color color, float minLife, float maxLife)
    {
        var emit = new ParticleSystem.EmitParams();
        while (budget >= 1f)
        {
            budget -= 1f;
            PointAt(Random.value * (path.Count - 1), out Vector3 position, out Vector3 forward);
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            emit.position = position + side * Random.Range(-halfWidth, halfWidth) + Vector3.up * Random.Range(minHeight, maxHeight);
            emit.velocity = forward * fx.streamSpeed * Random.Range(0.75f, 1.25f) + Vector3.up * Random.Range(0f, 0.12f);
            emit.startSize = Random.Range(size.x, size.y);
            emit.startLifetime = Random.Range(minLife, maxLife);
            emit.startColor = color;
            system.Emit(emit, 1);
        }
    }

    // Titik dan arah jalan pada indeks pecahan sepanjang titik jalur.
    private void PointAt(float index, out Vector3 position, out Vector3 forward)
    {
        int i = Mathf.Clamp(Mathf.FloorToInt(index), 0, path.Count - 2);
        float t = Mathf.Clamp01(index - i);
        position = Vector3.Lerp(path[i], path[i + 1], t);
        forward = path[i + 1] - path[i];
        forward.y = 0f;
        forward = forward.sqrMagnitude > 0.0001f ? forward.normalized : Vector3.forward;
    }

    private GameObject Spawn(GameObject prefab, float scale, Color? tint)
    {
        GameObject instance = Object.Instantiate(prefab, root);
        instance.transform.localScale = Vector3.one * scale;
        foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>())
        {
            ParticleSystem.MainModule main = system.main;
            // Prefab memakai skala Local; Hierarchy supaya ukuran ikut diperkecil.
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (tint.HasValue) main.startColor = tint.Value;
        }

        instance.SetActive(false);
        return instance;
    }

    private static void SetActive(GameObject item, bool active)
    {
        if (item != null && item.activeSelf != active) item.SetActive(active);
    }

    // Sistem partikel world-space yang diisi lewat Emit (tanpa emisi sendiri).
    private ParticleSystem BuildStream(string name, Material material, int maxParticles)
    {
        var holder = new GameObject(name);
        holder.transform.SetParent(root, false);
        var system = holder.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        ParticleSystem.MainModule main = system.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = maxParticles;
        main.startSpeed = 0f;
        ParticleSystem.EmissionModule emission = system.emission;
        emission.enabled = false;
        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;

        // Muncul pelan, menghilang di akhir umur.
        ParticleSystem.ColorOverLifetimeModule fade = system.colorOverLifetime;
        fade.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(0f, 1f) });
        fade.color = gradient;
        ParticleSystem.SizeOverLifetimeModule shrink = system.sizeOverLifetime;
        shrink.enabled = true;
        shrink.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.4f));

        var renderer = holder.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        system.Play();
        return system;
    }
}

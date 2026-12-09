using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// N7_03_Families (Village Night): barisan lentera keluarga yang turun dari
/// jalan pass menuju gerbang kota. Lentera dibuat saat Play (bola bercahaya,
/// sebagian dengan Point Light) dan berjalan di sepanjang titik Path, lalu
/// meredup di ujung dan muncul lagi dari awal supaya barisannya tidak putus.
/// Begin() dipanggil step pertama N7_03; Play On Start untuk pratinjau.
/// </summary>
[DisallowMultipleComponent]
public sealed class LanternProcession : MonoBehaviour
{
    [Tooltip("Titik jalan berurutan, dari ujung pass sampai gerbang kota.")]
    public List<Transform> path = new List<Transform>();
    public bool playOnStart = true;

    [Header("Lentera")]
    [Min(1)] public int lanterns = 18;
    [Min(0.5f)] public float spacing = 3.2f;
    [Min(0.1f)] public float speed = 1.1f;
    [Tooltip("Tinggi lentera dari tanah (dibawa setinggi dada).")]
    public float carryHeight = 1.25f;
    public Color glow = new Color(1f, 0.6f, 0.28f);
    [Tooltip("Satu dari tiap N lentera diberi Point Light (hemat lampu).")]
    [Min(1)] public int lightEvery = 3;
    [Min(0f)] public float lightRange = 5f;
    [Min(0f)] public float lightIntensity = 2.2f;

    private readonly List<Transform> spawned = new List<Transform>();
    private readonly List<float> distance = new List<float>();
    private readonly List<float> sway = new List<float>();
    private float length;
    private bool running;
    private Material material;

    private void Start()
    {
        if (playOnStart) Begin();
    }

    public void Begin()
    {
        if (running || path.Count < 2) return;
        running = true;
        length = 0f;
        for (int i = 1; i < path.Count; i++) length += Vector3.Distance(path[i - 1].position, path[i].position);

        material = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color"));
        material.color = glow * 1.5f;

        for (int i = 0; i < lanterns; i++)
        {
            var lantern = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(lantern.GetComponent<Collider>());
            lantern.name = "FamilyLantern_" + i;
            lantern.transform.SetParent(transform, false);
            lantern.transform.localScale = Vector3.one * 0.22f;
            lantern.GetComponent<Renderer>().sharedMaterial = material;
            lantern.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            if (i % lightEvery == 0)
            {
                Light light = lantern.AddComponent<Light>();
                light.type = LightType.Point;
                light.color = glow;
                light.range = lightRange;
                light.intensity = lightIntensity;
                light.shadows = LightShadows.None;
            }

            spawned.Add(lantern.transform);
            distance.Add(-i * spacing);
            sway.Add(Random.value * 10f);
        }
    }

    private void Update()
    {
        if (!running) return;

        for (int i = 0; i < spawned.Count; i++)
        {
            distance[i] += speed * Time.deltaTime;
            if (distance[i] > length) distance[i] -= length + spacing;

            Transform lantern = spawned[i];
            bool visible = distance[i] >= 0f;
            lantern.gameObject.SetActive(visible);
            if (!visible) continue;

            // Muncul pelan di awal pass dan meredup saat sampai di gerbang.
            float fade = Mathf.Clamp01(distance[i] / 4f) * Mathf.Clamp01((length - distance[i]) / 4f);
            float bob = Mathf.Sin(Time.time * 2.4f + sway[i]) * 0.06f;
            lantern.position = PointAt(distance[i]) + Vector3.up * (carryHeight + bob);
            lantern.localScale = Vector3.one * (0.22f * Mathf.Lerp(0.3f, 1f, fade));
            Light light = lantern.GetComponent<Light>();
            if (light != null) light.intensity = lightIntensity * fade * (0.85f + 0.15f * Mathf.Sin(Time.time * 7f + sway[i]));
        }
    }

    private Vector3 PointAt(float d)
    {
        for (int i = 1; i < path.Count; i++)
        {
            Vector3 a = path[i - 1].position, b = path[i].position;
            float segment = Vector3.Distance(a, b);
            if (d <= segment) return Vector3.Lerp(a, b, segment > 0f ? d / segment : 0f);
            d -= segment;
        }

        return path[path.Count - 1].position;
    }

    private void OnDestroy()
    {
        if (material != null) Destroy(material);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = glow;
        for (int i = 1; i < path.Count; i++)
        {
            if (path[i - 1] != null && path[i] != null) Gizmos.DrawLine(path[i - 1].position, path[i].position);
        }
    }
}

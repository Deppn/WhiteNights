using UnityEngine;

/// <summary>
/// Efek partikel Wayfinding (Resources/WayfindingFx), dari paket PolygonParticles:
/// aliran cahaya lembut dan kilau yang mengalir sepanjang jalur ke arah tujuan, plus
/// efek di kaki dan di atas tujuan. Diisi bridge setup-wayfinding-fx.
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Wayfinding Fx")]
public sealed class WayfindingFx : ScriptableObject
{
    [Header("Aliran Cahaya")]
    [Tooltip("Material titik cahaya lembut, mis. PolygonParticleFX_Soft_Spot. Membentuk badan jalur yang tebal.")]
    public Material glowMaterial;
    public Color glowColor = new Color(1f, 0.78f, 0.36f, 0.85f);
    [Tooltip("Ukuran titik cahaya (min, maks) dalam meter.")]
    public Vector2 glowSize = new Vector2(0.6f, 1.05f);
    [Tooltip("Jumlah titik cahaya per detik untuk setiap meter jalur yang tampil.")]
    [Min(0f)] public float glowPerMeter = 5f;
    [Tooltip("Setengah lebar aliran, dalam meter.")]
    [Min(0f)] public float streamHalfWidth = 0.28f;
    [Tooltip("Kecepatan partikel mengalir ke arah tujuan, meter per detik.")]
    [Min(0f)] public float streamSpeed = 1.2f;

    [Header("Kilau")]
    [Tooltip("Material partikel kilau, mis. PolygonParticleFX_Sparkle.")]
    public Material sparkleMaterial;
    public Color sparkleColor = new Color(1f, 0.86f, 0.5f, 1f);
    public Vector2 sparkleSize = new Vector2(0.3f, 0.55f);
    [Tooltip("Jumlah kilau per detik untuk setiap meter jalur yang tampil.")]
    [Min(0f)] public float sparklesPerMeter = 2f;

    [Header("Tujuan")]
    [Tooltip("Efek di kaki tujuan, mis. FX_Healing_Cirle_01.")]
    public GameObject destinationPrefab;
    [Min(0.05f)] public float destinationScale = 0.4f;
    public Color destinationTint = new Color(1f, 0.82f, 0.42f, 1f);
    [Tooltip("Kilau terang yang melayang di atas tujuan supaya terlihat dari jauh, mis. FX_GlowSpot_01.")]
    public GameObject destinationGlowPrefab;
    [Min(0.05f)] public float destinationGlowScale = 1.4f;
    [Min(0f)] public float destinationGlowHeight = 1.1f;

    [Header("Jalur")]
    [Tooltip("Jarak antar titik sampel jalur (meter).")]
    [Min(0.05f)] public float sampleSpacing = 0.35f;
    [Tooltip("Jarak titik pertama dari kaki Ivo (meter).")]
    [Min(0f)] public float firstSample = 0.9f;
    [Tooltip("Panjang jalur maksimal yang ditampilkan (meter).")]
    [Min(1f)] public float maxTrailLength = 40f;
    [Tooltip("Semua penanda hilang saat jarak ke tujuan kurang dari ini (meter).")]
    [Min(0f)] public float arriveDistance = 3.5f;
    [Tooltip("Warna penanda tujuan di layar.")]
    public Color markerColor = new Color32(242, 212, 138, 255);

    private static WayfindingFx current;
    public static WayfindingFx Current => current != null ? current : current = Resources.Load<WayfindingFx>("WayfindingFx");
}

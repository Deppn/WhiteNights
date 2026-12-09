using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Village Night tidak memakai lightmap (salinan tata letak Village Day),
/// jadi cahaya ambient malam dihitung ulang saat scene dimulai dari warna
/// Trilight di Lighting Settings scene ini. Dipasang oleh setup-village-night.
/// </summary>
[DisallowMultipleComponent]
public sealed class NightAmbience : MonoBehaviour
{
    private void Start()
    {
        if (RenderSettings.ambientMode != AmbientMode.Trilight && RenderSettings.ambientMode != AmbientMode.Flat) return;
        DynamicGI.UpdateEnvironment();
    }
}

using System.Collections;
using UnityEngine;

/// <summary>
/// Hari 7 (N7_02_Sunset, Village Day): matahari turun untuk pertama kalinya
/// dalam seminggu, lalu pindah ke Village Night.
/// - BeginDusk: cahaya matahari dan kabut pelan-pelan berubah jingga lalu
///   redup (dipanggil onStepReached step pertama N7_02).
/// - GoToNight: fade ke hitam lalu muat scene malam (onCutsceneFinished N7_02).
/// Dipasang oleh bridge setup-village-night.
/// </summary>
[DisallowMultipleComponent]
public sealed class SunsetTransition : MonoBehaviour
{
    [Header("Tujuan")]
    public string nightScene = "VIllage Night";
    public string nightSpawnId = "Night_Gate";

    [Header("Senja")]
    [Min(0.1f)] public float duskDuration = 6f;
    public Color duskLightColor = new Color(1f, 0.5f, 0.28f);
    [Min(0f)] public float duskLightIntensity = 0.8f;
    public Color duskFogColor = new Color(0.55f, 0.32f, 0.3f);

    private bool dusking;
    private bool travelling;

    public void BeginDusk()
    {
        if (dusking) return;
        dusking = true;
        StartCoroutine(DuskRoutine());
    }

    public void GoToNight()
    {
        if (travelling) return;
        travelling = true;
        if (!dusking) BeginDusk();
        ScenePortal.TravelTo(nightScene, nightSpawnId, null, this);
    }

    private IEnumerator DuskRoutine()
    {
        Light sun = FindSun();
        Color lightFrom = sun != null ? sun.color : Color.white;
        float intensityFrom = sun != null ? sun.intensity : 1f;
        Color fogFrom = RenderSettings.fogColor;

        for (float t = 0f; t < duskDuration; t += Time.unscaledDeltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / duskDuration);
            if (sun != null)
            {
                sun.color = Color.Lerp(lightFrom, duskLightColor, k);
                sun.intensity = Mathf.Lerp(intensityFrom, duskLightIntensity, k);
            }

            RenderSettings.fogColor = Color.Lerp(fogFrom, duskFogColor, k);
            yield return null;
        }
    }

    private static Light FindSun()
    {
        if (RenderSettings.sun != null) return RenderSettings.sun;

        Light best = null;
        foreach (Light light in FindObjectsByType<Light>(FindObjectsInactive.Exclude))
        {
            if (light.type == LightType.Directional && (best == null || light.intensity > best.intensity)) best = light;
        }

        return best;
    }
}

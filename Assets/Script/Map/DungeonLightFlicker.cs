using UnityEngine;

/// <summary>Gentle continuous flame movement, without changing shared light settings.</summary>
[RequireComponent(typeof(Light))]
public sealed class DungeonLightFlicker : MonoBehaviour
{
    [Range(0f, 0.3f)] public float strength = 0.09f;
    [Min(0.1f)] public float speed = 1.8f;
    private Light source;
    private float baseline, phase;

    private void OnEnable()
    {
        source = GetComponent<Light>();
        baseline = source.intensity;
        phase = Mathf.Abs(transform.position.x * 0.73f + transform.position.z * 0.31f);
    }

    private void Update()
    {
        source.intensity = baseline * (1f + strength * (Mathf.PerlinNoise(phase, Time.time * speed) * 2f - 1f));
    }

    private void OnDisable()
    {
        if (source != null) source.intensity = baseline;
    }
}

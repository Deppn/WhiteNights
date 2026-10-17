using UnityEngine;

/// <summary>
/// Satu efek yang sedang tampil: muncul setelah jeda, berhenti memancarkan
/// setelah lifetime (efek loop pun berhenti), lalu dihapus saat partikel habis.
/// </summary>
public sealed class BattleVfxInstance : MonoBehaviour
{
    private GameObject prefab;
    private float scale, delay, lifetime, age;
    private GameObject spawned;
    private ParticleSystem[] systems = new ParticleSystem[0];
    private bool stopped;

    public void Init(GameObject source, float effectScale, float startDelay, float duration)
    {
        prefab = source;
        scale = effectScale;
        delay = startDelay;
        lifetime = duration;
        if (delay <= 0f) Spawn();
    }

    private void Spawn()
    {
        spawned = Instantiate(prefab, transform.position, transform.rotation, transform);
        spawned.transform.localScale = prefab.transform.localScale * scale;
        systems = spawned.GetComponentsInChildren<ParticleSystem>(true);
        foreach (ParticleSystem system in systems)
        {
            ParticleSystem.MainModule main = system.main;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            if (!system.isPlaying) system.Play(false);
        }
    }

    private void Update()
    {
        // Sisa efek yang terlanjur tersimpan di scene tidak punya prefab.
        if (prefab == null)
        {
            Destroy(gameObject);
            return;
        }

        age += Time.deltaTime;
        if (spawned == null)
        {
            if (age >= delay) Spawn();
            return;
        }

        float alive = age - delay;
        if (!stopped && alive >= lifetime)
        {
            stopped = true;
            foreach (ParticleSystem system in systems)
            {
                if (system != null) system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }
        }

        if (stopped)
        {
            bool any = false;
            foreach (ParticleSystem system in systems)
            {
                if (system != null && system.IsAlive(false)) { any = true; break; }
            }

            if (!any || alive > lifetime + 3f) Destroy(gameObject);
        }
    }
}

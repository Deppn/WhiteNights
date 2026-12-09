using UnityEngine;

/// <summary>
/// Titik yang selalu mengikuti MC, untuk dipakai sebagai Destination Point,
/// Look At Target, atau Camera Focus di StoryCutsceneDirector. MC ikut pindah
/// scene sehingga tidak bisa diseret ke Inspector; seret penanda ini saja.
///
/// Bila Approacher diisi, titik berdiri sejauh Distance dari MC ke arah
/// approacher, supaya aktor berhenti tepat di depan MC dan tidak tertahan
/// collider-nya (gerak cutscene gagal bila aktor tidak bisa sampai).
/// </summary>
[DefaultExecutionOrder(-50)]
[DisallowMultipleComponent]
public sealed class PlayerMarker : MonoBehaviour
{
    [Tooltip("Kosong = tepat di posisi MC. Diisi = berdiri di antara MC dan objek ini.")]
    public Transform approacher;

    [Tooltip("Jarak dari MC ke titik ini bila Approacher diisi.")]
    [Min(0f)] public float distance = 1.1f;

    private Transform player;

    private void OnEnable() => Follow();
    private void Update() => Follow();
    private void LateUpdate() => Follow();

    private void Follow()
    {
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            PlayerWalk walk = FindFirstObjectByType<PlayerWalk>();
            if (walk == null) return;
            player = walk.spriteRenderer != null ? walk.spriteRenderer.transform : walk.transform;
        }

        Vector3 position = player.position;

        if (approacher != null)
        {
            Vector3 toward = approacher.position - position;
            toward.y = 0f;
            if (toward.sqrMagnitude > 0.0001f) position += toward.normalized * distance;
        }

        transform.position = position;
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = approacher != null ? new Color(1f, 0.5f, 0.2f, 0.9f) : new Color(0.3f, 0.8f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, 0.2f);
    }
#endif
}

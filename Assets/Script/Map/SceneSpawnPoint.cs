using UnityEngine;

public class SceneSpawnPoint : MonoBehaviour
{
    [Header("Identitas")]
    [Tooltip(
        "Harus sama dengan Target Spawn ID pada ScenePortal."
    )]
    [SerializeField]
    private string spawnId = "Spawn_FromRoom1";

    [Header("Visualisasi")]
    [SerializeField]
    private float gizmoRadius = 0.3f;

    [SerializeField]
    private float directionLength = 1.5f;

    public string SpawnId
    {
        get
        {
            if (string.IsNullOrWhiteSpace(spawnId))
            {
                return gameObject.name.Trim();
            }

            return spawnId.Trim();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(
            transform.position,
            gizmoRadius
        );

        Gizmos.DrawLine(
            transform.position,
            transform.position +
            transform.forward * directionLength
        );
    }
}
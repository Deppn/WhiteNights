using UnityEngine;
using UnityEngine.Events;

public sealed class TownRoutePoint : MonoBehaviour
{
    public string label = "Patrol";
    [Min(0)] public float waitSeconds = 1.5f;
    [Tooltip("Arah panah biru Transform menjadi arah hadap saat tiba.")]
    public bool useFacing = true;
    public UnityEvent onArrived = new UnityEvent();
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = Color.green; Gizmos.DrawWireSphere(transform.position, 0.16f);
        Gizmos.DrawLine(transform.position, transform.position + transform.forward * 0.65f);
        UnityEditor.Handles.Label(transform.position + Vector3.up * 0.3f, name + "\n" + label + " | " + waitSeconds + " s");
    }
#endif
}

using UnityEngine;

/// <summary>
/// Titik tujuan satu step cutscene. Hanya penanda di scene: posisi objek ini
/// yang dipakai StoryCutsceneDirector, sedangkan label dan arah hadap di sini
/// dipakai untuk gambar gizmo supaya mudah diatur langsung di Scene view.
/// </summary>
public enum CutscenePointRole { Destination, Entry, Via, ArrivalTeleport }

[DisallowMultipleComponent]
public sealed class CutsceneWaypoint : MonoBehaviour
{
    public CutscenePointRole pointRole;
    [Tooltip("Cutscene pemilik titik ini, mis. N1_01_WakeUp.")]
    public string cutsceneId;

    [Tooltip("Nomor step pada director, dimulai dari 1.")]
    public int stepNumber = 1;

    [Tooltip("Keterangan singkat, mis. Ivo jalan ke jendela.")]
    public string label;

    [Tooltip("Aktor yang berjalan ke titik ini.")]
    public StoryCutsceneActorSlot actor =
        StoryCutsceneActorSlot.MC;

    [Tooltip(
        "Arah hadap setelah sampai. Dipakai tombol Sinkronkan Waypoint " +
        "pada jendela Cutscene Builder."
    )]
    public StoryCutsceneLookDirection facing =
        StoryCutsceneLookDirection.None;

    [Tooltip("ON = lari, OFF = jalan.")]
    public bool run;

    public Color GizmoColor
    {
        get
        {
            switch (actor)
            {
                case StoryCutsceneActorSlot.MC:
                    return new Color(1f, 0.82f, 0.28f);

                case StoryCutsceneActorSlot.FemaleFriend:
                    return new Color(0.98f, 0.45f, 0.55f);

                case StoryCutsceneActorSlot.MaleFriend:
                    return new Color(0.42f, 0.68f, 1f);

                default:
                    return new Color(0.7f, 0.7f, 0.7f);
            }
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        DrawGizmo(0.16f, 0.45f);
    }

    private void OnDrawGizmosSelected()
    {
        DrawGizmo(0.24f, 0.9f);
    }

    private void DrawGizmo(float radius, float labelDistance)
    {
        if (pointRole == CutscenePointRole.Entry) return; // Legacy Entry is no longer used.
        Color color = GizmoColor;

        Gizmos.color = color;
        Gizmos.DrawSphere(transform.position, radius);

        Vector3 direction = pointRole == CutscenePointRole.Entry ? transform.forward : FacingVector();

        if (direction != Vector3.zero)
        {
            Vector3 tip = transform.position + direction * 0.9f;

            Gizmos.DrawLine(transform.position, tip);
            Gizmos.DrawSphere(tip, radius * 0.5f);
        }

        UnityEditor.Handles.color = color;

        UnityEditor.Handles.Label(
            transform.position + Vector3.up * labelDistance,
            pointRole + " | " + stepNumber + ". " + label
        );
    }

    private Vector3 FacingVector()
    {
        switch (facing)
        {
            case StoryCutsceneLookDirection.Up:
                return Vector3.forward;

            case StoryCutsceneLookDirection.Down:
                return Vector3.back;

            case StoryCutsceneLookDirection.Left:
                return Vector3.left;

            case StoryCutsceneLookDirection.Right:
                return Vector3.right;

            default:
                return Vector3.zero;
        }
    }
#endif
}

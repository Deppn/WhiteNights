using UnityEngine;

public enum DungeonMarkerType
{
    Battle = 0,
    Puzzle = 1,
    Minigame = 2,
    Item = 3,
    Cutscene = 4,
    Note = 5
}

/// <summary>
/// Penanda rancangan dari NoctisAlba_DungeonLayout.json: tempat battle,
/// puzzle, minigame, item, atau cutscene. Tidak berfungsi saat Play; hanya
/// label di Scene view supaya trigger aslinya mudah dipasang di tempatnya.
/// </summary>
public sealed class DungeonMarker : MonoBehaviour
{
    public DungeonMarkerType type = DungeonMarkerType.Note;

    [TextArea(1, 4)]
    public string note;

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Color color = ColorFor(type);
        Gizmos.color = color;
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.5f, 0.45f);
        Gizmos.DrawLine(transform.position, transform.position + Vector3.up * 1.4f);

        var style = new GUIStyle(UnityEditor.EditorStyles.boldLabel);
        style.normal.textColor = color;
        UnityEditor.Handles.Label(
            transform.position + Vector3.up * 1.6f,
            type + (string.IsNullOrWhiteSpace(note) ? string.Empty : ": " + note),
            style
        );
    }

    private static Color ColorFor(DungeonMarkerType markerType)
    {
        switch (markerType)
        {
            case DungeonMarkerType.Battle: return new Color(1f, 0.35f, 0.3f);
            case DungeonMarkerType.Puzzle: return new Color(0.4f, 0.75f, 1f);
            case DungeonMarkerType.Minigame: return new Color(0.75f, 0.5f, 1f);
            case DungeonMarkerType.Item: return new Color(1f, 0.85f, 0.3f);
            case DungeonMarkerType.Cutscene: return new Color(0.4f, 1f, 0.6f);
            default: return Color.white;
        }
    }
#endif
}

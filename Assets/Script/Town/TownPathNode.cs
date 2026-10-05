using System.Collections.Generic;
using UnityEngine;

/// <summary>A shared, static road junction; links are traversable in both directions.</summary>
public sealed class TownPathNode : MonoBehaviour
{
    public bool open = true;
    public List<TownPathNode> links = new List<TownPathNode>();
#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        Gizmos.color = open ? Color.cyan : Color.gray;
        Gizmos.DrawWireSphere(transform.position, 0.18f);
        UnityEditor.Handles.Label(transform.position + Vector3.up * 0.25f, name);
        foreach (var other in links)
            if (other != null && other != this) Gizmos.DrawLine(transform.position, other.transform.position);
    }
#endif
}

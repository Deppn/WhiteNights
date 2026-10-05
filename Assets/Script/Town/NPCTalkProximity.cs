using UnityEngine;

/// <summary>Legacy NPC interaction can use proximity without enlarging physical colliders.</summary>
public static class NPCTalkProximity
{
    private static Transform player;
    public static bool IsNear(Transform npc, float radius, float heightTolerance)
    {
        if (npc == null) return false;
        if (PersistentPlayerRig.Instance != null) player = PersistentPlayerRig.Instance.PlayerTransform;
        if (player == null || !player.gameObject.activeInHierarchy)
        {
            var walk = Object.FindAnyObjectByType<PlayerWalk>();
            player = walk != null ? walk.transform : null;
        }
        if (player == null) return false;
        Vector3 delta = player.position - npc.position;
        if (Mathf.Abs(delta.y) > heightTolerance) return false;
        delta.y = 0f;
        return delta.sqrMagnitude <= radius * radius;
    }
}

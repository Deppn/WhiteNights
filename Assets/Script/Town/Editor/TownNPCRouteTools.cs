using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class TownNPCRouteTools
{
    public static void BuildRoutes(TownNPC npc)
    {
        if (npc.daySpots.Count == 0) { Debug.LogWarning("Buat Titik per Hari terlebih dahulu.", npc); return; }
        Undo.RecordObject(npc, "Lengkapi rute NPC");
        if (npc.GetComponent<WanderingNPC>() == null) Undo.AddComponent<WanderingNPC>(npc.gameObject);
        foreach (var spot in npc.daySpots)
        {
            if (spot == null || spot.point == null) continue;
            var parent = spot.point.parent;
            // Same sibling group, never parent route markers to the moving NPC.
            if (spot.arrivalPoint == null) spot.arrivalPoint = Make(parent, spot.point.name + "_01_Masuk", spot.point.position - Vector3.forward * 2f, "Asal masuk; kosongkan Arrival Point bila langsung muncul");
            if (spot.arrivalRoute.Count == 0) spot.arrivalRoute.Add(Make(parent, spot.point.name + "_02_Lewat", spot.point.position - Vector3.forward, "Jalan masuk menuju posisi harian"));
            if (spot.patrolPoints.Count == 0)
            {
                spot.patrolMode = WanderMode.WaypointsPingPong;
                for (int i = 0; i < 3; i++) spot.patrolPoints.Add(Make(parent, spot.point.name + "_Patroli_" + (i + 1).ToString("00"), spot.point.position + Vector3.right * i * 1.5f, "Patroli hari " + spot.fromDay));
            }
            if (spot.point.GetComponent<TownRoutePoint>() == null) { var marker = Undo.AddComponent<TownRoutePoint>(spot.point.gameObject); marker.label = "Posisi harian / tujuan masuk"; }
        }
        EditorUtility.SetDirty(npc); PrefabUtility.RecordPrefabInstancePropertyModifications(npc);
        EditorSceneManager.MarkSceneDirty(npc.gameObject.scene); Selection.activeGameObject = npc.daySpots[0].point.parent.gameObject;
    }
    private static Transform Make(Transform parent, string name, Vector3 position, string label)
    {
        var go = new GameObject(name); Undo.RegisterCreatedObjectUndo(go, "Titik rute NPC"); go.transform.SetParent(parent, true); go.transform.position = position;
        var marker = Undo.AddComponent<TownRoutePoint>(go); marker.label = label; return go.transform;
    }
}

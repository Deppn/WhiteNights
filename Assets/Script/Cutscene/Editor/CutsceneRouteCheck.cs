using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>
/// Memeriksa rute cutscene di scene yang terbuka tanpa Play mode: ruas garis lurus
/// tiap aktor diuji dengan capsule cast yang sama seperti CutsceneNavigation, lalu
/// collider yang menghalangi dilaporkan. Hanya membaca scene.
/// </summary>
public static class CutsceneRouteCheck
{
    public static string Report(string cutsceneId)
    {
        var text = new StringBuilder();
        StoryCutsceneDirector director = Object.FindObjectsByType<StoryCutsceneDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => new SerializedObject(d).FindProperty("cutsceneId").stringValue == cutsceneId);
        if (director == null) return "Director " + cutsceneId + " tidak ditemukan di scene aktif.";

        var steps = (List<StoryCutsceneStep>)typeof(StoryCutsceneDirector)
            .GetField("steps", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(director);
        text.AppendLine("Director: " + Path(director.transform) + " (" + steps.Count + " step)");

        foreach (Transform spawn in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .Where(t => t.name.StartsWith("Spawn") || t.name.Contains("_From")))
            text.AppendLine("Spawn: " + Path(spawn) + " " + spawn.position.ToString("F2"));

        var last = new Dictionary<StoryCutsceneActorSlot, Vector3>();
        for (int i = 0; i < steps.Count; i++)
        {
            StoryCutsceneStep step = steps[i];
            string route = step.routePoints == null ? "" : string.Join(", ", step.routePoints.Where(p => p != null).Select(p => p.name));
            text.AppendLine(string.Format("Step {0} '{1}': actor {2}{3} -> {4} {5}{6}", i + 1, step.stepName, step.actor,
                step.actorOverride != null ? " (" + step.actorOverride.name + ")" : "",
                step.destinationPoint != null ? step.destinationPoint.name : "-",
                step.destinationPoint != null ? step.destinationPoint.position.ToString("F2") : "",
                route.Length > 0 ? " lewat [" + route + "]" : ""));
            if (step.destinationPoint == null) continue;

            var points = new List<Vector3>();
            if (step.routePoints != null) points.AddRange(step.routePoints.Where(p => p != null).Select(p => p.position));
            points.Add(step.destinationPoint.position);

            var starts = new List<KeyValuePair<string, Vector3>>();
            if (last.TryGetValue(step.actor, out Vector3 previous)) starts.Add(new KeyValuePair<string, Vector3>("tujuan sebelumnya", previous));
            else
            {
                if (last.TryGetValue(StoryCutsceneActorSlot.MC, out Vector3 mc)) starts.Add(new KeyValuePair<string, Vector3>("dekat MC", mc));
                foreach (Transform spawn in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(t => t.name.StartsWith("Spawn") || t.name.Contains("_From")))
                    starts.Add(new KeyValuePair<string, Vector3>(spawn.name, spawn.position));
            }

            foreach (var start in starts)
            {
                Vector3 from = start.Value;
                foreach (Vector3 to in points)
                {
                    foreach (RaycastHit hit in Obstacles(from, to))
                        text.AppendLine(string.Format("   TERHALANG dari {0} {1}: {2} di {3} (jarak {4:F1} m dari awal ruas {5:F1} m)",
                            start.Key, from.ToString("F1"), Path(hit.collider.transform), hit.point.ToString("F2"),
                            hit.distance, Vector3.Distance(Flat(from), Flat(to))));
                    from = to;
                }
            }

            last[step.actor] = step.destinationPoint.position;
        }

        return text.ToString();
    }

    /// <summary>
    /// Menambah titik lewat (salinan titik tujuan, jadi komponennya sama) sebelum
    /// Destination Point step yang tujuannya bernama destinationName. Bisa di-Undo.
    /// </summary>
    public static string AddDetour(string cutsceneId, string destinationName, string waypointName, Vector3 position)
    {
        StoryCutsceneDirector director = Object.FindObjectsByType<StoryCutsceneDirector>(FindObjectsInactive.Include, FindObjectsSortMode.None)
            .FirstOrDefault(d => new SerializedObject(d).FindProperty("cutsceneId").stringValue == cutsceneId);
        if (director == null) return "Director " + cutsceneId + " tidak ditemukan.";

        var data = new SerializedObject(director);
        SerializedProperty steps = data.FindProperty("steps");
        for (int i = 0; i < steps.arraySize; i++)
        {
            SerializedProperty step = steps.GetArrayElementAtIndex(i);
            var destination = step.FindPropertyRelative("destinationPoint").objectReferenceValue as Transform;
            if (destination == null || destination.name != destinationName) continue;

            SerializedProperty route = step.FindPropertyRelative("routePoints");
            for (int r = 0; r < route.arraySize; r++)
                if (route.GetArrayElementAtIndex(r).objectReferenceValue is Transform existing && existing.name == waypointName)
                    return "Titik " + waypointName + " sudah terpasang di step " + (i + 1) + ".";

            if (Physics.Raycast(position + Vector3.up * 3f, Vector3.down, out RaycastHit floor, 10f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                position.y = floor.point.y;

            GameObject waypoint = Object.Instantiate(destination.gameObject, destination.parent);
            waypoint.name = waypointName;
            waypoint.transform.position = position;
            waypoint.transform.SetSiblingIndex(destination.GetSiblingIndex());
            Undo.RegisterCreatedObjectUndo(waypoint, "Titik lewat cutscene");

            route.arraySize++;
            route.GetArrayElementAtIndex(route.arraySize - 1).objectReferenceValue = waypoint.transform;
            data.ApplyModifiedProperties();
            UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(director.gameObject.scene);
            return "Titik " + waypointName + " " + position.ToString("F2") + " dipasang di step " + (i + 1) + " (" + destinationName + ").";
        }

        return "Tidak ada step menuju " + destinationName + ".";
    }

    // Sama dengan CutsceneNavigation.Blocked untuk badan standar (radius 0,2, tinggi 1,2).
    static IEnumerable<RaycastHit> Obstacles(Vector3 from, Vector3 to)
    {
        const float radius = 0.2f, height = 1.2f, step = 0.5f;
        Vector3 delta = Flat(to - from);
        float distance = delta.magnitude;
        if (distance < 0.01f) return new RaycastHit[0];
        Vector3 bottom = from + Vector3.up * (step + radius);
        Vector3 top = from + Vector3.up * Mathf.Max(step + radius, height - radius);
        return Physics.CapsuleCastAll(bottom, top, radius, delta / distance, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
            .Where(h => h.normal.y <= 0.55f && h.distance > 0f && !CutsceneNavigation.IsCharacter(h.collider))
            .GroupBy(h => h.collider).Select(g => g.OrderBy(h => h.distance).First())
            .OrderBy(h => h.distance);
    }

    static Vector3 Flat(Vector3 value) { value.y = 0f; return value; }

    static string Path(Transform transform)
    {
        string path = transform.name;
        for (Transform parent = transform.parent; parent != null; parent = parent.parent) path = parent.name + "/" + path;
        return path;
    }
}

using System;
using System.Collections.Generic;

/// <summary>Dijkstra over nonnegative edge costs; infinity means no connection.</summary>
public static class TownPathSearch
{
    public static bool Find(float[,] costs, int start, int goal, List<int> result)
    {
        result.Clear();
        int count = costs.GetLength(0);
        if (costs.GetLength(1) != count || start < 0 || goal < 0 || start >= count || goal >= count) return false;
        var distance = new float[count]; var previous = new int[count]; var visited = new bool[count];
        for (int i = 0; i < count; i++) { distance[i] = float.PositiveInfinity; previous[i] = -1; }
        distance[start] = 0f;
        for (int pass = 0; pass < count; pass++)
        {
            int best = -1;
            for (int i = 0; i < count; i++)
                if (!visited[i] && (best < 0 || distance[i] < distance[best])) best = i;
            if (best < 0 || float.IsPositiveInfinity(distance[best])) break;
            if (best == goal)
            {
                for (int node = goal; node >= 0; node = previous[node]) result.Add(node);
                result.Reverse(); return true;
            }
            visited[best] = true;
            for (int next = 0; next < count; next++)
            {
                float edge = costs[best, next];
                if (visited[next] || edge < 0 || float.IsNaN(edge) || float.IsInfinity(edge)) continue;
                float candidate = distance[best] + edge;
                if (candidate < distance[next]) { distance[next] = candidate; previous[next] = best; }
            }
        }
        return false;
    }
}

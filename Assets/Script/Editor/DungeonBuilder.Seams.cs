using UnityEngine;

public static partial class DungeonBuilder
{
    // A plinth overlaps the irregular lowest stone course and the floor.
    private static void BuildWallFooting(Build b, Transform run, float length)
    {
        const string trim = "SM_Env_Wall_Trim_Floor_01";
        Bounds bounds = PrefabBounds(Prefab(trim));
        int count = Mathf.Max(1, Mathf.CeilToInt(length / 5f));
        float segment = length / count;
        for (int i = 0; i < count; i++)
        {
            Vector3 at = run.position + run.right * (-length * 0.5f + (i + 0.5f) * segment);
            at.y -= 0.12f;
            var go = Place(trim, run, at, run.eulerAngles.y,
                new Vector3((segment + 0.08f) / bounds.size.x, 0.86f / bounds.size.y, 1f));
            go.name = "Wall_Footing_" + i;
            go.layer = b.obsLayer;
            CollectConeHole(b, go);
        }
    }
}

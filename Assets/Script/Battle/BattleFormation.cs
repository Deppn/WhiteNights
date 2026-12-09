using UnityEngine;

/// <summary>
/// Titik muncul musuh di scene Battle. Encounter yang punya formasi sendiri
/// (BattleEncounterData.formation, diisi Tools > Battle > Formasi Musuh)
/// memakai posisi itu relatif ke Formation Anchor; selain itu dipakai
/// Enemy Spawns seperti biasa.
/// </summary>
public static class BattleFormation
{
    public static Transform Anchor(BattleSetup setup)
    {
        if (setup == null) return null;
        if (setup.enemyFormationAnchor != null) return setup.enemyFormationAnchor;

        if (setup.enemySpawns != null && setup.enemySpawns.Length > 0 && setup.enemySpawns[0] != null &&
            setup.enemySpawns[0].parent != null)
        {
            return setup.enemySpawns[0].parent;
        }

        return setup.transform;
    }

    public static bool HasFormation(BattleEncounterData encounter, int index) =>
        encounter != null && encounter.formation != null && index < encounter.formation.Count;

    /// <summary>Banyak musuh yang punya titik muncul untuk encounter ini.</summary>
    public static int Capacity(BattleSetup setup, BattleEncounterData encounter)
    {
        int spawns = setup != null && setup.enemySpawns != null ? setup.enemySpawns.Length : 0;
        int formation = encounter != null && encounter.formation != null ? encounter.formation.Count : 0;
        return Mathf.Max(spawns, formation);
    }

    public static float Scale(BattleEncounterData encounter) =>
        encounter != null ? Mathf.Max(0.1f, encounter.formationScale) : 1f;

    /// <summary>
    /// Mengecilkan/membesarkan musuh dari root-nya tanpa mengangkat kakinya:
    /// titik terbawah sprite tetap di tinggi yang sama seperti skala 1.
    /// </summary>
    public static void ApplyScale(GameObject enemy, float scale)
    {
        if (enemy == null || Mathf.Approximately(scale, 1f)) return;

        float before = FeetHeight(enemy);
        enemy.transform.localScale *= scale;
        float after = FeetHeight(enemy);
        if (!float.IsNaN(before) && !float.IsNaN(after)) enemy.transform.position += Vector3.up * (before - after);
    }

    // Musuh terbang melayang setinggi ini di atas lantai (meter); yang lain menapak.
    static readonly System.Collections.Generic.Dictionary<string, float> Hover =
        new System.Collections.Generic.Dictionary<string, float>
        {
            { "Heavenwing", 1.25f }, { "Forest Moth", 1.3f }, { "Cateracta", 0.9f }
        };

    public static float HoverHeight(EnemyBattle enemy)
    {
        if (enemy == null) return 0f;
        if (enemy.HasPhases) return 0.8f; // Dream Dragon: sayap terbuka, kaki menggantung
        return Hover.TryGetValue(enemy.characterName, out float height) ? height : 0f;
    }

    /// <summary>
    /// Titik terbawah sprite tepat di lantai (raycast), atau melayang setinggi
    /// HoverHeight untuk musuh terbang. Dipanggil setelah ApplyScale.
    /// </summary>
    public static void Ground(GameObject enemy)
    {
        float feet = FeetHeight(enemy);
        if (float.IsNaN(feet)) return;

        Vector3 at = enemy.transform.position;
        Physics.SyncTransforms();
        var hits = new RaycastHit[8];
        int count = enemy.scene.GetPhysicsScene().Raycast(new Vector3(at.x, feet + 3f, at.z), Vector3.down, hits, 12f,
            Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        float floor = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].normal.y < 0.5f || hits[i].collider.transform.IsChildOf(enemy.transform)) continue;
            floor = Mathf.Max(floor, hits[i].point.y);
        }

        if (float.IsNegativeInfinity(floor)) return;
        float lift = floor + 0.02f + HoverHeight(enemy.GetComponent<EnemyBattle>()) - feet;
        if (Mathf.Abs(lift) < 4f) enemy.transform.position += Vector3.up * lift;
    }

    static float FeetHeight(GameObject enemy)
    {
        float min = float.NaN;
        foreach (SpriteRenderer renderer in enemy.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (renderer.sprite == null) continue;
            float y = renderer.bounds.min.y;
            min = float.IsNaN(min) ? y : Mathf.Min(min, y);
        }

        return min;
    }

    public static Vector3 SpawnPosition(BattleSetup setup, BattleEncounterData encounter, int index)
    {
        if (HasFormation(encounter, index))
        {
            return Anchor(setup).TransformPoint(encounter.formation[index]);
        }

        if (setup.enemySpawns != null && index < setup.enemySpawns.Length && setup.enemySpawns[index] != null)
        {
            return setup.enemySpawns[index].position;
        }

        return Anchor(setup).position;
    }
}

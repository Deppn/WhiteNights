using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Memunculkan beberapa simbol musuh (RoamingEnemy) di titik acak dalam kotak
/// zona ini, dengan encounter acak dari FieldEncounterTable sesuai malam.
///
/// - Jumlahnya mengikuti luas zona dan makin padat di malam-malam akhir
///   (Density + Density Per Night, paling banyak Max Count), sedikit acak
///   per kunjungan. Mulai Malam III sekitar sepertiga simbol elite: lebih
///   merah, lebih besar, lebih cepat dari MC berlari, dan musuhnya +2 level.
/// - Susunan acak dibuat sekali per kunjungan area (AreaVisit), jadi tetap
///   sama saat pemain kembali dari battle; musuh yang sudah kalah tidak
///   muncul lagi sampai pemain pindah area lalu kembali.
/// - Titik dipilih di lantai yang kosong, berjauhan satu sama lain, dan tidak
///   dekat pintu masuk (SceneSpawnPoint / ScenePortal) maupun pemain.
/// </summary>
[DisallowMultipleComponent]
public sealed class EnemySpawnZone : MonoBehaviour
{
    [Tooltip("Prefab simbol musuh (Assets/Battle/Monster/prefabs/Roaming Monster).")]
    public GameObject symbolPrefab;

    [Tooltip("Daftar encounter acak per malam.")]
    public FieldEncounterTable table;

    [Header("Area (kotak lokal XZ, berpusat di objek ini, di tinggi lantai)")]
    public Vector2 size = new Vector2(8f, 8f);

    [Header("Jumlah")]
    [Tooltip("Zona baru aktif mulai Story Stage ini. 1 = Malam II (Malam I adalah tutorial).")]
    [Min(0)] public int minStoryStage = 1;
    [Tooltip("Rata-rata simbol per m² zona di Malam II. Sisa pecahan menjadi peluang satu simbol tambahan per kunjungan.")]
    [Min(0f)] public float density = 0.0075f;
    [Tooltip("Tambahan kepadatan untuk setiap malam sesudah Malam II.")]
    [Min(0f)] public float densityPerNight = 0.0014f;
    [Min(0)] public int maxCount = 3;
    [Tooltip("Simbol yang sudah dipasang manual di ruangan ini; jumlah zona dikurangi sebanyak ini.")]
    [Min(0)] public int placedNearby = 0;

    [Header("Elite")]
    [Range(1, 7)] public int eliteFromNight = 3;
    [Range(0f, 1f)] public float eliteChance = 0.35f;
    public Color eliteTint = new Color(1f, 0.55f, 0.5f, 1f);
    [Min(1f)] public float eliteScale = 1.2f;

    [Header("Penempatan")]
    [Min(0.5f)] public float minSpacing = 3f;
    [Min(0f)] public float keepAwayFromEntrances = 6f;
    public LayerMask groundLayers = ~0;
    public LayerMask obstacleLayers = ~0;

    private sealed class Plan
    {
        public Vector3 position;
        public BattleEncounterData encounter;
        public bool elite;
    }

    private string ZoneId => gameObject.scene.name + "_Zone_" + name;

    // Rata-rata jumlah simbol zona ini pada malam tertentu.
    public float ExpectedCount(int night) =>
        Mathf.Max(0f, Mathf.Min(maxCount, size.x * size.y * (density + densityPerNight * Mathf.Max(0, night - 2))) - placedNearby);

    public int CountFor(int night, System.Random random)
    {
        float expected = ExpectedCount(night);
        int whole = Mathf.FloorToInt(expected);
        return whole + (random.NextDouble() < expected - whole ? 1 : 0);
    }

    private void Start()
    {
        if (symbolPrefab == null || table == null || !StoryProgressManager.HasReachedStage(minStoryStage))
        {
            return;
        }

        int night = QuestManager.CurrentDay;
        List<Plan> plans = AreaVisit.Layout(ZoneId, () => BuildLayout(night));

        for (int i = 0; i < plans.Count; i++)
        {
            string id = ZoneId + "#" + i;
            if (!AreaVisit.IsDefeated(id))
            {
                Spawn(plans[i], id, i);
            }
        }
    }

    // Pratinjau editor: titik yang akan dipakai pada malam tertentu, dan jumlah yang diminta.
    public List<Vector3> PreviewPositions(int night, out int requested)
    {
        var random = new System.Random(StableHash(ZoneId) ^ (AreaVisit.VisitNumber * 7919));
        requested = CountFor(night, random);
        var result = new List<Vector3>();
        foreach (Plan plan in BuildLayout(night)) result.Add(plan.position);
        return result;
    }

    private List<Plan> BuildLayout(int night)
    {
        var plans = new List<Plan>();
        var random = new System.Random(StableHash(ZoneId) ^ (AreaVisit.VisitNumber * 7919));
        int count = CountFor(night, random);
        if (count <= 0)
        {
            return plans;
        }
        List<Vector3> avoid = EntrancePoints();
        var taken = new List<Vector3>();
        foreach (RoamingEnemy placed in FindObjectsByType<RoamingEnemy>(FindObjectsInactive.Exclude))
        {
            taken.Add(placed.transform.position);
        }

        for (int i = 0; i < count; i++)
        {
            BattleEncounterData encounter = table.Pick(night, random);
            if (encounter == null)
            {
                break;
            }

            for (int attempt = 0; attempt < 30; attempt++)
            {
                var local = new Vector3(
                    ((float)random.NextDouble() - 0.5f) * size.x, 0f,
                    ((float)random.NextDouble() - 0.5f) * size.y);
                if (!TryGround(transform.TransformPoint(local), out Vector3 point)) continue;
                if (!IsFarFrom(point, avoid, keepAwayFromEntrances) || !IsFarFrom(point, taken, minSpacing)) continue;
                if (IsBlocked(point)) continue;

                taken.Add(point);
                plans.Add(new Plan
                {
                    position = point,
                    encounter = encounter,
                    elite = night >= eliteFromNight && random.NextDouble() < eliteChance
                });
                break;
            }
        }

        return plans;
    }

    private void Spawn(Plan plan, string id, int index)
    {
        // Dibuat di bawah induk nonaktif supaya ID dan encounter terisi
        // sebelum Awake RoamingEnemy berjalan.
        var holder = new GameObject("Pending");
        holder.SetActive(false);
        holder.transform.SetParent(transform, false);

        GameObject symbol = Instantiate(symbolPrefab, plan.position, Quaternion.identity, holder.transform);
        symbol.name = $"Symbol_{index}_{plan.encounter.encounterName}{(plan.elite ? " (Elite)" : string.Empty)}";

        RoamingEnemy enemy = symbol.GetComponent<RoamingEnemy>();
        if (enemy != null)
        {
            enemy.idOverride = id;
            enemy.encounter = plan.encounter;
            enemy.battleSceneName = "Battle";
            enemy.respawnAfterVictory = false;
            enemy.respawnOnAreaReentry = true;
            enemy.levelBonus = plan.elite ? EnemyScaling.EliteLevelBonus : 0;
        }

        if (plan.elite)
        {
            symbol.transform.localScale *= eliteScale;
            foreach (SpriteRenderer sprite in symbol.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (sprite.gameObject.name != "Alert") sprite.color *= eliteTint;
            }
        }

        symbol.transform.SetParent(transform, true);
        Destroy(holder);
    }

    private bool TryGround(Vector3 around, out Vector3 point)
    {
        point = around;
        RaycastHit[] hits = Physics.RaycastAll(
            around + Vector3.up * 3f, Vector3.down, 6f, groundLayers, QueryTriggerInteraction.Ignore);

        // Hanya lantai setinggi zona (di atas peti, meja, atau rak tidak dihitung).
        float best = float.NegativeInfinity;
        foreach (RaycastHit hit in hits)
        {
            if (hit.normal.y < 0.7f || IsActor(hit.collider)) continue;
            if (Mathf.Abs(hit.point.y - transform.position.y) > 0.6f) continue;
            best = Mathf.Max(best, hit.point.y);
        }

        if (float.IsNegativeInfinity(best))
        {
            return false;
        }

        point.y = best;
        return true;
    }

    // Ruang setinggi badan dan selebar simbol bebas dari dinding/props.
    private bool IsBlocked(Vector3 point)
    {
        Collider[] hits = Physics.OverlapCapsule(
            point + Vector3.up * 0.75f, point + Vector3.up * 1.5f, 0.55f,
            obstacleLayers, QueryTriggerInteraction.Ignore);

        foreach (Collider hit in hits)
        {
            if (!IsActor(hit)) return true;
        }

        return false;
    }

    private static bool IsActor(Collider hit) =>
        hit.GetComponentInParent<PlayerWalk>() != null ||
        hit.GetComponentInParent<PersistentPlayerRig>() != null ||
        hit.GetComponentInParent<RoamingEnemy>() != null ||
        hit.GetComponentInParent<TownNPC>() != null ||
        hit.GetComponentInParent<StoryNPCActor>() != null;

    private static List<Vector3> EntrancePoints()
    {
        var points = new List<Vector3>();
        foreach (SceneSpawnPoint spawn in FindObjectsByType<SceneSpawnPoint>(FindObjectsInactive.Include))
            points.Add(spawn.transform.position);
        foreach (ScenePortal portal in FindObjectsByType<ScenePortal>(FindObjectsInactive.Include))
            points.Add(portal.transform.position);
        PlayerWalk walk = FindAnyObjectByType<PlayerWalk>();
        if (walk != null) points.Add(walk.transform.position);
        return points;
    }

    private static bool IsFarFrom(Vector3 point, List<Vector3> others, float distance)
    {
        foreach (Vector3 other in others)
        {
            Vector3 flat = point - other;
            flat.y = 0f;
            if (flat.sqrMagnitude < distance * distance && Mathf.Abs(point.y - other.y) < 2.5f) return false;
        }

        return true;
    }

    private static int StableHash(string text)
    {
        unchecked
        {
            int hash = 23;
            foreach (char c in text) hash = hash * 31 + c;
            return hash;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.35f, 0.3f, 0.12f);
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.DrawCube(Vector3.up * 0.05f, new Vector3(size.x, 0.1f, size.y));
        Gizmos.color = new Color(1f, 0.35f, 0.3f, 0.8f);
        Gizmos.DrawWireCube(Vector3.up * 0.05f, new Vector3(size.x, 0.1f, size.y));
    }
#endif
}

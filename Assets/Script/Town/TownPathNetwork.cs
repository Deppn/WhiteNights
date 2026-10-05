using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Shared village road graph. Markers describe walkable floor positions.</summary>
public sealed class TownPathNetwork : MonoBehaviour
{
    public List<TownPathNode> nodes = new List<TownPathNode>();
    [Tooltip("Layer lantai untuk klik titik di editor.")]
    public LayerMask floorLayers = ~0;
    [Tooltip("Jarak maksimum NPC mencari sambungan masuk ke jalan.")]
    [Min(0.2f)] public float attachDistance = 4f;
    [Tooltip("Di dekat tujuan, NPC keluar dari jalan jika ruas langsung aman.")]
    [Min(0.2f)] public float exitDistance = 2f;
    [Min(0.1f)] public float probeSpacing = 0.35f;

    public static TownPathNetwork FindFor(GameObject actor)
    {
        foreach (var network in UnityEngine.Object.FindObjectsByType<TownPathNetwork>(FindObjectsSortMode.None))
            if (network.isActiveAndEnabled && network.gameObject.scene == actor.scene) return network;
        return null;
    }

    public List<TownPathNode> ActiveNodes()
    {
        var result = new List<TownPathNode>();
        foreach (var node in nodes)
            if (node != null && node.open && node.isActiveAndEnabled && node.gameObject.scene == gameObject.scene && !result.Contains(node)) result.Add(node);
        return result;
    }

    public bool TryRoute(Transform actor, Vector3 destination, CutsceneNavigationSettings settings, List<Vector3> route)
        => TryRoute(actor, destination, settings, route, out _);

    public bool TryRoute(Transform actor, Vector3 destination, CutsceneNavigationSettings settings,
        List<Vector3> route, out string reason)
    {
        route.Clear(); reason = null;
        if (actor == null) { reason = "NPC belum dipilih."; return false; }
        settings = settings.ForActor(actor);
        // Use the same floor projection as Move: markers may sit above the floor,
        // and a centred sprite's root is not its foot position.
        if (!TryFloorPoint(actor, actor.position - Vector3.up * settings.footOffset, settings, out var from))
        { reason = "Lantai di bawah NPC tidak ditemukan. Periksa Ground Layers dan collider lantainya."; return false; }
        if (!TryFloorPoint(actor, destination, settings, out destination))
        { reason = "Lantai di bawah tujuan tidak ditemukan. Periksa posisi tujuan, Ground Layers, dan collider lantainya."; return false; }
        // A short unobstructed connection inside the same area needs no road detour.
        if (Vector3.Distance(from, destination) <= exitDistance && CanConnect(actor, from, destination, settings))
        { route.Add(destination); return true; }
        var available = ActiveNodes();
        int count = available.Count, start = count, goal = count + 1;
        if (count == 0)
        { reason = "Jaringan tidak memiliki titik aktif. Isi Nodes dengan titik jalan yang aktif dan Open, lalu simpan scene."; return false; }
        var positions = new Vector3[count];
        var grounded = new bool[count];
        for (int i = 0; i < count; i++)
            grounded[i] = TryFloorPoint(actor, available[i].transform.position, settings, out positions[i]);
        int entries = 0, exits = 0;
        float nearestEntry = float.PositiveInfinity, nearestExit = float.PositiveInfinity;
        string entryName = null, exitName = null, entryFailure = null, exitFailure = null, floorFailure = null;
        var blockedLinks = new List<string>();
        var costs = new float[count + 2, count + 2];
        for (int i = 0; i < count + 2; i++) for (int j = 0; j < count + 2; j++) costs[i, j] = float.PositiveInfinity;
        for (int i = 0; i < count; i++)
        {
            if (!grounded[i]) { if (floorFailure == null) floorFailure = available[i].name; continue; }
            Vector3 pos = positions[i];
            float enter = Vector3.Distance(from, pos), leave = Vector3.Distance(destination, pos);
            if (enter < nearestEntry) { nearestEntry = enter; entryName = available[i].name; }
            if (leave < nearestExit) { nearestExit = leave; exitName = available[i].name; }
            if (enter <= attachDistance)
            {
                if (CanConnect(actor, from, pos, settings, out var issue)) { costs[start, i] = enter; entries++; }
                else if (entryFailure == null) entryFailure = $"NPC → '{available[i].name}': {issue}";
            }
            if (leave <= exitDistance)
            {
                if (CanConnect(actor, pos, destination, settings, out var issue)) { costs[i, goal] = leave; exits++; }
                else if (exitFailure == null) exitFailure = $"'{available[i].name}' → tujuan: {issue}";
            }
            foreach (var linked in available[i].links)
            {
                int j = available.IndexOf(linked);
                if (j < 0 || j == i || !grounded[j]) continue;
                // Reject authored shortcuts through walls, gaps, or wrong floors too.
                if (!CanConnect(actor, pos, positions[j], settings, out var issue) ||
                    !CanConnect(actor, positions[j], pos, settings, out issue))
                {
                    if (blockedLinks.Count < 3) blockedLinks.Add($"'{available[i].name}' ↔ '{available[j].name}': {issue}");
                    continue;
                }
                costs[i, j] = costs[j, i] = Vector3.Distance(pos, positions[j]);
            }
        }
        var indices = new List<int>();
        if (!TownPathSearch.Find(costs, start, goal, indices))
        {
            var issues = new List<string>();
            if (entries == 0) issues.Add(entryName == null ? "Tidak ada titik jalan dengan lantai yang terdeteksi." :
                nearestEntry > attachDistance ? $"Titik masuk terdekat '{entryName}' berjarak {nearestEntry:F2}, melebihi Attach Distance {attachDistance:F2}. Tambahkan titik dekat NPC dan hubungkan ke jalan." :
                "Sambungan masuk tertutup. " + entryFailure);
            if (exits == 0 && exitName != null) issues.Add(nearestExit > exitDistance ?
                $"Titik keluar terdekat '{exitName}' berjarak {nearestExit:F2}, melebihi Exit Distance {exitDistance:F2}. Tambahkan titik dekat tujuan dan hubungkan ke jalan." :
                "Sambungan ke tujuan tertutup. " + exitFailure);
            if (entries > 0 && exits > 0)
            {
                issues.Add($"Ada {entries} sambungan masuk dan {exits} sambungan keluar, tetapi Links yang aman tidak menghubungkannya. Periksa simpang/tangga di antaranya.");
                if (blockedLinks.Count > 0) issues.Add("Contoh ruas yang ditolak: " + string.Join("; ", blockedLinks));
            }
            if (floorFailure != null) issues.Add($"Lantai di bawah titik '{floorFailure}' tidak ditemukan.");
            reason = string.Join("\n", issues); return false;
        }
        foreach (int index in indices) if (index < count) route.Add(positions[index]);
        route.Add(destination); return true;
    }

    public bool CanLeavePath(Transform actor, Vector3 destination, CutsceneNavigationSettings settings)
    {
        settings = settings.ForActor(actor);
        if (!TryFloorPoint(actor, destination, settings, out destination)) return false;
        Vector3 feet = actor.position - Vector3.up * settings.footOffset;
        return Vector3.Distance(feet, destination) <= exitDistance && CanConnect(actor, feet, destination, settings);
    }

    /// <summary>Same entry, road-following, and safe final approach for arrivals and returns.</summary>
    public IEnumerator MoveAlongPath(Transform actor, CharacterController controller, Vector3 destination,
        CutsceneNavigationSettings settings, float speed, float stopDistance, float maxSegmentDuration,
        Action<Vector3> animate, Func<bool> canContinue, CutsceneNavigation.Result result)
    {
        result.arrived = false; result.reason = null;
        if (actor == null || !canContinue()) { result.reason = "Gerakan dibatalkan."; yield break; }
        // Resolve once; the shared graph takes precedence over optional NavMesh movement.
        settings = settings.ForActor(actor, controller).WithoutNavMesh();
        var route = new List<Vector3>();
        if (!TryRoute(actor, destination, settings, route, out var failure))
        { result.reason = failure; yield break; }
        destination = route[route.Count - 1];
        for (int i = 0; i < route.Count - 1; i++)
        {
            if (actor == null || !canContinue()) { result.reason = "Gerakan dibatalkan."; yield break; }
            if (CanLeavePath(actor, destination, settings)) break;
            bool leaving = false;
            float nextCheck = Time.unscaledTime + 0.15f;
            var segment = new CutsceneNavigation.Result();
            yield return CutsceneNavigation.Move(actor, controller, route[i], settings, speed, stopDistance,
                SegmentDuration(actor.position, route[i], speed, maxSegmentDuration), animate,
                () =>
                {
                    if (actor == null || !canContinue()) return false;
                    if (Time.unscaledTime >= nextCheck)
                    {
                        nextCheck = Time.unscaledTime + 0.15f;
                        leaving = CanLeavePath(actor, destination, settings);
                    }
                    return !leaving;
                }, segment);
            if (actor == null || !canContinue()) { result.reason = "Gerakan dibatalkan."; yield break; }
            if (leaving) break;
            if (!segment.arrived) { result.reason = segment.reason; yield break; }
        }
        if (actor == null || !canContinue()) { result.reason = "Gerakan dibatalkan."; yield break; }
        yield return CutsceneNavigation.Move(actor, controller, destination, settings, speed, stopDistance,
            SegmentDuration(actor.position, destination, speed, maxSegmentDuration), animate, canContinue, result);
    }

    private static float SegmentDuration(Vector3 from, Vector3 to, float speed, float configured) =>
        Mathf.Max(configured, Vector3.Distance(from, to) / Mathf.Max(0.1f, speed) * 3f + 2f);

    private bool CanConnect(Transform actor, Vector3 from, Vector3 to, CutsceneNavigationSettings settings)
        => CanConnect(actor, from, to, settings, out _);

    private static bool TryFloorPoint(Transform actor, Vector3 marker, CutsceneNavigationSettings settings, out Vector3 feet)
    {
        bool found = CutsceneNavigation.TryGround(actor, marker + Vector3.up * settings.footOffset, settings, out var root);
        feet = root - Vector3.up * settings.footOffset;
        return found;
    }

    private bool CanConnect(Transform actor, Vector3 from, Vector3 to, CutsceneNavigationSettings settings, out string reason)
    {
        reason = null;
        // Walk the floor horizontally, using the previous tread's height for the
        // next probe, just like CutsceneNavigation.Move. Interpolating Y between
        // markers incorrectly treats a landing followed by stairs as a ramp.
        Vector3 horizontal = to - from; horizontal.y = 0f;
        float spacing = Mathf.Min(0.1f, Mathf.Max(0.02f, probeSpacing));
        int samples = Mathf.Max(1, Mathf.CeilToInt(horizontal.magnitude / spacing));
        Vector3 previous = from;
        for (int i = 0; i <= samples; i++)
        {
            Vector3 expected = Vector3.Lerp(from, to, (float)i / samples);
            expected.y = previous.y;
            if (!CutsceneNavigation.TryGround(actor, expected + Vector3.up * settings.footOffset, settings, out var root))
            { reason = $"lantai tidak ditemukan di {expected.ToString("F2")}."; return false; }
            Vector3 feet = root - Vector3.up * settings.footOffset;
            if (Mathf.Abs(feet.y - previous.y) > settings.maxFloorDifference)
            { reason = $"lantai terputus/tinggi satu pijakan melebihi {settings.maxFloorDifference:F2} di {expected.ToString("F2")} (lantai Y={feet.y:F2}). Periksa collider anak tangga atau apakah garis melintasi tepi lantai."; return false; }
            if (i > 0)
            {
                // Match the horizontal body sweep used by cutscene movement.
                // A diagonal downward sweep can hit the riser of a valid stair.
                Vector3 delta = feet - previous; delta.y = 0f;
                float length = delta.magnitude;
                if (length > 0.001f)
                {
                    float radius = settings.bodyRadius;
                    Vector3 bottom = previous + Vector3.up * (settings.maxFloorDifference + radius);
                    Vector3 top = previous + Vector3.up * Mathf.Max(settings.maxFloorDifference + radius, settings.bodyHeight - radius);
                    foreach (var hit in Physics.CapsuleCastAll(bottom, top, radius, delta / length, length, settings.obstacleLayers, QueryTriggerInteraction.Ignore))
                    {
                        var t = hit.collider.transform;
                        if (t == actor || t.IsChildOf(actor) || hit.normal.y > 0.55f ||
                            t.GetComponentInParent<TownNPC>() != null || t.GetComponentInParent<StoryNPCActor>() != null ||
                            t.GetComponentInParent<PlayerWalk>() != null || t.GetComponentInParent<PersistentPlayerRig>() != null) continue;
                        reason = $"terhalang collider '{hit.collider.name}' di {hit.point.ToString("F2")}."; return false;
                    }
                }
            }
            previous = feet;
        }
        // Stacked floors can share X/Z. Reaching the coordinates on the wrong
        // storey is not a valid connection to the requested node.
        if (Mathf.Abs(previous.y - to.y) > settings.maxFloorDifference)
        { reason = $"jalur tiba di lantai Y={previous.y:F2}, tetapi tujuan berada di Y={to.y:F2}. Hubungkan melalui tangga yang mencapai lantai tujuan."; return false; }
        return true;
    }
}

using System;
using System.Collections;
using UnityEngine;
using UnityEngine.AI;

[Serializable]
public sealed class CutsceneNavigationSettings
{
    [Tooltip("Opsional: ON mencari jalan di NavMesh. OFF mengikuti titik lewat dan tujuan tanpa bake.")]
    public bool useNavigation = false;
    public int agentTypeId = 0;
    public int areaMask = NavMesh.AllAreas;
    [Tooltip("Layer collider lantai/tangga. Jangan memasukkan atap bila karakter berada di bawahnya.")]
    public LayerMask groundLayers = ~0;
    [Min(0.05f)] public float sampleRadius = 0.75f;
    [Min(0.05f)] public float maxFloorDifference = 0.5f;
    [Min(0.05f)] public float groundProbeUp = 0.4f;
    [Min(0.1f)] public float groundProbeDown = 8f;
    [Tooltip("Koreksi tambahan setelah posisi kaki dihitung otomatis. Biarkan 0 untuk prefab standar.")]
    public float footOffset = 0f;
    [Tooltip("Hitung posisi kaki dari CharacterController. Foot Offset menjadi penyesuaian tambahan.")]
    public bool autoControllerFootOffset = true;
    [Tooltip("Tanpa CharacterController, hitung jarak kaki dari sprite agar pivot tengah tidak masuk lantai.")]
    public bool autoSpriteFootOffset = true;
    [Tooltip("Jangkauan probe tambahan di sekitar kaki untuk tepi tangga/celah collider kecil.")]
    [Min(0.01f)] public float groundSupportRadius = 0.12f;
    public CutsceneNavigationSettings WithoutNavMesh()
    {
        var copy = (CutsceneNavigationSettings)MemberwiseClone();
        copy.useNavigation = false;
        return copy;
    }

    public CutsceneNavigationSettings ForActor(Transform actor, CharacterController controller = null)
    {
        if (actor == null) return this;
        if (controller == null) controller = actor.GetComponent<CharacterController>();
        bool useController = autoControllerFootOffset && controller != null;
        bool useSprite = autoSpriteFootOffset && controller == null;
        if (!useController && !useSprite) return this;
        var copy = (CutsceneNavigationSettings)MemberwiseClone();
        // Resolved settings are passed through several navigation helpers.
        copy.autoControllerFootOffset = false;
        copy.autoSpriteFootOffset = false;
        copy.footOffset += CutsceneNavigation.RootToFeetOffset(actor, controller);
        if (!useController) return copy;
        Vector3 scale = controller.transform.lossyScale;
        float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
        copy.groundProbeUp = Mathf.Max(groundProbeUp, controller.stepOffset * Mathf.Abs(scale.y) + controller.skinWidth * Mathf.Abs(scale.y) + 0.05f);
        copy.maxFloorDifference = Mathf.Max(maxFloorDifference, controller.stepOffset * Mathf.Abs(scale.y) + controller.skinWidth * Mathf.Abs(scale.y) + 0.05f);
        copy.groundSupportRadius = Mathf.Max(groundSupportRadius, Mathf.Min(radius * 0.75f, 0.3f));
        return copy;
    }
    [Tooltip("Penghalang fisik pada rute waypoint tanpa NavMesh.")]
    public LayerMask obstacleLayers = ~0;
    [Min(0.05f)] public float bodyRadius = 0.2f;
    [Min(0.5f)] public float bodyHeight = 1.2f;
    [Min(0.1f)] public float repathInterval = 0.5f;
    [Min(0.5f)] public float stuckTimeout = 3f;
    public NavMeshQueryFilter Filter => new NavMeshQueryFilter { agentTypeID = agentTypeId, areaMask = areaMask };
}

/// <summary>Shared cutscene movement; no straight-line fallback when a NavMesh route fails.</summary>
public static class CutsceneNavigation
{
    public sealed class Result { public bool arrived; public string reason; }

    /// <summary>Signed world-space distance from the actor root to its feet.</summary>
    public static float RootToFeetOffset(Transform actor, CharacterController controller = null, SpriteRenderer sprite = null)
    {
        if (actor == null) return 0f;
        if (controller == null) controller = actor.GetComponent<CharacterController>();
        if (controller != null)
        {
            Vector3 scale = controller.transform.lossyScale;
            float radius = controller.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float halfHeight = Mathf.Max(controller.height * Mathf.Abs(scale.y) * 0.5f, radius);
            return actor.position.y - (controller.transform.TransformPoint(controller.center).y - halfHeight);
        }
        if (sprite == null) sprite = actor.GetComponentInChildren<SpriteRenderer>(true);
        if (sprite == null || sprite.sprite == null) return 0f;
        // Use sprite geometry, even while its renderer is hidden. Do not use the
        // interaction capsule: its dimensions describe talking range, not feet.
        Bounds bounds = sprite.sprite.bounds;
        Vector3 center = bounds.center;
        if (sprite.flipX) center.x = -center.x;
        if (sprite.flipY) center.y = -center.y;
        Vector3 extents = bounds.extents;
        Transform visual = sprite.transform;
        float halfHeightWorld = Mathf.Abs(visual.TransformVector(Vector3.right * extents.x).y)
            + Mathf.Abs(visual.TransformVector(Vector3.up * extents.y).y)
            + Mathf.Abs(visual.TransformVector(Vector3.forward * extents.z).y);
        return actor.position.y - (visual.TransformPoint(center).y - halfHeightWorld);
    }


    public static bool TryGround(Transform actor, Vector3 hint, CutsceneNavigationSettings settings, out Vector3 ground)
    {
        settings = settings.ForActor(actor);
        ground = hint;
        float up = Mathf.Max(settings.groundProbeUp, settings.maxFloorDifference + 0.05f);
        Vector3 origin = hint - Vector3.up * settings.footOffset + Vector3.up * up;
        bool found = Probe(actor, origin, up + settings.groundProbeDown, settings, out var hit);
        if (found)
        {
            ground.y = hit.point.y + settings.footOffset;
            if (Mathf.Abs(ground.y - hint.y) <= settings.maxFloorDifference) return true;
        }
        // Use nearby support only when the centre missed or hit a much lower floor.
        // Preserve X/Z: probing beside the foot must not pull the actor sideways.
        float bestDelta = found ? Mathf.Abs(ground.y - hint.y) : float.PositiveInfinity;
        float radius = Mathf.Max(0.01f, settings.groundSupportRadius);
        for (int i = 0; i < 4; i++)
        {
            Vector3 offset = i == 0 ? Vector3.right : i == 1 ? Vector3.left : i == 2 ? Vector3.forward : Vector3.back;
            if (!Probe(actor, origin + offset * radius, up + settings.groundProbeDown, settings, out hit)) continue;
            float y = hit.point.y + settings.footOffset;
            float delta = Mathf.Abs(y - hint.y);
            if (delta > settings.maxFloorDifference || delta >= bestDelta) continue;
            found = true; bestDelta = delta; ground.y = y;
        }
        return found;
    }

    private static bool Probe(Transform actor, Vector3 origin, float distance, CutsceneNavigationSettings settings, out RaycastHit selected)
    {
        selected = default;
        float nearest = float.PositiveInfinity;
        foreach (var hit in Physics.RaycastAll(origin, Vector3.down, distance, settings.groundLayers, QueryTriggerInteraction.Ignore))
        {
            Transform t = hit.collider.transform;
            if (actor != null && (t == actor || t.IsChildOf(actor))) continue;
            if (hit.collider.GetComponentInParent<StoryNPCActor>() != null ||
                hit.collider.GetComponentInParent<TownNPC>() != null ||
                hit.collider.GetComponentInParent<PlayerWalk>() != null ||
                hit.collider.GetComponentInParent<PersistentPlayerRig>() != null) continue;
            if (hit.normal.y < 0.55f || hit.distance >= nearest) continue;
            nearest = hit.distance; selected = hit;
        }
        return nearest < float.PositiveInfinity;
    }

    public static bool TryPosition(Transform actor, Vector3 hint, CutsceneNavigationSettings settings, out Vector3 position)
    {
        settings = settings.ForActor(actor);
        // Ground projection corrects waypoints placed above the walking surface.
        bool hasGround = TryGround(actor, hint, settings, out position);
        if (!settings.useNavigation) return hasGround;
        Vector3 feet = position - Vector3.up * settings.footOffset;
        if (!NavMesh.SamplePosition(feet, out var sample, settings.sampleRadius, settings.Filter)) return false;
        if (Mathf.Abs(sample.position.y - feet.y) > settings.maxFloorDifference) return false;
        position = sample.position + Vector3.up * settings.footOffset;
        // A baked height mesh can approximate stair treads; use their real collider height.
        if (TryGround(actor, position, settings, out var physical) &&
            Mathf.Abs(physical.y - position.y) <= settings.maxFloorDifference) position = physical;
        return true;
    }

    public static bool TryPath(Transform actor, Vector3 from, Vector3 to, CutsceneNavigationSettings settings,
        NavMeshPath path, out Vector3 start, out Vector3 end)
    {
        settings = settings.ForActor(actor);
        start = from; end = to;
        if (!TryPosition(actor, from, settings, out start) || !TryPosition(actor, to + Vector3.up * settings.footOffset, settings, out end)) return false;
        Vector3 offset = Vector3.up * settings.footOffset;
        return NavMesh.CalculatePath(start - offset, end - offset, settings.Filter, path) &&
               path.status == NavMeshPathStatus.PathComplete && path.corners.Length > 0;
    }

    public static void Place(Transform actor, CharacterController controller, Vector3 position)
    {
        bool enabled = controller != null && controller.enabled;
        if (enabled) controller.enabled = false;
        actor.position = position;
        Physics.SyncTransforms();
        if (enabled) controller.enabled = true;
    }

    public static bool Snap(Transform actor, CharacterController controller, Vector3 hint, CutsceneNavigationSettings settings)
    {
        settings = settings.ForActor(actor, controller);
        if (!TryPosition(actor, hint + Vector3.up * settings.footOffset, settings, out var position))
        {
            Debug.LogWarning($"[Cutscene] {actor.name}: " + (settings.useNavigation ? "titik tidak berada di lantai/NavMesh. Periksa layer dan bake." : "lantai tidak ditemukan. Periksa collider dan Ground Layers; NavMesh tidak diperlukan."), actor);
            return false;
        }
        Place(actor, controller, position);
        return true;
    }

    public static bool IsCharacter(Collider collider) =>
        collider.GetComponentInParent<PlayerWalk>() != null ||
        collider.GetComponentInParent<PersistentPlayerRig>() != null ||
        collider.GetComponentInParent<StoryNPCActor>() != null ||
        collider.GetComponentInParent<TownNPC>() != null;

    private static bool Blocked(Transform actor, Vector3 from, Vector3 to, CutsceneNavigationSettings settings)
    {
        Vector3 delta = to - from; delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 0.00001f) return false;
        float radius = Mathf.Max(0.05f, settings.bodyRadius);
        Vector3 feet = from - Vector3.up * settings.footOffset;
        Vector3 bottom = feet + Vector3.up * (settings.maxFloorDifference + radius);
        Vector3 top = feet + Vector3.up * Mathf.Max(settings.maxFloorDifference + radius, settings.bodyHeight - radius);
        foreach (var hit in Physics.CapsuleCastAll(bottom, top, radius, delta / distance, distance, settings.obstacleLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform == actor || hit.collider.transform.IsChildOf(actor)) continue;
            if (hit.normal.y > 0.55f) continue;
            // MC, pendamping, dan NPC bukan bangunan: cukup dilewati, jangan gagalkan cutscene.
            if (IsCharacter(hit.collider)) continue;
            return true;
        }
        return false;
    }

    public static IEnumerator Move(Transform actor, CharacterController controller, Transform target,
        CutsceneNavigationSettings settings, float speed, float stopDistance, float maxDuration,
        Action<Vector3> animate, Func<bool> canContinue, Result result) =>
        MoveInternal(actor, controller, () => target.position, () => target != null, settings,
            speed, stopDistance, maxDuration, animate, canContinue, result);

    // Static road segments need no temporary scene GameObject, including on skip/cancellation.
    public static IEnumerator Move(Transform actor, CharacterController controller, Vector3 target,
        CutsceneNavigationSettings settings, float speed, float stopDistance, float maxDuration,
        Action<Vector3> animate, Func<bool> canContinue, Result result) =>
        MoveInternal(actor, controller, () => target, () => true, settings,
            speed, stopDistance, maxDuration, animate, canContinue, result);

    private static IEnumerator MoveInternal(Transform actor, CharacterController controller,
        Func<Vector3> targetPosition, Func<bool> targetExists,
        CutsceneNavigationSettings settings, float speed, float stopDistance, float maxDuration,
        Action<Vector3> animate, Func<bool> canContinue, Result result)
    {
        result.arrived = false;
        if (actor == null || !targetExists()) { result.reason = "Aktor atau tujuan hilang."; yield break; }
        settings = settings.ForActor(actor, controller);
        var path = new NavMeshPath();
        Vector3 start, end;
        if (settings.useNavigation)
        {
            if (!TryPath(actor, actor.position, targetPosition(), settings, path, out start, out end))
            { result.reason = "Tidak ada jalur lengkap. Bake NavMesh dan tempatkan titik di lantai yang terhubung."; yield break; }
        }
        else if (!TryPosition(actor, actor.position, settings, out start) || !TryPosition(actor, targetPosition() + Vector3.up * settings.footOffset, settings, out end))
        { result.reason = "Collider lantai tidak ditemukan."; yield break; }
        // Correct the initial foot height without walking vertically through the air.
        if (controller == null || !controller.enabled || !controller.isGrounded) Place(actor, controller, start);
        Vector3[] corners = settings.useNavigation ? path.corners : new[] { start - Vector3.up * settings.footOffset, end - Vector3.up * settings.footOffset };
        int corner = corners.Length > 1 ? 1 : 0;
        float elapsed = 0f, repathAt = settings.repathInterval, lastProgressAt = 0f;
        float verticalVelocity = -4f;
        Vector3 progressPosition = actor.position;
        float tolerance = Mathf.Max(0.02f, stopDistance);
        while (elapsed < maxDuration && actor != null && targetExists() && canContinue())
        {
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            elapsed += Time.unscaledDeltaTime;
            float horizontalDistance = Vector2.Distance(new Vector2(actor.position.x, actor.position.z), new Vector2(end.x, end.z));
            float verticalTolerance = controller != null ? Mathf.Max(tolerance, controller.skinWidth * Mathf.Abs(controller.transform.lossyScale.y) + 0.02f) : tolerance;
            if (horizontalDistance <= tolerance && Mathf.Abs(actor.position.y - end.y) <= verticalTolerance) { result.arrived = true; yield break; }
            if (settings.useNavigation && elapsed >= repathAt)
            {
                if (!TryPath(actor, actor.position, targetPosition(), settings, path, out start, out end))
                { result.reason = "Jalur tertutup atau tujuan tidak lagi dapat dicapai."; yield break; }
                corners = path.corners; corner = corners.Length > 1 ? 1 : 0;
                repathAt = elapsed + Mathf.Max(0.1f, settings.repathInterval);
            }
            Vector3 goal = corners[corner] + Vector3.up * settings.footOffset;
            if (Vector2.Distance(new Vector2(actor.position.x, actor.position.z), new Vector2(goal.x, goal.z)) <= tolerance && Mathf.Abs(actor.position.y - goal.y) <= settings.maxFloorDifference && corner < corners.Length - 1)
                goal = corners[++corner] + Vector3.up * settings.footOffset;
            if (!settings.useNavigation) goal.y = actor.position.y;
            Vector3 next = Vector3.MoveTowards(actor.position, goal, Mathf.Max(0.01f, speed) * dt);
            if (settings.useNavigation)
            {
                Vector3 feet = next - Vector3.up * settings.footOffset;
                if (!NavMesh.SamplePosition(feet, out var sample, settings.sampleRadius, settings.Filter) ||
                    Mathf.Abs(sample.position.y - feet.y) > settings.maxFloorDifference ||
                    NavMesh.Raycast(actor.position - Vector3.up * settings.footOffset, sample.position, out _, settings.Filter))
                { result.reason = "Rute berubah atau keluar dari permukaan NavMesh."; yield break; }
                next = sample.position + Vector3.up * settings.footOffset;
            }
            bool floorFound = TryGround(actor, next, settings, out var grounded);
            if (!settings.useNavigation)
            {
                if (!floorFound)
                { result.reason = $"Collider lantai tidak ditemukan di {next:F2}. Periksa Ground Layers (mask {settings.groundLayers.value}) dan collider di bawah kaki."; yield break; }
                float floorDelta = grounded.y - actor.position.y;
                if (Mathf.Abs(floorDelta) > settings.maxFloorDifference)
                { result.reason = $"Beda tinggi lantai {floorDelta:F2} m melebihi {settings.maxFloorDifference:F2} m di {next:F2}. Periksa apakah rute melewati tangga dan lantai yang benar (offset kaki {settings.footOffset:F2})."; yield break; }
                if ((controller == null || !controller.enabled) && Blocked(actor, actor.position, grounded, settings))
                { result.reason = "Ruas waypoint terhalang. Tambahkan titik lewat di tikungan untuk mengitari bangunan."; yield break; }
                next = grounded;
            }
            else if (floorFound && Mathf.Abs(grounded.y - next.y) <= settings.maxFloorDifference) next = grounded;
            Vector3 before = actor.position;
            if (controller != null && controller.enabled)
            {
                Vector3 motion = next - before;
                if (!settings.useNavigation)
                {
                    // Let the same controller used during gameplay climb steps and settle under gravity.
                    verticalVelocity = controller.isGrounded ? -4f : Mathf.Max(-20f, verticalVelocity - 20f * dt);
                    motion.y = verticalVelocity * dt;
                }
                controller.Move(motion);
            }
            else actor.position = next;
            Vector3 moved = actor.position - before; moved.y = 0f;
            animate?.Invoke(moved.sqrMagnitude > 0.000001f ? moved.normalized : Vector3.zero);
            if (Vector3.Distance(actor.position, progressPosition) > 0.03f)
            { progressPosition = actor.position; lastProgressAt = elapsed; }
            if (elapsed - lastProgressAt > settings.stuckTimeout)
            { result.reason = settings.useNavigation ? "Karakter terhalang collider. Periksa ukuran agent, tangga, dan NavMeshObstacle." : "Karakter tertahan collider. Periksa pintu/dinding di rute dan Step Offset CharacterController; tambahkan titik lewat bila perlu."; yield break; }
            yield return null;
        }
        result.reason = "Gerakan dibatalkan atau melewati batas waktu.";
    }
}

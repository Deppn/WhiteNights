using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Tombol Unstuck (Pause Menu) dan pengaman jatuh keluar map.
/// Selama pemain berjalan normal di lantai yang rata, posisinya dicatat sebagai "titik aman"
/// (paling banyak satu tiap meter). Unstuck memindahkan pemain ke titik aman terbaru yang
/// sudah agak jauh dari tempat ia tersangkut dan masih punya ruang berdiri; bila tidak ada,
/// ke Spawn Point terdekat di scene ini. Bila pemain jatuh jauh di bawah lantai terakhir
/// (tembus map), ia dikembalikan otomatis.
/// </summary>
public sealed class PlayerUnstuck : MonoBehaviour
{
    private const int MaxSafePoints = 40;
    private const float SafeSpacing = 1f;
    private const float SampleInterval = 0.25f;
    private const float MinDistanceFromStuck = 1.5f;
    private const float FallLimit = 12f;

    private static PlayerUnstuck instance;

    private readonly List<Vector3> safePoints = new List<Vector3>();
    private float nextSample;
    private float lowestFloor = float.PositiveInfinity;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (instance != null) return;
        var go = new GameObject("[PlayerUnstuck]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<PlayerUnstuck>();
    }

    private void Awake() => SceneManager.sceneLoaded += OnSceneLoaded;

    private void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        if (instance == this) instance = null;
    }

    // Titik aman milik scene lain tidak berlaku lagi.
    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        safePoints.Clear();
        lowestFloor = float.PositiveInfinity;
    }

    /// <summary>Bisa dipakai sekarang (di field, bukan saat battle, cutscene, atau pindah scene).</summary>
    public static bool Available =>
        PersistentPlayerRig.Instance != null &&
        BattleManager.instance == null &&
        !StoryCutsceneDirector.IsAnyCutscenePlaying &&
        !GameUiState.IsTransitioning &&
        !PersistentPlayerRig.Instance.IsSpawning &&
        !PersistentPlayerRig.Instance.IsFrozenForBattle;

    /// <summary>Pindahkan pemain ke tempat berdiri yang valid di dekatnya.</summary>
    public static bool Unstuck()
    {
        if (instance == null || !Available) return false;
        bool moved = instance.MoveToSafeSpot();
        if (GameHUD.Instance != null)
            GameHUD.Instance.ShowNotification(moved ? "Moved to a safe spot." : "No safe spot found nearby.");
        return moved;
    }

    private void Update()
    {
        if (!Available || Time.unscaledTime < nextSample) return;
        nextSample = Time.unscaledTime + SampleInterval;

        PlayerWalk walk = Walk();
        Transform body = Body(walk);
        if (walk == null || body == null || !walk.enabled || !walk.gameObject.activeInHierarchy) return;

        // Jatuh tembus lantai: jauh di bawah lantai terendah yang pernah dipijak di scene ini.
        if (lowestFloor < float.PositiveInfinity && body.position.y < lowestFloor - FallLimit)
        {
            if (MoveToSafeSpot() && GameHUD.Instance != null) GameHUD.Instance.ShowNotification("You fell out of the map. Moved back to a safe spot.");
            return;
        }

        if (GameUiState.BlocksField) return;
        // Titik sprite bisa di kaki atau di tengah badan; lebih dari itu berarti sedang jatuh.
        if (!Floor(body.position, out Vector3 feet) || body.position.y - feet.y > 1.3f) return;
        if (!HasRoom(feet)) return;

        lowestFloor = Mathf.Min(lowestFloor, feet.y);
        if (safePoints.Count > 0 && Vector3.Distance(safePoints[safePoints.Count - 1], feet) < SafeSpacing) return;
        safePoints.Add(feet);
        if (safePoints.Count > MaxSafePoints) safePoints.RemoveAt(0);
    }

    private bool MoveToSafeSpot()
    {
        PersistentPlayerRig rig = PersistentPlayerRig.Instance;
        Transform body = Body(Walk());
        if (rig == null || body == null) return false;

        Vector3 here = body.position;
        Quaternion rotation = rig.PlayerTransform != null ? rig.PlayerTransform.rotation : Quaternion.identity;

        // Titik aman terbaru yang cukup jauh dari tempat tersangkut dan masih bisa dipijak.
        for (int i = safePoints.Count - 1; i >= 0; i--)
        {
            Vector3 point = safePoints[i];
            if (Vector3.Distance(Flat(point), Flat(here)) < MinDistanceFromStuck && Mathf.Abs(point.y - here.y) < 2f) continue;
            if (!Floor(point + Vector3.up * 0.5f, out Vector3 feet) || !HasRoom(feet)) continue;
            safePoints.RemoveRange(i + 1, safePoints.Count - i - 1);
            return rig.PlaceFeetAt(feet, rotation);
        }

        // Tidak ada catatan (baru masuk scene): Spawn Point terdekat di scene ini.
        SceneSpawnPoint best = null;
        float bestDistance = float.MaxValue;
        Scene active = SceneManager.GetActiveScene();
        foreach (SceneSpawnPoint spawn in FindObjectsByType<SceneSpawnPoint>(FindObjectsSortMode.None))
        {
            if (spawn.gameObject.scene != active) continue;
            float d = Vector3.Distance(spawn.transform.position, here);
            if (d < bestDistance) { bestDistance = d; best = spawn; }
        }

        if (best == null) return false;
        Vector3 target = Floor(best.transform.position + Vector3.up * 0.5f, out Vector3 ground) ? ground : best.transform.position;
        return rig.PlaceFeetAt(target, best.transform.rotation);
    }

    private static PlayerWalk Walk()
    {
        PersistentPlayerRig rig = PersistentPlayerRig.Instance;
        Transform root = rig != null ? rig.PlayerTransform : null;
        return root != null ? root.GetComponentInChildren<PlayerWalk>() : FindAnyObjectByType<PlayerWalk>();
    }

    // Sprite dan collider Ivo ada di child, bergeser dari root Player (sama seperti Wayfinding).
    private static Transform Body(PlayerWalk walk)
    {
        if (walk == null) return null;
        return walk.spriteRenderer != null ? walk.spriteRenderer.transform : walk.transform;
    }

    // Lantai rata di bawah titik (bukan dinding, bukan karakter, bukan trigger).
    private static bool Floor(Vector3 at, out Vector3 feet)
    {
        feet = at;
        float best = float.MaxValue;
        bool found = false;
        foreach (RaycastHit hit in Physics.RaycastAll(at + Vector3.up * 1f, Vector3.down, 4f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (hit.normal.y < 0.7f || CutsceneNavigation.IsCharacter(hit.collider) || hit.distance >= best) continue;
            best = hit.distance;
            feet = hit.point;
            found = true;
        }

        return found;
    }

    // Ada ruang setinggi badan di atas titik (tidak di dalam dinding/benda).
    private static bool HasRoom(Vector3 feet)
    {
        Vector3 bottom = feet + Vector3.up * 0.45f;
        Vector3 top = feet + Vector3.up * 1.5f;
        foreach (Collider collider in Physics.OverlapCapsule(bottom, top, 0.3f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            if (CutsceneNavigation.IsCharacter(collider)) continue;
            if (collider.GetComponentInParent<RoamingEnemy>() != null) continue;
            return false;
        }

        return true;
    }

    private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
}

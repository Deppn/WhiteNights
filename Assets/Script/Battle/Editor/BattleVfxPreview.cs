using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Render efek partikel di scene Battle (preview scene, tanpa Play mode):
/// partikel disimulasikan ke beberapa titik waktu lalu dirender dari arah
/// kamera battle, dekat dengan posisi musuh. Untuk mengecek shader (tidak
/// pink), skala, dan orientasi efek skill.
/// </summary>
public static class BattleVfxPreview
{
    public const string PrefabFolder = "Assets/PolygonPackage/PolygonParticles/Prefabs/";

    public static readonly string[] Candidates =
    {
        "FX_Slash_01", "FX_Slash_Large_01", "FX_SwordSlash_01", "FX_SwordStab_01", "FX_Impact_Small_01", "FX_Impact_Large_01",
        "FX_Impact_Metal_01", "FX_Fire_Explosion_01", "FX_Fireball_01", "FX_Explosion_01", "FX_ShardIce_Explosion_01",
        "FX_ShardMagic_Explosion_01", "FX_Electricity_01", "FX_Electricity_02", "FX_LightningStrike_01", "FX_MagicBlast_01",
        "FX_MagicBlast_02", "FX_Heal_01", "FX_Heal_02", "FX_Healing_Cirle_01", "FX_Healing_Cirle_02", "FX_Hexagon_01",
        "FX_Hexagon_02", "FX_LevelUp_01", "FX_Swirl_01", "FX_Swirl_Fast_01", "FX_Sparkles_Large_01", "FX_Magic_Lights_01",
        "FX_PowerDraw_01", "FX_Ritual_Circle_01", "FX_GroundCrack_Blast_01", "FX_Poison_Purple_01", "FX_BloodSplat_Small_01",
        "FX_Dust_Small_01", "FX_Sparkle_Orbit_01", "FX_RainbowSparkle_01", "FX_Nuke_Smaller_01", "FX_ShardRock_Explosion_01",
        "FX_Fire_Small_01", "FX_StarStunned_01",
    };

    /// <summary>name -> (prefab, skala, rotasi Euler); file: folder/name_t.png</summary>
    public static string Capture(string folder, IList<(string label, GameObject prefab, float scale, Vector3 euler, float height)> effects,
        float[] times, int size = 320)
    {
        Directory.CreateDirectory(folder);
        var log = new StringBuilder();
        Scene scene = EditorSceneManager.OpenPreviewScene(BattleFormationBuilder.BattleScene);
        try
        {
            BattleSetup setup = BattleFormationBuilder.FindSetup(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null) root.SetActive(false);
            }

            Camera battle = setup.battleCamera;
            float spawnY = BattleFormationBuilder.SpawnHeight(setup);
            float floorY = BattleFormationBuilder.FloorHeight(setup, spawnY);
            Vector3 ground = BattleFormation.Anchor(setup).TransformPoint(new Vector3(1.3f, 0f, 2.95f));
            ground.y = floorY;

            var cameraObject = new GameObject("VFX Preview Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.CopyFrom(battle);
            camera.scene = scene;
            camera.aspect = 1f;
            camera.fieldOfView = 40f;
            cameraObject.transform.rotation = battle.transform.rotation;
            cameraObject.transform.position = ground + Vector3.up * 1.4f - battle.transform.forward * 9f;

            foreach (var effect in effects)
            {
                if (effect.prefab == null)
                {
                    log.AppendLine(effect.label + ": prefab tidak ada");
                    continue;
                }

                var instance = (GameObject)PrefabUtility.InstantiatePrefab(effect.prefab, scene);
                instance.transform.position = ground + Vector3.up * effect.height;
                instance.transform.rotation = Quaternion.Euler(effect.euler);
                instance.transform.localScale *= effect.scale;
                ParticleSystem[] systems = instance.GetComponentsInChildren<ParticleSystem>(true);
                ParticleSystem[] roots = systems.Where(s => s.transform.parent == null ||
                    s.transform.parent.GetComponentInParent<ParticleSystem>() == null).ToArray();
                float duration = systems.Length == 0 ? 0f : systems.Max(s => s.main.duration + s.main.startLifetime.constantMax);

                foreach (float time in times)
                {
                    foreach (ParticleSystem system in roots) system.Simulate(time, true, true, true);
                    Object.DestroyImmediate(BattleFormationBuilder.RenderCamera(camera, size, size,
                        Path.Combine(folder, effect.label + "_" + time.ToString("0.00") + ".png")));
                }

                log.AppendLine(string.Format("{0}: {1} sistem, durasi+lifetime {2:0.0} dtk, loop {3}", effect.label, systems.Length, duration,
                    systems.Any(s => s.main.loop)));
                Object.DestroyImmediate(instance);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        return log.ToString();
    }

    static readonly HashSet<string> OnParty = new HashSet<string>(System.StringComparer.OrdinalIgnoreCase)
    {
        "Heal", "TacticalOrder", "GuardOrder", "EmergencySupport", "default heal", "default buff", "default enemyAttack",
        "cateracta_attack", "heavenwing_attack", "tyrannodrake_attack", "emeralddirewolf_attack", "forestmoth_attack",
        "grotesquemonster_attack", "lajackalofthesorrowfulmoon_attack", "FreezingHowl", "ShadowDecree", "InvertedChant",
        "ResonantEcho", "HeavySlam", "RoyalSmash",
    };

    /// <summary>Efek hit tiap entri BattleVfxLibrary, dari dekat, pada sasaran yang sesuai.</summary>
    public static string CaptureLibrary(string folder)
    {
        BattleVfxLibrary library = BattleVfxLibrary.Instance;
        if (library == null) return "BattleVfxLibrary belum ada (jalankan Pasang VFX Skill).";
        Directory.CreateDirectory(folder);
        foreach (string file in Directory.GetFiles(folder, "*.png")) File.Delete(file);

        var entries = new List<(string label, BattleVfxEntry entry)>();
        foreach (BattleVfxEntry entry in library.skills) entries.Add((entry.skillId, entry));
        entries.Add(("default physicalAttack", library.physicalAttack));
        entries.Add(("default magicAttack", library.magicAttack));
        entries.Add(("default heal", library.heal));
        entries.Add(("default buff", library.buff));
        entries.Add(("default debuff", library.debuff));
        entries.Add(("default enemyAttack", library.enemyAttack));

        var log = new StringBuilder();
        Scene scene = EditorSceneManager.OpenPreviewScene(BattleFormationBuilder.BattleScene);
        try
        {
            BattleSetup setup = BattleFormationBuilder.FindSetup(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null) root.SetActive(false);
            }

            Transform anchor = BattleFormation.Anchor(setup);
            var enemy = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab"), scene);
            enemy.transform.position = anchor.TransformPoint(new Vector3(1.3f, 0f, 2.95f));
            BattleFormation.ApplyScale(enemy, 0.85f);

            GameObject member = null;
            for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
            {
                var partyBattle = setup.playerPrefabs[i].GetComponent<PlayerBattle>();
                if (partyBattle == null || partyBattle.role != PartyRole.FemaleFriend) continue;
                member = (GameObject)PrefabUtility.InstantiatePrefab(setup.playerPrefabs[i], scene);
                member.transform.position = setup.playerSpawns[i].position;
            }

            Camera battle = setup.battleCamera;
            var cameraObject = new GameObject("VFX Library Camera");
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.CopyFrom(battle);
            camera.scene = scene;
            camera.aspect = 1f;
            camera.fieldOfView = 38f;
            cameraObject.transform.rotation = battle.transform.rotation;

            foreach (var (label, entry) in entries)
            {
                GameObject target = OnParty.Contains(label) && member != null ? member : enemy;
                Bounds bounds = Bounds(target);
                float distance = target == enemy ? 10f : 6f;
                cameraObject.transform.position = bounds.center - battle.transform.forward * distance;
                float? floor = scene.GetPhysicsScene().Raycast(bounds.center, Vector3.down, out RaycastHit hit, 8f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : (float?)null;

                var spawned = new List<(GameObject go, float delay)>();
                foreach (BattleVfxEffect effect in entry.hit)
                {
                    if (effect == null || effect.prefab == null) continue;
                    BattleVfx.Placement(effect, bounds, floor, cameraObject.transform.position, 0, out Vector3 position, out Quaternion rotation, out float scale);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(effect.prefab, scene);
                    instance.transform.SetPositionAndRotation(position, rotation);
                    instance.transform.localScale *= scale;
                    foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ParticleSystem.MainModule main = system.main;
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    }
                    spawned.Add((instance, effect.delay));
                }

                foreach (float time in new[] { 0.08f, 0.22f, 0.5f })
                {
                    foreach (var (go, delay) in spawned)
                    {
                        foreach (ParticleSystem system in go.GetComponentsInChildren<ParticleSystem>(true)
                                     .Where(s => s.transform.parent == null || s.transform.parent.GetComponentInParent<ParticleSystem>() == null))
                            system.Simulate(Mathf.Max(0f, time - delay), true, true, true);
                    }

                    Object.DestroyImmediate(BattleFormationBuilder.RenderCamera(camera, 300, 300,
                        Path.Combine(folder, label.Replace(' ', '_') + "_" + time.ToString("0.00") + ".png")));
                }

                foreach (var (go, _) in spawned) Object.DestroyImmediate(go);
                log.AppendLine(label + ": " + string.Join(", ", entry.hit.Where(e => e != null && e.prefab != null).Select(e => e.prefab.name)));
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        return log.ToString();
    }

    static Bounds Bounds(GameObject go)
    {
        Bounds bounds = new Bounds(go.transform.position, Vector3.one);
        bool any = false;
        foreach (SpriteRenderer sprite in go.GetComponentsInChildren<SpriteRenderer>())
        {
            if (sprite.sprite == null) continue;
            if (!any) { bounds = sprite.bounds; any = true; }
            else bounds.Encapsulate(sprite.bounds);
        }

        return bounds;
    }

    public static string CaptureCandidates(string folder) =>
        Capture(folder, Candidates.Select(n => (n, AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + n + ".prefab"), 1f, Vector3.zero, 0.6f)).ToList(),
            new[] { 0.15f, 0.45f, 0.9f });
}

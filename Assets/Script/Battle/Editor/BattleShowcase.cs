using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Simulasi satu adegan battle di editor (tanpa Play mode) untuk memeriksa kamera
/// BattleCameraDirector dan VFX skill: kamera dijalankan per frame (60 fps) lewat
/// Step(), partikel disimulasikan ke waktu yang sama, lalu frame penting dirender ke
/// Artifacts/BattleShowcase/.
/// </summary>
public static class BattleShowcase
{
    const float Dt = 1f / 60f;

    static readonly string[] Lineup =
    {
        "Assets/Battle/Monster/prefabs/Forest Moth.prefab",
        "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab",
        "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab",
    };

    struct Spawned
    {
        public GameObject instance;
        public float time;
        public ParticleSystem[] roots;
    }

    public static string Capture(string folder)
    {
        Directory.CreateDirectory(folder);
        foreach (string file in Directory.GetFiles(folder, "*.png")) File.Delete(file);
        var log = new StringBuilder();

        Scene scene = EditorSceneManager.OpenPreviewScene(BattleFormationBuilder.BattleScene);
        try
        {
            BattleSetup setup = BattleFormationBuilder.FindSetup(scene);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null) root.SetActive(false);
            }

            var party = new List<GameObject>();
            for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
                party.Add(Place(setup.playerPrefabs[i], setup.playerSpawns[i].position, scene));

            List<GameObject> prefabs = Lineup.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
            BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, prefabs);
            Transform anchor = BattleFormation.Anchor(setup);
            var enemies = new List<GameObject>();
            for (int i = 0; i < prefabs.Count; i++)
            {
                GameObject enemy = Place(prefabs[i], anchor.TransformPoint(arrangement.positions[i]), scene);
                BattleFormation.ApplyScale(enemy, arrangement.scale);
                enemies.Add(enemy);
            }

            Camera camera = setup.battleCamera;
            camera.scene = scene;
            camera.aspect = 16f / 9f;
            var director = camera.gameObject.AddComponent<BattleCameraDirector>();
            director.InitForPreview();
            director.ApplyLookForPreview();

            BattleVfxLibrary library = BattleVfxLibrary.Instance;
            PlayerBattle Member(PartyRole role) => party.Select(p => p.GetComponent<PlayerBattle>()).FirstOrDefault(p => p != null && p.role == role);
            PlayerBattle mc = Member(PartyRole.MC), wren = Member(PartyRole.FemaleFriend), corin = Member(PartyRole.MaleFriend);

            var spawned = new List<Spawned>();
            void Vfx(BattleVfxEntry entry, bool cast, Component anchorComponent, float time)
            {
                if (entry == null || anchorComponent == null) return;
                foreach (BattleVfxEffect effect in cast ? entry.cast : entry.hit)
                {
                    if (effect == null || effect.prefab == null) continue;
                    Bounds bounds = SpriteBounds(anchorComponent.gameObject);
                    float? floor = scene.GetPhysicsScene().Raycast(bounds.center, Vector3.down, out RaycastHit hit, 8f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? hit.point.y : (float?)null;
                    BattleVfx.Placement(effect, bounds, floor, camera.transform.position, 0, out Vector3 position, out Quaternion rotation, out float scale);
                    var instance = (GameObject)PrefabUtility.InstantiatePrefab(effect.prefab, scene);
                    instance.transform.SetPositionAndRotation(position, rotation);
                    instance.transform.localScale *= scale;
                    foreach (ParticleSystem system in instance.GetComponentsInChildren<ParticleSystem>(true))
                    {
                        ParticleSystem.MainModule main = system.main;
                        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                    }

                    ParticleSystem[] roots = instance.GetComponentsInChildren<ParticleSystem>(true)
                        .Where(s => s.transform.parent == null || s.transform.parent.GetComponentInParent<ParticleSystem>() == null).ToArray();
                    spawned.Add(new Spawned { instance = instance, time = time + effect.delay, roots = roots });
                }
            }

            SkillData Skill(string id) => ScriptableObjectSkill(id);

            // Naskah adegan: (waktu, aksi).
            var script = new List<(float time, System.Action action)>
            {
                (0f, () => director.Home()),
                (1.3f, () => director.Command(wren)),
                (2.4f, () => director.Action(wren, false)),
                (3.0f, () => { director.Impact(enemies[0].transform, 0.55f); Vfx(library.For(Skill("Firebolt"), false), false, enemies[0].transform, 3.0f); }),
                (4.2f, () => director.Home()),
                (5.5f, () => director.Action(enemies[1].transform, false)),
                (6.1f, () => { director.Impact(corin, 1f); Vfx(library.For(Skill("lajackalofthesorrowfulmoon_attack"), true), false, corin, 6.1f); }),
                (6.9f, () => director.Action(corin, false)),
                (7.4f, () => { director.Impact(enemies[1].transform, 0.55f); Vfx(library.For(Skill("Slash"), false), false, enemies[1].transform, 7.4f); }),
                (8.0f, () => director.Action(enemies[2].transform, false)),
                (8.5f, () => { director.Impact(wren, 0.55f); Vfx(library.For(Skill("emeralddirewolf_attack"), true), false, wren, 8.5f); }),
                (9.0f, () => director.Home()),
                (9.2f, () => { director.Action(mc, true); Vfx(library.For(Skill("CoreflameResonance"), false), true, mc, 9.2f); }),
                (11.0f, () =>
                {
                    director.Impact(enemies[2].transform, 1f);
                    foreach (GameObject enemy in enemies) Vfx(library.For(Skill("CoreflameResonance"), false), false, enemy.transform, 11.0f);
                }),
                (12.5f, () => director.Victory(party.Aggregate(Vector3.zero, (sum, p) => sum + p.transform.position) / party.Count)),
            };

            var shots = new List<(float time, string name)>
            {
                (1.2f, "01_diam"), (2.3f, "02_pilih_perintah_wren"), (2.95f, "03_wren_beraksi"), (3.1f, "04_benturan_firebolt"),
                (3.6f, "05_setelah_benturan"), (5.4f, "06_kembali"), (6.05f, "07_musuh_beraksi"), (6.15f, "08_musuh_kena_corin"),
                (7.47f, "09_tebasan_corin"), (8.57f, "10_cakaran_direwolf_ke_wren"),
                (9.9f, "11_skill_spesial_mc"), (10.9f, "12_skill_spesial_berputar"), (11.15f, "13_coreflame_kena"), (11.8f, "14_coreflame_efek"),
                (13.6f, "15_menang"), (15.8f, "16_menang_berputar"),
            };

            // Render pertama kamera baru di editor kadang membawa sisa buffer: buang satu frame.
            Object.DestroyImmediate(BattleFormationBuilder.RenderCamera(camera, 64, 36));

            int next = 0, shot = 0;
            for (float t = 0f; t <= 16f && shot < shots.Count; t += Dt)
            {
                while (next < script.Count && script[next].time <= t) script[next++].action();
                director.Step(Dt, 100f + t);

                if (t + 1e-4f >= shots[shot].time)
                {
                    foreach (Spawned item in spawned)
                    {
                        float age = t - item.time;
                        bool visible = age >= 0f;
                        item.instance.SetActive(visible);
                        if (visible) foreach (ParticleSystem system in item.roots) system.Simulate(age, true, true, true);
                    }

                    string file = Path.Combine(folder, shots[shot].name + ".png");
                    Object.DestroyImmediate(BattleFormationBuilder.RenderCamera(camera, 960, 540, file));
                    log.AppendLine(string.Format("{0:0.00}s {1}: kamera {2} rot {3}", t, shots[shot].name,
                        camera.transform.position.ToString("F1"), camera.transform.eulerAngles.ToString("F1")));
                    shot++;
                }
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }

        return log.ToString();
    }

    // SkillData sementara hanya untuk mencari entri library (id + jenis).
    static readonly Dictionary<string, SkillData> skills = new Dictionary<string, SkillData>();

    static SkillData ScriptableObjectSkill(string id)
    {
        if (!skills.TryGetValue(id, out SkillData skill) || skill == null)
        {
            skill = ScriptableObject.CreateInstance<SkillData>();
            skill.hideFlags = HideFlags.DontSave;
            skill.skillId = id;
            skills[id] = skill;
        }

        return skill;
    }

    static Bounds SpriteBounds(GameObject go)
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

    static GameObject Place(GameObject prefab, Vector3 position, Scene scene)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        return go;
    }
}

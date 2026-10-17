using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;

/// <summary>
/// Tools > Battle > Pasang VFX Skill.
///   1. Membuat efek sendiri di Assets/Battle/VFX (tebasan bergaya Octopath yang selalu
///      menghadap kamera, tebasan berat, cakaran musuh, percikan benturan) dari tekstur
///      POLYGON Particles.
///   2. Mengisi Assets/Battle/VFX/Resources/BattleVfxLibrary.asset: efek tiap skill party
///      dan musuh + default per jenis. Entri bisa diubah bebas di Inspector; menjalankan
///      menu ini lagi menimpa entri skill yang tercantum di bawah dengan nilai awalnya.
/// </summary>
public static class BattleVfxBuilder
{
    const string Root = "Assets/Battle/VFX";
    const string Pack = "Assets/PolygonPackage/PolygonParticles/";
    const string LibraryPath = Root + "/Resources/BattleVfxLibrary.asset";

    [MenuItem("Tools/Battle/Pasang VFX Skill")]
    public static void BuildFromMenu() => Debug.Log("[Battle] " + Build());

    public static string Build()
    {
        Directory.CreateDirectory(Root + "/Resources");
        AssetDatabase.Refresh();

        Material swipe = ParticleMaterial("VFX_Swipe", Pack + "Textures/PolygonParticles_Swipe_02.png");
        Material star = ParticleMaterial("VFX_Star", Pack + "Textures/PolygonParticles_Sparkle.png");
        Material glow = ParticleMaterial("VFX_Glow", Pack + "Textures/PolygonParticles_Soft_Spot.png");
        Material ring = ParticleMaterial("VFX_Ring", Pack + "Textures/PolygonParticles_Ring_02.png");

        GameObject slash = SavePrefab("VFX_Slash", root =>
        {
            Swipe(root, swipe, 3.4f, new Color(1f, 0.97f, 0.88f), -0.75f, -0.35f, 0f);
            Flash(root, star, 1.7f, new Color(1f, 0.95f, 0.8f), 0.02f);
            Sparks(root, glow, 10, new Color(1f, 0.85f, 0.45f));
        });

        GameObject slashHeavy = SavePrefab("VFX_Slash_Heavy", root =>
        {
            Swipe(root, swipe, 4.6f, new Color(1f, 0.95f, 0.8f), -0.8f, -0.55f, 0f);
            Swipe(root, swipe, 4.2f, new Color(1f, 0.85f, 0.55f), 0.6f, 0.9f, 0.07f);
            Flash(root, star, 3f, new Color(1f, 0.92f, 0.7f), 0.05f);
            Shockwave(root, ring, new Color(1f, 0.85f, 0.55f));
            Sparks(root, glow, 24, new Color(1f, 0.75f, 0.35f));
        });

        GameObject claw = SavePrefab("VFX_Claw", root =>
        {
            for (int i = 0; i < 3; i++)
            {
                GameObject mark = Swipe(root, swipe, 2.6f, new Color(1f, 0.38f, 0.28f), -1.05f, -1.05f, 0.035f * i);
                mark.transform.localPosition = new Vector3((i - 1) * 0.38f, (1 - i) * 0.12f, 0f);
            }

            Flash(root, star, 1.3f, new Color(1f, 0.6f, 0.45f), 0.06f);
        });

        GameObject spark = SavePrefab("VFX_HitSpark", root =>
        {
            Flash(root, star, 1.4f, Color.white, 0f);
            Flash(root, glow, 1.8f, new Color(1f, 0.85f, 0.6f, 0.7f), 0f);
            Sparks(root, glow, 14, new Color(1f, 0.9f, 0.6f));
        });

        GameObject fire = SavePrefab("VFX_FireBurst", root =>
        {
            Flash(root, glow, 3.2f, new Color(1f, 0.6f, 0.25f), 0f);
            Flash(root, star, 1.8f, new Color(1f, 0.9f, 0.6f), 0f);
            Puffs(root, glow, 10, new Color(1f, 0.45f, 0.12f));
            Shockwave(root, ring, new Color(1f, 0.55f, 0.2f));
            Sparks(root, glow, 18, new Color(1f, 0.6f, 0.2f));
        });

        BattleVfxLibrary library = AssetDatabase.LoadAssetAtPath<BattleVfxLibrary>(LibraryPath);
        if (library == null)
        {
            library = ScriptableObject.CreateInstance<BattleVfxLibrary>();
            AssetDatabase.CreateAsset(library, LibraryPath);
        }

        Fill(library, slash, slashHeavy, claw, spark, fire);
        EditorUtility.SetDirty(library);
        AssetDatabase.SaveAssets();
        return "VFX: 5 prefab di " + Root + ", " + library.skills.Count + " entri skill di " + LibraryPath;
    }

    // -------------------
    // Daftar efek
    // -------------------
    static GameObject P(string name) => AssetDatabase.LoadAssetAtPath<GameObject>(Pack + "Prefabs/" + name + ".prefab");

    static BattleVfxEffect E(GameObject prefab, float scale, float height, float lifetime = 1.2f, float delay = 0f, bool face = false) =>
        new BattleVfxEffect { prefab = prefab, scale = scale, height = height, lifetime = lifetime, delay = delay, faceCamera = face };

    static BattleVfxEntry Entry(string id, BattleVfxEffect[] cast, BattleVfxEffect[] hit, float shake = 0f, bool special = false, bool every = true) =>
        new BattleVfxEntry { skillId = id, cast = cast ?? new BattleVfxEffect[0], hit = hit ?? new BattleVfxEffect[0], cameraShake = shake, special = special, hitEveryStrike = every };

    static void Fill(BattleVfxLibrary library, GameObject slash, GameObject slashHeavy, GameObject claw, GameObject spark, GameObject fireBurst)
    {
        GameObject crack = P("FX_GroundCrack_Blast_01"), impactLarge = P("FX_Impact_Large_01"), impactSmall = P("FX_Impact_Small_01");
        GameObject powerDraw = P("FX_PowerDraw_01"), blueColumn = P("FX_MagicBlast_02"), magicBlast = P("FX_MagicBlast_01");
        GameObject lightning = P("FX_LightningStrike_01"), ice = P("FX_ShardIce_Explosion_01"), magicShard = P("FX_ShardMagic_Explosion_01");
        GameObject fire = fireBurst, explosion = P("FX_Explosion_01"), heal = P("FX_Heal_01"), heal2 = P("FX_Heal_02");
        GameObject healCircle = P("FX_Healing_Cirle_02"), levelUp = P("FX_LevelUp_01"), orbit = P("FX_Sparkle_Orbit_01");
        GameObject rainbow = P("FX_RainbowSparkle_01"), water = P("FX_Impact_Water_01"), poison = P("FX_Poison_Purple_01");

        BattleVfxEffect[] magicCast = { E(blueColumn, 0.45f, 0f, 0.8f) };
        BattleVfxEffect[] supportCast = { E(powerDraw, 0.6f, 0.45f, 0.9f) };

        library.physicalAttack = Entry("", null, new[] { E(slash, 1f, 0.55f, 0.5f), E(spark, 0.9f, 0.5f, 0.4f) });
        library.magicAttack = Entry("", magicCast, new[] { E(magicBlast, 0.8f, 0f, 1f), E(spark, 0.8f, 0.5f, 0.4f) });
        library.heal = Entry("", supportCast, new[] { E(heal, 1f, 0f, 1.5f) });
        library.buff = Entry("", supportCast, new[] { E(levelUp, 0.6f, 0f, 1.4f) });
        library.debuff = Entry("", null, new[] { E(magicShard, 0.6f, 0f, 1f) });
        library.enemyAttack = Entry("", null, new[] { E(claw, 1f, 0.55f, 0.5f, 0f, true), E(spark, 0.8f, 0.5f, 0.4f) });

        var entries = new List<BattleVfxEntry>
        {
            // Corin (pedang)
            Entry("Slash", null, new[] { E(slash, 1f, 0.55f, 0.5f), E(spark, 0.9f, 0.5f, 0.4f) }),
            Entry("HeavyStrike", null, new[] { E(slashHeavy, 1f, 0.55f, 0.6f), E(crack, 0.8f, 0f, 1.2f), E(impactLarge, 0.8f, 0.4f, 0.8f) }, 0.35f),
            Entry("DoubleEdge", null, new[] { E(slash, 0.95f, 0.55f, 0.5f), E(spark, 0.8f, 0.5f, 0.4f) }),
            Entry("BreakGuard", null, new[] { E(slashHeavy, 0.9f, 0.55f, 0.6f), E(magicShard, 0.6f, 0f, 1f) }, 0.3f),
            Entry("FinishingBlow", null, new[] { E(slashHeavy, 1.25f, 0.55f, 0.6f), E(crack, 1f, 0f, 1.4f), E(impactLarge, 1.1f, 0.4f, 0.8f) }, 0.6f, true),
            // Wren (sihir)
            Entry("Firebolt", supportCast, new[] { E(fire, 1f, 0.45f, 0.7f) }),
            Entry("FrostLance", magicCast, new[] { E(ice, 0.75f, 0f, 1.2f), E(spark, 0.7f, 0.5f, 0.4f) }, 0.2f),
            Entry("TwinBolt", magicCast, new[] { E(lightning, 0.7f, 0f, 0.8f) }),
            Entry("ChainLightning", magicCast, new[] { E(lightning, 0.9f, 0f, 0.9f) }, 0.3f, true),
            Entry("Meteor", new[] { E(magicBlast, 0.6f, 0f, 1f) }, new[] { E(fire, 1.5f, 0.35f, 0.8f), E(explosion, 0.45f, 0f, 1.5f), E(crack, 0.9f, 0f, 1.4f) }, 0.6f, true),
            // MC (dukungan)
            Entry("Heal", supportCast, new[] { E(heal, 1f, 0f, 1.5f) }),
            Entry("TacticalOrder", supportCast, new[] { E(levelUp, 0.6f, 0f, 1.4f), E(orbit, 0.8f, 0.5f, 1.2f) }),
            Entry("GuardOrder", supportCast, new[] { E(healCircle, 0.8f, 0f, 1.6f) }),
            Entry("EmergencySupport", supportCast, new[] { E(heal2, 1f, 0f, 1.5f) }),
            Entry("CoreflameResonance", new[] { E(levelUp, 0.8f, 0f, 1.6f) }, new[] { E(magicBlast, 1f, 0f, 1.5f), E(rainbow, 0.4f, 0f, 1.2f) }, 0.5f, true),
            // Monster Octopath
            Entry("cateracta_attack", null, new[] { E(blueColumn, 1f, 0f, 1f), E(water, 2f, 0.3f, 1f), E(spark, 0.8f, 0.5f, 0.4f) }, 0.15f),
            Entry("heavenwing_attack", null, new[] { E(spark, 0.8f, 0.5f, 0.4f), E(impactSmall, 1f, 0.45f, 0.6f) }),
            Entry("tyrannodrake_attack", null, new[] { E(crack, 0.7f, 0f, 1f), E(spark, 0.8f, 0.5f, 0.4f) }, 0.3f),
            Entry("emeralddirewolf_attack", null, new[] { E(claw, 1f, 0.55f, 0.5f, 0f, true), E(spark, 0.8f, 0.5f, 0.4f) }),
            Entry("forestmoth_attack", null, new[] { E(poison, 2.2f, 0.3f, 0.9f), E(magicShard, 0.35f, 0f, 0.8f), E(spark, 0.8f, 0.5f, 0.4f) }),
            Entry("grotesquemonster_attack", null, new[] { E(claw, 1.2f, 0.55f, 0.5f, 0f, true), E(impactLarge, 0.8f, 0.4f, 0.8f) }, 0.3f),
            Entry("lajackalofthesorrowfulmoon_attack", null, new[] { E(spark, 1f, 0.5f, 0.4f), E(impactSmall, 1.2f, 0.45f, 0.6f) }),
            // Jurus musuh SkillDatabase
            Entry("FreezingHowl", null, new[] { E(ice, 0.6f, 0f, 1f) }, 0.2f),
            Entry("ShadowDecree", null, new[] { E(magicShard, 0.6f, 0f, 1f) }, 0.2f),
            Entry("InvertedChant", null, new[] { E(magicBlast, 0.6f, 0f, 1f) }),
            Entry("ResonantEcho", null, new[] { E(magicBlast, 0.6f, 0f, 1f) }),
            Entry("HeavySlam", null, new[] { E(crack, 0.7f, 0f, 1f), E(spark, 0.8f, 0.5f, 0.4f) }, 0.3f),
            Entry("RoyalSmash", null, new[] { E(crack, 0.7f, 0f, 1f), E(spark, 0.8f, 0.5f, 0.4f) }, 0.3f),
        };

        // Entri lain yang ditambahkan sendiri di Inspector dipertahankan.
        var ids = new HashSet<string>();
        foreach (BattleVfxEntry entry in entries) ids.Add(entry.skillId.ToLowerInvariant());
        foreach (BattleVfxEntry existing in library.skills)
        {
            if (existing != null && !string.IsNullOrEmpty(existing.skillId) && !ids.Contains(existing.skillId.ToLowerInvariant()))
                entries.Add(existing);
        }

        library.skills = entries;
    }

    // -------------------
    // Efek buatan sendiri
    // -------------------
    static Material ParticleMaterial(string name, string texturePath)
    {
        string path = Root + "/" + name + ".mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(material, path);
        }

        material.shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
        material.SetColor("_BaseColor", Color.white);
        material.SetFloat("_Surface", 1f);
        material.SetFloat("_Blend", 2f);
        material.SetFloat("_Cull", 0f);
        BaseShaderGUI.SetMaterialKeywords(material);
        EditorUtility.SetDirty(material);
        return material;
    }

    static GameObject SavePrefab(string name, System.Action<GameObject> build)
    {
        var root = new GameObject(name);
        try
        {
            build(root);
            return PrefabUtility.SaveAsPrefabAsset(root, Root + "/" + name + ".prefab");
        }
        finally { Object.DestroyImmediate(root); }
    }

    static ParticleSystem NewSystem(GameObject parent, string name, Material material, out ParticleSystemRenderer renderer)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        var system = go.AddComponent<ParticleSystem>();
        system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.sharedMaterial = material;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sortingOrder = 60;

        ParticleSystem.MainModule main = system.main;
        main.loop = false;
        main.playOnAwake = true;
        main.duration = 0.6f;
        main.startSpeed = 0f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 64;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = false;
        return system;
    }

    static void Burst(ParticleSystem system, int count, float time)
    {
        ParticleSystem.EmissionModule emission = system.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(time, (short)count) });
    }

    static void Fade(ParticleSystem system, Color color, float hold)
    {
        ParticleSystem.ColorOverLifetimeModule over = system.colorOverLifetime;
        over.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(color, 0.5f), new GradientColorKey(color, 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, hold), new GradientAlphaKey(0f, 1f) });
        over.color = gradient;
    }

    static void Grow(ParticleSystem system, float from, float to)
    {
        ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, from, 1f, to));
    }

    // Busur tebasan: animasi 4 frame tekstur swipe, membesar sedikit lalu memudar.
    static GameObject Swipe(GameObject parent, Material material, float size, Color color, float rotationMin, float rotationMax, float delay)
    {
        ParticleSystem system = NewSystem(parent, "Swipe", material, out _);
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = 0.24f;
        main.startSize = size;
        main.startRotation = new ParticleSystem.MinMaxCurve(rotationMin, rotationMax);
        main.startColor = color;
        Burst(system, 1, delay);
        Fade(system, color, 0.45f);
        Grow(system, 0.85f, 1.12f);

        ParticleSystem.TextureSheetAnimationModule sheet = system.textureSheetAnimation;
        sheet.enabled = true;
        sheet.numTilesX = 4;
        sheet.numTilesY = 1;
        sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
        return system.gameObject;
    }

    static void Flash(GameObject parent, Material material, float size, Color color, float delay)
    {
        ParticleSystem system = NewSystem(parent, "Flash", material, out _);
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = 0.14f;
        main.startSize = size;
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 0.6f);
        main.startColor = color;
        Burst(system, 1, delay);
        Fade(system, color, 0.2f);
        Grow(system, 0.35f, 1.15f);
    }

    static void Sparks(GameObject parent, Material material, int count, Color color)
    {
        ParticleSystem system = NewSystem(parent, "Sparks", material, out ParticleSystemRenderer renderer);
        renderer.renderMode = ParticleSystemRenderMode.Stretch;
        renderer.velocityScale = 0.05f;
        renderer.lengthScale = 2.5f;

        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.4f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(4f, 9f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.16f);
        main.startColor = color;
        main.gravityModifier = 0.6f;
        Burst(system, count, 0.02f);
        Fade(system, color, 0.5f);

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.15f;
    }

    // Gumpalan api: bulatan lembut oranye yang menyebar, membesar, lalu padam.
    static void Puffs(GameObject parent, Material material, int count, Color color)
    {
        ParticleSystem system = NewSystem(parent, "Puffs", material, out _);
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.9f, 1.6f);
        main.startColor = color;
        main.gravityModifier = -0.15f;
        Burst(system, count, 0f);
        Grow(system, 0.6f, 1.4f);

        ParticleSystem.ColorOverLifetimeModule over = system.colorOverLifetime;
        over.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(1f, 0.9f, 0.6f), 0f), new GradientColorKey(color, 0.35f), new GradientColorKey(new Color(0.5f, 0.1f, 0.05f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        over.color = gradient;

        ParticleSystem.ShapeModule shape = system.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = 0.3f;
    }

    static void Shockwave(GameObject parent, Material material, Color color)
    {
        ParticleSystem system = NewSystem(parent, "Shockwave", material, out _);
        ParticleSystem.MainModule main = system.main;
        main.startLifetime = 0.3f;
        main.startSize = 4.2f;
        main.startColor = color;
        Burst(system, 1, 0.04f);
        Fade(system, color, 0.2f);
        Grow(system, 0.15f, 1f);
    }
}

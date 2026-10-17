using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Membangun empat musuh Octopath (Cateracta, Heavenwing, Tyrannodrake, Emerald Direwolf)
/// dari data referensi gameplay YouTube. Urutan frame, durasi (frame 60 fps), posisi tiap
/// frame, kilatan saat beraksi, dan gerakan maju diukur dengan mencocokkan sprite sheet ke
/// video frame per frame (lihat Assets/Battle/Monster/README.md).
///
/// Prefab, encounter, dan skill yang sudah ada tidak diganti isinya (stat, jurus). Clip,
/// controller, dan susunan visual prefab (child "Sprite") selalu dibangun ulang dari data.
/// </summary>
public static partial class OctopathEnemyBuilder
{
    const string Root = "Assets/Battle/Monster";
    const string Output = "Artifacts/MonsterAnimations";
    const string SpritePath = "Sprite";
    const string FlashProperty = "_FlashAmount";
    const float FrameRate = 60f;

    // Enemy Spawns di scene Battle ada di y 2,49 sedangkan lantainya di y 0,01 (diukur
    // dengan raycast). Kaki monster diturunkan sejauh ini supaya menapak lantai.
    const float GroundOffset = 2.48f;

    // Satu frame animasi: slice sprite sheet, lama tampil (frame 60 fps), dan posisi pojok
    // kiri-atas slice di video (piksel sheet, y ke bawah). from != to berarti monster
    // bergeser linear selama frame itu (misalnya maju saat menyerang).
    struct Key
    {
        public int slice, frames;
        public Vector2 from, to;
    }

    static Key K(int slice, int frames, float x, float y) => K(slice, frames, x, y, x, y);

    static Key K(int slice, int frames, float x, float y, float toX, float toY) =>
        new Key { slice = slice, frames = frames, from = new Vector2(x, y), to = new Vector2(toX, toY) };

    sealed class Monster
    {
        public string name, sheet, reference;
        public Key[] idle, attack;
        public Vector2[] flash = new Vector2[0]; // (frame, kekuatan putih 0..1)
        public Vector2 anchor;    // titik tengah-bawah siklus idle di koordinat video (piksel sheet)
        public float alphaHeight; // tinggi siklus idle (piksel sheet)
        public float height;      // tinggi di dunia (unit)
        public int hp, atk, def;
    }

    static readonly Monster[] Monsters =
    {
        // Summon Ochette "Ocean's Blessing": Cateracta muncul di sisi party menghadap kiri,
        // jadi datanya dicerminkan. Frame 10/15/16 tertutup cahaya di video; posisinya
        // disejajarkan dengan lingkaran tubuh idle.
        new Monster
        {
            name = "Cateracta", sheet = "Nintendo Switch - Octopath Traveler II - Bosses - Cateracta",
            reference = "youtu.be/6BAyZC3s1tU 7:52 (Ocean's Blessing)",
            idle = new[] { K(8,19,0f,0f), K(7,19,-0.4f,2.5f), K(5,19,0.2f,7f), K(2,18,3.2f,16.7f), K(4,19,1.8f,13.1f), K(3,18,1.9f,13f) },
            attack = new[]
            {
                K(6,2,-0.2f,4.9f), K(0,12,-26.4f,14.3f), K(9,8,-42.6f,6f), K(10,4,-100.1f,-22f),
                K(15,20,-69.2f,-40.3f), K(16,22,-73.2f,-38.3f), K(15,14,-69.2f,-40.3f), K(16,14,-73.2f,-38.3f),
                K(1,14,-13.4f,14.3f), K(3,16,1.9f,13f),
            },
            anchor = new Vector2(189.8f, 316.7f), alphaHeight = 317f, height = 3.6f, hp = 300, atk = 26, def = 9,
        },
        // Feather Shot: kepak 2-0-5, tahan 4, bulu 17-22, kepak lagi, lalu turun ke idle.
        new Monster
        {
            name = "Heavenwing", sheet = "Nintendo Switch - Octopath Traveler II - Bosses - Heavenwing",
            reference = "youtu.be/iS85I5nQHIc 10:37 (Feather Shot)",
            idle = new[] { K(8,13,0f,0f), K(9,13,0.8f,-0.1f), K(10,13,0.5f,1.1f), K(11,13,0.2f,3.2f), K(13,13,0.3f,3.1f), K(12,13,0.4f,0.2f) },
            attack = new[]
            {
                K(2,6,-16.7f,55.8f), K(0,6,43.3f,29.2f), K(5,6,-20.7f,14.5f), K(4,18,-15.6f,83.3f),
                K(17,4,-18.7f,29.2f), K(18,4,-18.7f,29.2f), K(19,4,-18.7f,29.2f), K(20,4,-18.7f,29.2f), K(21,4,-18.7f,29.2f), K(22,4,-18.7f,29.2f),
                K(4,6,-15.6f,83.3f), K(2,6,-16.7f,55.8f), K(0,6,43.3f,29.2f), K(5,6,-20.7f,14.5f), K(4,4,-15.6f,83.3f),
                K(2,6,-16.7f,55.8f), K(0,6,43.3f,29.2f), K(4,6,-15.6f,83.3f), K(8,12,0f,9.3f),
            },
            anchor = new Vector2(169.4f, 295.4f), alphaHeight = 321f, height = 3.2f, hp = 220, atk = 23, def = 7,
        },
        // Berkilat dua kali sambil maju, berdiri 2-3-0, mengaum 13-12-11, lalu mundur ke idle.
        // Di game aumannya diulang sepanjang efek jurus; di sini dua kali.
        new Monster
        {
            name = "Tyrannodrake", sheet = "Nintendo Switch - Octopath Traveler II - Bosses - Tyrannodrake",
            reference = "youtu.be/6BAyZC3s1tU 10:00 (idle), 12:19 (serangan)",
            idle = new[] { K(1,22,0f,0f), K(5,12,-0.1f,-1.2f), K(10,18,-0.1f,-3.6f), K(6,14,-0.1f,-3.6f), K(7,12,-0.3f,-3.5f), K(8,10,-0.2f,-3.6f), K(9,8,-0.2f,-3.6f), K(4,12,-0.1f,-2.4f) },
            attack = new[]
            {
                K(7,14,-0.3f,-3.5f,56.7f,-8.8f), K(2,10,52.8f,-7.5f), K(3,14,41.2f,-6.2f), K(0,30,39.9f,-4.9f),
                K(13,12,46.4f,-23f), K(12,12,33.4f,-21.7f), K(11,12,25.7f,-17.8f), K(12,12,33.4f,-21.7f), K(11,12,25.7f,-17.8f), K(13,6,46.4f,-23f),
                K(6,12,42.6f,-7.5f,19.8f,-5.4f), K(8,10,19.7f,-5.4f,5.5f,-4.1f), K(9,8,5.5f,-4.1f,-0.2f,-3.6f), K(4,12,-0.1f,-2.4f),
            },
            flash = new[] { new Vector2(0, 0.2f), new Vector2(4, 0), new Vector2(8, 0.2f), new Vector2(14, 0) },
            anchor = new Vector2(170.8f, 256.8f), alphaHeight = 260f, height = 3.6f, hp = 360, atk = 30, def = 12,
        },
        // Octopath 0: saat beraksi serigala tidak ganti pose, hanya berkilat putih 4 frame
        // lalu idle tetap berjalan. Clip Attack = kilatan + satu siklus idle penuh.
        new Monster
        {
            name = "Emerald Direwolf", sheet = "PC _ Computer - Octopath Traveler 0 - Bosses - Emerald Direwolf",
            reference = "youtu.be/TtTHyST1mc8 0:38 (idle), 1:03 (Vicious Charge)",
            idle = new[] { K(0,24,0f,0f), K(1,24,1f,-0.9f), K(5,24,-1.1f,-1f), K(6,24,-0.1f,-3.1f), K(10,24,-0.1f,2.1f), K(11,24,3.9f,-5f), K(15,24,8.8f,-3.1f), K(16,24,5f,1.1f) },
            flash = new[] { new Vector2(0, 0.9f), new Vector2(4, 0) },
            anchor = new Vector2(80.9f, 146.1f), alphaHeight = 151f, height = 2.7f, hp = 200, atk = 25, def = 6,
        },
    };

    [MenuItem("Tools/Battle/Bangun Enemy Octopath (Referensi Video)")]
    public static void Build()
    {
        Directory.CreateDirectory(Output);
        EnsureFolder(Root + "/prefabs");
        EnsureFolder(Root + "/encounters");
        EnsureFolder(Root + "/skills");
        Material material = SpriteMaterial();
        var report = new List<string>();

        foreach (Monster monster in Monsters)
        {
            string folder = Root + "/anim/" + monster.name;
            EnsureFolder(folder);
            string sheetPath = Root + "/sprite/" + monster.sheet + ".png";
            var sprites = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>()
                .ToDictionary(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)));
            if (sprites.Count == 0) throw new Exception("Sheet tanpa slice: " + sheetPath);

            AnimationClip idle = Clip(folder + "/Idle.anim");
            AnimationClip attack = Clip(folder + "/Attack.anim");
            AnimationClip die = Clip(folder + "/Die.anim");
            FillClip(idle, monster, monster.idle, sprites, new Vector2[0], true);
            FillClip(attack, monster, monster.attack ?? monster.idle, sprites, monster.flash, false);
            FillDeathClip(die, monster, sprites);

            AnimatorController controller = Controller(folder + "/" + monster.name + ".controller", idle, attack, die);
            GameObject prefab = Prefab(monster, material, controller, sprites);
            Encounter(monster, prefab);

            report.Add(monster.name + ": " + Validate(monster, prefab, idle, attack, die));
            Capture(monster, prefab, idle, attack, die);
        }

        BuildHandAnimated(material, report);
        BuildRoamingSymbol(report);
        BuildAmbush(report);
        report.Add(BattleImpactTiming.Apply());

        AssetDatabase.SaveAssets();
        File.WriteAllLines(Output + "/validation.txt", report);
        Debug.Log("[Monster] " + string.Join("\n", report));
    }

    // ---------------------------------------------------------------- clips

    static AnimationClip Clip(string path)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        if (clip != null) return clip;
        clip = new AnimationClip { name = Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    static void ClearClip(AnimationClip clip)
    {
        foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip))
            AnimationUtility.SetEditorCurve(clip, binding, null);
        foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
            AnimationUtility.SetObjectReferenceCurve(clip, binding, null);
        clip.frameRate = FrameRate;
    }

    // Posisi lokal child "Sprite" agar pojok kiri-atas slice jatuh di tempat yang sama
    // seperti di video, relatif terhadap anchor (tengah-bawah idle = lantai di bawah spawn).
    static Vector2 LocalPosition(Monster monster, Sprite sprite, Vector2 topLeft)
    {
        var pivotFromTopLeft = new Vector2(sprite.pivot.x, sprite.rect.height - sprite.pivot.y);
        Vector2 pivot = topLeft + pivotFromTopLeft - monster.anchor;
        float rootScale = monster.height / (monster.alphaHeight / sprite.pixelsPerUnit);
        return new Vector2(pivot.x, -pivot.y) / sprite.pixelsPerUnit - new Vector2(0, GroundOffset / rootScale);
    }

    static void FillClip(AnimationClip clip, Monster monster, IList<Key> keys,
        Dictionary<int, Sprite> sprites, Vector2[] flash, bool loop)
    {
        ClearClip(clip);
        var spriteKeys = new List<ObjectReferenceKeyframe>();
        var times = new List<float>();
        var positions = new List<Vector2>();
        var linearOut = new List<bool>();
        int frame = 0;

        foreach (Key key in keys)
        {
            Sprite sprite = sprites[key.slice];
            float start = frame / FrameRate;
            float end = (frame + key.frames) / FrameRate;
            bool slide = key.from != key.to;
            spriteKeys.Add(new ObjectReferenceKeyframe { time = start, value = sprite });
            times.Add(start); positions.Add(LocalPosition(monster, sprite, key.from)); linearOut.Add(slide);

            if (slide)
            {
                times.Add(end - 0.5f / FrameRate); positions.Add(LocalPosition(monster, sprite, key.to)); linearOut.Add(false);
            }

            frame += key.frames;
        }

        // Key sprite terakhir tampil satu frame penuh, jadi diletakkan 1/60 dtk sebelum akhir
        // agar panjang clip (dan siklus idle) tepat sama dengan data.
        float length = frame / FrameRate;
        spriteKeys.Add(new ObjectReferenceKeyframe { time = length - 1f / FrameRate, value = spriteKeys[spriteKeys.Count - 1].value });
        times.Add(length); positions.Add(positions[positions.Count - 1]); linearOut.Add(false);

        var x = new AnimationCurve(times.Select((t, i) => new Keyframe(t, positions[i].x)).ToArray());
        var y = new AnimationCurve(times.Select((t, i) => new Keyframe(t, positions[i].y)).ToArray());
        for (int i = 0; i < times.Count; i++)
        {
            bool linearIn = i > 0 && linearOut[i - 1];
            foreach (AnimationCurve curve in new[] { x, y })
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, linearIn ? AnimationUtility.TangentMode.Linear : AnimationUtility.TangentMode.Constant);
                AnimationUtility.SetKeyRightTangentMode(curve, i, linearOut[i] ? AnimationUtility.TangentMode.Linear : AnimationUtility.TangentMode.Constant);
            }
        }

        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(SpritePath, typeof(SpriteRenderer), "m_Sprite"), spriteKeys.ToArray());
        SetCurve(clip, typeof(Transform), "m_LocalPosition.x", x);
        SetCurve(clip, typeof(Transform), "m_LocalPosition.y", y);
        SetCurve(clip, typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0, length, 0));
        foreach (string channel in new[] { "r", "g", "b", "a" })
            SetCurve(clip, typeof(SpriteRenderer), "m_Color." + channel, AnimationCurve.Constant(0, length, 1));
        SetCurve(clip, typeof(SpriteRenderer), "material." + FlashProperty, FlashCurve(flash, length));
        SetLoop(clip, loop);
    }

    static AnimationCurve FlashCurve(Vector2[] flash, float length)
    {
        var keys = new List<Keyframe>();
        if (flash.Length == 0 || flash[0].x > 0) keys.Add(new Keyframe(0, 0));
        keys.AddRange(flash.Select(f => new Keyframe(f.x / FrameRate, f.y)));
        keys.Add(new Keyframe(length, 0));
        var curve = new AnimationCurve(keys.ToArray());
        for (int i = 0; i < curve.length; i++)
        {
            AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
            AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Constant);
        }
        return curve;
    }

    static void FillDeathClip(AnimationClip clip, Monster monster, Dictionary<int, Sprite> sprites)
    {
        Key first = monster.idle[0];
        Sprite sprite = sprites[first.slice];
        FillDeathClip(clip, SpritePath, sprite, LocalPosition(monster, sprite, first.from));
    }

    // Di Octopath musuh yang kalah memerah sesaat lalu larut menghilang (~0,75 dtk).
    // position = null untuk sprite di root: posisi root milik titik spawn, jangan dianimasikan.
    static void FillDeathClip(AnimationClip clip, string path, Sprite sprite, Vector2? position)
    {
        ClearClip(clip);
        const float tint = 0.15f, gone = 0.75f;

        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve(path, typeof(SpriteRenderer), "m_Sprite"),
            new[] { new ObjectReferenceKeyframe { time = 0, value = sprite } });
        if (position.HasValue)
        {
            SetCurve(clip, path, typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0, gone, position.Value.x));
            SetCurve(clip, path, typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0, gone, position.Value.y));
            SetCurve(clip, path, typeof(Transform), "m_LocalPosition.z", AnimationCurve.Constant(0, gone, 0));
        }
        SetCurve(clip, path, typeof(SpriteRenderer), "m_Color.r", AnimationCurve.Constant(0, gone, 1));
        SetCurve(clip, path, typeof(SpriteRenderer), "m_Color.g", AnimationCurve.Linear(0, 1, tint, 0.38f));
        SetCurve(clip, path, typeof(SpriteRenderer), "m_Color.b", AnimationCurve.Linear(0, 1, tint, 0.5f));
        SetCurve(clip, path, typeof(SpriteRenderer), "m_Color.a", new AnimationCurve(new Keyframe(0, 1), new Keyframe(tint, 1), new Keyframe(gone, 0)));
        SetCurve(clip, path, typeof(SpriteRenderer), "material." + FlashProperty, AnimationCurve.Constant(0, gone, 0));
        SetLoop(clip, false);
    }

    static void SetCurve(AnimationClip clip, Type type, string property, AnimationCurve curve) =>
        SetCurve(clip, SpritePath, type, property, curve);

    static void SetCurve(AnimationClip clip, string path, Type type, string property, AnimationCurve curve) =>
        AnimationUtility.SetEditorCurve(clip, EditorCurveBinding.FloatCurve(path, type, property), curve);

    static void SetLoop(AnimationClip clip, bool loop)
    {
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
    }

    // ---------------------------------------------------------------- assets

    static AnimatorController Controller(string path, AnimationClip idle, AnimationClip attack, AnimationClip die)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) controller = AnimatorController.CreateAnimatorControllerAtPath(path);

        foreach (string trigger in new[] { "Attack", "Die" })
            if (controller.parameters.All(p => p.name != trigger))
                controller.AddParameter(trigger, AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions.ToArray())
            machine.RemoveAnyStateTransition(transition);
        foreach (ChildAnimatorState child in machine.states.ToArray())
            machine.RemoveState(child.state);

        AnimatorState idleState = machine.AddState("Idle");
        idleState.motion = idle;
        machine.defaultState = idleState;
        AnimatorState attackState = machine.AddState("Attack");
        attackState.motion = attack;
        AnimatorState dieState = machine.AddState("Die");
        dieState.motion = die;

        AnimatorStateTransition start = idleState.AddTransition(attackState);
        start.hasExitTime = false; start.duration = 0; start.AddCondition(AnimatorConditionMode.If, 0, "Attack");
        AnimatorStateTransition finish = attackState.AddTransition(idleState);
        finish.hasExitTime = true; finish.exitTime = 1; finish.duration = 0;
        AnimatorStateTransition death = machine.AddAnyStateTransition(dieState);
        death.hasExitTime = false; death.duration = 0; death.canTransitionToSelf = false;
        death.AddCondition(AnimatorConditionMode.If, 0, "Die");

        EditorUtility.SetDirty(controller);
        return controller;
    }

    // Root menyimpan EnemyBattle + Animator + skala; sprite ada di child "Sprite" supaya
    // animasi boleh menggeser posisi tanpa menimpa titik spawn dari BattleSetup.
    static GameObject Prefab(Monster monster, Material material, AnimatorController controller, Dictionary<int, Sprite> sprites)
    {
        string path = Root + "/prefabs/" + monster.name + ".prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null)
        {
            var go = new GameObject(monster.name);
            try
            {
                var enemy = go.AddComponent<EnemyBattle>();
                enemy.characterName = monster.name;
                enemy.role = EnemyRole.Custom;
                enemy.maxHP = monster.hp; enemy.baseAtk = monster.atk; enemy.baseDef = monster.def;
                enemy.moves = new List<SkillData> { BasicMove(monster) };
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            Key first = monster.idle[0];
            Sprite sprite = sprites[first.slice];
            int sortingOrder = 1;
            var legacy = root.GetComponent<SpriteRenderer>();
            if (legacy != null)
            {
                sortingOrder = legacy.sortingOrder;
                Object.DestroyImmediate(legacy);
            }

            Transform child = root.transform.Find(SpritePath);
            if (child == null)
            {
                child = new GameObject(SpritePath).transform;
                child.SetParent(root.transform, false);
            }

            var renderer = child.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = child.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            child.localPosition = LocalPosition(monster, sprite, first.from);
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            root.transform.localScale = Vector3.one * monster.height / (monster.alphaHeight / sprite.pixelsPerUnit);

            var animator = root.GetComponent<Animator>();
            if (animator == null) animator = root.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    static void Encounter(Monster monster, GameObject prefab) => Encounter(monster.name, prefab);

    static BattleEncounterData Encounter(string name, GameObject prefab)
    {
        string path = Root + "/encounters/" + name + ".asset";
        var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(path);
        if (encounter != null) return encounter;
        encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
        encounter.encounterName = name;
        encounter.enemyPrefabs.Add(prefab);
        AssetDatabase.CreateAsset(encounter, path);
        return encounter;
    }

    static SkillData BasicMove(Monster monster) => BasicMove(monster.name);

    static SkillData BasicMove(string name)
    {
        string path = Root + "/skills/" + name + " Attack.asset";
        var move = AssetDatabase.LoadAssetAtPath<SkillData>(path);
        if (move != null) return move;
        move = ScriptableObject.CreateInstance<SkillData>();
        move.skillId = name.Replace(" ", "").ToLowerInvariant() + "_attack";
        move.skillName = name + " Attack";
        move.animationTrigger = "Attack";
        move.targetType = SkillTargetType.SingleAlly;
        move.effectType = SkillEffectType.Damage;
        move.damageMultiplier = 1;
        move.accuracy = 100;
        move.description = "Serangan dasar untuk balance proyek; bukan salinan statistik atau seluruh jurus Octopath.";
        AssetDatabase.CreateAsset(move, path);
        return move;
    }

    static Material SpriteMaterial()
    {
        const string path = Root + "/anim/MonsterSprite.mat";
        Shader shader = Shader.Find("Custom/URP/Monster Sprite Flash");
        if (shader == null || !shader.isSupported) throw new Exception("Shader Monster Sprite Flash tidak tersedia");
        var material = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, path);
        }
        material.shader = shader;
        material.SetFloat(FlashProperty, 0);
        EditorUtility.SetDirty(material);
        return material;
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
    }

    // ---------------------------------------------------------------- checks

    static string Validate(Monster monster, GameObject prefab, AnimationClip idle, AnimationClip attack, AnimationClip die)
    {
        float flash = ValidatePrefab(monster.name, prefab, idle, attack, die);
        if (monster.flash.Length > 0 && flash < 0.1f) Debug.LogWarning("[Monster] " + monster.name + ": kilatan belum terbaca di mode edit");

        return string.Format("idle {0:0.00}s ({1} frame), attack {2:0.00}s ({3} frame){4}, die {5:0.00}s; kilatan {6:0.00}; {7}",
            idle.length, monster.idle.Length, attack.length, (monster.attack ?? monster.idle).Length,
            monster.attack == null ? " = kilatan + idle" : "", die.length, flash, monster.reference);
    }

    // Menjalankan trigger asli EnemyBattle pada instance di preview scene: Attack harus
    // masuk lalu kembali ke Idle, Die harus menetap dan transparan. Mengembalikan kilatan
    // yang terbaca di awal Attack.
    static float ValidatePrefab(string name, GameObject prefab, AnimationClip idle, AnimationClip attack, AnimationClip die)
    {
        if (prefab.GetComponent<EnemyBattle>() == null || prefab.GetComponent<EnemyBattle>().moves.Count == 0)
            throw new Exception("Enemy tidak lengkap: " + name);

        Scene scene = EditorSceneManager.NewPreviewScene();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        try
        {
            var animator = go.GetComponentInChildren<Animator>();
            var renderer = go.GetComponentInChildren<SpriteRenderer>();
            animator.fireEvents = false; // event benturan diterima BattleImpactRelay saat battle

            foreach (AnimationClip clip in new[] { idle, attack, die })
            {
                foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
                    if (AnimationUtility.GetObjectReferenceCurve(clip, binding).Any(k => k.value == null))
                        throw new Exception(name + " sprite hilang di " + clip.name);
                foreach (EditorCurveBinding binding in AnimationUtility.GetCurveBindings(clip)
                    .Where(b => !b.propertyName.StartsWith("material.")))
                    if (AnimationUtility.GetAnimatedObject(animator.gameObject, binding) == null)
                        throw new Exception(name + " binding tidak tersambung: " + binding.path + "/" + binding.propertyName);
            }

            animator.Rebind();
            animator.Update(0.01f);

            // Mode edit tidak menjalankan Start(); isi field Animator lalu panggil Attack() asli.
            var enemy = go.GetComponent<EnemyBattle>();
            typeof(EnemyBattle).GetField("animator", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(enemy, animator);
            enemy.Attack();
            animator.Update(0.001f);
            animator.Update(0.001f);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName(StateName(animator, attack)))
                throw new Exception(name + " trigger Attack gagal");

            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            float flash = block.GetFloat(FlashProperty);

            int steps = Mathf.CeilToInt((attack.length + 0.2f) * 60f);
            for (int n = 0; n < steps; n++) animator.Update(1f / 60f);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName(StateName(animator, idle)))
                throw new Exception(name + " tidak kembali ke Idle");

            animator.SetTrigger("Die");
            for (int n = 0; n < 60; n++) animator.Update(1f / 60f);
            if (!animator.GetCurrentAnimatorStateInfo(0).IsName("Die") || renderer.color.a > 0.01f)
                throw new Exception(name + " animasi Die gagal");

            return flash;
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    // Controller buatan tangan memakai nama state sendiri ("boss idle", "keroco attc").
    static string StateName(Animator animator, AnimationClip clip)
    {
        var controller = (AnimatorController)animator.runtimeAnimatorController;
        foreach (ChildAnimatorState child in controller.layers[0].stateMachine.states)
            if (child.state.motion == clip) return child.state.name;
        throw new Exception(clip.name + " tidak dipakai controller " + controller.name);
    }

    static void Capture(Monster monster, GameObject prefab, params AnimationClip[] clips) =>
        Capture(monster.name, prefab, null, monster.height, monster.height * 0.55f - GroundOffset, clips);

    // Render tiap clip pada 30 fps ke Artifacts/MonsterAnimations/Preview/<nama>/.
    // animatedPath = child pemilik Animator (null = root).
    static void Capture(string name, GameObject prefab, string animatedPath, float height, float centerY, params AnimationClip[] clips)
    {
        string folder = Output + "/Preview/" + name;
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);

        Scene scene = EditorSceneManager.NewPreviewScene();
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        GameObject animated = animatedPath == null ? go : go.transform.Find(animatedPath).gameObject;
        animated.GetComponent<Animator>().enabled = false;
        var renderer = animated.GetComponentInChildren<SpriteRenderer>();
        var camObject = new GameObject("Preview Camera");
        SceneManager.MoveGameObjectToScene(camObject, scene);
        var cam = camObject.AddComponent<Camera>();
        cam.enabled = false;
        cam.scene = scene;
        cam.orthographic = true;
        cam.orthographicSize = height * 0.85f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.085f, 0.115f);
        cam.cameraType = CameraType.Game;
        cam.transform.position = new Vector3(height * 0.1f, centerY, -20f);

        var rt = new RenderTexture(480, 360, 24);
        var texture = new Texture2D(480, 360, TextureFormat.RGB24, false);
        var block = new MaterialPropertyBlock();
        RenderTexture previous = RenderTexture.active;
        cam.targetTexture = rt;
        try
        {
            foreach (AnimationClip clip in clips)
            {
                EditorCurveBinding flashBinding = AnimationUtility.GetCurveBindings(clip)
                    .FirstOrDefault(b => b.propertyName == "material." + FlashProperty);
                AnimationCurve flash = flashBinding.propertyName != null ? AnimationUtility.GetEditorCurve(clip, flashBinding) : null;
                string clipName = clip.name.Replace(" ", "_");
                int frames = Mathf.Max(1, Mathf.RoundToInt(clip.length * 30f));
                for (int frame = 0; frame <= frames; frame++)
                {
                    float time = Mathf.Min(frame / 30f, clip.length - 0.0001f);
                    clip.SampleAnimation(animated, time);
                    renderer.GetPropertyBlock(block);
                    block.SetFloat(FlashProperty, flash != null ? flash.Evaluate(time) : 0);
                    renderer.SetPropertyBlock(block);

                    var request = new RenderPipeline.StandardRequest { destination = rt };
                    if (RenderPipeline.SupportsRenderRequest(cam, request)) RenderPipeline.SubmitRenderRequest(cam, request);
                    else cam.Render();
                    RenderTexture.active = rt;
                    texture.ReadPixels(new Rect(0, 0, 480, 360), 0, 0);
                    texture.Apply();
                    File.WriteAllBytes(string.Format("{0}/{1}_{2:000}.png", folder, clipName, frame), texture.EncodeToPNG());
                }
            }
        }
        finally
        {
            RenderTexture.active = previous;
            cam.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(texture);
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }
}

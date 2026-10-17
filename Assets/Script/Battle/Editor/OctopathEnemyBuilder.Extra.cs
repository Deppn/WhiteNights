using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using Object = UnityEngine.Object;

// Monster yang animasinya sudah dibuat tangan (tanpa referensi video) dan simbol
// field untuk sistem roaming ala Persona.
public static partial class OctopathEnemyBuilder
{
    const string Anim = Root + "/anim";
    const string RoamingPrefab = Root + "/prefabs/Roaming Monster.prefab";
    const string FieldSpriteSource = "Assets/Character/Char Prefab/Player 1.prefab";

    // Idle/Attack memakai clip yang sudah ada (tidak diubah). Clip-clip itu
    // menganimasikan SpriteRenderer di root, jadi prefab-nya juga ber-sprite di root.
    sealed class HandMonster
    {
        public string name, sheet, idleClip, attackClip;
        public string controller;    // controller lama yang cukup ditambah Die; null = buat baru
        public Vector2[] flash;      // dipakai bila tidak ada clip Attack
        public float scale = 1f;
        public float lift;           // meter di atas lantai (monster terbang)
        public int hp, atk, def;
    }

    static readonly HandMonster[] HandMonsters =
    {
        // Sama dengan Assets/Battle/Enemy.prefab (boss.controller).
        new HandMonster
        {
            name = "Grotesque Monster", sheet = "Nintendo Switch - Octopath Traveler II - Bosses - Grotesque Monster",
            idleClip = Anim + "/boss idle.anim", attackClip = Anim + "/boss attack.anim", controller = Anim + "/boss.controller",
            hp = 340, atk = 28, def = 11,
        },
        // Sama dengan Assets/Battle/Keroco.prefab (keroco.controller).
        new HandMonster
        {
            name = "Lajackal of the Sorrowful Moon", sheet = "Nintendo Switch - Octopath Traveler II - Bosses - Lajackal of the Sorrowful Moon B",
            idleClip = Anim + "/keroco idle.anim", attackClip = Anim + "/keroco attc.anim", controller = Anim + "/keroco.controller",
            hp = 260, atk = 27, def = 8,
        },
        // Hanya punya clip terbang (Kupu2); saat beraksi berkilat putih seperti musuh Octopath.
        new HandMonster
        {
            name = "Forest Moth", sheet = "Emd_Forest_0051_01_L_cl", idleClip = Anim + "/Kupu2.anim",
            flash = new[] { new Vector2(0, 0.9f), new Vector2(4, 0) },
            scale = 1.25f, lift = 0.8f, hp = 160, atk = 20, def = 5,
        },
    };

    static void BuildHandAnimated(Material material, List<string> report)
    {
        foreach (HandMonster monster in HandMonsters)
        {
            string folder = Anim + "/" + monster.name;
            EnsureFolder(folder);

            AnimationClip idle = AssetDatabase.LoadAssetAtPath<AnimationClip>(monster.idleClip);
            if (idle == null) throw new Exception("Clip idle tidak ada: " + monster.idleClip);
            Sprite first = FirstSprite(idle);

            AnimationClip die = Clip(folder + "/Die.anim");
            FillDeathClip(die, "", first, null);

            AnimationClip attack;
            if (monster.attackClip != null)
            {
                attack = AssetDatabase.LoadAssetAtPath<AnimationClip>(monster.attackClip);
                if (attack == null) throw new Exception("Clip attack tidak ada: " + monster.attackClip);
            }
            else
            {
                attack = Clip(folder + "/Attack.anim");
                FillFlashAttack(attack, idle, monster.flash);
            }

            AnimatorController controller = monster.controller != null
                ? UpgradeController(AssetDatabase.LoadAssetAtPath<AnimatorController>(monster.controller), idle, attack, die)
                : Controller(folder + "/" + monster.name + ".controller", idle, attack, die);

            GameObject prefab = HandPrefab(monster, material, controller, first);
            Encounter(monster.name, prefab);

            float flash = ValidatePrefab(monster.name, prefab, idle, attack, die);
            report.Add(string.Format("{0}: idle {1:0.00}s, attack {2:0.00}s{3}, die {4:0.00}s; kilatan {5:0.00}; controller {6}",
                monster.name, idle.length, attack.length, monster.attackClip == null ? " = kilatan + idle" : "",
                die.length, flash, controller.name));

            float height = first.bounds.size.y * monster.scale;
            Capture(monster.name, prefab, SpritePath, height, height * 0.55f + monster.lift - GroundOffset, idle, attack, die);
        }
    }

    static Sprite FirstSprite(AnimationClip clip)
    {
        EditorCurveBinding binding = AnimationUtility.GetObjectReferenceCurveBindings(clip)
            .First(b => b.propertyName == "m_Sprite");
        return (Sprite)AnimationUtility.GetObjectReferenceCurve(clip, binding)[0].value;
    }

    // Kilatan putih di awal lalu satu siklus idle penuh, supaya kembali ke Idle tanpa lompatan.
    static void FillFlashAttack(AnimationClip attack, AnimationClip idle, Vector2[] flash)
    {
        ClearClip(attack);
        foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(idle))
            AnimationUtility.SetObjectReferenceCurve(attack, binding, AnimationUtility.GetObjectReferenceCurve(idle, binding));
        SetCurve(attack, "", typeof(SpriteRenderer), "material." + FlashProperty, FlashCurve(flash, idle.length));
        SetLoop(attack, false);
    }

    // Controller buatan tangan ditambah state Die. Transisi Idle -> Attack-nya memakai exit
    // time, sehingga serangan baru tampil sampai satu siklus idle setelah damage masuk;
    // transisi itu dibuat langsung seperti monster lain. Transisi lain tidak diubah.
    static AnimatorController UpgradeController(AnimatorController controller, AnimationClip idle, AnimationClip attack, AnimationClip die)
    {
        if (controller.parameters.All(p => p.name != "Die"))
            controller.AddParameter("Die", AnimatorControllerParameterType.Trigger);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idleState = machine.states.Select(s => s.state).First(s => s.motion == idle);
        foreach (AnimatorStateTransition transition in idleState.transitions)
        {
            if (transition.destinationState == null || transition.destinationState.motion != attack) continue;
            transition.hasExitTime = false;
            transition.duration = 0;
        }

        AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Die");
        if (state == null) state = machine.AddState("Die");
        state.motion = die;

        if (!machine.anyStateTransitions.Any(t => t.destinationState == state))
        {
            AnimatorStateTransition death = machine.AddAnyStateTransition(state);
            death.hasExitTime = false;
            death.duration = 0;
            death.canTransitionToSelf = false;
            death.AddCondition(AnimatorConditionMode.If, 0, "Die");
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    static GameObject HandPrefab(HandMonster monster, Material material, AnimatorController controller, Sprite sprite)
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
                enemy.moves = new List<SkillData> { BasicMove(monster.name) };
                PrefabUtility.SaveAsPrefabAsset(go, path);
            }
            finally { Object.DestroyImmediate(go); }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            // Clip lama menganimasikan sprite pada objek pemilik Animator, jadi Animator
            // ikut pindah ke child "Sprite". Child diturunkan supaya kaki menapak lantai.
            foreach (Component legacy in new Component[] { root.GetComponent<Animator>(), root.GetComponent<SpriteRenderer>() })
                if (legacy != null) Object.DestroyImmediate(legacy);

            Transform child = root.transform.Find(SpritePath);
            if (child == null)
            {
                child = new GameObject(SpritePath).transform;
                child.SetParent(root.transform, false);
            }
            child.localPosition = new Vector3(0f, (monster.lift - GroundOffset) / monster.scale - sprite.bounds.min.y, 0f);
            child.localRotation = Quaternion.identity;
            child.localScale = Vector3.one;
            root.transform.localScale = Vector3.one * monster.scale;

            var renderer = child.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = child.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = 1;

            var animator = child.GetComponent<Animator>();
            if (animator == null) animator = child.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        return AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    // ---------------------------------------------------------------- simbol field

    // Bulu babi Emd_B06 (clip Roam) berkeliling di field; saat tersentuh, battle
    // dimulai dengan Encounter-nya. Pengaturan RoamingEnemy yang sudah diubah di
    // prefab tidak ditimpa; hanya visual yang dibangun ulang.
    static void BuildRoamingSymbol(List<string> report)
    {
        const string sheetPath = Root + "/sprite/Emd_B06_3_05_M_cl.png";
        const float scale = 1.4f; // sama dengan sprite MC di field

        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(sheetPath).OfType<Sprite>().OrderBy(s => s.name).First();
        var controller = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Anim + "/Emd_B06_3_05_M_cl_0.controller");
        if (controller == null) throw new Exception("Controller roaming tidak ada");
        GameObject fieldPlayer = AssetDatabase.LoadAssetAtPath<GameObject>(FieldSpriteSource);
        SpriteRenderer fieldRenderer = fieldPlayer != null ? fieldPlayer.GetComponentInChildren<SpriteRenderer>(true) : null;

        if (AssetDatabase.LoadAssetAtPath<GameObject>(RoamingPrefab) == null)
        {
            var go = new GameObject("Roaming Monster");
            try
            {
                var roaming = go.AddComponent<RoamingEnemy>();
                roaming.encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(Root + "/encounters/Forest Moth.asset");
                go.AddComponent<SphereCollider>().isTrigger = true;
                PrefabUtility.SaveAsPrefabAsset(go, RoamingPrefab);
            }
            finally { Object.DestroyImmediate(go); }
        }

        GameObject root = PrefabUtility.LoadPrefabContents(RoamingPrefab);
        try
        {
            float bottom = -sprite.bounds.min.y * scale;
            float height = sprite.bounds.size.y * scale;

            Transform visual = root.transform.Find("Visual");
            if (visual == null)
            {
                visual = new GameObject("Visual").transform;
                visual.SetParent(root.transform, false);
            }
            visual.localPosition = new Vector3(0f, bottom, 0f);
            visual.localScale = Vector3.one * scale;

            var renderer = visual.GetComponent<SpriteRenderer>();
            if (renderer == null) renderer = visual.gameObject.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            if (fieldRenderer != null) renderer.sharedMaterial = fieldRenderer.sharedMaterial;

            var animator = visual.GetComponent<Animator>();
            if (animator == null) animator = visual.gameObject.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            if (visual.GetComponent<CameraFacingBillboard>() == null) visual.gameObject.AddComponent<CameraFacingBillboard>();

            var trigger = root.GetComponent<SphereCollider>();
            trigger.isTrigger = true;
            trigger.radius = height * 0.4f;
            trigger.center = new Vector3(0f, height * 0.5f, 0f);

            var roaming = root.GetComponent<RoamingEnemy>();
            roaming.animator = animator;
            roaming.spriteRenderer = renderer;
            if (roaming.alertMarker == null)
                roaming.alertMarker = NPCPrefabBuilder.CreateMarker(root.transform, "Alert", "!", new Color(1f, 0.35f, 0.25f), height + 0.35f);

            // Aktor cutscene: simbol yang sama bisa dipakai sebagai aktor SceneNPC.
            var actor = root.GetComponent<StoryNPCActor>();
            if (actor == null) actor = root.AddComponent<StoryNPCActor>();
            actor.useSharedVillagePaths = false;
            actor.sideSpriteFacesLeft = !roaming.spriteFacesRight;
            var actorData = new SerializedObject(actor);
            actorData.FindProperty("actorId").stringValue = "monster";
            actorData.FindProperty("visualRoot").objectReferenceValue = visual.gameObject;
            actorData.FindProperty("animator").objectReferenceValue = animator;
            actorData.FindProperty("spriteRenderer").objectReferenceValue = renderer;
            SerializedProperty colliders = actorData.FindProperty("npcColliders");
            colliders.arraySize = 1;
            colliders.GetArrayElementAtIndex(0).objectReferenceValue = trigger;
            actorData.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(root, RoamingPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RoamingPrefab);
        var settings = prefab.GetComponent<RoamingEnemy>();
        if (settings.animator == null || settings.spriteRenderer == null || prefab.GetComponent<Rigidbody>() == null)
            throw new Exception("Roaming Monster tidak lengkap");

        AnimationClip roam = controller.animationClips[0];
        report.Add(string.Format("Roaming Monster: clip {0} {1:0.00}s, tinggi {2:0.00} m, encounter {3}",
            roam.name, roam.length, sprite.bounds.size.y * scale,
            settings.encounter != null ? settings.encounter.encounterName : "(kosong: musuh default BattleSetup)"));
        Capture("Roaming Monster", prefab, "Visual", sprite.bounds.size.y * scale, sprite.bounds.size.y * scale * 0.5f, roam);
    }
}

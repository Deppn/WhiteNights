using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Memasang AnimationEvent "OnBattleImpact" di frame benturan tiap clip
/// serangan, membetulkan transisi controller supaya clip aksi mulai seketika
/// dan diputar sampai habis, lalu memasang BattleImpactRelay di prefab.
/// Waktu benturan dipilih dari frame sprite (lihat catatan tiap baris) dan
/// boleh digeser di jendela Animation; menjalankan menu ini lagi mengembalikan
/// nilai di bawah.
/// </summary>
public static class BattleImpactTiming
{
    struct Impact
    {
        public string clip;
        public float[] times;

        public Impact(string clip, params float[] times)
        {
            this.clip = clip;
            this.times = times;
        }
    }

    const string Player = "Assets/Battle/Player/";
    const string Monster = "Assets/Battle/Monster/anim/";

    static readonly Impact[] Impacts =
    {
        // Wren: tongkat terjulur penuh (frame 4) / ayunan skill (frame 3).
        new Impact(Player + "battle attack.anim", 0.367f),
        new Impact(Player + "battle skill.anim", 0.667f),
        // Corin: Slash = pedang turun (frame 3); Double Edge = dua jejak tebasan;
        // skill = tiap tusukan tombak.
        new Impact(Player + "att2 male.anim", 0.333f),
        new Impact(Player + "att male.anim", 0.167f, 0.25f),
        new Impact(Player + "skill male.anim", 0.167f, 0.333f, 0.5f, 0.667f),
        // MC: tangan menunjuk setelah merapal (frame 10).
        new Impact(Player + "skill.anim", 1.5f),

        // Grotesque menerkam (frame 5); Lajackal cakaran kuning (frame 3).
        new Impact(Monster + "boss attack.anim", 0.667f),
        new Impact(Monster + "keroco attc.anim", 0.417f),
        // Cateracta menyembur air setelah meluncur; Heavenwing bulu sampai di party;
        // Tyrannodrake tiap auman; Direwolf/Forest Moth sesaat setelah kilatan.
        new Impact(Monster + "Cateracta/Attack.anim", 0.433f),
        new Impact(Monster + "Heavenwing/Attack.anim", 0.733f, 0.867f),
        new Impact(Monster + "Tyrannodrake/Attack.anim", 1.133f, 1.533f, 1.933f),
        new Impact(Monster + "Emerald Direwolf/Attack.anim", 0.25f),
        new Impact(Monster + "Forest Moth/Attack.anim", 0.25f),
    };

    static readonly string[] Controllers =
    {
        Player + "Battle.controller",
        Player + "male.controller",
        Player + "mc.controller",
        Monster + "boss.controller",
        Monster + "keroco.controller",
    };

    static readonly string[] PartyAndLegacyPrefabs =
    {
        "Assets/Battle/MC.prefab",
        "Assets/Battle/Female.prefab",
        "Assets/Battle/Male.prefab",
        "Assets/Battle/Enemy.prefab",
        "Assets/Battle/Keroco.prefab",
    };

    [MenuItem("Tools/Battle/Pasang Timing Benturan (Animation Event)")]
    public static void ApplyFromMenu() => Debug.Log("[Battle] " + Apply());

    public static string Apply()
    {
        var log = new StringBuilder();

        foreach (Impact impact in Impacts)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(impact.clip);
            if (clip == null)
            {
                log.AppendLine("Clip tidak ada: " + impact.clip);
                continue;
            }

            List<AnimationEvent> events = AnimationUtility.GetAnimationEvents(clip)
                .Where(e => e.functionName != BattleTiming.ImpactEvent).ToList();
            foreach (float time in impact.times)
            {
                events.Add(new AnimationEvent { time = Mathf.Min(time, clip.length), functionName = BattleTiming.ImpactEvent });
            }

            AnimationUtility.SetAnimationEvents(clip, events.OrderBy(e => e.time).ToArray());
            EditorUtility.SetDirty(clip);
            log.AppendLine(string.Format("{0}: benturan {1} dari {2:0.000} dtk",
                Path.GetFileNameWithoutExtension(impact.clip),
                string.Join(", ", impact.times.Select(t => t.ToString("0.000"))), clip.length));
        }

        foreach (string path in Controllers)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (controller != null) log.AppendLine(Path.GetFileName(path) + ": " + FixTransitions(controller) + " transisi dibetulkan");
        }

        IEnumerable<string> monsterPrefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Battle/Monster/prefabs" })
            .Select(AssetDatabase.GUIDToAssetPath);
        foreach (string path in PartyAndLegacyPrefabs.Concat(monsterPrefabs))
        {
            if (AddRelay(path)) log.AppendLine(Path.GetFileNameWithoutExtension(path) + ": BattleImpactRelay dipasang");
        }

        AssetDatabase.SaveAssets();
        return log.ToString();
    }

    // Idle -> aksi (bertrigger): langsung, tanpa exit time dan tanpa blend (sprite
    // tidak bisa di-blend). Aksi -> Idle: setelah clip habis (exit time 1).
    static int FixTransitions(AnimatorController controller)
    {
        var triggers = new HashSet<string>(controller.parameters
            .Where(p => p.type == AnimatorControllerParameterType.Trigger).Select(p => p.name));
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState idle = machine.defaultState;
        int changed = 0;

        foreach (ChildAnimatorState child in machine.states)
        {
            foreach (AnimatorStateTransition transition in child.state.transitions)
            {
                bool start = child.state == idle && transition.conditions.Any(c => triggers.Contains(c.parameter));
                bool finish = child.state != idle && transition.destinationState == idle && transition.conditions.Length == 0;

                if (start && (transition.hasExitTime || transition.duration > 0f || transition.offset > 0f))
                {
                    transition.hasExitTime = false;
                    transition.duration = 0f;
                    transition.offset = 0f;
                    changed++;
                }
                else if (finish && (!transition.hasExitTime || !Mathf.Approximately(transition.exitTime, 1f) || transition.duration > 0f))
                {
                    transition.hasExitTime = true;
                    transition.exitTime = 1f;
                    transition.duration = 0f;
                    changed++;
                }
            }
        }

        EditorUtility.SetDirty(controller);
        return changed;
    }

    static bool AddRelay(string path)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            // Hanya petarung battle (simbol field tidak memutar clip serangan).
            bool added = false;
            if (root.GetComponent<EnemyBattle>() == null && root.GetComponent<PlayerBattle>() == null) return false;

            foreach (Animator animator in root.GetComponentsInChildren<Animator>(true))
            {
                if (animator.GetComponent<BattleImpactRelay>() != null) continue;
                animator.gameObject.AddComponent<BattleImpactRelay>();
                added = true;
            }

            if (added) PrefabUtility.SaveAsPrefabAsset(root, path);
            return added;
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }
}

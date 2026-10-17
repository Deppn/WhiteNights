using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Uji Play mode otomatis untuk scene Battle (dipanggil lewat EditorTaskBridge
/// "playtest-battle"): memulai battle dengan encounter contoh + Serangan
/// Pertama, menekan tombol UI seperti pemain, mencatat waktu clip penyerang
/// setiap kali damage masuk (harus sama dengan AnimationEvent benturan), dan
/// mengambil screenshot Game view. Selesai sendiri lalu keluar Play mode.
/// Hasil: Artifacts/BattlePlaytest/log.txt dan *.png.
/// </summary>
[InitializeOnLoad]
public static class BattlePlaytest
{
    const string Folder = "Artifacts/BattlePlaytest";
    const string ActiveKey = "BattlePlaytest.Active";
    const string FormationKey = "BattlePlaytest.Formation";
    const float TimeLimit = 75f;

    static readonly string[] Lineup =
    {
        "Assets/Battle/Monster/prefabs/Forest Moth.prefab",
        "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab",
        "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab",
    };

    static readonly StringBuilder log = new StringBuilder();
    static float started, nextAction, lastShot;
    static int actions;
    static readonly HashSet<string> shots = new HashSet<string>();

    static BattlePlaytest()
    {
        EditorApplication.playModeStateChanged += OnPlayMode;
    }

    public static string Start()
    {
        if (EditorApplication.isPlaying) return "Sudah dalam Play mode.";
        if (EditorSceneManager.GetActiveScene().path != BattleFormationBuilder.BattleScene)
            return "Scene aktif bukan Battle.";

        // Encounter contoh di memori (tidak disimpan), formasi otomatis.
        var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
        encounter.name = "Uji Playtest";
        encounter.hideFlags = HideFlags.DontSave;
        encounter.enemyPrefabs = Lineup.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
        BattleFormationBuilder.Arrangement arrangement =
            BattleFormationBuilder.AutoArrange(BattleFormationBuilder.FindSetup(EditorSceneManager.GetActiveScene()), encounter.enemyPrefabs);
        encounter.formation = arrangement.positions;
        encounter.formationScale = arrangement.scale;

        Directory.CreateDirectory(Folder);
        foreach (string file in Directory.GetFiles(Folder)) File.Delete(file);

        // Domain reload saat masuk Play mode menghapus isi objek di memori, jadi
        // formasi dititipkan sebagai teks dan encounter dibuat ulang di sana.
        SessionState.SetBool(ActiveKey, true);
        SessionState.SetString(FormationKey, encounter.formationScale.ToString(System.Globalization.CultureInfo.InvariantCulture) + ";" +
            string.Join(";", encounter.formation.Select(v => string.Join(",", new[] { v.x, v.y, v.z }
                .Select(f => f.ToString(System.Globalization.CultureInfo.InvariantCulture))))));
        Object.DestroyImmediate(encounter);
        EditorApplication.isPlaying = true;
        return "Play mode dimulai; hasil di " + Folder + "/log.txt";
    }

    static void OnPlayMode(PlayModeStateChange change)
    {
        if (!SessionState.GetBool(ActiveKey, false)) return;

        if (change == PlayModeStateChange.EnteredPlayMode)
        {
            // Seperti masuk battle dari field: encounter dititipkan lalu scene
            // Battle dimuat ulang (Start() scene pertama sudah lewat).
            BattleState.pendingEncounter = RebuildEncounter();
            BattleState.activeAdvantage = BattleAdvantage.PlayerFirst;
            BattleState.returnScene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            UnityEngine.SceneManagement.SceneManager.LoadScene(UnityEngine.SceneManagement.SceneManager.GetActiveScene().name);
            log.Clear();
            shots.Clear();
            pending.Clear();
            actions = 0;
            started = Time.realtimeSinceStartup;
            gameStarted = Time.time;
            nextAction = started + 1.5f;
            log.AppendLine("Encounter: " + (BattleState.pendingEncounter != null ? BattleState.pendingEncounter.name : "(default BattleSetup)"));
            Application.logMessageReceived += OnLog;
            EditorApplication.update += Tick;
        }
        else if (change == PlayModeStateChange.ExitingPlayMode)
        {
            Finish("keluar Play mode");
        }
    }

    static BattleEncounterData RebuildEncounter()
    {
        var culture = System.Globalization.CultureInfo.InvariantCulture;
        string[] parts = SessionState.GetString(FormationKey, "1").Split(';');
        var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
        encounter.name = "Uji Playtest";
        encounter.hideFlags = HideFlags.DontSave;
        encounter.enemyPrefabs = Lineup.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
        encounter.formationScale = float.Parse(parts[0], culture);
        encounter.formation = parts.Skip(1).Select(part =>
        {
            float[] v = part.Split(',').Select(f => float.Parse(f, culture)).ToArray();
            return new Vector3(v[0], v[1], v[2]);
        }).ToList();
        return encounter;
    }

    static string lastPhase;

    // Waktu nyata | waktu game. Editor yang tidak aktif bisa diperlambat
    // (deltaTime dibatasi), jadi waktu game yang menentukan.
    static string Stamp() => $"[{Time.realtimeSinceStartup - started:0.00} | game {Time.time - gameStarted:0.00}]";
    static float gameStarted;

    static void Finish(string reason)
    {
        EditorApplication.update -= Tick;
        Application.logMessageReceived -= OnLog;
        if (!SessionState.GetBool(ActiveKey, false)) return;
        SessionState.SetBool(ActiveKey, false);
        log.AppendLine("SELESAI: " + reason);
        File.WriteAllText(Path.Combine(Folder, "log.txt"), log.ToString());
        if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
    }

    // Damage tercatat dari Debug.Log "<nama> HP: <n>" di TakeDamage: saat itu
    // juga dibaca clip penyerang dan waktunya di clip.
    static void OnLog(string message, string stack, LogType type)
    {
        float now = Time.realtimeSinceStartup - started;
        if (type == LogType.Error || type == LogType.Exception)
        {
            log.AppendLine($"{Stamp()} {type}: {message}");
            return;
        }

        if (!message.Contains(" HP: ") || BattleManager.instance == null) return;

        Animator animator = null;
        string attacker = "?";
        BattleTurn turn = BattleManager.instance.CurrentTurn;
        if (turn != null && turn.member != null) { animator = turn.member.animator; attacker = turn.member.characterName; }
        else if (turn != null && turn.enemy != null) { animator = turn.enemy.GetComponentInChildren<Animator>(); attacker = turn.enemy.characterName; }

        string clipInfo = "tanpa animator";
        if (animator != null)
        {
            AnimatorClipInfo[] clips = animator.GetCurrentAnimatorClipInfo(0);
            AnimatorStateInfo state = animator.GetCurrentAnimatorStateInfo(0);
            if (clips.Length > 0)
            {
                AnimationClip clip = clips[0].clip;
                string events = string.Join(",", BattleTiming.ImpactTimes(clip).Select(t => t.ToString("0.000")));
                clipInfo = $"clip '{clip.name}' t={state.normalizedTime * clip.length:0.000}s (benturan {events})";
            }
        }

        log.AppendLine($"{Stamp()} {attacker} -> {message}  | {clipInfo}");
        Shot("impact_" + attacker, 0f);
    }

    static void Tick()
    {
        if (!EditorApplication.isPlaying) return;
        float now = Time.realtimeSinceStartup;
        if (now - started > TimeLimit) { Finish("batas waktu"); return; }

        BattleManager manager = BattleManager.instance;
        var ui = Object.FindAnyObjectByType<BattleUIController>();
        if (manager == null || ui == null) return;

        if (manager.IsBattleEnded)
        {
            Shot("result", 0.3f);
            if (now - lastShot > 1.5f && shots.Contains("result")) Finish("battle selesai");
            return;
        }

        if (manager.CurrentRound == 1 && manager.Advantage != BattleAdvantage.Normal) Shot("advantage", 0.25f);

        BattleTurn turn = manager.CurrentTurn;
        string phase = turn == null ? "-" :
            turn.member != null
                ? turn.member.characterName + (turn.member.IsActing ? " beraksi" : manager.IsWaitingForPlayerInput ? " menunggu input" : " jeda")
                : turn.enemy.characterName + (turn.enemy.IsActing ? " beraksi" : " jeda");
        if (phase != lastPhase)
        {
            log.AppendLine($"{Stamp()} fase: {phase}");
            lastPhase = phase;
        }

        if (turn != null && turn.enemy != null) Shot("enemy_turn", 0.5f);

        if (!manager.IsWaitingForPlayerInput || now < nextAction) return;

        PlayerBattle actor = manager.CurrentActor;
        if (actor == null) return;

        // Tekan tombol seperti pemain: Attack -> musuh pertama, MC: Skill -> skill pertama.
        if (ui.commandPanel != null && ui.commandPanel.activeInHierarchy)
        {
            Shot("command", 0f);
            if (actor.HasOwnHp && ui.attackButton != null && ui.attackButton.gameObject.activeInHierarchy)
            {
                log.AppendLine($"{Stamp()} {actor.characterName}: Attack");
                ui.attackButton.onClick.Invoke();
            }
            else if (ui.skillButton != null)
            {
                ui.skillButton.onClick.Invoke();
            }

            nextAction = now + 0.6f;
            return;
        }

        if (ui.skillPanel != null && ui.skillPanel.activeInHierarchy)
        {
            Shot("skill", 0f);
            BattleUIController.SkillButtonSlot slot = ui.skillButtons.FirstOrDefault(s =>
                s.button != null && s.button.gameObject.activeInHierarchy && s.button.interactable);
            if (slot != null)
            {
                log.AppendLine($"{Stamp()} {actor.characterName}: Skill {slot.label.text}");
                slot.button.onClick.Invoke();
            }
            else if (ui.skillBackButton != null)
            {
                ui.skillBackButton.onClick.Invoke();
                ui.defendButton.onClick.Invoke();
            }

            nextAction = now + 0.6f;
            return;
        }

        if (ui.targetPanel != null && ui.targetPanel.activeInHierarchy)
        {
            Shot("target", 0f);
            BattleUIController.EnemyHudSlot enemySlot = ui.enemyHud.FirstOrDefault(s =>
                s.selectButton != null && s.selectButton.gameObject.activeInHierarchy);
            BattleUIController.PartyHudSlot allySlot = ui.partyHud.Skip(1).FirstOrDefault(s =>
                s.selectButton != null && s.selectButton.gameObject.activeInHierarchy);

            if (ui.targetPromptText != null && ui.targetPromptText.text.Contains("party") && allySlot != null)
                allySlot.selectButton.onClick.Invoke();
            else
                enemySlot?.selectButton.onClick.Invoke();

            actions++;
            nextAction = now + 0.6f;
        }
    }

    // Satu screenshot per nama (delay = tunggu sejak kejadian pertama terlihat).
    static readonly Dictionary<string, float> pending = new Dictionary<string, float>();

    static void Shot(string name, float delay)
    {
        if (shots.Contains(name)) return;
        float now = Time.realtimeSinceStartup;
        if (!pending.TryGetValue(name, out float due))
        {
            pending[name] = now + delay;
            if (delay > 0f) return;
        }
        else if (now < due) return;

        pending.Remove(name);
        shots.Add(name);
        lastShot = now;
        string file = Path.Combine(Folder, shots.Count.ToString("00") + "_" + name.Replace(' ', '_') + ".png");
        ScreenCapture.CaptureScreenshot(file);
        log.AppendLine($"{Stamp()} screenshot {file}");
    }
}

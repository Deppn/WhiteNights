using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tes intent musuh, pola jurus, dan QTE bertahan tanpa Play mode, plus
/// render pratinjau chip intent dan panel QTE.
/// Bridge: test-intents, capture-intents-ui.
/// </summary>
public static class IntentTools
{
    const string Menu = "Tools/Battle/Intents/";
    const string MonsterPrefabs = "Assets/Battle/Monster/prefabs/";
    const string DreamDragonPrefab = MonsterPrefabs + "Dream Dragon.prefab";
    const string DreamDragonEncounter = "Assets/Battle/Monster/encounters/Dream Dragon.asset";

    // -------------------
    // Tes logika
    // -------------------
    [MenuItem(Menu + "Run Intent and QTE Test")]
    public static void RunTestMenu() => Debug.Log(RunTest());

    public static string RunTest()
    {
        var report = new StringBuilder();
        int failures = 0;

        void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "PASS " : "FAIL ") + what);
            if (!ok) failures++;
        }

        var created = new List<GameObject>();
        BattleManager previousInstance = BattleManager.instance;

        try
        {
            // Pola berurutan (Tabel 3.15) dan jenis intent
            EnemyBattle warden = MakeEnemy(created, "Shadow Warden", EnemyRole.ShadowWarden);
            Check(warden.NextAction().move.skillId == "ShadowClaw", "Shadow Warden opens with Shadow Claw");
            string order = string.Join(",", Enumerable.Range(0, 4).Select(_ => warden.TakeNextAction().move.skillId));
            Check(order == "ShadowClaw,HeavySlam,TwinSlash,ShadowClaw", "moves follow the list in order, then repeat (" + order + ")");

            EnemyBattle fresh = MakeEnemy(created, "Shadow Warden", EnemyRole.ShadowWarden);
            EnemyAction claw = fresh.NextAction(0), slam = fresh.NextAction(1), twin = fresh.NextAction(2);
            Check(claw.Kind == IntentKind.Attack && !claw.HasQte, "Shadow Claw intent: Attack");
            Check(slam.Kind == IntentKind.Heavy && slam.HasQte && slam.Label == "Heavy · QTE" && slam.move.qteTemplate == QteTemplate.Timing,
                "Heavy Slam intent: Heavy · QTE (Timing)");
            Check(twin.Kind == IntentKind.MultiHit && twin.Label == "2 Hits", "Twin Slash intent: 2 Hits");

            // Monster Octopath: serangan dasarnya sendiri + sisa pola proposal
            SkillData drakeAttack = MonsterAttack("Tyrannodrake");
            EnemyBattle drake = MakeEnemy(created, "Tyrannodrake", EnemyRole.Custom, drakeAttack);
            Check(drake.moves.Count == 2 && drake.moves[0] == drakeAttack && drake.moves[1].skillId == "DrakeCharge",
                "Tyrannodrake keeps its own attack, adds Drake Charge");
            EnemyAction predicted = drake.NextAction(1);
            EnemyAction a1 = drake.TakeNextAction(), a2 = drake.TakeNextAction(), a3 = drake.TakeNextAction(), a4 = drake.TakeNextAction();
            Check(a1.move == drakeAttack && a2.charge && a2.Kind == IntentKind.Charging && !a2.HasQte,
                "wind-up: Drake Charge is preceded by a Charging action (no QTE)");
            Check(!a3.charge && a3.move.skillId == "DrakeCharge" && a3.Kind == IntentKind.Heavy && a3.HasQte && a4.move == drakeAttack,
                "after charging, Drake Charge lands (Heavy · QTE), then the pattern repeats");
            Check(predicted.charge && predicted.move == a2.move, "NextAction(1) predicts the Charging step (Gossip Notebook)");

            EnemyBattle wolf = MakeEnemy(created, "Emerald Direwolf", EnemyRole.Custom, MonsterAttack("Emerald Direwolf"));
            Check(wolf.PatternRole == EnemyRole.Snowolf && wolf.moves.Count == 3 && wolf.moves[2].skillId == "FreezingHowl" && wolf.moves[2].windUp,
                "Emerald Direwolf uses the Snowolf pattern (Freezing Howl with wind-up)");

            EnemyBattle wing = MakeEnemy(created, "Heavenwing", EnemyRole.Custom, MonsterAttack("Heavenwing"));
            EnemyAction sweep = wing.NextAction(1);
            Check(sweep.Kind == IntentKind.Area && sweep.Label == "All · QTE" && sweep.move.qteTemplate == QteTemplate.Sequence,
                "Heavenwing Feather Sweep: All · QTE (Sequence)");

            EnemyBattle cat = MakeEnemy(created, "Cateracta", EnemyRole.Custom, MonsterAttack("Cateracta"));
            Check(cat.NextAction(1).move.skillId == "CoilingStrike" && cat.NextAction(1).Kind == IntentKind.MultiHit && cat.NextAction(1).HasQte,
                "Cateracta Coiling Strike: 2 Hits · QTE");

            SkillData[] manual = SkillDatabase.GetMonarchMoves().Take(2).ToArray();
            EnemyBattle custom = MakeEnemy(created, "Lajackal of the Sorrowful Moon", EnemyRole.Custom, manual);
            Check(custom.moves.Count == 2 && custom.moves[1] == manual[1], "two or more manual moves are kept as they are");

            EnemyBattle keroco = MakeEnemy(created, "Enemy", EnemyRole.ThreeFacedShadow);
            Check(keroco.moves.Count == 3 && keroco.moves[0].skillId == "ResonantEcho", "legacy role keeps its old move set");

            // QTE Timing
            var rng = new System.Random(7);
            var timing = new DefensiveQteSession(QteTemplate.Timing, 1, rng);
            timing.Tick(timing.Duration * (timing.ZoneStart + DefensiveQteSession.TimingZoneWidth / 2f));
            timing.Press(timing.Keys[0]);
            Check(timing.Result == QteResult.Success, "Timing: right key inside the zone succeeds");

            var early = new DefensiveQteSession(QteTemplate.Timing, 1, new System.Random(7));
            early.Tick(early.Duration * 0.1f);
            early.Press(early.Keys[0]);
            Check(early.Result == QteResult.Fail, "Timing: pressing before the zone fails");

            var wrong = new DefensiveQteSession(QteTemplate.Timing, 1, new System.Random(7));
            wrong.Tick(wrong.Duration * (wrong.ZoneStart + 0.05f));
            wrong.Press((wrong.Keys[0] + 1) % 4);
            Check(wrong.Result == QteResult.Fail, "Timing: wrong key fails");

            var late = new DefensiveQteSession(QteTemplate.Timing, 1, new System.Random(7));
            late.Tick(late.Duration + 0.1f);
            Check(late.Result == QteResult.Fail, "Timing: no input until time runs out fails");

            // QTE Sequence
            var sequence = new DefensiveQteSession(QteTemplate.Sequence, 4, new System.Random(3));
            Check(sequence.Keys.Count == 4 && Mathf.Approximately(sequence.Duration, 0.9f + 0.55f * 4), "Sequence: 4 keys in 3.1 s");
            foreach (int key in sequence.Keys.ToList()) { sequence.Tick(0.3f); sequence.Press(key); }
            Check(sequence.Result == QteResult.Success, "Sequence: all keys in order succeeds");

            var badSequence = new DefensiveQteSession(QteTemplate.Sequence, 4, new System.Random(3));
            badSequence.Press(badSequence.Keys[0]);
            badSequence.Press((badSequence.Keys[1] + 2) % 4);
            Check(badSequence.Result == QteResult.Fail && badSequence.Index == 1, "Sequence: a wrong key fails");

            var slowSequence = new DefensiveQteSession(QteTemplate.Sequence, 4, new System.Random(3));
            slowSequence.Press(slowSequence.Keys[0]);
            slowSequence.Tick(slowSequence.Duration);
            Check(slowSequence.Result == QteResult.Fail, "Sequence: time running out fails");

            // Pengurangan damage
            PlayerBattle corin = LanternworksTools.MakeMember(created, "Corin", PartyRole.MaleFriend, 300, 20, 12);
            LanternworksTools.Safe(() => corin.TakeDamage(100, PlayerBattle.QteGuardMultiplier));
            Check(corin.CurrentHP == 250, "QTE success halves the damage (100 -> 50)");
            corin.Defend();
            LanternworksTools.Safe(() => corin.TakeDamage(100, PlayerBattle.QteGuardMultiplier));
            Check(corin.CurrentHP == 210, "Defend + QTE: 0.7 x 0.5 is capped at -60% (100 -> 40)");
            LanternworksTools.Safe(() => corin.TakeDamage(1, PlayerBattle.QteGuardMultiplier));
            Check(corin.CurrentHP == 209, "at least 1 damage per hit");

            // Gossip Notebook
            var managerObject = new GameObject("IntentTest_Manager");
            created.Add(managerObject);
            BattleManager manager = managerObject.AddComponent<BattleManager>();
            LanternworksTools.Invoke(manager, "Awake");
            BattleLantern lantern = manager.Lantern;
            Check(!lantern.RevealIntents, "intents show one action by default");
            lantern.Install(LanternCharmCatalog.Find("GossipNotebook"));
            Check(lantern.RevealIntents, "Gossip Notebook (Kindle) reveals the next two intents");

            // Keroco (anjing liar tutorial) memakai pola Shadow Warden
            EnemyBattle kerocoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Battle/Keroco.prefab").GetComponent<EnemyBattle>();
            Check(kerocoPrefab.role == EnemyRole.ShadowWarden && kerocoPrefab.ExpValue == 90, "Keroco uses the Shadow Warden role (90 EXP)");

            // Dream Dragon: tiga fase (FSM Gambar 3.18)
            EnemyBattle dragon = MakeEnemy(created, "Dream Dragon", EnemyRole.DreamDragon);
            dragon.maxHP = 1200;
            LanternworksTools.Invoke(dragon, "Start");
            Check(dragon.HasPhases && dragon.Phase == 1 && dragon.NextAction().move.skillId == "ResonantEcho", "Dream Dragon starts in phase 1");
            LanternworksTools.Safe(() => dragon.TakeDamage(600));
            EnemyAction enrage = dragon.NextAction();
            Check(enrage.IsPhaseShift && enrage.phase == 2 && enrage.fallingShelves && enrage.Label == "Enrage",
                "HP <= 50%: next intent is Enrage (with Falling Shelves)");
            Check(dragon.NextAction(1).move.skillId == "InvertedChant", "after Enrage the phase 2 pattern starts with Inverted Chant");
            dragon.TakeNextAction();
            string phase2 = string.Join(",", Enumerable.Range(0, 4).Select(_ => dragon.TakeNextAction().move.skillId));
            Check(dragon.Phase == 2 && phase2 == "InvertedChant,RelentlessStrikes,InvertedChant,ResonantEcho",
                "phase 2 uses the QTE attack twice as often (" + phase2 + ")");
            LanternworksTools.Safe(() => dragon.TakeDamage(200));
            EnemyAction frenzy = dragon.NextAction();
            Check(frenzy.IsPhaseShift && frenzy.phase == 3 && !frenzy.fallingShelves && frenzy.Label == "Frenzy",
                "HP <= 35%: Frenzy (shelves only fall once)");
            dragon.TakeNextAction();
            string phase3 = string.Join(",", Enumerable.Range(0, 3).Select(_ => dragon.TakeNextAction().move.skillId));
            Check(dragon.Phase == 3 && phase3 == "RelentlessStrikes,InvertedChant,RelentlessStrikes", "phase 3 pattern (" + phase3 + ")");

            EnemyBattle skipper = MakeEnemy(created, "Dream Dragon", EnemyRole.DreamDragon);
            skipper.maxHP = 1200;
            LanternworksTools.Invoke(skipper, "Start");
            LanternworksTools.Safe(() => skipper.TakeDamage(900));
            EnemyAction jump = skipper.NextAction();
            Check(jump.phase == 3 && jump.fallingShelves, "a big hit from phase 1 goes straight to phase 3, still with Falling Shelves");
            skipper.CancelNextAction();
            Check(skipper.TakeNextAction().IsPhaseShift && skipper.NextAction().cancelled, "Quench cannot stop a phase change; it cancels the next attack");

            PlayerBattle wren = LanternworksTools.MakeMember(created, "Wren", PartyRole.FemaleFriend, 110, 22, 9);
            wren.Defend();
            LanternworksTools.Safe(() => wren.LoseHp(Mathf.CeilToInt(wren.maxHP * BattleManager.FallingShelfPercent / 100f)));
            Check(wren.CurrentHP == 110 - 11, "Falling Shelves: -10% max HP, not reduced by Defend");

            // Falling Shelves (minigame menghindar)
            var shelves = new FallingShelvesSim(1);
            shelves.AddHazard(shelves.Player + new Vector2(0f, 60f), new Vector2(200f, FallingShelvesSim.ShelfHeight), 600f, true);
            int hitsSeen = 0;
            for (int i = 0; i < 30; i++) if (shelves.Step(1f / 60f, Vector2.zero, false)) hitsSeen++;
            Check(hitsSeen == 1 && shelves.Hits == 1 && shelves.Invulnerable > 0f, "a falling shelf hits once, then a short invulnerability");

            var dodge = new FallingShelvesSim(1);
            dodge.AddHazard(dodge.Player + new Vector2(0f, 200f), new Vector2(120f, FallingShelvesSim.ShelfHeight), 600f, true);
            for (int i = 0; i < 30; i++) dodge.Step(1f / 60f, Vector2.right, false);
            Check(dodge.Hits == 0, "moving out of the way dodges the shelf");

            var warned = new FallingShelvesSim(1);
            warned.AddHazard(warned.Player, new Vector2(200f, FallingShelvesSim.ShelfHeight), 600f, true, FallingShelvesSim.ShelfWarning);
            warned.Step(0.1f, Vector2.zero, false);
            Check(warned.Hits == 0, "a shelf still showing its warning does not hurt yet");

            var full = new FallingShelvesSim(3);
            int steps = 0;
            while (!full.Finished && steps++ < 2000) full.Step(1f / 60f, Vector2.zero, false);
            Check(full.Finished && full.Elapsed >= FallingShelvesSim.Duration - 0.001f,
                "the minigame ends when time runs out (" + FallingShelvesSim.Duration + " s)");

            var stopped = new FallingShelvesSim(3);
            stopped.Stop();
            Check(stopped.Finished && !stopped.Step(1f, Vector2.zero, false), "the minigame stops early when the whole party is down");

            report.Insert(0, failures == 0 ? "ALL PASS\n" : failures + " FAILED\n");
        }
        catch (System.Exception exception)
        {
            report.AppendLine("EXCEPTION " + exception);
        }
        finally
        {
            BattleManager.instance = previousInstance;
            foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
            foreach (BattlePopup popup in Object.FindObjectsByType<BattlePopup>(FindObjectsInactive.Include)) Object.DestroyImmediate(popup.gameObject);
        }

        return report.ToString();
    }

    static EnemyBattle MakeEnemy(List<GameObject> created, string name, EnemyRole role, params SkillData[] moves)
    {
        var go = new GameObject("IntentTest_" + name);
        created.Add(go);
        EnemyBattle enemy = go.AddComponent<EnemyBattle>();
        enemy.characterName = name;
        enemy.role = role;
        enemy.moves = new List<SkillData>(moves);
        LanternworksTools.Invoke(enemy, "Start");
        return enemy;
    }

    static SkillData MonsterAttack(string monster) =>
        AssetDatabase.LoadAssetAtPath<SkillData>("Assets/Battle/Monster/skills/" + monster + " Attack.asset");

    // -------------------
    // Pratinjau
    // -------------------
    [MenuItem(Menu + "Capture Intent and QTE Preview")]
    public static void CaptureMenu() => Debug.Log(Capture("Artifacts/Intents"));

    // -------------------
    // Dream Dragon (prefab varian + encounter Far End)
    // -------------------
    [MenuItem(Menu + "Create Dream Dragon (Prefab + Encounter)")]
    public static void BuildDreamDragonMenu() => Debug.Log(BuildDreamDragon());

    // Placeholder visual: Grotesque Monster. Statistik Tabel 3.16, pola dan
    // fase dari SkillDatabase (Role Dream Dragon), level saran 15.
    public static string BuildDreamDragon()
    {
        GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabs + "Grotesque Monster.prefab");
        if (source == null)
        {
            return "Grotesque Monster prefab not found";
        }

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
        GameObject saved;
        try
        {
            instance.name = "Dream Dragon";
            EnemyBattle enemy = instance.GetComponent<EnemyBattle>();
            enemy.characterName = "Dream Dragon";
            enemy.maxHP = 1200;
            enemy.baseAtk = 40;
            enemy.baseDef = 12;
            enemy.speed = 9;
            enemy.role = EnemyRole.DreamDragon;
            enemy.expValue = -1;
            enemy.moves = new List<SkillData>();
            saved = PrefabUtility.SaveAsPrefabAsset(instance, DreamDragonPrefab);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(DreamDragonEncounter);
        bool created = encounter == null;
        if (created) encounter = ScriptableObject.CreateInstance<BattleEncounterData>();

        encounter.encounterName = "Far End - Dream Dragon";
        encounter.enemyPrefabs = new List<GameObject> { saved };
        encounter.recommendedLevel = 15;

        Scene scene = EditorSceneManager.OpenPreviewScene(LanternworksTools.BattleScene);
        try
        {
            BattleSetup setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleSetup>(true)).First();
            BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, encounter.enemyPrefabs);
            encounter.formation = arrangement.positions;
            encounter.formationScale = arrangement.scale;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }

        if (created) AssetDatabase.CreateAsset(encounter, DreamDragonEncounter);
        else EditorUtility.SetDirty(encounter);
        AssetDatabase.SaveAssets();
        return DreamDragonPrefab + " + " + DreamDragonEncounter + " (scale " + encounter.formationScale.ToString("0.00") + ")";
    }

    enum Variant { Timing, Sequence, Boss }

    public static string Capture(string folder)
    {
        Directory.CreateDirectory(folder);
        var log = new StringBuilder();
        log.AppendLine(CaptureVariant(folder, "intent_qte_timing", Variant.Timing));
        log.AppendLine(CaptureVariant(folder, "intent_reveal_qte_sequence", Variant.Sequence));
        if (File.Exists(DreamDragonPrefab))
        {
            log.AppendLine(CaptureVariant(folder, "dream_dragon_falling_shelves", Variant.Boss));
        }

        return log.ToString();
    }

    static string CaptureVariant(string folder, string fileName, Variant variant)
    {
        bool sequence = variant == Variant.Sequence;
        BattleManager previousInstance = BattleManager.instance;
        Scene scene = EditorSceneManager.OpenPreviewScene(LanternworksTools.BattleScene);

        try
        {
            BattleSetup setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleSetup>(true)).First();
            Camera camera = setup.battleCamera;
            camera.scene = scene;
            camera.aspect = LanternworksTools.Width / (float)LanternworksTools.Height;

            var members = new List<PlayerBattle>();
            for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(setup.playerPrefabs[i], scene);
                go.transform.SetPositionAndRotation(setup.playerSpawns[i].position, Quaternion.identity);
                PlayerBattle member = go.GetComponent<PlayerBattle>();
                if (member != null) { LanternworksTools.Invoke(member, "Start"); members.Add(member); }
            }

            string[] lineup = variant == Variant.Boss ? new[] { "Dream Dragon" }
                : sequence ? new[] { "Heavenwing", "Lajackal of the Sorrowful Moon" }
                : new[] { "Lajackal of the Sorrowful Moon", "Emerald Direwolf" };
            var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
            encounter.hideFlags = HideFlags.DontSave;
            encounter.enemyPrefabs = lineup.Select(n => AssetDatabase.LoadAssetAtPath<GameObject>(MonsterPrefabs + n + ".prefab")).Where(p => p != null).ToList();
            BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, encounter.enemyPrefabs);
            encounter.formation = arrangement.positions;
            encounter.formationScale = arrangement.scale * (variant == Variant.Boss ? 1f : 0.7f);

            var enemies = new List<EnemyBattle>();
            for (int i = 0; i < encounter.enemyPrefabs.Count; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(encounter.enemyPrefabs[i], scene);
                go.transform.SetPositionAndRotation(BattleFormation.SpawnPosition(setup, encounter, i), Quaternion.identity);
                BattleFormation.ApplyScale(go, BattleFormation.Scale(encounter));
                EnemyBattle enemy = go.GetComponent<EnemyBattle>();
                LanternworksTools.Invoke(enemy, "Start");
                enemies.Add(enemy);
            }

            // Dream Dragon di HP 45%: intent Enrage, lalu rak runtuh.
            if (variant == Variant.Boss)
            {
                LanternworksTools.Safe(() => enemies[0].TakeDamage(Mathf.CeilToInt(enemies[0].maxHP * 0.55f)));
            }
            // Direwolf satu langkah sebelum Freezing Howl: intent Charging.
            else if (!sequence)
            {
                enemies[1].TakeNextAction();
                enemies[1].TakeNextAction();
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null && root.name.StartsWith("BattleCanvas")) Object.DestroyImmediate(root);
            }

            BattleManager manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleManager>(true)).First();
            LanternworksTools.Invoke(manager, "Awake");
            manager.party.Clear();
            manager.party.AddRange(members);
            manager.enemies.Clear();
            manager.enemies.AddRange(enemies);
            PartyProgress.PrepareBattle(members);
            LanternworksTools.Invoke(manager, "RebuildOrderedParty");

            GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.5f;
            canvas.sortingOrder = 32000;

            var ui = canvasObject.GetComponent<BattleUIController>();
            LanternworksTools.Invoke(ui, "Awake");
            LanternworksTools.Safe(() => LanternworksTools.Invoke(ui, "RefreshPartyHud"));
            LanternworksTools.Safe(() => LanternworksTools.Invoke(ui, "RefreshEnemyHud"));
            ui.commandPanel.SetActive(false);
            ui.turnLabelText.text = "Turn: " + BattleUIController.ShortName(enemies[0].characterName);

            foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
            Canvas.ForceUpdateCanvases();

            var intents = canvasObject.GetComponent<EnemyIntentUI>();
            intents.previewEnemies = enemies;
            intents.previewReveal = variant != Variant.Timing;
            intents.previewCamera = camera;
            intents.Refresh();

            // Panel QTE seperti di game: jurus ber-QTE sudah diambil musuh
            // penyerang, jadi intent-nya sudah maju ke aksi berikutnya.
            EnemyBattle attacker = enemies[0];
            var qte = canvasObject.GetComponent<DefensiveQteUI>();
            if (variant == Variant.Boss)
            {
                ui.turnLabelText.text = "Turn: Dream Dragon";
                intents.Refresh();
                string bossFile = Path.Combine(folder, "dream_dragon_enrage.png");
                LanternworksTools.Render(camera, canvasObject, bossFile);

                // Lalu minigame Falling Shelves di tengah jalan (detik ke-9).
                canvasObject.GetComponent<FallingShelvesUI>().ShowPreview(4, 9f, Vector2.zero);
                string shelvesFile = Path.Combine(folder, fileName + ".png");
                LanternworksTools.Render(camera, canvasObject, shelvesFile);
                return bossFile + ", " + shelvesFile + "  Dream Dragon: " + attacker.NextAction().Label + " > " + attacker.NextAction(1).Label;
            }

            EnemyAction taken = attacker.TakeNextAction();
            while (!taken.HasQte) taken = attacker.TakeNextAction();
            SkillData move = taken.move;
            intents.Refresh();
            if (sequence)
            {
                qte.ShowPreview(move, attacker, 1.2f, 2, 11);
            }
            else
            {
                qte.ShowPreview(move, attacker, DefensiveQteSession.TimingDuration * 0.42f, 0, 5);
            }

            string file = Path.Combine(folder, fileName + ".png");
            LanternworksTools.Render(camera, canvasObject, file);
            return file + "  " + string.Join(" | ", enemies.Select(e => e.characterName + ": " + e.NextAction().Label + " > " + e.NextAction(1).Label));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            BattleManager.instance = previousInstance;
        }
    }
}

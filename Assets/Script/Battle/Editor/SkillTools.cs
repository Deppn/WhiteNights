using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tes skill tambahan proposal (Tabel 3.3-3.6) tanpa Play mode: syarat
/// level/quest, Stoke the Bellows, Temper, Quench, Spark Shower, Analyze,
/// Rekindle, Double Wick, Night Watch, Hold the Line, Watchman's Counter,
/// Last Patrol; plus render panel skill berhalaman.
/// Bridge: test-skills, capture-skills-ui. PlayerPrefs yang disentuh dikembalikan.
/// </summary>
public static class SkillTools
{
    const string Menu = "Tools/Battle/Skills/";
    const string TestQuest = "Q_Test_SkillUnlock";

    static readonly MethodInfo ApplyHit = typeof(PlayerBattle).GetMethod("ApplySkillHit", BindingFlags.Instance | BindingFlags.NonPublic);

    [MenuItem(Menu + "Run Skill Test")]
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

        var backup = new Backup(PartyProgress.SaveKey, Lanternworks.RunKey, QuestKey(SkillDatabase.QuestWellStreet),
            QuestKey(SkillDatabase.QuestOilForCommittee), QuestKey(SkillDatabase.QuestFourYearsLate), QuestKey(TestQuest));
        var created = new List<GameObject>();
        BattleManager previousInstance = BattleManager.instance;

        try
        {
            PartyProgress.ResetForTesting();
            PlayerPrefs.DeleteKey(Lanternworks.RunKey);
            PlayerPrefs.DeleteKey(QuestKey(SkillDatabase.QuestWellStreet));
            PlayerPrefs.DeleteKey(QuestKey(SkillDatabase.QuestOilForCommittee));
            PlayerPrefs.DeleteKey(QuestKey(SkillDatabase.QuestFourYearsLate));
            Lanternworks.ReloadForTesting();

            var managerObject = new GameObject("SkillTest_Manager");
            created.Add(managerObject);
            BattleManager manager = managerObject.AddComponent<BattleManager>();
            LanternworksTools.Invoke(manager, "Awake");
            BattleLantern lantern = manager.Lantern;

            PlayerBattle ivo = LanternworksTools.MakeMember(created, "MC", PartyRole.MC, 100, 20, 8);
            PlayerBattle wren = LanternworksTools.MakeMember(created, "Female Friend", PartyRole.FemaleFriend, 110, 22, 9);
            PlayerBattle corin = LanternworksTools.MakeMember(created, "Male Friend", PartyRole.MaleFriend, 120, 20, 12);
            manager.party.AddRange(new[] { ivo, wren, corin });

            // Syarat level (Tabel 3.6)
            SetLevels(1, 1, 1, manager.party);
            Check(Ids(corin) == "HeavyStrike,DoubleEdge", "Corin Lv 1: Heavy Strike, Double Edge (" + Ids(corin) + ")");
            Check(Ids(wren) == "FrostLance,TwinBolt" && Ids(ivo) == "Heal,TacticalOrder,GuardOrder,EmergencySupport",
                "Wren and Ivo Lv 1: starting skills only");
            SetLevels(3, 5, 5, manager.party);
            Check(Ids(ivo).Contains("Analyze") && Ids(wren).Contains("StokeTheBellows") && Ids(corin).Contains("NightWatch"),
                "Lv 3/5: Analyze (Ivo), Stoke the Bellows (Wren), Night Watch (Corin)");
            SetLevels(9, 9, 9, manager.party);
            Check(Ids(ivo).Contains("Rekindle") && Ids(wren).Contains("Temper") && Ids(corin).Contains("HoldTheLine"),
                "Lv 9: Rekindle, Temper, Hold the Line");
            Check(!Ids(wren).Contains("Quench") && !Ids(corin).Contains("WatchmansCounter"), "Quench and Watchman's Counter still locked at Lv 9");
            SetLevels(14, 14, 14, manager.party);
            Check(Ids(wren).Contains("Quench") && Ids(corin).Contains("WatchmansCounter") && !Ids(corin).Contains("SweepingStaff"),
                "Lv 14: Quench, Watchman's Counter");
            SetLevels(20, 20, 18, manager.party);
            Check(Ids(corin) == "HeavyStrike,DoubleEdge,NightWatch,HoldTheLine,WatchmansCounter,SweepingStaff",
                "Corin Lv 18: Sweeping Staff (" + Ids(corin) + ")");

            var questSkill = ScriptableObject.CreateInstance<SkillData>();
            questSkill.requiredQuestId = TestQuest;
            Check(!questSkill.IsUnlocked(), "quest skill locked before the quest is completed");
            PlayerPrefs.SetInt(QuestKey(TestQuest), (int)TownQuestState.Completed);
            Check(questSkill.IsUnlocked(), "quest skill unlocked after the quest is completed");
            Object.DestroyImmediate(questSkill);

            PlayerPrefs.SetInt(QuestKey(SkillDatabase.QuestFourYearsLate), (int)TownQuestState.Completed);
            Check(Ids(corin).EndsWith("SweepingStaff,LastPatrol"), "Four Years Late unlocks Last Patrol");

            // Stoke the Bellows
            SetLevels(20, 20, 20, manager.party);
            lantern.BeginBattle(manager);
            SkillData bellows = Skill(wren, "StokeTheBellows");
            int glow = lantern.GlowHalves;
            int hp = wren.CurrentHP;
            Hit(wren, bellows, manager);
            wren.NotifySkillUsed(bellows);
            Check(wren.CurrentHP == hp - Mathf.CeilToInt(wren.maxHP * 0.1f) && lantern.GlowHalves == glow + 2,
                "Stoke the Bellows: Wren -10% max HP, party +1 Glow");
            Check(!wren.IsSkillAvailable(bellows), "Stoke the Bellows: once per turn");
            wren.OnTurnStart();
            Check(wren.IsSkillAvailable(bellows), "Stoke the Bellows is available again next turn");
            wren.ApplyProgress(20, wren.maxHP, wren.baseAtk, wren.baseDef, Mathf.CeilToInt(wren.maxHP * 0.1f));
            Check(!wren.IsSkillAvailable(bellows), "Stoke the Bellows cannot knock Wren out");
            wren.ApplyProgress(20, wren.maxHP, wren.baseAtk, wren.baseDef, wren.maxHP);

            // Temper
            EnemyBattle dummyA = MakeEnemy(created, "Shadow Warden", 0);
            EnemyBattle dummyB = MakeEnemy(created, "Shadow Warden", 0);
            SkillData frost = Skill(wren, "FrostLance");
            Hit(wren, frost, manager, null, new List<EnemyBattle> { dummyA }, 1f);
            Hit(wren, frost, manager, null, new List<EnemyBattle> { dummyB }, 1.6f);
            int plain = dummyA.maxHP - dummyA.CurrentHP, tempered = dummyB.maxHP - dummyB.CurrentHP;
            Check(tempered == Mathf.RoundToInt(plain * 1.6f), "Temper: +60% damage (" + plain + " -> " + tempered + ")");
            Hit(wren, Skill(wren, "Temper"), manager);
            Check(wren.IsTempered, "Temper readies Wren's next skill");
            LanternworksTools.Safe(() => wren.UseSkill(Skill(wren, "Firebolt"), manager.party, new List<EnemyBattle> { dummyA }));
            Check(wren.IsTempered, "the basic Attack does not use up Temper");
            LanternworksTools.Safe(() => wren.UseSkill(frost, manager.party, new List<EnemyBattle> { dummyA }));
            Check(!wren.IsTempered, "the next damaging skill uses up Temper");

            // Quench
            EnemyBattle warden = MakeEnemy(created, "Shadow Warden", 5);
            Hit(wren, Skill(wren, "Quench"), manager, null, new List<EnemyBattle> { warden });
            Check(warden.NextAction().cancelled && warden.NextAction().Label == "Quenched", "Quench: the enemy's next action shows Quenched");
            EnemyAction cancelled = warden.TakeNextAction();
            Check(cancelled.cancelled && warden.NextAction().move.skillId == "HeavySlam", "the cancelled action is skipped (next: Heavy Slam)");

            EnemyBattle drake = MakeEnemy(created, "Tyrannodrake", 5);
            drake.TakeNextAction();
            drake.CancelNextAction();
            drake.TakeNextAction();
            Check(drake.NextAction().charge, "a cancelled Charging action has to be repeated");

            // Spark Shower
            EnemyBattle sparkA = MakeEnemy(created, "Shadow Warden", 0), sparkB = MakeEnemy(created, "Shadow Warden", 0);
            SkillData spark = Skill(wren, "SparkShower");
            var both = new List<EnemyBattle> { sparkA, sparkB };
            for (int i = 0; i < 3; i++) Hit(wren, spark, manager, null, both, 1f, i, true);
            int perHit = Mathf.RoundToInt(wren.baseAtk * 3f);
            int lost = sparkA.maxHP - sparkA.CurrentHP + sparkB.maxHP - sparkB.CurrentHP;
            Check(lost == perHit * 3, "Spark Shower: 3 hits of 3.0x ATK spread over random enemies");

            // Analyze
            EnemyBattle analyzed = MakeEnemy(created, "Monarch", 5);
            Hit(ivo, Skill(ivo, "Analyze"), manager, null, new List<EnemyBattle> { analyzed });
            Check(analyzed.IntentsRevealed, "Analyze reveals that enemy's next two intents");

            // Rekindle
            SkillData rekindle = Skill(ivo, "Rekindle");
            Check(!lantern.IsSkillUsable(ivo, rekindle), "Rekindle needs a fallen ally");
            corin.ApplyProgress(20, corin.maxHP, corin.baseAtk, corin.baseDef, 0);
            Check(lantern.IsSkillUsable(ivo, rekindle), "Rekindle is usable when Corin is down");
            Hit(ivo, rekindle, manager, new List<PlayerBattle> { corin, wren, ivo });
            Check(!corin.IsDead && corin.CurrentHP == Mathf.RoundToInt(corin.maxHP * 0.3f), "Rekindle revives Corin with 30% HP");

            // Double Wick
            PlayerPrefs.SetInt(QuestKey(SkillDatabase.QuestOilForCommittee), (int)TownQuestState.Completed);
            SkillData doubleWick = Skill(ivo, "DoubleWick");
            Check(doubleWick != null && !lantern.IsSkillUsable(ivo, doubleWick), "Double Wick needs a frame with a charm");
            lantern.Install(LanternCharmCatalog.Find("FestivalFlag"));
            Check(lantern.IsSkillUsable(ivo, doubleWick), "Double Wick is usable with Festival Flag installed");
            glow = lantern.GlowHalves;
            LanternworksTools.Drain(lantern.DoubleWickRoutine());
            Check(lantern.GlowHalves == Mathf.Min(lantern.CapacityHalves, glow + 4), "Double Wick brightens the Base Frame (Flag 1/2 + slot 1/2 + Flare 1)");

            // Night Watch
            Hit(corin, Skill(corin, "NightWatch"), manager);
            MethodInfo victims = typeof(BattleManager).GetMethod("BuildEnemyVictimList", BindingFlags.Instance | BindingFlags.NonPublic);
            bool alwaysCorin = Enumerable.Range(0, 8).All(_ => ((List<PlayerBattle>)victims.Invoke(manager, null))[0] == corin);
            Check(corin.IsNightWatching && alwaysCorin && Mathf.Approximately(corin.DamageTakenMultiplier, 0.8f),
                "Night Watch: single-target attacks go to Corin, who takes -20%");

            // Hold the Line (+ Guard Order)
            wren.ApplyProgress(20, wren.maxHP, wren.baseAtk, wren.baseDef, wren.maxHP / 3);
            wren.ApplyDamageReduction(25f, 2);
            Hit(corin, Skill(corin, "HoldTheLine"), manager, manager.party);
            Check(Mathf.Approximately(wren.DamageTakenMultiplier, 0.525f) && Mathf.Approximately(ivo.DamageTakenMultiplier, 1f),
                "Hold the Line protects the lowest-HP ally (stacks with Guard Order: -47.5%)");
            Check(Mathf.Approximately(corin.DamageTakenMultiplier, 0.8f * 0.7f), "Hold the Line also protects Corin (with Night Watch: -44%)");
            corin.OnTurnStart();
            Check(Mathf.Approximately(wren.DamageTakenMultiplier, 0.75f) && !corin.IsNightWatching,
                "Corin's next turn ends Hold the Line and Night Watch (Guard Order stays)");

            // Watchman's Counter
            Hit(corin, Skill(corin, "WatchmansCounter"), manager);
            corin.NotifyAttackedBy(warden);
            Check(corin.TakeCounterTarget() == warden && corin.TakeCounterTarget() == null && !corin.HasCounterReady,
                "Watchman's Counter strikes back once at the attacker");

            // Last Patrol
            Hit(corin, Skill(corin, "LastPatrol"), manager);
            LanternworksTools.Safe(() => corin.TakeDamage(9999));
            Check(!corin.IsDead && corin.CurrentHP == 1, "Last Patrol: HP stays at 1");
            corin.OnTurnStart();
            LanternworksTools.Safe(() => corin.TakeDamage(9999));
            Check(corin.IsDead, "Last Patrol ends at Corin's next turn");

            report.Insert(0, failures == 0 ? "ALL PASS\n" : failures + " FAILED\n");
        }
        catch (System.Exception exception)
        {
            report.AppendLine("EXCEPTION " + exception);
        }
        finally
        {
            backup.Restore();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
            foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
            foreach (BattlePopup popup in Object.FindObjectsByType<BattlePopup>(FindObjectsInactive.Include)) Object.DestroyImmediate(popup.gameObject);
        }

        return report.ToString();
    }

    static string QuestKey(string questId) => "TownQuest_State_" + questId;

    static void SetLevels(int ivo, int wren, int corin, List<PlayerBattle> party)
    {
        PartyProgress.DebugSetExp(PartyMemberId.Ivo, PartyProgress.ExpForLevel(PartyMemberId.Ivo, ivo));
        PartyProgress.DebugSetExp(PartyMemberId.Wren, PartyProgress.ExpForLevel(PartyMemberId.Wren, wren));
        PartyProgress.DebugSetExp(PartyMemberId.Corin, PartyProgress.ExpForLevel(PartyMemberId.Corin, corin));
        foreach (PlayerBattle member in party) PartyProgress.ApplyTo(member);
    }

    static string Ids(PlayerBattle member) =>
        string.Join(",", member.GetUnlockedSkills().Where(s => !s.isBasicAttack).Select(s => s.skillId));

    static SkillData Skill(PlayerBattle member, string id) => member.skills.FirstOrDefault(s => s.skillId == id);

    static void Hit(PlayerBattle actor, SkillData skill, BattleManager manager, List<PlayerBattle> allies = null,
        List<EnemyBattle> enemies = null, float bonus = 1f, int hit = 0, bool random = false)
    {
        enemies ??= new List<EnemyBattle>();
        List<EnemyBattle> damageTargets = random
            ? new List<EnemyBattle> { enemies.Where(e => !e.IsDead).ElementAt(hit % enemies.Count) }
            : enemies.Take(1).ToList();
        LanternworksTools.Safe(() => ApplyHit.Invoke(actor, new object[] { skill, hit, allies ?? manager.party, enemies, damageTargets, bonus }));
    }

    static EnemyBattle MakeEnemy(List<GameObject> created, string name, int def)
    {
        var go = new GameObject("SkillTest_" + name);
        created.Add(go);
        EnemyBattle enemy = go.AddComponent<EnemyBattle>();
        enemy.characterName = name;
        enemy.maxHP = 5000;
        enemy.baseDef = def;
        LanternworksTools.Invoke(enemy, "Start");
        return enemy;
    }

    // Menyimpan kunci PlayerPrefs (string atau int) lalu mengembalikannya.
    sealed class Backup
    {
        readonly List<(string key, bool had, string text, int number)> entries = new List<(string, bool, string, int)>();

        public Backup(params string[] keys)
        {
            foreach (string key in keys)
            {
                entries.Add((key, PlayerPrefs.HasKey(key), PlayerPrefs.GetString(key, string.Empty), PlayerPrefs.GetInt(key, int.MinValue)));
            }
        }

        public void Restore()
        {
            foreach ((string key, bool had, string text, int number) in entries)
            {
                if (!had) PlayerPrefs.DeleteKey(key);
                else if (number != int.MinValue) PlayerPrefs.SetInt(key, number);
                else PlayerPrefs.SetString(key, text);
            }

            PlayerPrefs.Save();
        }
    }

    // -------------------
    // Pratinjau panel skill
    // -------------------
    [MenuItem(Menu + "Capture Skill Panel Preview")]
    public static void CaptureMenu() => Debug.Log(Capture("Artifacts/Skills"));

    public static string Capture(string folder)
    {
        Directory.CreateDirectory(folder);
        var backup = new Backup(PartyProgress.SaveKey, Lanternworks.RunKey, QuestKey(SkillDatabase.QuestFourYearsLate));
        BattleManager previousInstance = BattleManager.instance;
        var log = new StringBuilder();

        try
        {
            PartyProgress.ResetForTesting();
            PartyProgress.DebugSetExp(PartyMemberId.Corin, PartyProgress.ExpForLevel(PartyMemberId.Corin, 18));
            PlayerPrefs.SetInt(QuestKey(SkillDatabase.QuestFourYearsLate), (int)TownQuestState.Completed);

            foreach (int page in new[] { 0, 1 })
            {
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

                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        if (root.GetComponent<Canvas>() != null && root.name.StartsWith("BattleCanvas")) Object.DestroyImmediate(root);
                    }

                    BattleManager manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleManager>(true)).First();
                    LanternworksTools.Invoke(manager, "Awake");
                    manager.party.Clear();
                    manager.party.AddRange(members);
                    PartyProgress.PrepareBattle(members);
                    LanternworksTools.Invoke(manager, "RebuildOrderedParty");
                    manager.Lantern.BeginBattle(manager);
                    manager.Lantern.Gain(6);

                    GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
                    var canvas = canvasObject.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + 0.5f;
                    canvas.sortingOrder = 32000;

                    var ui = canvasObject.GetComponent<BattleUIController>();
                    LanternworksTools.Invoke(ui, "Awake");
                    LanternworksTools.Safe(() => LanternworksTools.Invoke(ui, "RefreshPartyHud"));
                    PlayerBattle corin = members.First(m => m.role == PartyRole.MaleFriend);
                    canvasObject.GetComponent<BattleLanternUI>().previewActor = corin;

                    typeof(BattleUIController).GetField("skillPage", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(ui, page);
                    typeof(BattleUIController).GetMethod("RefreshSkillButtons", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(ui, new object[] { corin });
                    ui.commandPanel.SetActive(false);
                    ui.skillPanel.SetActive(true);
                    ui.turnLabelText.text = "Turn: " + corin.characterName;
                    canvasObject.GetComponent<BattleLanternUI>().Refresh();

                    foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
                    Canvas.ForceUpdateCanvases();
                    canvasObject.GetComponent<BattleLanternUI>().PositionGlowMeter();

                    string file = Path.Combine(folder, $"corin_skills_page{page + 1}.png");
                    LanternworksTools.Render(camera, canvasObject, file);
                    log.AppendLine(file + "  " + string.Join(", ", ui.skillButtons.Where(b => b.button.gameObject.activeSelf).Select(b => b.label.text)));
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }
        finally
        {
            backup.Restore();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
        }

        return log.ToString();
    }
}

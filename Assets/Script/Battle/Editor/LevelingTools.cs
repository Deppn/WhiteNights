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
/// Tes level/EXP/Glow Share/HP tetap tanpa Play mode, render panel EXP, dan
/// menu debug progres party. Bridge: test-leveling, capture-leveling-ui.
/// PlayerPrefs yang disentuh tes (progres party, run Lanternworks) dikembalikan.
/// </summary>
public static class LevelingTools
{
    const string Menu = "Tools/Battle/Leveling/";

    // -------------------
    // Menu debug
    // -------------------
    [MenuItem(Menu + "Show Party Progress")]
    public static void ShowProgress() => Debug.Log("[PartyProgress]\n" + PartyProgress.Describe());

    [MenuItem(Menu + "Give 100 EXP to Each")]
    public static void GiveExp()
    {
        for (int i = 0; i < PartyProgress.MemberCount; i++)
        {
            PartyProgress.GiveExp((PartyMemberId)i, 100);
        }

        ShowProgress();
    }

    [MenuItem(Menu + "Rest (Full HP)")]
    public static void Rest()
    {
        PartyProgress.RestAll();
        ShowProgress();
    }

    [MenuItem(Menu + "Reset Party Progress")]
    public static void ResetProgress()
    {
        PartyProgress.ResetForTesting();
        ShowProgress();
    }

    // -------------------
    // Tes logika
    // -------------------
    [MenuItem(Menu + "Run Leveling Test")]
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

        var backup = new PrefsBackup(PartyProgress.SaveKey, Lanternworks.RunKey);
        var created = new List<GameObject>();
        BattleManager previousInstance = BattleManager.instance;
        BattleEncounterData previousEncounter = BattleState.activeEncounter;
        var ivoId = PartyMemberId.Ivo;
        var wrenId = PartyMemberId.Wren;
        var corinId = PartyMemberId.Corin;

        try
        {
            PartyProgress.ResetForTesting();
            PlayerPrefs.DeleteKey(Lanternworks.RunKey);
            Lanternworks.ReloadForTesting();

            // Tabel 3.7 dan 3.8-3.10
            Check(PartyProgress.LevelForExp(corinId, 21) == 1 && PartyProgress.LevelForExp(corinId, 22) == 2, "Corin reaches Lv 2 at 22 EXP");
            Check(PartyProgress.LevelForExp(wrenId, 37) == 1 && PartyProgress.LevelForExp(wrenId, 38) == 2, "Wren reaches Lv 2 at 38 EXP");
            Check(PartyProgress.LevelForExp(ivoId, 1619) == 19 && PartyProgress.LevelForExp(ivoId, 1620) == 20, "Ivo reaches Lv 20 at 1620 EXP");
            Check(PartyProgress.LevelForExp(ivoId, 5000) == 20, "level is capped at 20");
            Check(SameStats(PartyProgress.StatsAt(ivoId, 1), 100, 20, 8) && SameStats(PartyProgress.StatsAt(ivoId, 13), 168, 31, 14) &&
                  SameStats(PartyProgress.StatsAt(ivoId, 20), 208, 38, 17), "Ivo stats match Tabel 3.8 (Lv 1, 13, 20)");
            Check(SameStats(PartyProgress.StatsAt(wrenId, 10), 170, 35, 13) && SameStats(PartyProgress.StatsAt(wrenId, 20), 236, 49, 18),
                "Wren stats match Tabel 3.9 (Lv 10, 20)");
            Check(SameStats(PartyProgress.StatsAt(corinId, 8), 173, 27, 19) && SameStats(PartyProgress.StatsAt(corinId, 20), 264, 38, 30),
                "Corin stats match Tabel 3.10 (Lv 8, 20)");

            // Pengurangan EXP di atas level saran
            Check(Mathf.Approximately(PartyProgress.Dampening(11, 7), 0.6f) && Mathf.Approximately(PartyProgress.Dampening(8, 7), 0.9f),
                "over-level: -10% per level (Corin Lv 11 in a Lv 7 area gets 60%)");
            Check(Mathf.Approximately(PartyProgress.Dampening(6, 7), 1f) && Mathf.Approximately(PartyProgress.Dampening(20, 1), 0.4f),
                "no penalty at or below the area level, floor 40%");

            // Glow Share: contoh proposal (pool 300, Wren memakai 4 dari 8 Glow)
            BattleExpResult share = PartyProgress.ComputeBattle(300, Inputs((ivoId, true, 4), (wrenId, true, 8), (corinId, true, 4)), 1);
            Check(Gained(share, wrenId) == 135 && Gained(share, ivoId) == 83 && Gained(share, corinId) == 83,
                "Glow Share: Wren 30 + 105 = 135, Ivo/Corin 30 + 52.5 = 83");

            BattleExpResult fallen = PartyProgress.ComputeBattle(300, Inputs((ivoId, true, 4), (wrenId, true, 8), (corinId, false, 4)), 1);
            Check(Gained(fallen, corinId) == 53 && Gained(fallen, ivoId) == 98 && Gained(fallen, wrenId) == 150,
                "fallen Corin keeps only the Glow part (53); even share split by the two standing");

            BattleExpResult noGlow = PartyProgress.ComputeBattle(90, Inputs((ivoId, true, 0), (wrenId, true, 0), (corinId, true, 0)), 1);
            Check(noGlow.awards.All(a => a.gained == 30), "no Glow spent: the whole pool is split evenly");

            PartyProgress.DebugSetExp(corinId, PartyProgress.ExpForLevel(corinId, 11));
            BattleExpResult damped = PartyProgress.ComputeBattle(300, Inputs((ivoId, true, 0), (wrenId, true, 0), (corinId, true, 16)), 7);
            Check(Gained(damped, corinId) == 144, "Corin Lv 11 in a Lv 7 area: (30 + 210) x 60% = 144");
            PartyProgress.ResetForTesting();

            BattleExpResult tutorial = PartyProgress.AwardBattle(180, Inputs((ivoId, true, 2), (wrenId, true, 2), (corinId, true, 2)), 1);
            Check(PartyProgress.Exp(ivoId) == 60 && PartyProgress.Level(ivoId) == 3 && PartyProgress.Level(wrenId) == 2 && PartyProgress.Level(corinId) == 3,
                "tutorial pool 180 split evenly: 60 EXP -> Ivo Lv 3, Wren Lv 2, Corin Lv 3");
            Check(tutorial.awards.First(a => a.member == wrenId).LeveledUp, "award reports the level up");

            // HP tetap; naik level hanya menaikkan HP maksimum
            PartyProgress.ResetForTesting();
            PartyProgress.SetHp(ivoId, 35);
            PartyProgress.GiveExp(ivoId, 29);
            Check(PartyProgress.Level(ivoId) == 2 && PartyProgress.CurrentHp(ivoId) == 35 && PartyProgress.Stats(ivoId).maxHp == 106,
                "Ivo 35/100 levels up to 35/106");
            PartyProgress.SetHp(wrenId, 0);
            PartyProgress.GiveExp(wrenId, 38);
            Check(PartyProgress.CurrentHp(wrenId) == 0, "a fallen character stays at 0 HP after a level up");
            Check(PartyProgress.IsHurt, "party is hurt");
            PartyProgress.RestAll();
            Check(!PartyProgress.IsHurt && PartyProgress.CurrentHp(ivoId) == 106 && PartyProgress.CurrentHp(wrenId) == 117, "Rest restores full HP");

            // EXP quest
            PartyProgress.ResetForTesting();
            PartyProgress.GiveQuestExp("Corin", 30);
            PartyProgress.GiveQuestExp("All", 20);
            Check(PartyProgress.Exp(corinId) == 50 && PartyProgress.Exp(ivoId) == 20 && PartyProgress.Exp(wrenId) == 20,
                "quest EXP goes to one character, or All");

            // Menerapkan progres ke PlayerBattle
            PartyProgress.DebugSetExp(wrenId, PartyProgress.ExpForLevel(wrenId, 10));
            PartyProgress.SetHp(wrenId, 50);
            PlayerBattle wren = LanternworksTools.MakeMember(created, "Female Friend", PartyRole.FemaleFriend, 100, 20, 10);
            PartyProgress.ApplyTo(wren);
            LanternworksTools.Invoke(wren, "Start");
            Check(wren.characterName == "Wren" && wren.Level == 10 && wren.maxHP == 170 && wren.baseAtk == 35 && wren.baseDef == 13,
                "Wren Lv 10 in battle: name, HP 170, ATK 35, DEF 13");
            Check(wren.CurrentHP == 50 && !wren.IsDead, "saved HP 50 is kept (Start does not refill it)");

            PartyProgress.SetHp(corinId, 0);
            PlayerBattle corin = LanternworksTools.MakeMember(created, "Male Friend", PartyRole.MaleFriend, 100, 20, 10);
            PartyProgress.ApplyTo(corin);
            Check(corin.IsDead && corin.CurrentHP == 0, "Corin with 0 saved HP starts the battle fallen");

            PartyProgress.SetHp(ivoId, 0);
            PartyProgress.SetHp(wrenId, 0);
            PlayerBattle ivo = LanternworksTools.MakeMember(created, "MC", PartyRole.MC, 100, 20, 10);
            PartyProgress.PrepareBattle(new List<PlayerBattle> { ivo, wren, corin });
            Check(!ivo.IsDead && !wren.IsDead && !corin.IsDead, "whole party at 0 HP: restored instead of an instant Game Over");

            // Nilai EXP musuh
            Check(EnemyBattle.DefaultExp("Enemy", EnemyRole.ThreeFacedShadow) == 90 && EnemyBattle.DefaultExp("Tyrannodrake", EnemyRole.Custom) == 210 &&
                  EnemyBattle.DefaultExp("Emerald Direwolf", EnemyRole.Custom) == 120, "enemy EXP: Keroco 90, Tyrannodrake 210, Direwolf 120");
            var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
            encounter.hideFlags = HideFlags.DontSave;
            encounter.recommendedLevel = 9;
            Check(PartyProgress.RecommendedLevel(encounter) == 9, "encounter can override the area level");

            // Milestone Ivo
            PartyProgress.ResetForTesting();
            var managerObject = new GameObject("LevelTest_Manager");
            created.Add(managerObject);
            BattleManager manager = managerObject.AddComponent<BattleManager>();
            LanternworksTools.Invoke(manager, "Awake");
            BattleLantern lantern = manager.Lantern;
            manager.party.AddRange(new[] { ivo, wren, corin });

            PartyProgress.DebugSetExp(ivoId, PartyProgress.ExpForLevel(ivoId, 6));
            Check(Lanternworks.SlotCount(LanternFrame.Base) == 3, "Ivo Lv 6: Base Frame 3 slots");
            PartyProgress.DebugSetExp(ivoId, PartyProgress.ExpForLevel(ivoId, 7));
            Check(Lanternworks.SlotCount(LanternFrame.Base) == 4, "Ivo Lv 7: Base Frame 4 slots");
            PartyProgress.DebugSetExp(ivoId, PartyProgress.ExpForLevel(ivoId, 12));
            lantern.BeginBattle(manager);
            Check(lantern.CapacityHalves == 14 && lantern.BrightenCost == 2, "Ivo Lv 12: Glow capacity 7");
            PartyProgress.DebugSetExp(ivoId, PartyProgress.ExpForLevel(ivoId, 16));
            lantern.BeginBattle(manager);
            Check(lantern.BrightenCost == 1, "Ivo Lv 16: Brighten costs 1/2 Glow");
            PartyProgress.DebugSetExp(ivoId, PartyProgress.ExpForLevel(ivoId, 20));
            lantern.BeginBattle(manager);
            Check(lantern.CapacityHalves == 16 && lantern.GlowHalves == 2, "Ivo Lv 20: capacity 8 and +1 Glow at battle start");

            // Glow per karakter dan EXP kemenangan lewat BattleManager
            PartyProgress.ResetForTesting();
            PartyProgress.RestAll();
            foreach (PlayerBattle member in manager.party) PartyProgress.ApplyTo(member);
            lantern.BeginBattle(manager);
            lantern.Gain(12);
            lantern.Spend(8, wren);
            lantern.Spend(2, ivo);
            lantern.Spend(10, corin);
            Check(lantern.SpentBy(wren) == 8 && lantern.SpentBy(ivo) == 2 && lantern.SpentBy(corin) == 2,
                "Glow is counted per payer (only what was actually paid)");

            foreach ((string name, int exp) in new[] { ("Shadow Warden", -1), ("Tyrannodrake", -1), ("Custom", 90) })
            {
                var enemyObject = new GameObject("LevelTest_" + name);
                created.Add(enemyObject);
                EnemyBattle enemy = enemyObject.AddComponent<EnemyBattle>();
                enemy.characterName = name;
                enemy.expValue = exp;
                manager.enemies.Add(enemy);
            }

            encounter.recommendedLevel = 1;
            BattleState.activeEncounter = encounter;
            wren.ApplyProgress(1, 110, 22, 9, 64);
            MethodInfo award = typeof(BattleManager).GetMethod("AwardVictoryExp", BindingFlags.Instance | BindingFlags.NonPublic);
            var victory = (BattleExpResult)award.Invoke(manager, null);
            Check(victory.pool == 390, "victory pool = sum of enemy EXP (90 + 210 + 90)");
            Check(Gained(victory, wrenId) == 39 + 182 && wren.Level == 5 && wren.maxHP == 137 && wren.CurrentHP == 64,
                "Wren (8 of 12 Glow) gets 39 + 182 EXP, reaches Lv 5: HP 64/137");
            Check(PartyProgress.CurrentHp(wrenId) == 64, "HP after victory is saved for the next battle");

            // Simpanan Lanternworks dibaca ulang setelah dihapus dari luar (New Game)
            Lanternworks.Run.satchel.Add("FestivalFlag");
            Lanternworks.Save();
            PlayerPrefs.DeleteKey(Lanternworks.RunKey);
            Check(Lanternworks.Run.satchel.Count == 0, "Lanternworks run resets after PlayerPrefs are cleared");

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
            BattleState.activeEncounter = previousEncounter;
            foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
            foreach (BattlePopup popup in Object.FindObjectsByType<BattlePopup>(FindObjectsInactive.Include)) Object.DestroyImmediate(popup.gameObject);
        }

        return report.ToString();
    }

    static bool SameStats(MemberStats stats, int hp, int atk, int def) =>
        stats.maxHp == hp && stats.atk == atk && stats.def == def;

    static List<ExpShareInput> Inputs(params (PartyMemberId member, bool standing, int glowHalves)[] entries) =>
        entries.Select(e => new ExpShareInput { member = e.member, standing = e.standing, glowSpentHalves = e.glowHalves }).ToList();

    static int Gained(BattleExpResult result, PartyMemberId member) =>
        result.awards.First(a => a.member == member).gained;

    // Menyimpan beberapa kunci PlayerPrefs string dan mengembalikannya.
    sealed class PrefsBackup
    {
        readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public PrefsBackup(params string[] keys)
        {
            foreach (string key in keys)
            {
                values[key] = PlayerPrefs.HasKey(key) ? PlayerPrefs.GetString(key, string.Empty) : null;
            }
        }

        public void Restore()
        {
            foreach (KeyValuePair<string, string> pair in values)
            {
                if (pair.Value == null) PlayerPrefs.DeleteKey(pair.Key);
                else PlayerPrefs.SetString(pair.Key, pair.Value);
            }

            PlayerPrefs.Save();
        }
    }

    // -------------------
    // Pratinjau panel EXP
    // -------------------
    [MenuItem(Menu + "Capture Results Preview")]
    public static void CaptureMenu() => Debug.Log(CaptureResults("Artifacts/Leveling"));

    public static string CaptureResults(string folder)
    {
        Directory.CreateDirectory(folder);
        var backup = new PrefsBackup(PartyProgress.SaveKey, Lanternworks.RunKey);
        BattleManager previousInstance = BattleManager.instance;
        Scene scene = EditorSceneManager.OpenPreviewScene(LanternworksTools.BattleScene);

        try
        {
            // Malam ke-3 (area Lv 6): Corin sudah di atas level saran.
            PartyProgress.ResetForTesting();
            PartyProgress.DebugSetExp(PartyMemberId.Ivo, 230);
            PartyProgress.DebugSetExp(PartyMemberId.Wren, 160);
            PartyProgress.DebugSetExp(PartyMemberId.Corin, 300);
            PartyProgress.SetHp(PartyMemberId.Ivo, 88);
            PartyProgress.SetHp(PartyMemberId.Wren, 71);
            PartyProgress.SetHp(PartyMemberId.Corin, 0);

            BattleSetup setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleSetup>(true)).First();
            Camera camera = setup.battleCamera;
            camera.scene = scene;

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

            // Seperti saat menang: EXP disimpan, lalu HUD memakai level baru.
            BattleExpResult result = PartyProgress.AwardBattle(300, Inputs(
                (PartyMemberId.Ivo, true, 4), (PartyMemberId.Wren, true, 9), (PartyMemberId.Corin, false, 3)), 6);
            foreach (PlayerBattle member in members) PartyProgress.ApplyTo(member);

            GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.5f;
            canvas.sortingOrder = 32000;
            camera.aspect = LanternworksTools.Width / (float)LanternworksTools.Height;

            var ui = canvasObject.GetComponent<BattleUIController>();
            LanternworksTools.Invoke(ui, "Awake");
            LanternworksTools.Safe(() => LanternworksTools.Invoke(ui, "RefreshPartyHud"));
            ui.commandPanel.SetActive(false);
            ui.turnLabelText.text = "Victory!";
            ui.victoryPanel.SetActive(true);
            canvasObject.GetComponent<BattleResultsUI>().ShowFinished(result, LanternCharmCatalog.Find("OilFlask"));

            foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
            Canvas.ForceUpdateCanvases();

            string file = Path.Combine(folder, "results.png");
            LanternworksTools.Render(camera, canvasObject, file);
            return file + "\n" + string.Join("\n", result.awards.Select(a =>
                $"{a.name}: +{a.gained} (even {a.evenPart:0.#}, glow {a.glowPart:0.#}, x{a.dampening:0.##}) Lv {a.oldLevel}->{a.newLevel}"));
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            backup.Restore();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
        }
    }
}

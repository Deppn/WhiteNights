using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tes logika Glow/Lanternworks tanpa Play mode, dan render pratinjau UI-nya.
/// Bridge: test-lanternworks, capture-lanternworks-ui.
/// PlayerPrefs yang disentuh tes (run malam ini + debug) dikembalikan lagi.
/// </summary>
public static class LanternworksTools
{
    internal const string BattleScene = "Assets/Scenes/Battle.unity";
    internal const int Width = 1920, Height = 1080;

    // -------------------
    // Tes logika
    // -------------------
    // Untuk mencoba Lantern Satchel/Install tanpa menyelesaikan side quest.
    [MenuItem("Tools/Battle/Lanternworks/Debug: Own All Charms")]
    public static void ToggleOwnAllCharms()
    {
        Lanternworks.DebugOwnAllCharms = !Lanternworks.DebugOwnAllCharms;
        Debug.Log("[Lanternworks] Own all charms: " + (Lanternworks.DebugOwnAllCharms ? "ON" : "OFF"));
    }

    [MenuItem("Tools/Battle/Lanternworks/Debug: Own All Charms", true)]
    public static bool ToggleOwnAllCharmsValidate()
    {
        Menu.SetChecked("Tools/Battle/Lanternworks/Debug: Own All Charms", Lanternworks.DebugOwnAllCharms);
        return true;
    }

    [MenuItem("Tools/Battle/Lanternworks/Run Logic Test")]
    public static void RunLogicTestMenu() => Debug.Log(RunLogicTest());

    public static string RunLogicTest()
    {
        var report = new StringBuilder();
        int failures = 0;

        void Check(bool ok, string what)
        {
            report.AppendLine((ok ? "PASS " : "FAIL ") + what);
            if (!ok) failures++;
        }

        string runKey = Lanternworks.RunKey;
        bool hadRun = PlayerPrefs.HasKey(runKey);
        string oldRun = PlayerPrefs.GetString(runKey, string.Empty);
        int oldDebug = PlayerPrefs.GetInt(Lanternworks.DebugKey, 0);
        bool hadParty = PlayerPrefs.HasKey(PartyProgress.SaveKey);
        string oldParty = PlayerPrefs.GetString(PartyProgress.SaveKey, string.Empty);
        var created = new List<GameObject>();
        BattleManager previousInstance = BattleManager.instance;

        try
        {
            // Level Ivo mengubah slot dan kapasitas; tes ini memakai level 1.
            PartyProgress.ResetForTesting();
            PlayerPrefs.DeleteKey(runKey);
            Lanternworks.ReloadForTesting();
            Lanternworks.DebugOwnAllCharms = true;

            Check(Lanternworks.OwnedCharms().Count == 14, "debug: all 14 charms owned");

            // Satchel yang terisi otomatis saat belum punya charm (battle
            // tutorial) diisi lagi begitu charm dimiliki.
            Lanternworks.Run.satchelChosen = true;
            Lanternworks.Save();
            Lanternworks.EnsureSatchel();
            Check(Lanternworks.Run.satchel.Count == 3, "an empty auto-packed satchel is refilled once charms are owned");
            PlayerPrefs.DeleteKey(runKey);
            Lanternworks.ReloadForTesting();

            // Charm Vault: ditemukan sekali lewat battle, lalu langsung ikut
            // satchel malam itu di luar jatah 3.
            LanternCharm vaultFlag = LanternCharmCatalog.Find("FestivalFlag");
            bool hadFlag = Lanternworks.IsFound(vaultFlag);
            Check(LanternCharmCatalog.All.Count(c => c.FromBattle) == 7 &&
                  vaultFlag.FromBattle && !LanternCharmCatalog.Find("LunchboxCharm").FromBattle,
                "7 of 14 charms come from battles (Festival Flag yes, Lunchbox no)");
            Lanternworks.SetFoundForTesting("FestivalFlag", false);
            Lanternworks.ChooseSatchel(new[] { "LunchboxCharm", "OilFlask", "SunsetPoem" });
            Check(Lanternworks.GrantBattleCharm("FestivalFlag") == vaultFlag && Lanternworks.IsFound(vaultFlag),
                "winning its battle finds Festival Flag");
            Check(Lanternworks.Run.satchel.Count == 4 && Lanternworks.Run.satchel.Contains("FestivalFlag"),
                "a found charm joins tonight's satchel beyond the 3");
            Check(Lanternworks.GrantBattleCharm("FestivalFlag") == null && Lanternworks.GrantBattleCharm("LunchboxCharm") == null,
                "a charm is found only once; village charms are not battle rewards");
            Lanternworks.SetFoundForTesting("FestivalFlag", hadFlag);
            PlayerPrefs.DeleteKey(runKey);
            Lanternworks.ReloadForTesting();

            Check(Lanternworks.NeedsSatchelChoice, "more than 3 charms -> satchel choice needed");

            Lanternworks.ChooseSatchel(new[] { "FestivalFlag", "OilFlask", "LunchboxCharm", "PostStamp" });
            Check(Lanternworks.Run.satchel.Count == 3 && Lanternworks.Run.satchelChosen, "satchel keeps 3 charms");

            var managerObject = new GameObject("LanternTest_Manager");
            created.Add(managerObject);
            BattleManager manager = managerObject.AddComponent<BattleManager>();
            Invoke(manager, "Awake");
            BattleLantern lantern = manager.Lantern;
            Check(lantern != null && BattleManager.instance == manager, "BattleManager creates its BattleLantern");

            PlayerBattle ivo = MakeMember(created, "Ivo", PartyRole.MC, 100, 20, 8);
            PlayerBattle wren = MakeMember(created, "Wren", PartyRole.FemaleFriend, 110, 22, 9);
            PlayerBattle corin = MakeMember(created, "Corin", PartyRole.MaleFriend, 120, 20, 12);
            manager.party.AddRange(new[] { ivo, wren, corin });
            Check(ivo.HasOwnHp && ivo.CurrentHP == 100, "Ivo (MC) has HP");

            lantern.BeginBattle(manager);
            Check(lantern.GlowHalves == 0, "battle starts with 0 Glow (no afterglow yet)");

            lantern.BeginRound(1, BattleAdvantage.Normal);
            Check(lantern.GlowHalves == 4, "round income +2 Glow");

            SkillData firebolt = SkillDatabase.GetFemaleFriendSkills().First(s => s.skillId == "Firebolt");
            SkillData frostLance = SkillDatabase.GetFemaleFriendSkills().First(s => s.skillId == "FrostLance");
            SkillData meteor = SkillDatabase.GetFemaleFriendSkills().First(s => s.skillId == "Meteor");
            Check(lantern.CostOf(firebolt) == 1 && lantern.CostOf(frostLance) == 2 && lantern.CostOf(meteor) == 10,
                "skill costs: Firebolt 1/2, Frost Lance 1, Meteor 5");
            Check(!firebolt.UsesQte && !meteor.UsesQte && meteor.cooldownTurns == 0, "skills have no QTE and no cooldown");

            lantern.PaySkill(firebolt);
            Check(lantern.GlowHalves == 3, "Attack costs 1/2 Glow");

            LanternCharm flag = LanternCharmCatalog.Find("FestivalFlag");
            LanternCharm oil = LanternCharmCatalog.Find("OilFlask");
            LanternCharm lunch = LanternCharmCatalog.Find("LunchboxCharm");
            LanternCharm harvest = LanternCharmCatalog.Find("FestivalLantern");
            Check(lantern.InstallCost(lunch) == 1 && lantern.InstallCost(flag) == 2 && lantern.InstallCost(harvest) == 4,
                "each charm has its own Install cost (Lunchbox 1/2, Flag 1, Festival Lantern 2)");

            lantern.Spend(lantern.InstallCost(lunch));
            lantern.Install(lunch);
            Check(lantern.GlowHalves == 3 && lantern.TokensOf(lunch).sparks == 1,
                "Lunchbox (Kindle): +1/2 Glow and a Spark when installed");

            lantern.Spend(lantern.InstallCost(flag));
            lantern.Install(flag);
            Check(lantern.GlowHalves == 1 && lantern.InstalledIn(LanternFrame.Base).Count == 2, "Install fills the next Base slot");

            lantern.BeginRound(2, BattleAdvantage.Normal);
            Check(lantern.GlowHalves == 5, "Glow carries over between rounds");

            // Brighten = dive: slot 1 (+1/2), Flag Pulse (+1/2) + slot 2 (Spark), Flare (+1)
            Check(lantern.CanBrighten(LanternFrame.Base), "any frame with a charm can be Brightened");
            lantern.Spend(BattleLantern.BrightenCostHalves);
            Drain(lantern.BrightenRoutine(LanternFrame.Base));
            Check(lantern.GlowHalves == 7, "Brighten Base: slot 1 +1/2, Festival Flag +1/2, Flare +1");
            Check(lantern.TokensOf(flag).sparks == 1, "slot 2 bonus Sparks Festival Flag");
            Check(!lantern.CanBrighten(LanternFrame.Base), "a frame lights only once per round");

            lantern.Spend(lantern.InstallCost(oil));
            lantern.Install(oil);
            Check(lantern.CapacityHalves == 14, "Oil Flask (Steady) raises capacity to 7");

            lantern.BeginRound(3, BattleAdvantage.Normal);
            lantern.Spend(BattleLantern.BrightenCostHalves);
            Drain(lantern.BrightenRoutine(LanternFrame.Base));
            Check(lantern.FlameCount == 2 && lantern.SparkCount == 0, "slot 3 Ignites every Spark in the frame (2 Flames)");
            Check(lantern.GlowHalves == 10, "no second Flare in the same battle (6 + 4 - 2 + 1/2 + 1/2)");

            // Menimpa charm termurah; token di slot itu ikut pindah.
            Check(lantern.ReplaceTarget(harvest) == lunch, "a pricier charm replaces the cheapest one in a full frame");
            lantern.Install(harvest);
            Check(lantern.InstalledIn(LanternFrame.Base)[0] == harvest && lantern.TokensOf(harvest).flames == 1 &&
                  !lantern.Installed.Contains(lunch), "Festival Lantern takes slot 1 and keeps its Flame");
            Check(!lantern.CanInstall(lunch), "a charm can't replace one that costs the same or more");

            // Blaze: Flame ketiga di Festival Flag
            for (int round = 4; round <= 5; round++)
            {
                lantern.BeginRound(round, BattleAdvantage.Normal);
                Drain(lantern.BrightenRoutine(LanternFrame.Base));
            }

            Check(lantern.BlazeCount == 1 && lantern.TokensOf(flag).blaze, "three Flames on Festival Flag form a Blaze");
            Check(lantern.CapacityHalves == 15, "Oil Flask: +1/2 capacity per Blaze");
            lantern.Spend(lantern.GlowHalves);
            lantern.BeginRound(6, BattleAdvantage.Normal);
            Check(lantern.GlowHalves == 5, "Blaze: +1/2 Glow every round (2 + 1/2)");

            for (int i = 0; i < 6; i++) lantern.BeginRound(7 + i, BattleAdvantage.Normal);
            Check(lantern.GlowHalves == lantern.CapacityHalves, "Glow is capped at capacity");

            // Defend dan batas pengurangan damage
            ivo.Defend();
            Check(Mathf.Approximately(ivo.DamageTakenMultiplier, 0.7f), "Defend: -30% damage");
            ivo.ApplyDamageReduction(25f, 2);
            Check(Mathf.Approximately(ivo.DamageTakenMultiplier, 0.525f), "Defend + Guard Order: -47.5%");
            ivo.ApplyDamageReduction(50f, 2);
            Check(Mathf.Approximately(ivo.DamageTakenMultiplier, 0.4f), "damage reduction capped at 60%");
            Safe(() => ivo.TakeDamage(100));
            Check(ivo.CurrentHP == 60, "Ivo takes 40 of 100 damage at the 60% cap (HP 60)");
            ivo.OnTurnStart();
            ivo.ApplyDamageReduction(0f, 1);
            Check(Mathf.Approximately(ivo.DamageTakenMultiplier, 1f), "Defend ends when Ivo's next turn starts");

            // Lentera meredup kalau Ivo pingsan
            Safe(() => ivo.TakeDamage(1000));
            int before = lantern.GlowHalves;
            lantern.Spend(before);
            lantern.BeginRound(20, BattleAdvantage.Normal);
            Check(ivo.IsDead && lantern.GlowHalves == 3, "Ivo down: income drops to 1 Glow (+1/2 from the Blaze)");
            Check(!lantern.CanBrighten(LanternFrame.Base), "Ivo down: Brighten unavailable");

            // Kehabisan Glow -> giliran berakhir sendiri
            lantern.Spend(lantern.GlowHalves);
            Check(!lantern.CanAffordAnything(wren), "0 Glow: no action affordable (turn auto-ends)");

            // Warmth untuk Coreflame Resonance
            SkillData coreflame = SkillDatabase.GetMcSkills().First(s => s.skillId == "CoreflameResonance");
            Check(coreflame.requiresFullWarmth && lantern.CostOf(coreflame) == 0, "Coreflame Resonance is paid with Warmth");
            Check(lantern.Warmth == BattleLantern.WarmthFull, "Warmth fills as Glow is spent (" + lantern.Warmth + ")");

            // Afterglow, charm terpasang, dan token tersimpan untuk battle berikutnya
            lantern.Gain(3);
            lantern.CommitVictory();
            Check(Lanternworks.Run.installed.Count == 3 && Lanternworks.Run.afterglowHalves == 3 &&
                  Lanternworks.Run.tokens.Exists(t => t.id == "FestivalFlag" && t.blaze),
                "victory saves installed charms, their tokens, and afterglow (1 1/2)");

            Safe(() => ivo.Revive(100f));
            lantern.BeginBattle(manager);
            Check(lantern.Installed.Count == 3 && lantern.BlazeCount == 1, "charms and their Blaze persist into the next battle tonight");
            Check(lantern.GlowHalves == 6, "next battle: afterglow 1 1/2 + Festival Lantern 1 1/2 (1 Flame, 1 Blaze)");

            // First Strike dan Ambushed (Blaze tetap menambah 1/2)
            lantern.Spend(lantern.GlowHalves);
            lantern.BeginRound(1, BattleAdvantage.PlayerFirst);
            Check(lantern.GlowHalves == 7, "First Strike: round 1 gives +3 Glow (+1/2 Blaze)");
            lantern.Spend(lantern.GlowHalves);
            lantern.BeginRound(1, BattleAdvantage.EnemyFirst);
            Check(lantern.GlowHalves == 3, "Ambushed: round 1 gives only 1 Glow (+1/2 Blaze)");

            // Vigil: Post Stamp menyiapkan battle berikutnya setelah menang
            LanternCharm stamp = LanternCharmCatalog.Find("PostStamp");
            lantern.Install(stamp);
            lantern.CommitVictory();
            Check(lantern.TokensOf(stamp).flames == 1 && lantern.TokensOf(stamp).sparks == 0,
                "Post Stamp (Vigil): after a victory, Spark its frame then Ignite itself");


            report.Insert(0, failures == 0 ? "ALL PASS\n" : failures + " FAILED\n");
        }
        catch (System.Exception exception)
        {
            report.AppendLine("EXCEPTION " + exception);
        }
        finally
        {
            if (hadRun) PlayerPrefs.SetString(runKey, oldRun);
            else PlayerPrefs.DeleteKey(runKey);
            PlayerPrefs.SetInt(Lanternworks.DebugKey, oldDebug);
            if (hadParty) PlayerPrefs.SetString(PartyProgress.SaveKey, oldParty);
            else PlayerPrefs.DeleteKey(PartyProgress.SaveKey);
            PlayerPrefs.Save();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
            foreach (GameObject go in created) if (go != null) Object.DestroyImmediate(go);
            foreach (BattlePopup popup in Object.FindObjectsByType<BattlePopup>(FindObjectsInactive.Include)) Object.DestroyImmediate(popup.gameObject);
        }

        return report.ToString();
    }

    internal static PlayerBattle MakeMember(List<GameObject> created, string name, PartyRole role, int hp, int atk, int def)
    {
        var go = new GameObject("LanternTest_" + name);
        created.Add(go);
        PlayerBattle member = go.AddComponent<PlayerBattle>();
        member.characterName = name;
        member.role = role;
        member.maxHP = hp;
        member.baseAtk = atk;
        member.baseDef = def;
        Invoke(member, "Start");
        return member;
    }

    internal static void Invoke(Object target, string method)
    {
        MethodInfo info = target.GetType().GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
        info?.Invoke(target, null);
    }

    internal static void Drain(IEnumerator routine)
    {
        var stack = new Stack<IEnumerator>();
        stack.Push(routine);
        while (stack.Count > 0)
        {
            IEnumerator top = stack.Peek();
            if (!top.MoveNext()) { stack.Pop(); continue; }
            if (top.Current is IEnumerator nested) stack.Push(nested);
        }
    }

    internal static void Safe(System.Action action)
    {
        try { action(); }
        catch (System.Exception exception) { Debug.LogWarning("[LanternTest] " + exception.Message); }
    }

    // -------------------
    // Pratinjau UI
    // -------------------
    [MenuItem("Tools/Battle/Lanternworks/Capture UI Preview")]
    public static void CaptureMenu() => Debug.Log(CaptureUi("Artifacts/Lanternworks"));

    public static string CaptureUi(string folder)
    {
        Directory.CreateDirectory(folder);
        var log = new StringBuilder();
        string runKey = Lanternworks.RunKey;
        bool hadRun = PlayerPrefs.HasKey(runKey);
        string oldRun = PlayerPrefs.GetString(runKey, string.Empty);
        int oldDebug = PlayerPrefs.GetInt(Lanternworks.DebugKey, 0);
        BattleManager previousInstance = BattleManager.instance;

        try
        {
            foreach (string variant in new[] { "ivo_command", "brighten", "install", "wren_skills" })
            {
                PlayerPrefs.DeleteKey(runKey);
                Lanternworks.ReloadForTesting();
                Lanternworks.DebugOwnAllCharms = true;
                Lanternworks.ChooseSatchel(new[] { "FestivalFlag", "OilFlask", "LunchboxCharm" });

                Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
                try
                {
                    BattleSetup setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleSetup>(true)).First();
                    Camera camera = setup.battleCamera;
                    camera.scene = scene;

                    var members = new List<PlayerBattle>();
                    for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
                    {
                        var go = (GameObject)PrefabUtility.InstantiatePrefab(setup.playerPrefabs[i], scene);
                        go.transform.SetPositionAndRotation(setup.playerSpawns[i].position, Quaternion.identity);
                        PlayerBattle member = go.GetComponent<PlayerBattle>();
                        if (member != null) { Invoke(member, "Start"); members.Add(member); }
                    }

                    foreach (GameObject root in scene.GetRootGameObjects())
                    {
                        if (root.GetComponent<Canvas>() != null && root.name.StartsWith("BattleCanvas")) Object.DestroyImmediate(root);
                    }

                    BattleManager manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleManager>(true)).FirstOrDefault();
                    if (manager == null)
                    {
                        manager = new GameObject("PreviewManager").AddComponent<BattleManager>();
                        SceneManager.MoveGameObjectToScene(manager.gameObject, scene);
                    }

                    Invoke(manager, "Awake");
                    manager.party.Clear();
                    manager.party.AddRange(members);
                    BattleLantern lantern = manager.Lantern;

                    // Mesin contoh: tiga charm Base dinyalakan dua ronde (Spark/Flame
                    // terlihat di papan), Festival Lantern menunggu di satchel.
                    Lanternworks.EnsureSatchel();
                    Lanternworks.Run.satchel.Add("FestivalLantern");
                    Lanternworks.Save();
                    lantern.BeginBattle(manager);
                    lantern.BeginRound(1, BattleAdvantage.Normal);
                    foreach (string id in new[] { "LunchboxCharm", "FestivalFlag", "OilFlask" })
                    {
                        lantern.Install(LanternCharmCatalog.Find(id));
                    }

                    for (int round = 2; round <= 3; round++)
                    {
                        lantern.BeginRound(round, BattleAdvantage.Normal);
                        Drain(lantern.BrightenRoutine(LanternFrame.Base));
                    }

                    lantern.BeginRound(4, BattleAdvantage.Normal);
                    lantern.Spend(Mathf.Max(0, lantern.GlowHalves - 7));

                    GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
                    var canvas = canvasObject.GetComponent<Canvas>();
                    canvas.renderMode = RenderMode.ScreenSpaceCamera;
                    canvas.worldCamera = camera;
                    canvas.planeDistance = camera.nearClipPlane + 0.5f;
                    canvas.sortingOrder = 32000;
                    camera.aspect = Width / (float)Height;

                    var ui = canvasObject.GetComponent<BattleUIController>();
                    Invoke(ui, "Awake");
                    var lanternUi = canvasObject.GetComponent<BattleLanternUI>();

                    PlayerBattle ivo = members.FirstOrDefault(m => m.role == PartyRole.MC);
                    PlayerBattle wren = members.FirstOrDefault(m => m.role == PartyRole.FemaleFriend);
                    PlayerBattle actor = variant == "wren_skills" ? wren : ivo;
                    lanternUi.previewActor = actor;

                    ui.commandPanel.SetActive(variant == "ivo_command");
                    if (variant == "wren_skills")
                    {
                        MethodInfo refresh = typeof(BattleUIController).GetMethod("RefreshSkillButtons", BindingFlags.Instance | BindingFlags.NonPublic);
                        refresh.Invoke(ui, new object[] { wren });
                        ui.skillPanel.SetActive(true);
                    }
                    else if (variant != "ivo_command")
                    {
                        lanternUi.PreviewOpen(variant == "brighten");
                    }

                    ui.turnLabelText.text = "Turn: " + (actor != null ? actor.characterName : "-");
                    lanternUi.Refresh();
                    foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
                    LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
                    Canvas.ForceUpdateCanvases();
                    lanternUi.PositionGlowMeter();

                    string file = Path.Combine(folder, variant + ".png");
                    Render(camera, canvasObject, file);
                    log.AppendLine(file);
                }
                finally
                {
                    EditorSceneManager.ClosePreviewScene(scene);
                }
            }
        }
        finally
        {
            if (hadRun) PlayerPrefs.SetString(runKey, oldRun);
            else PlayerPrefs.DeleteKey(runKey);
            PlayerPrefs.SetInt(Lanternworks.DebugKey, oldDebug);
            PlayerPrefs.Save();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
        }

        return log.ToString();
    }

    // Gambar rancangan battle untuk proposal: giliran Ivo dengan musuh, HUD
    // terisi, bar Glow, dan tombol Lanternworks.
    static readonly string[] FigureLineup =
    {
        "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab",
        "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab",
    };

    public static string CaptureFigure(string folder)
    {
        Directory.CreateDirectory(folder);
        string runKey = Lanternworks.RunKey;
        bool hadRun = PlayerPrefs.HasKey(runKey);
        string oldRun = PlayerPrefs.GetString(runKey, string.Empty);
        int oldDebug = PlayerPrefs.GetInt(Lanternworks.DebugKey, 0);
        BattleManager previousInstance = BattleManager.instance;
        Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);

        try
        {
            PlayerPrefs.DeleteKey(runKey);
            Lanternworks.ReloadForTesting();
            Lanternworks.DebugOwnAllCharms = true;
            Lanternworks.ChooseSatchel(new[] { "FestivalFlag", "OilFlask", "LunchboxCharm" });

            BattleSetup setup = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleSetup>(true)).First();
            Camera camera = setup.battleCamera;
            camera.scene = scene;

            var members = new List<PlayerBattle>();
            for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
            {
                var go = (GameObject)PrefabUtility.InstantiatePrefab(setup.playerPrefabs[i], scene);
                go.transform.SetPositionAndRotation(setup.playerSpawns[i].position, Quaternion.identity);
                PlayerBattle member = go.GetComponent<PlayerBattle>();
                if (member != null) { Invoke(member, "Start"); members.Add(member); }
            }

            var encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
            encounter.hideFlags = HideFlags.DontSave;
            encounter.enemyPrefabs = FigureLineup.Select(AssetDatabase.LoadAssetAtPath<GameObject>).Where(p => p != null).ToList();
            BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, encounter.enemyPrefabs);
            encounter.formation = arrangement.positions;
            encounter.formationScale = arrangement.scale * 0.7f;
            var enemyNames = new List<string>();
            for (int i = 0; i < encounter.enemyPrefabs.Count; i++)
            {
                var enemy = (GameObject)PrefabUtility.InstantiatePrefab(encounter.enemyPrefabs[i], scene);
                enemy.transform.SetPositionAndRotation(BattleFormation.SpawnPosition(setup, encounter, i), Quaternion.identity);
                BattleFormation.ApplyScale(enemy, BattleFormation.Scale(encounter));
                EnemyBattle data = enemy.GetComponent<EnemyBattle>();
                enemyNames.Add(data != null ? data.characterName : "Enemy");
            }

            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (root.GetComponent<Canvas>() != null && root.name.StartsWith("BattleCanvas")) Object.DestroyImmediate(root);
            }

            BattleManager manager = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<BattleManager>(true)).First();
            Invoke(manager, "Awake");
            manager.party.Clear();
            manager.party.AddRange(members);
            BattleLantern lantern = manager.Lantern;
            lantern.BeginBattle(manager);
            lantern.BeginRound(1, BattleAdvantage.Normal);
            lantern.Spend(2);
            lantern.Install(LanternCharmCatalog.Find("FestivalFlag"));
            lantern.BeginRound(2, BattleAdvantage.Normal);
            lantern.Gain(1);

            GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = camera.nearClipPlane + 0.5f;
            canvas.sortingOrder = 32000;
            camera.aspect = Width / (float)Height;

            var ui = canvasObject.GetComponent<BattleUIController>();
            Invoke(ui, "Awake");
            var lanternUi = canvasObject.GetComponent<BattleLanternUI>();
            PlayerBattle ivo = members.First(m => m.role == PartyRole.MC);
            lanternUi.previewActor = ivo;

            // HUD dan urutan giliran seperti saat battle berjalan.
            ui.roundLabelText.text = "Round 2";
            ui.turnLabelText.text = "Turn: Ivo";
            string[] names = { "Ivo", "Wren", "Corin" };
            int[] hp = { 88, 71, 102 }, maxHp = { 100, 110, 120 };
            for (int i = 0; i < ui.partyHud.Count && i < names.Length; i++)
            {
                BattleUIController.PartyHudSlot slot = ui.partyHud[i];
                slot.nameText.text = names[i];
                slot.hpRoot.SetActive(true);
                if (slot.cooldownText != null) slot.cooldownText.gameObject.SetActive(false);
                float fill = (float)hp[i] / maxHp[i];
                slot.hpFillImage.fillAmount = fill;
                slot.hpFillImage.color = Color.Lerp(ui.partyHpLowColor, ui.partyHpColor, Mathf.InverseLerp(0.15f, 0.45f, fill));
                if (slot.hpTrailImage != null) slot.hpTrailImage.fillAmount = fill;
                slot.hpText.text = hp[i] + "/" + maxHp[i];
                if (slot.turnIndicator != null) slot.turnIndicator.SetActive(i == 0);
            }

            int[] enemyHp = { 180, 132, 150 }, enemyMax = { 260, 160, 160 };
            for (int i = 0; i < ui.enemyHud.Count; i++)
            {
                BattleUIController.EnemyHudSlot slot = ui.enemyHud[i];
                bool present = i < enemyNames.Count;
                slot.slotRoot.SetActive(present);
                if (!present) continue;
                slot.nameText.text = BattleUIController.ShortName(enemyNames[i]);
                slot.hpFillImage.fillAmount = (float)enemyHp[i] / enemyMax[i];
                if (slot.hpTrailImage != null) slot.hpTrailImage.fillAmount = slot.hpFillImage.fillAmount;
                slot.hpText.text = enemyHp[i] + "/" + enemyMax[i];
                if (slot.selectedIndicator != null) slot.selectedIndicator.SetActive(false);
            }

            var order = new List<(string, bool)> { ("Ivo", false), ("Wren", false) };
            foreach (string enemyName in enemyNames) order.Add((enemyName, true));
            order.Insert(3, ("Corin", false));
            FillChips(ui, ui.turnOrderSlots, order, 0);
            var next = new List<(string, bool)>(order);
            (next[1], next[2]) = (next[2], next[1]);
            FillChips(ui, ui.nextTurnOrderSlots, next, -1);

            ui.commandPanel.SetActive(true);
            ui.attackButton.image.sprite = ui.attackButton.spriteState.highlightedSprite;
            lanternUi.Refresh();
            foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
            Canvas.ForceUpdateCanvases();
            lanternUi.PositionGlowMeter();

            string file = Path.Combine(folder, "figure_battle.png");
            Render(camera, canvasObject, file);
            return file;
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
            if (hadRun) PlayerPrefs.SetString(runKey, oldRun);
            else PlayerPrefs.DeleteKey(runKey);
            PlayerPrefs.SetInt(Lanternworks.DebugKey, oldDebug);
            PlayerPrefs.Save();
            Lanternworks.ReloadForTesting();
            BattleManager.instance = previousInstance;
        }
    }

    static void FillChips(BattleUIController ui, List<TMP_Text> slots, List<(string name, bool enemy)> order, int current)
    {
        if (slots.Count == 0) return;
        while (slots.Count < order.Count)
        {
            GameObject box = slots[slots.Count - 1].transform.parent.gameObject;
            GameObject copy = Object.Instantiate(box, box.transform.parent);
            slots.Add(copy.GetComponentInChildren<TMP_Text>(true));
        }

        for (int i = 0; i < slots.Count; i++)
        {
            GameObject box = slots[i].transform.parent.gameObject;
            bool show = i < order.Count;
            box.SetActive(show);
            if (!show) continue;
            bool isCurrent = i == current;
            slots[i].text = BattleUIController.ShortName(order[i].name);
            slots[i].color = isCurrent ? ui.turnOrderActiveColor : order[i].enemy ? ui.turnOrderEnemyColor : ui.turnOrderIdleColor;
            Image chip = box.GetComponent<Image>();
            if (chip != null) chip.color = isCurrent ? ui.turnChipActiveColor : order[i].enemy ? ui.turnChipEnemyColor : ui.turnChipPartyColor;
            box.transform.localScale = Vector3.one * (isCurrent ? 1.12f : 1f);
            Transform marker = box.transform.Find("Marker");
            if (marker != null) marker.gameObject.SetActive(isCurrent);
        }
    }

    // Panel Lantern Satchel (sebelum berangkat), dirender lewat kamera sementara.
    public static string CaptureSatchel(string folder)
    {
        Directory.CreateDirectory(folder);
        string runKey = Lanternworks.RunKey;
        bool hadRun = PlayerPrefs.HasKey(runKey);
        string oldRun = PlayerPrefs.GetString(runKey, string.Empty);
        int oldDebug = PlayerPrefs.GetInt(Lanternworks.DebugKey, 0);
        GameObject cameraObject = null;
        LanternSatchelPanel panel = null;

        try
        {
            PlayerPrefs.DeleteKey(runKey);
            Lanternworks.ReloadForTesting();
            Lanternworks.DebugOwnAllCharms = true;
            Lanternworks.Run.satchel.AddRange(new[] { "FestivalFlag", "OilFlask" });

            cameraObject = new GameObject("SatchelPreviewCamera", typeof(Camera));
            Camera camera = cameraObject.GetComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.22f, 0.24f, 0.2f);
            camera.aspect = Width / (float)Height;

            panel = LanternSatchelPanel.Open(null, null);
            Canvas canvas = panel.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1f;

            string file = Path.Combine(folder, "satchel.png");
            Render(camera, panel.gameObject, file);
            return file;
        }
        finally
        {
            if (panel != null) Object.DestroyImmediate(panel.gameObject);
            if (cameraObject != null) Object.DestroyImmediate(cameraObject);
            if (hadRun) PlayerPrefs.SetString(runKey, oldRun);
            else PlayerPrefs.DeleteKey(runKey);
            PlayerPrefs.SetInt(Lanternworks.DebugKey, oldDebug);
            PlayerPrefs.Save();
            Lanternworks.ReloadForTesting();
        }
    }

    internal static void Render(Camera camera, GameObject canvasObject, string file)
    {
        var rt = new RenderTexture(Width, Height, 24);
        var texture = new Texture2D(Width, Height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        camera.targetTexture = rt;
        try
        {
            foreach (TMP_Text text in canvasObject.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvasObject.transform);
            Canvas.ForceUpdateCanvases();

            var request = new RenderPipeline.StandardRequest { destination = rt };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
            RenderTexture.active = rt;
            texture.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(file, texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(texture);
        }
    }
}

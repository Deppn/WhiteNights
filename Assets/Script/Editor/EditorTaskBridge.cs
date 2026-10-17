using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Menjalankan perintah editor dari file Temp/EditorTaskBridge/request.txt,
/// lalu menulis log hasilnya ke result.txt. Dipakai untuk menjalankan Dungeon
/// Builder dan mengambil screenshot preview dari luar Unity. Hanya perintah di
/// daftar Run yang bisa dijalankan. Aman dihapus bila tidak dipakai lagi.
/// </summary>
[InitializeOnLoad]
internal static class EditorTaskBridge
{
    private static readonly string Folder =
        Path.GetFullPath(Path.Combine(Application.dataPath, "../Temp/EditorTaskBridge"));

    private static double nextPoll;

    static EditorTaskBridge()
    {
        EditorApplication.update += Poll;
    }

    private static void Poll()
    {
        if (EditorApplication.timeSinceStartup < nextPoll)
        {
            return;
        }

        nextPoll = EditorApplication.timeSinceStartup + 1.0;

        string request = Path.Combine(Folder, "request.txt");

        if (
            !File.Exists(request) ||
            EditorApplication.isCompiling ||
            EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode
        )
        {
            return;
        }

        string command = File.ReadAllText(request).Trim();
        File.Delete(request);

        var log = new StringBuilder();
        log.AppendLine("COMMAND: " + command);

        Application.LogCallback capture = (message, stackTrace, type) =>
        {
            if (type != LogType.Log || message.StartsWith("[Dungeon]") || message.StartsWith("[Monster]") || message.StartsWith("[URP Converter] Done"))
            {
                log.AppendLine(type + ": " + message);
            }
        };

        Application.logMessageReceived += capture;

        try
        {
            Run(command, log);
            log.AppendLine("DONE");
        }
        catch (Exception exception)
        {
            log.AppendLine("EXCEPTION: " + exception);
        }
        finally
        {
            Application.logMessageReceived -= capture;
            File.WriteAllText(Path.Combine(Folder, "result.txt"), log.ToString());
        }
    }

    /// <summary>
    /// Batch mode (editor tertutup): Unity.exe -batchmode -executeMethod EditorTaskBridge.RunBatch
    /// -bridgeCommands "perintah1;perintah2" -bridgeLog path/hasil.txt -quit
    /// </summary>
    public static void RunBatch()
    {
        string[] args = Environment.GetCommandLineArgs();
        string commands = ArgValue(args, "-bridgeCommands") ?? string.Empty;
        string logPath = ArgValue(args, "-bridgeLog") ?? "Artifacts/bridge-batch.txt";
        var log = new StringBuilder();

        Application.LogCallback capture = (message, stackTrace, type) =>
        {
            if (type != LogType.Log || message.StartsWith("[Dungeon]") || message.StartsWith("[Monster]") || message.StartsWith("[Battle]"))
                log.AppendLine(type + ": " + message);
        };

        Application.logMessageReceived += capture;
        try
        {
            foreach (string command in commands.Split(';'))
            {
                if (string.IsNullOrWhiteSpace(command)) continue;
                log.AppendLine("COMMAND: " + command.Trim());
                try { Run(command.Trim(), log); }
                catch (Exception exception) { log.AppendLine("EXCEPTION: " + exception); }
            }

            log.AppendLine("DONE");
        }
        finally
        {
            Application.logMessageReceived -= capture;
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(logPath)));
            File.WriteAllText(logPath, log.ToString());
        }
    }

    private static string ArgValue(string[] args, string name)
    {
        int index = Array.IndexOf(args, name);
        return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
    }

    private static void Run(string command, StringBuilder log)
    {
        // Perintah berargumen: nama|arg1|arg2|...
        if (command.Contains("|"))
        {
            string[] parts = command.Split('|');
            log.AppendLine(SceneSetupCommands.Run(parts[0], parts.Skip(1).ToArray()));
            return;
        }

        switch (command)
        {
            case "install-return-to-village":
                ReturnToVillageSetup.Install();
                break;
            case "install-first-night-barrier":
                DungeonBuilder.InstallFirstNightBarrier();
                break;
            case "build-octopath-enemies":
                OctopathEnemyBuilder.Build();
                log.AppendLine(File.ReadAllText("Artifacts/MonsterAnimations/validation.txt"));
                break;
            case "apply-battle-speeds":
                log.AppendLine(BattleSpeedDefaults.Apply());
                break;
            case "apply-impact-timing":
                log.AppendLine(BattleImpactTiming.Apply());
                break;
            case "build-ui-theme":
                MedievalUIInstaller.BuildTheme();
                log.AppendLine("UI theme asset rebuilt (sprites, fonts)");
                break;
            case "apply-ui-theme":
                MedievalUIInstaller.Install();
                log.AppendLine("UI theme applied (Artifacts/MedievalUI/installation.txt)");
                break;
            case "rebuild-battle-canvas":
            {
                // Additive, so the scene open in the editor is left alone.
                var battleScene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(BattleFormationBuilder.BattleScene);
                bool openedHere = !battleScene.isLoaded;
                if (!openedHere && battleScene.isDirty)
                {
                    log.AppendLine("Battle scene has unsaved changes; save it first, canvas not rebuilt");
                    break;
                }
                if (openedHere)
                    battleScene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(
                        BattleFormationBuilder.BattleScene, UnityEditor.SceneManagement.OpenSceneMode.Additive);
                BattleCanvasBuilder.Build(battleScene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(battleScene);
                if (openedHere) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(battleScene, true);
                log.AppendLine("Battle canvas rebuilt and saved");
                break;
            }
            case "capture-ui-previews-themed":
                MedievalUIPreview.ThemeCopies = true;
                try { MedievalUIPreview.Capture(); }
                finally { MedievalUIPreview.ThemeCopies = false; }
                log.AppendLine("Themed UI previews in Artifacts/MedievalUI/Preview");
                break;
            case "capture-ui-previews":
                MedievalUIPreview.Capture();
                log.AppendLine("UI previews in Artifacts/MedievalUI/Preview");
                break;
            case "build-battle-canvas":
                log.AppendLine(BattleCanvasBuilder.BuildInOpenBattleScene());
                break;
            case "capture-battle-ui":
                log.AppendLine(BattleCanvasPreview.Capture("Artifacts/BattleUI"));
                break;
            case "test-lanternworks":
                log.AppendLine(LanternworksTools.RunLogicTest());
                break;
            case "capture-lanternworks-ui":
                log.AppendLine(LanternworksTools.CaptureUi("Artifacts/Lanternworks"));
                log.AppendLine(LanternworksTools.CaptureSatchel("Artifacts/Lanternworks"));
                log.AppendLine(LanternworksTools.CaptureFigure("Artifacts/Lanternworks"));
                break;
            case "test-skills":
                log.AppendLine(SkillTools.RunTest());
                break;
            case "capture-skills-ui":
                log.AppendLine(SkillTools.Capture("Artifacts/Skills"));
                break;
            case "wire-far-end":
                log.AppendLine(FarEndWiring.Wire());
                DungeonBuilder.CapturePreviews(System.IO.Path.GetFullPath("Artifacts/FarEnd"), DungeonBuilder.Area5ScenePath);
                break;
            case "build-dream-dragon":
                log.AppendLine(IntentTools.BuildDreamDragon());
                break;
            case "test-intents":
                log.AppendLine(IntentTools.RunTest());
                break;
            case "capture-intents-ui":
                log.AppendLine(IntentTools.Capture("Artifacts/Intents"));
                break;
            case "test-leveling":
                log.AppendLine(LevelingTools.RunTest());
                break;
            case "audit-scenes":
                log.AppendLine(SceneAuditTools.Run());
                break;
            case "editor-state":
                log.AppendLine(SceneSetupInspect.EditorState());
                break;
            case "setup-assets":
                log.AppendLine(SceneSetupAssets.Run());
                break;
            case "setup-village":
                log.AppendLine(SceneSetupVillage.Run());
                break;
            case "setup-forest":
                log.AppendLine(SceneSetupDungeons.Forest());
                break;
            case "setup-dungeons":
                log.AppendLine(SceneSetupDungeons.Dungeons());
                break;
            case "setup-fixes":
                log.AppendLine(SceneSetupDungeons.Fixes());
                break;
            case "inspect-story-scenes":
                log.AppendLine(SceneSetupInspect.InspectAll("Village Day,Forest,Dungeon 1.1,Dungeon 1.2,Dungeon 2.1,Dungeon 3.1,Dungeon 4.1,Dungeon 5.1"));
                break;
            case "capture-leveling-ui":
                log.AppendLine(LevelingTools.CaptureResults("Artifacts/Leveling"));
                break;
            case "report-polygon-particles":
                log.AppendLine(PolygonParticlesConverter.Report());
                break;
            case "report-vfx-renderers":
                log.AppendLine(PolygonParticlesConverter.RendererReport("FX_Electricity_01", "FX_Fire_Explosion_01", "FX_Heal_02",
                    "FX_Healing_Cirle_01", "FX_LightningStrike_01", "FX_Fireball_01", "FX_Fire_Small_01", "FX_Hexagon_01"));
                break;
            case "build-vfx":
                log.AppendLine(BattleVfxBuilder.Build());
                break;
            case "capture-vfx-library":
                log.AppendLine(BattleVfxPreview.CaptureLibrary("Artifacts/BattleVfx/Library"));
                break;
            case "capture-battle-showcase":
                log.AppendLine(BattleShowcase.Capture("Artifacts/BattleShowcase"));
                break;
            case "capture-vfx-candidates":
                log.AppendLine(BattleVfxPreview.CaptureCandidates("Artifacts/BattleVfx/Candidates"));
                break;
            case "convert-polygon-particles":
                log.AppendLine(PolygonParticlesConverter.Convert());
                log.AppendLine(PolygonParticlesConverter.Leftovers());
                break;
            case "playtest-battle":
                log.AppendLine(BattlePlaytest.Start());
                break;
            case "test-formations":
                log.AppendLine(BattleFormationBuilder.TestLayouts("Artifacts/BattleFormation/Test"));
                break;
            case "rearrange-formations":
                log.AppendLine(BattleFormationBuilder.ArrangeAll(true));
                log.AppendLine(BattleFormationBuilder.Capture("Artifacts/BattleFormation", BattleFormationBuilder.AllEncounters()));
                break;
            case "arrange-formations":
                log.AppendLine(BattleFormationBuilder.ArrangeAll(false));
                log.AppendLine(BattleFormationBuilder.Capture("Artifacts/BattleFormation", BattleFormationBuilder.AllEncounters()));
                break;
            case "link-n1-11-ambush":
                log.AppendLine(StoryBattleLinker.LinkTutorialAmbush());
                break;
            case "check-route-n1-11":
                log.AppendLine(CutsceneRouteCheck.Report("N1_11_Station"));
                break;
            case "fix-route-n1-11":
                // Corin berjalan memutar di samping Ivo (01_Depan stasiun) menuju 02_Belakang stasiun.
                log.AppendLine(CutsceneRouteCheck.AddDetour("N1_11_Station", "02_Belakang stasiun",
                    "02a_Lewat samping Ivo", new Vector3(-22.8f, 0f, -2.6f)));
                log.AppendLine(CutsceneRouteCheck.Report("N1_11_Station"));
                break;
            case "capture-battle-lineup":
                BattleLineupPreview.Capture("Artifacts/MonsterAnimations/Lineup",
                    new[] { "Assets/Battle/Keroco.prefab", "Assets/Battle/Keroco.prefab", "Assets/Battle/Enemy.prefab" },
                    new[] { "Assets/Battle/Monster/prefabs/Cateracta.prefab", "Assets/Battle/Monster/prefabs/Heavenwing.prefab", "Assets/Battle/Monster/prefabs/Tyrannodrake.prefab" },
                    new[] { "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab", "Assets/Battle/Keroco.prefab", "Assets/Battle/Enemy.prefab" },
                    new[] { "Assets/Battle/Monster/prefabs/Forest Moth.prefab", "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab", "Assets/Battle/Monster/prefabs/Grotesque Monster.prefab" });
                break;
            case "convert-polygon-urp":
                BuiltinToUrpMaterialConverter.ConvertPolygonDungeon();
                break;

            case "build-dungeon-area1":
                DungeonBuilder.BuildArea("terima");
                break;

            case "build-dungeon-area2":
                DungeonBuilder.BuildArea2AndCapture();
                break;

            case "build-dungeon-area3":
                DungeonBuilder.BuildArea3AndCapture();
                break;

            case "build-dungeon-area4":
                DungeonBuilder.BuildArea4AndCapture();
                break;

            case "build-dungeon-area5":
                DungeonBuilder.BuildArea5AndCapture();
                break;

            case "validate-dungeon-area5":
                DungeonBuilder.ValidateArea5();
                DungeonBuilder.ValidateArea4();
                break;

            case "validate-dungeon-area4":
                DungeonBuilder.ValidateArea4();
                DungeonBuilder.ValidateArea3();
                break;

            case "validate-dungeon-area3":
                DungeonBuilder.ValidateArea3();
                DungeonBuilder.ValidateArea2();
                break;

            case "validate-dungeon-area2":
                DungeonBuilder.ValidateArea2();
                DungeonBuilder.ValidateImmersiveArea();
                break;

            case "build-dungeon-sections":
                DungeonBuilder.RebuildSectionsBatch();
                break;

            case "validate-dungeon-sections":
                DungeonBuilder.ValidateSectionsAndCapture();
                break;

            case "inspect-dungeon-kit":
                DungeonBuilder.ReportKit();
                break;

            case "capture-dungeon":
                DungeonBuilder.CapturePreviews(Path.Combine(Folder, "Preview"));
                break;

            default:
                log.AppendLine("Perintah tidak dikenal.");
                break;
        }
    }
}

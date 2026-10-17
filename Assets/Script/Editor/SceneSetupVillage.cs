using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = SceneSetupKit;

/// <summary>
/// Langkah 2 pemasangan: Village Day (Hari 1-7, malam/ending belum).
/// Director cutscene (stage, pemicu, titik), NPC per hari + Halm, trigger
/// quest, minigame quest (Dial, Taiko, Lock Picking), hadiah item quest.
/// Cutscene gerobak dipindah ke Forest (tidak ada scene perjalanan).
/// Bridge: setup-village.
/// </summary>
public static class SceneSetupVillage
{
    private static readonly string[] CartIds = { "N2_04_CartUp", "N3_02_CartUp", "N3_05_CartDown", "N4_04_CartUp" };

    // Tempat-tempat di desa (lihat render tampak atas Artifacts/SceneSetup/village_top_npc.png).
    private static readonly Vector3 HouseMC = new Vector3(-17.3f, 6.8f, 6.6f);
    private static readonly Vector3 HouseFront = new Vector3(-15.6f, 6.8f, 7.4f);
    private static readonly Vector3 HouseNpc = new Vector3(-15.8f, 6.8f, 5.6f);
    private static readonly Vector3 StairsBottom = new Vector3(-16.3f, 2.6f, -2.7f);
    private static readonly Vector3 JobBoardMC = new Vector3(-13.4f, 0.1f, -17.0f);
    private static readonly Vector3 JobBoardNpc = new Vector3(-12.2f, 0.1f, -16.2f);
    private static readonly Vector3 CartMC = new Vector3(-19.6f, 0.2f, -28.2f);
    private static readonly Vector3 CartHorse = new Vector3(-22.0f, 0.2f, -30.0f);
    private static readonly Vector3 CartArea = new Vector3(-19.0f, 0.0f, -25.8f);
    private static readonly Vector3 OdellMC = new Vector3(-23.0f, 0.1f, -17.9f);
    private static readonly Vector3 DeadLettersMC = new Vector3(-27.5f, 0.1f, -19.2f);
    private static readonly Vector3 SafeSpot = new Vector3(-28.5f, 0.1f, -18.6f);
    private static readonly Vector3 HalmHouseMC = new Vector3(1.6f, 2.6f, -6.2f);
    private static readonly Vector3 HalmChair = new Vector3(3.2f, 2.6f, -5.4f);
    private static readonly Vector3 HalmArea = new Vector3(0.4f, 2.6f, -6.0f);
    private static readonly Vector3 DrumsMC = new Vector3(-2.4f, 2.7f, -7.4f);
    private static readonly Vector3 DrumsSpot = new Vector3(-1.0f, 2.7f, -8.0f);
    private static readonly Vector3 NestaStoneMC = new Vector3(-22.4f, 0.1f, -25.2f);
    private static readonly Vector3 TobinMC = new Vector3(-3.4f, 0.1f, -26.2f);
    private static readonly Vector3 TobinDoor = new Vector3(0.0f, 0.1f, -27.6f);
    private static readonly Vector3 NestaDay7 = new Vector3(-22.2f, 0.1f, -19.4f);
    private static readonly Vector3 DeliverMC = new Vector3(-21.0f, 0.1f, -20.4f);
    private static readonly Vector3 SquareCenter = new Vector3(-6.5f, 2.7f, -6.0f);

    public static string Run()
    {
        K.Log.Clear();
        Scene village = K.Open("Village Day");
        Scene forest = K.Open("Forest");

        MoveCartCutscenes(village, forest);
        Directors(village);
        NpcDays(village);
        Quests(village);
        Minigames(village);
        QuestRewards(village);

        K.Save(village);
        K.Save(forest);
        return K.Log.ToString();
    }

    // -------------------
    // Cutscene gerobak: Village Day -> Forest
    // -------------------
    private static void MoveCartCutscenes(Scene village, Scene forest)
    {
        foreach (string id in CartIds)
        {
            StoryCutsceneDirector director = K.FindDirector(village, id);
            if (director == null) continue;
            if (K.FindDirector(forest, id) != null)
            {
                UnityEngine.Object.DestroyImmediate(director.transform.root.gameObject);
                K.Log.AppendLine(id + ": duplikat di Village Day dihapus (sudah ada di Forest)");
                continue;
            }

            GameObject root = director.transform.root.gameObject;
            SceneManager.MoveGameObjectToScene(root, forest);
            K.Log.AppendLine(id + ": dipindah ke Forest");
        }
    }

    // -------------------
    // Director
    // -------------------
    private static void Directors(Scene scene)
    {
        StoryCutsceneDirector d;

        // Hari 2 pagi: bangun di rumah, Mara datang; lalu Pip menjemput ke Papan Kerja.
        d = K.EnsureDirector(scene, "N2_01_Home");
        K.Configure(d, 1, 2, true, new[] { "N1_13_CartDown" });
        K.SetPoint(scene, d, 1, HouseMC);
        K.SetArrival(scene, d, 3, HouseNpc, StairsBottom);
        StoryCutsceneDirector pip = K.EnsureDirector(scene, "N2_02_Pip");
        K.Configure(pip, 1, 2, false, new[] { "N2_01_Home" });
        K.SetPoint(scene, pip, 1, HouseFront);
        K.SetArrival(scene, pip, 3, HouseNpc, StairsBottom);
        K.SetPoint(scene, pip, 5, JobBoardMC);
        K.SetPoint(scene, pip, 6, JobBoardNpc);
        K.RemoveArea(scene, pip);
        K.Listen(d, "onCutsceneFinished", pip, "PlayCutscene");

        // Sebelum berangkat Hari 2: di depan gerobak (satu gerobak untuk semua hari).
        d = K.EnsureDirector(scene, "N2_03_Workshop");
        K.Configure(d, 1, 2, false, new[] { "N2_02_Pip" });
        K.SetPoint(scene, d, 1, CartMC);
        K.SetPoint(scene, d, 5, CartHorse);
        K.EnsureArea(scene, d, CartArea, new Vector3(7f, 2.5f, 4f));

        // Hari 3: kantor pos (diputar saat quest Odell diterima).
        d = K.EnsureDirector(scene, "N3_01_PostOffice");
        K.Configure(d, 2, 3, false, new string[0]);
        K.SetPoint(scene, d, 1, OdellMC);
        K.SetPoint(scene, d, 4, DeadLettersMC);

        // Hari 4.
        d = K.EnsureDirector(scene, "N4_01_Halm");
        K.Configure(d, 3, 4, false, new[] { "N3_05_CartDown" });
        K.SetPoint(scene, d, 1, HalmHouseMC);
        K.EnsureArea(scene, d, HalmArea, new Vector3(4f, 2.5f, 6f));

        d = K.EnsureDirector(scene, "N4_02_Bram");
        K.Configure(d, 3, 4, false, new string[0]);
        K.SetPoint(scene, d, 1, DrumsMC);

        d = K.EnsureDirector(scene, "N4_03_NestaTalk");
        K.Configure(d, 3, 4, false, new string[0]);
        K.SetPoint(scene, d, 1, NestaStoneMC);

        // Hari 5.
        d = K.EnsureDirector(scene, "N5_01_Tobin");
        K.Configure(d, 4, 5, false, new string[0]);
        K.SetPoint(scene, d, 1, TobinMC);

        // Hari 6.
        d = K.EnsureDirector(scene, "N6_01_Home");
        K.Configure(d, 5, 6, true, new[] { "N5_04_CartDown" });
        K.SetPoint(scene, d, 1, HouseMC);
        int npcStep = FirstNpcStep(d);
        if (npcStep > 0) K.SetArrival(scene, d, npcStep, HouseNpc, StairsBottom);

        d = K.EnsureDirector(scene, "N6_02_Send");
        K.Configure(d, 5, 6, false, new[] { "N6_01_Home" });
        K.SetPoint(scene, d, 1, CartMC);
        K.EnsureArea(scene, d, CartArea, new Vector3(7f, 2.5f, 4f));

        // Hari 7 siang (transisi ke Village Night dipasang nanti).
        StoryCutsceneDirector deliver = K.EnsureDirector(scene, "N7_01_Deliver");
        K.Configure(deliver, 6, 7, false, new[] { "N6_06_CartDown" });
        K.SetPoint(scene, deliver, 1, DeliverMC);
        StoryCutsceneDirector sunset = K.EnsureDirector(scene, "N7_02_Sunset");
        K.Configure(sunset, 6, 7, false, new[] { "N7_01_Deliver" });
        K.SetPoint(scene, sunset, 1, SquareCenter);
        K.Listen(deliver, "onCutsceneFinished", sunset, "PlayCutscene");

        // Semua director rapi di bawah root Cutscene.
        GameObject cutsceneRoot = K.Root(scene, "Cutscene");
        foreach (StoryCutsceneDirector director in K.All<StoryCutsceneDirector>(scene).ToList())
        {
            if (director.transform.parent == null && director.name.StartsWith("Cutscene_"))
                director.transform.SetParent(cutsceneRoot.transform, true);
        }
    }

    private static int FirstNpcStep(StoryCutsceneDirector director)
    {
        var so = new SerializedObject(director);
        SerializedProperty steps = so.FindProperty("steps");
        for (int i = 0; i < steps.arraySize; i++)
        {
            if (steps.GetArrayElementAtIndex(i).FindPropertyRelative("actor").enumValueIndex == (int)StoryCutsceneActorSlot.SceneNPC)
                return i + 1;
        }

        return 0;
    }

    // -------------------
    // NPC per hari (+ Halm)
    // -------------------
    private static void NpcDays(Scene scene)
    {
        EnsureHalm(scene);

        Spots(scene, "pip", (1, -11.4f, 2.7f, -4.2f, "Berlarian di sekitar alun-alun"), (2, -12.6f, 0.1f, -16.4f, "Papan Kerja"),
            (4, -6.5f, 2.7f, -8.6f, "Sekitar panggung drum"), (5, -2.6f, 0.1f, -24.4f, "Gang belakang dekat gudang Tobin"),
            (6, -19.0f, 0.2f, -31.2f, "Dekat gerobak Wren"), (7, -9.0f, 2.7f, -3.6f, "Berlarian di festival"));
        Spots(scene, "greta", (1, -12.5f, 0.2f, -20.6f, "Kedai minyak"), (6, -20.2f, 0.2f, -31.6f, "Dekat gerobak Wren"), (7, -12.5f, 0.2f, -20.6f, "Kedai minyak"));
        Spots(scene, "odell", (1, -24.5f, 0.1f, -17.1f, "Kantor pos"), (7, -7.8f, 2.7f, -8.6f, "Di keramaian festival"));
        Spots(scene, "tobin", (1, -0.4f, 0.2f, -26.3f, "Gang belakang"), (5, -2.4f, 0.1f, -25.4f, "Depan gudang yang macet"),
            (6, -0.4f, 0.2f, -26.3f, "Gang belakang"), (7, -1.8f, 2.6f, -7.6f, "Pinggir alun-alun"));
        Spots(scene, "nesta", (1, -24.6f, 1.0f, -24.5f, "Di atas batu"), (7, NestaDay7.x, NestaDay7.y, NestaDay7.z, "Dekat kantor pos"));
        Spots(scene, "halm", (4, HalmChair.x, HalmChair.y, HalmChair.z, "Kursi di depan rumahnya"), (6, -18.4f, 0.2f, -31.0f, "Dekat gerobak Wren"),
            (7, -35.6f, 0.2f, -28.4f, "Gerbang kota"));
        Spots(scene, "wren", (1, -10.9f, 3.4f, 0.2f, "Bengkel"), (6, -21.4f, 0.2f, -31.2f, "Gerobak"), (7, -35.0f, 0.2f, -30.2f, "Gerbang kota"));
        Spots(scene, "corin", (1, 5.0f, 3.6f, -15.7f, "Pos jaga"), (7, -6.0f, 2.7f, -4.2f, "Di keramaian festival"));
        Spots(scene, "lotte", (1, -15.7f, 0.2f, -22.5f, "Pasar"), (4, 10.8f, 0.1f, -25.6f, "Well Street"), (6, -15.7f, 0.2f, -22.5f, "Pasar"),
            (7, -9.4f, 2.7f, -7.8f, "Festival"));
        Spots(scene, "hilde", (1, -16.7f, 0.0f, -24.8f, "Pasar"), (4, 12.8f, 0.1f, -24.4f, "Rumahnya di Well Street"), (7, -10.2f, 2.7f, -8.6f, "Festival"));
    }

    private static TownNPC Npc(Scene scene, string id) => K.All<TownNPC>(scene).FirstOrDefault(n => n.npcId == id);

    private static void EnsureHalm(Scene scene)
    {
        if (Npc(scene, "halm") != null) return;

        Type type = Type.GetType("TownNPCBuilderWindow, Assembly-CSharp-Editor");
        var window = (EditorWindow)ScriptableObject.CreateInstance(type);
        Scene previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        try
        {
            TownNPCEntry entry = QuestManager.Catalog.Find("halm");
            type.GetMethod("BuildNew", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(window, new object[] { entry });
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
            UnityEngine.Object.DestroyImmediate(window);
        }

        TownNPC halm = Npc(scene, "halm");
        if (halm == null)
        {
            K.Log.AppendLine("Halm gagal dibuat");
            return;
        }

        GameObject npcRoot = K.Root(scene, "NPC");
        halm.transform.SetParent(npcRoot.transform, true);
        halm.transform.position = K.Ground(scene, HalmChair.x, HalmChair.y, HalmChair.z);
        K.Log.AppendLine("NPC Halm dibuat @ " + halm.transform.position);
    }

    private static void Spots(Scene scene, string id, params (int day, float x, float y, float z, string note)[] spots)
    {
        TownNPC npc = Npc(scene, id);
        if (npc == null)
        {
            K.Log.AppendLine("NPC tidak ada: " + id);
            return;
        }

        GameObject root = K.Root(scene, "TownNPCSpots");
        Transform old = root.transform.Find(npc.name + "_Titik");
        if (old != null) UnityEngine.Object.DestroyImmediate(old.gameObject);
        Transform group = K.Child(root.transform, npc.name + "_Titik").transform;

        npc.daySpots.Clear();
        foreach (var spot in spots)
        {
            Transform point = K.Child(group, $"Hari {spot.day} - {spot.note}").transform;
            point.position = K.Ground(scene, spot.x, spot.y, spot.z);
            npc.daySpots.Add(new TownNPCDaySpot { fromDay = spot.day, point = point, note = spot.note });
        }

        EditorUtility.SetDirty(npc);
        K.Log.AppendLine($"Titik harian {id}: {spots.Length}");
    }

    // -------------------
    // Trigger quest
    // -------------------
    private static void Quests(Scene scene)
    {
        BuildObjectives(scene, "dessa", "pip", "fenn", "odell", "bram", "tobin", "aldric");

        Objective(scene, "Q_D1_DessaSunset", 0, "HighPoint", new Vector3(-4.0f, 6.7f, 6.5f), 2.5f, null);
        Vector3[] flags = { new Vector3(-26.2f, 0.1f, -21.2f), new Vector3(8.6f, 0.1f, -25.4f), new Vector3(-4.6f, 0.1f, -30.4f), new Vector3(16.5f, 2.6f, -12.5f), new Vector3(-12.8f, 6.8f, 9.5f) };
        for (int i = 0; i < flags.Length; i++) Objective(scene, "Q_D2_PipFlags", i, "Flag" + (i + 1), flags[i], 1.4f, "flag");
        Objective(scene, "Q_D3_FennGlasses", 0, "SearchPost", new Vector3(3.6f, 2.6f, -14.5f), 3f, null);
        Objective(scene, "Q_D3_OdellSafe", 0, "Safe", SafeSpot, 1.4f, null);
        Objective(scene, "Q_D4_BramDrums", 0, "Drums", DrumsSpot, 1.4f, null);
        Objective(scene, "Q_D5_TobinDoor", 0, "Door", TobinDoor, 1.4f, null);
        Objective(scene, "Q_D6_PipLantern", 0, "PipLantern", new Vector3(4.0f, 2.6f, -8.2f), 1.6f, "lantern-high");
        Vector3[] lanterns = { new Vector3(-10.2f, 2.7f, -2.6f), new Vector3(-3.6f, 2.7f, -6.8f), new Vector3(-4.0f, 2.7f, -9.4f), new Vector3(-9.0f, 2.7f, -6.4f) };
        for (int i = 0; i < lanterns.Length; i++) Objective(scene, "Q_D7_FestivalLanterns", i, "Lantern" + (i + 1), lanterns[i], 1.4f, "lantern");
    }

    private static void BuildObjectives(Scene scene, params string[] npcIds)
    {
        Type type = Type.GetType("TownNPCBuilderWindow, Assembly-CSharp-Editor");
        MethodInfo build = type.GetMethod("BuildObjectives", BindingFlags.Static | BindingFlags.NonPublic);
        Scene previous = SceneManager.GetActiveScene();
        SceneManager.SetActiveScene(scene);
        try
        {
            foreach (string id in npcIds) build.Invoke(null, new object[] { QuestManager.Catalog.Find(id) });
        }
        finally
        {
            SceneManager.SetActiveScene(previous);
        }

        GameObject root = scene.GetRootGameObjects().FirstOrDefault(r => r.name == "TownQuestObjectives");
        K.Log.AppendLine("Trigger quest: " + (root != null ? root.GetComponentsInChildren<QuestObjectiveTrigger>(true).Length : 0));
    }

    private static QuestObjectiveTrigger Objective(Scene scene, string questId, int index, string objectiveId, Vector3 approx, float radius, string visual)
    {
        // Pakai trigger yang sudah ber-objectiveId ini; kalau belum ada, ambil
        // trigger baru dari NPC Builder (objectiveId Obj1, Obj2, ...).
        var all = K.All<QuestObjectiveTrigger>(scene).Where(t => t.questId == questId).ToList();
        QuestObjectiveTrigger trigger = all.FirstOrDefault(t => t.objectiveId == objectiveId);
        if (trigger == null) trigger = all.Where(t => t.objectiveId.StartsWith("Obj")).OrderBy(t => t.objectiveId).FirstOrDefault();
        if (trigger == null)
        {
            K.Log.AppendLine($"Trigger {questId}#{index} tidak ada");
            return null;
        }

        trigger.objectiveId = objectiveId;
        trigger.radius = radius;
        trigger.transform.position = K.Ground(scene, approx.x, approx.y, approx.z);
        trigger.name = questId + "_" + objectiveId;
        if (visual != null) Visual(trigger.transform, visual);
        EditorUtility.SetDirty(trigger);
        return trigger;
    }

    private static void Visual(Transform parent, string kind)
    {
        if (parent.Find("Visual") != null) return;
        var root = new GameObject("Visual");
        root.transform.SetParent(parent, false);

        if (kind == "flag")
        {
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.06f, 0.8f, 0.06f), new Color(0.45f, 0.32f, 0.2f));
            Part(root.transform, PrimitiveType.Cube, new Vector3(0.28f, 1.35f, 0f), new Vector3(0.5f, 0.32f, 0.03f), new Color(0.85f, 0.25f, 0.2f));
        }
        else
        {
            float height = kind == "lantern-high" ? 2.4f : 1.6f;
            Part(root.transform, PrimitiveType.Cylinder, new Vector3(0f, height / 2f, 0f), new Vector3(0.05f, height / 2f, 0.05f), new Color(0.45f, 0.32f, 0.2f));
            Part(root.transform, PrimitiveType.Sphere, new Vector3(0f, height + 0.15f, 0f), Vector3.one * 0.35f, new Color(1f, 0.6f, 0.3f));
        }
    }

    private static void Part(Transform parent, PrimitiveType type, Vector3 position, Vector3 scale, Color color)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        UnityEngine.Object.DestroyImmediate(part.GetComponent<Collider>());
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = scale;
        part.GetComponent<Renderer>().sharedMaterial = K.GlowMaterial(color);
    }

    // -------------------
    // Minigame quest
    // -------------------
    private static void Minigames(Scene scene)
    {
        GameObject root = K.Root(scene, "TownMinigames");

        // Dial Combo Lock: brankas Odell.
        var dial = SceneSetupMinigames.CopyMinigame<DialComboLockMinigame>("3", scene, root.transform, "MG_OdellSafe", SafeSpot);
        if (dial != null)
            SceneSetupMinigames.WireQuest(scene, dial, "MG_VillageDay_OdellSafe", "Q_D3_OdellSafe", K.FindDirector(scene, "N3_01_PostOffice"));

        // Taiko Rhythm: drum Bram di panggung.
        var taiko = SceneSetupMinigames.CopyMinigame<TaikoRhythmMinigame>("Easter", scene, root.transform, "MG_BramDrums", DrumsSpot);
        if (taiko != null)
            SceneSetupMinigames.WireQuest(scene, taiko, "MG_VillageDay_BramDrums", "Q_D4_BramDrums", K.FindDirector(scene, "N4_02_Bram"));

        // Lock Picking: pintu gudang Tobin (panel baru CanvasLockPick).
        var lockPick = SceneSetupMinigames.CreateLockPick(scene, root.transform, "MG_TobinDoor", TobinDoor);
        if (lockPick != null)
            SceneSetupMinigames.WireQuest(scene, lockPick, "MG_VillageDay_TobinDoor", "Q_D5_TobinDoor", K.FindDirector(scene, "N5_01_Tobin"));
    }

    // -------------------
    // Hadiah item quest: masukkan aset ke Reward Items NPC pemberinya.
    // -------------------
    private static void QuestRewards(Scene scene)
    {
        foreach (TownNPCEntry entry in QuestManager.Catalog.npcs)
        {
            TownNPC npc = Npc(scene, entry.id);
            if (npc == null || entry.quests == null) continue;

            var items = new List<InventoryItemData>(npc.rewardItems ?? new InventoryItemData[0]);
            foreach (TownQuest quest in entry.quests)
            {
                string id = quest?.reward?.itemId;
                if (string.IsNullOrEmpty(id)) continue;
                InventoryItemData item = K.Item(id);
                if (item == null)
                {
                    K.Log.AppendLine($"Hadiah {quest.id}: item {id} tidak ada (dilewati)");
                    continue;
                }

                if (!items.Contains(item)) items.Add(item);
                K.Log.AppendLine($"Hadiah {quest.id}: {item.itemName} -> {entry.id}");
            }

            npc.rewardItems = items.ToArray();
            EditorUtility.SetDirty(npc);
        }
    }
}

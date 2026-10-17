using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using K = SceneSetupKit;

/// <summary>
/// Langkah 3 pemasangan: Forest (cutscene gerobak, tidak ada scene
/// perjalanan) dan Dungeon 1.1-5.1 (battle di marker, cutscene + trigger +
/// titik, item, puzzle, minigame, pintu berkunci, goal per malam, batas
/// portal per malam). Posisi diambil dari DungeonMarker (rancangan JSON).
/// Bridge: setup-forest, setup-dungeons.
/// </summary>
public static class SceneSetupDungeons
{
    private static readonly Vector3 CartUpPoint = new Vector3(64.9f, 175.6f, 121.1f);
    private static readonly Vector3 CartDownPoint = new Vector3(95.4f, 175.4f, 111.7f);

    public static string Forest()
    {
        K.Log.Clear();
        Scene scene = K.Open("Forest");
        (string id, int day, string required, bool up)[] carts =
        {
            ("N2_04_CartUp", 2, "N1_13_CartDown", true), ("N2_07_CartDown", 2, "N2_06_Hat", false),
            ("N3_02_CartUp", 3, "N2_07_CartDown", true), ("N3_05_CartDown", 3, "N3_04_FindHalm", false),
            ("N4_04_CartUp", 4, "N3_05_CartDown", true), ("N4_06_CartDown", 4, "N4_05_WetRoom", false),
            ("N5_02_CartUp", 5, "N4_06_CartDown", true), ("N5_04_CartDown", 5, "N5_03_Map", false),
            ("N6_06_CartDown", 6, "N6_05_Letters", false)
        };

        GameObject root = K.Root(scene, "Cutscene");
        foreach (var cart in carts)
        {
            StoryCutsceneDirector d = K.EnsureDirector(scene, cart.id);
            K.Configure(d, cart.day - 1, cart.day, true, new[] { cart.required });
            // Pindahkan director dulu, baru titiknya (titik ikut bergeser bersama induknya).
            d.transform.SetParent(root.transform, true);
            d.transform.position = cart.up ? CartUpPoint : CartDownPoint;
            K.SetPoint(scene, d, 1, cart.up ? CartUpPoint : CartDownPoint);
        }

        foreach (string id in new[] { "N1_10_CartUp", "N1_13_CartDown" })
        {
            StoryCutsceneDirector d = K.FindDirector(scene, id);
            if (d != null && d.transform.parent == null) d.transform.SetParent(root.transform, true);
        }

        K.Save(scene);
        return K.Log.ToString();
    }

    // Hidden Clue dari scene 4 ikut membawa MinigameUnlockGate prototipe yang
    // menunggu progres scene lama; clue di Malam V tidak perlu dikunci.
    public static string Fixes()
    {
        K.Log.Clear();
        Scene scene = K.Open("Dungeon 4.1");
        try
        {
            HiddenClueReveal clue = K.All<HiddenClueReveal>(scene).FirstOrDefault();
            if (clue != null)
            {
                foreach (MinigameUnlockGate gate in clue.GetComponentsInChildren<MinigameUnlockGate>(true))
                {
                    K.Log.AppendLine("Gate prototipe dilepas dari " + gate.name + " (id " + new SerializedObject(gate).FindProperty("gateId").stringValue + ")");
                    Object.DestroyImmediate(gate);
                }

                foreach (Collider collider in clue.GetComponentsInChildren<Collider>(true)) collider.enabled = true;
            }

            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }

        // GameHUD bawaan scene (bukan prefab) juga butuh teks notifikasi,
        // supaya pesan seperti portal terkunci terlihat saat Play langsung dari scene.
        foreach (string name in new[] { "Village Day", "Dungeon 1.1" })
        {
            Scene hudScene = K.Open(name);
            try
            {
                bool changed = false;
                foreach (GameHUD hud in K.All<GameHUD>(hudScene))
                {
                    if (new SerializedObject(hud).FindProperty("notificationText").objectReferenceValue != null) continue;
                    Transform systems = hud.transform.root;
                    Transform canvas = systems.GetComponentsInChildren<Canvas>(true).Select(c => c.transform).FirstOrDefault(c => c.name == "Canvas");
                    if (canvas == null) continue;
                    K.SetField(hud, "notificationText", SceneSetupAssets.EnsureNotificationText(canvas));
                    K.Log.AppendLine($"{name}: Notification Text dipasang di {systems.name}");
                    changed = true;
                }

                if (changed) K.Save(hudScene);
            }
            finally
            {
                K.CloseIfNotActive(hudScene);
            }
        }

        // Director yang dipindah/dibangun saat Village Day ikut terbuka bisa
        // menyimpan referensi lintas-scene; dikosongkan (diisi otomatis saat Play).
        Scene forest = K.Open("Forest");
        foreach (StoryCutsceneDirector director in K.All<StoryCutsceneDirector>(forest))
        {
            var so = new SerializedObject(director);
            foreach (string field in new[] { "femaleFriend", "maleFriend", "dialoguePresenter", "playerRoot", "playerAnimator", "playerSpriteRenderer" })
            {
                SerializedProperty property = so.FindProperty(field);
                if (property == null) continue;
                Object value = property.objectReferenceValue;
                bool foreign = value is Component c ? c.gameObject.scene != forest : value is GameObject g && g.scene != forest;
                if (foreign || (value == null && property.objectReferenceInstanceIDValue != 0))
                {
                    property.objectReferenceValue = null;
                    K.Log.AppendLine($"Forest/{director.name}: {field} lintas-scene dikosongkan");
                }
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }

        K.Save(forest);

        // Canvas minigame yang ikut tersalin tanpa pengendali (tetap tampil
        // di layar) dan sisa Battle Popup dari tes editor dihapus.
        foreach (string name in new[] { "Village Day", "Dungeon 1.1", "Dungeon 2.1", "Dungeon 4.1", "Forest", "Dungeon 1.2", "Dungeon 3.1", "Dungeon 5.1" })
        {
            Scene cleanScene = K.Open(name);
            try
            {
                var used = new HashSet<Canvas>();
                foreach (MonoBehaviour behaviour in K.All<MonoBehaviour>(cleanScene).Where(b => b != null && b.GetType().Name.EndsWith("Minigame")))
                {
                    var group = new SerializedObject(behaviour).FindProperty("minigameCanvasGroup")?.objectReferenceValue as Component;
                    Canvas canvas = group != null ? group.GetComponentInParent<Canvas>(true) : null;
                    if (canvas != null) used.Add(canvas.rootCanvas);
                }

                foreach (Transform root in cleanScene.GetRootGameObjects().Select(r => r.transform).Where(r => r.name.StartsWith("Canvas MG_")).ToList())
                {
                    foreach (Canvas child in root.GetComponentsInChildren<Canvas>(true).Where(c => c.isRootCanvas).ToList())
                    {
                        if (used.Contains(child)) continue;
                        bool scripted = child.GetComponentsInChildren<MonoBehaviour>(true).Any(b => b != null && b.GetType().Name.EndsWith("Minigame"));
                        if (scripted) continue;
                        K.Log.AppendLine($"{name}: canvas tanpa pengendali dihapus: {root.name}/{child.name}");
                        Object.DestroyImmediate(child.gameObject);
                    }
                }

                foreach (Transform root in cleanScene.GetRootGameObjects().Select(r => r.transform).Where(r => r.name == "Canvas").ToList())
                {
                    foreach (Transform child in root.Cast<Transform>().Where(c => c.name.StartsWith("Canvas MG_")).ToList())
                    {
                        foreach (Canvas inner in child.GetComponentsInChildren<Canvas>(true).Where(c => c.transform != child && c.transform.parent == child).ToList())
                        {
                            if (used.Contains(inner) || used.Contains(inner.rootCanvas)) continue;
                            if (inner.GetComponentsInChildren<MonoBehaviour>(true).Any(b => b != null && b.GetType().Name.EndsWith("Minigame"))) continue;
                            K.Log.AppendLine($"{name}: canvas tanpa pengendali dihapus: {child.name}/{inner.name}");
                            Object.DestroyImmediate(inner.gameObject);
                        }
                    }
                }

                // Panel minigame tersembunyi sejak edit mode (skripnya membuka saat main).
                foreach (MonoBehaviour behaviour in K.All<MonoBehaviour>(cleanScene).Where(b => b != null && b.name.StartsWith("MG_") && b.GetType().Name.EndsWith("Minigame")))
                {
                    if (new SerializedObject(behaviour).FindProperty("minigameCanvasGroup")?.objectReferenceValue is CanvasGroup panel && panel.alpha > 0f)
                    {
                        panel.alpha = 0f;
                        panel.interactable = false;
                        panel.blocksRaycasts = false;
                        EditorUtility.SetDirty(panel);
                        K.Log.AppendLine($"{name}: panel {behaviour.name} disembunyikan di edit mode");
                    }
                }

                int popups = 0;
                foreach (BattlePopup popup in K.All<BattlePopup>(cleanScene).ToList())
                {
                    Object.DestroyImmediate(popup.gameObject);
                    popups++;
                }
                if (popups > 0) K.Log.AppendLine($"{name}: {popups} Battle Popup sisa tes dihapus");

                K.Save(cleanScene);
            }
            finally
            {
                K.CloseIfNotActive(cleanScene);
            }
        }

        // Minigame salinan dari scene uji (Easter) mereset dirinya sendiri
        // setelah selesai; di game asli hadiah/quest tidak boleh terulang.
        foreach (string name in new[] { "Village Day", "Dungeon 1.1", "Dungeon 2.1", "Dungeon 4.1" })
        {
            Scene minigameScene = K.Open(name);
            try
            {
                foreach (MonoBehaviour behaviour in K.All<MonoBehaviour>(minigameScene).Where(b => b != null && b.GetType().Name.EndsWith("Minigame")).ToList())
                {
                    UnityEngine.Events.UnityEvent completed = K.EventOf(behaviour, "onMinigameCompleted");
                    int before = completed.GetPersistentEventCount();
                    K.ClearListeners(behaviour, "onMinigameCompleted", "ResetMinigameState");
                    if (completed.GetPersistentEventCount() != before) K.Log.AppendLine($"{name}/{behaviour.name}: listener ResetMinigameState dilepas");
                }

                K.Save(minigameScene);
            }
            finally
            {
                K.CloseIfNotActive(minigameScene);
            }
        }

        return K.Log.ToString();
    }

    public static string Dungeons()
    {
        K.Log.Clear();
        Dungeon11();
        Dungeon12();
        Dungeon21();
        Dungeon31();
        Dungeon41();
        Dungeon51();
        return K.Log.ToString();
    }

    // -------------------
    // Helper
    // -------------------
    private static Transform Gameplay(Scene scene)
    {
        GameObject area = scene.GetRootGameObjects().First(r => r.name.StartsWith("Dungeon_Area_"));
        return K.Child(area.transform, "Gameplay").transform;
    }

    private static Transform Story(Scene scene) => K.Child(Gameplay(scene), "Story").transform;

    private static Vector3 Marker(Scene scene, string startsWith)
    {
        DungeonMarker marker = K.All<DungeonMarker>(scene).FirstOrDefault(m => m.name.StartsWith(startsWith));
        if (marker == null) throw new System.Exception(scene.name + ": marker " + startsWith + " tidak ada");
        return marker.transform.position;
    }

    private static void Battle(Scene scene, string marker, string encounter, float dx = 0f, float dz = 0f)
    {
        Vector3 at = Marker(scene, marker) + new Vector3(dx, 0f, dz);
        K.PlaceBattle(scene, K.Child(Gameplay(scene), "Battles").transform, "Battle_" + encounter.Split(' ')[0], at, K.Encounter(encounter));
    }

    private static void PortalStage(Scene scene, string targetScene, int stage)
    {
        foreach (ScenePortal portal in K.All<ScenePortal>(scene))
        {
            if (new SerializedObject(portal).FindProperty("targetSceneName").stringValue != targetScene) continue;
            portal.minimumStoryStage = stage;
            EditorUtility.SetDirty(portal);
            K.Log.AppendLine($"Portal {scene.name} -> {targetScene}: Minimum Story Stage {stage}");
        }
    }

    // Pindahkan director yang dibangun di scene yang salah.
    private static void Adopt(Scene into, string fromScene, params string[] ids)
    {
        Scene other = K.Open(fromScene);
        try
        {
            foreach (string id in ids)
            {
                StoryCutsceneDirector director = K.FindDirector(other, id);
                if (director == null) continue;
                if (K.FindDirector(into, id) != null)
                {
                    Object.DestroyImmediate(director.transform.root.gameObject);
                    K.Log.AppendLine($"{id}: duplikat di {fromScene} dihapus");
                    continue;
                }

                GameObject root = director.transform.root.gameObject;
                root.transform.SetParent(null, true);
                SceneManager.MoveGameObjectToScene(root, into);
                K.Log.AppendLine($"{id}: dipindah {fromScene} -> {into.name}");
            }

            K.Save(other);
        }
        finally
        {
            K.CloseIfNotActive(other);
        }
    }

    private static StoryCutsceneDirector Cutscene(Scene scene, string id, int day, string[] required)
    {
        StoryCutsceneDirector d = K.EnsureDirector(scene, id);
        K.Configure(d, day - 1, day, false, required);
        d.transform.SetParent(Story(scene), true);
        return d;
    }

    // Pintu jeruji/portcullis dari builder dibuat berengsel dan butuh kunci.
    private static void LockedDoor(Scene scene, string doorName, InventoryItemData key, string doorId)
    {
        Transform door = K.All<Transform>(scene).FirstOrDefault(t => t.name == doorName);
        if (door == null)
        {
            K.Log.AppendLine("Pintu tidak ada: " + doorName);
            return;
        }

        Transform hinge = door.parent != null && door.parent.name == doorName + "_Hinge" ? door.parent : null;
        if (hinge == null)
        {
            Bounds bounds = door.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            bool alongX = bounds.size.x >= bounds.size.z;
            Vector3 edge = alongX ? new Vector3(bounds.min.x, bounds.min.y, bounds.center.z) : new Vector3(bounds.center.x, bounds.min.y, bounds.min.z);
            hinge = new GameObject(doorName + "_Hinge").transform;
            hinge.SetParent(door.parent, false);
            hinge.position = edge;
            door.SetParent(hinge, true);
        }

        GameObject use = K.Child(hinge.parent, doorName + "_Use");
        Bounds doorBounds = door.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
        use.transform.position = doorBounds.center;
        var box = K.Get<BoxCollider>(use);
        box.isTrigger = true;
        box.center = Vector3.zero;
        box.size = doorBounds.size + new Vector3(3f, 0f, 3f);
        var body = K.Get<Rigidbody>(use);
        body.isKinematic = true;
        body.useGravity = false;
        var hingeDoor = K.Get<DoorHingeFixed>(use);
        K.SetField(hingeDoor, "doorHinge", hinge);
        K.SetField(hingeDoor, "doorId", doorId);
        K.SetField(hingeDoor, "requiredItem", key);
        K.SetField(hingeDoor, "startsUnlocked", false);
        K.SetField(hingeDoor, "saveUnlockedState", true);
        K.SetField(hingeDoor, "canCloseAgain", false);
        K.Log.AppendLine($"Pintu {doorName}: butuh {key.itemName}");
    }

    private static void ItemReward(Transform parent, string name, InventoryItemData item, StoryCutsceneDirector director)
    {
        GameObject go = K.Child(parent, name);
        var reward = K.Get<StoryCutsceneItemReward>(go);
        K.SetField(reward, "rewardId", name);
        K.SetField(reward, "rewardItem", item);
        K.Listen(director, "onCutsceneFinished", reward, "GiveReward");
    }

    // -------------------
    // Dungeon 1.1 (R1-R3)
    // -------------------
    private static void Dungeon11()
    {
        Scene scene = K.Open("Dungeon 1.1");
        try
        {
            RoamingEnemy test = K.All<RoamingEnemy>(scene).FirstOrDefault(r => r.name == "Roaming Monster");
            if (test != null)
            {
                test.transform.SetParent(K.Child(Gameplay(scene), "Battles").transform, true);
                test.name = "Battle_N2_R3";
            }
            Battle(scene, "Marker_B_R3", "N2_R3 Shadow Warden");

            StoryCutsceneDirector d = Cutscene(scene, "N2_05_Reception", 2, new[] { "N2_04_CartUp" });
            K.SetPoint(scene, d, 1, new Vector3(-24.0f, 0f, -35.5f));
            K.SetPoint(scene, d, 3, new Vector3(-25.0f, 0f, -31.0f));
            K.EnsureArea(scene, d, new Vector3(-24.0f, 0f, -23.5f), new Vector3(6f, 2.5f, 3f));

            K.PlacePickup(scene, Gameplay(scene), "Pickup_RustyKey", "Pickup_D1_1_RustyKey", K.Item("BrokenKey"), Marker(scene, "Marker_I_R2"), new Color(0.8f, 0.55f, 0.3f));

            // Forge Rhythm: perbaiki Rusty Key di dekat tangga R1.
            var forge = SceneSetupMinigames.CopyMinigame<QTESequenceMinigame>("Easter", scene, Gameplay(scene), "MG_ForgeRhythm", new Vector3(-21.5f, 0f, -10.0f));
            if (forge != null)
            {
                SceneSetupMinigames.Common(forge, "MG_D1_1_ForgeRhythm", K.Item("BrokenKey"), K.Item("RepairedKey"));
                K.SetField(forge, "consumeStartItem", true);
                K.SetField(forge, "minigameDisplayName", "Forge Rhythm");
            }

            // Goal Malam I hanya aktif di malam itu (objective di HUD ikut benar).
            ExpeditionGoal goal = K.All<ExpeditionGoal>(scene).FirstOrDefault(g => g.name == "Goal_Day1_RuangTerima");
            if (goal != null && goal.transform.parent.GetComponent<StoryStageActive>() == null)
            {
                GameObject holder = K.Child(goal.transform.parent, "Goal_Day1_RuangTerima_Malam");
                holder.transform.position = goal.transform.position;
                goal.transform.SetParent(holder.transform, true);
                var gate = K.Get<StoryStageActive>(holder);
                gate.fromStage = 0;
                gate.untilStage = 1;
                gate.targets = new[] { goal.gameObject };
            }

            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }

    // -------------------
    // Dungeon 1.2 (R4, R5, EX)
    // -------------------
    private static void Dungeon12()
    {
        Scene scene = K.Open("Dungeon 1.2");
        try
        {
            Battle(scene, "Marker_B_R4", "N2_R4 Shadow Warden");
            Battle(scene, "Marker_B_R5", "N2_R5 Shadow Warden");

            // Drawer Lock: Repaired Key -> Vault Key.
            GameObject drawer = K.Child(Gameplay(scene), "Puzzle_DrawerLock");
            drawer.transform.position = K.Ground(scene, -26.1f, 0f, -63.9f);
            var box = K.Get<BoxCollider>(drawer);
            box.isTrigger = true;
            box.center = new Vector3(0f, 1f, 0f);
            box.size = new Vector3(2.5f, 2f, 2.5f);
            var socket = K.Get<PuzzleItemSocket>(drawer);
            K.SetField(socket, "puzzleId", "Puzzle_D1_2_DrawerLock");
            K.SetField(socket, "requiredItem", K.Item("RepairedKey"));
            K.SetField(socket, "consumeRequiredItem", true);
            K.SetField(socket, "rewardQuestItem", K.Item("VaultKey"));
            K.SetField(socket, "puzzleDisplayName", "Drawer Lock");
            K.SetField(socket, "completionPopupMessage", "The drawer clicks open. Inside: a heavy key.");
            K.SetField(socket, "interactionTrigger", box);
            Transform deskVisual = drawer.transform.Find("Visual");
            if (deskVisual == null)
            {
                GameObject desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                desk.name = "Visual";
                Object.DestroyImmediate(desk.GetComponent<Collider>());
                desk.transform.SetParent(drawer.transform, false);
                desk.transform.localPosition = new Vector3(0f, 0.45f, 0f);
                desk.transform.localScale = new Vector3(1.2f, 0.9f, 0.6f);
                desk.GetComponent<Renderer>().sharedMaterial = K.GlowMaterial(new Color(0.42f, 0.3f, 0.2f));
            }

            LockedDoor(scene, "Door_locked_Vault Key", K.Item("VaultKey"), "Door_D1_2_VaultKey");
            LockedDoor(scene, "Door_barred_Old Iron Key", K.Item("OldIronKey"), "Door_D1_2_IronDoor");

            StoryCutsceneDirector hat = Cutscene(scene, "N2_06_Hat", 2, new[] { "N2_05_Reception" });
            K.SetPoint(scene, hat, 1, new Vector3(-24.0f, 0f, -88.5f));
            ItemReward(Story(scene), "Reward_N2_06_HalmHat", K.Item("HalmHat"), hat);
            ExpeditionGoal goal = K.EnsureGoal(scene, Gameplay(scene), "Goal_Malam2", Marker(scene, "Marker_C_R5"), "Telusuri Ruang Terima sampai ke pintu besi.", 1, 2);
            K.Listen(hat, "onCutsceneFinished", goal, "ReachGoal");

            StoryCutsceneDirector iron = K.EnsureDirector(scene, "EX_01_IronDoor");
            K.Configure(iron, 7, -1, false, new[] { "N7_05_Ending" });
            iron.transform.SetParent(Story(scene), true);
            K.SetPoint(scene, iron, 1, new Vector3(-10.0f, 0f, -85.0f));
            K.EnsureArea(scene, iron, new Vector3(-10.0f, 0f, -84.5f), new Vector3(4f, 2.5f, 4f));

            PortalStage(scene, "Dungeon 2.1", 2);
            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }

    // -------------------
    // Dungeon 2.1 (Simpang Rak, Malam III)
    // -------------------
    private static void Dungeon21()
    {
        Scene scene = K.Open("Dungeon 2.1");
        try
        {
            StoryCutsceneDirector shelves = Cutscene(scene, "N3_03_Shelves", 3, new[] { "N3_02_CartUp" });
            K.SetPoint(scene, shelves, 1, new Vector3(52.5f, 0f, -30.4f));
            K.SetPoint(scene, shelves, 3, new Vector3(47.0f, 0f, -33.5f));
            K.EnsureArea(scene, shelves, new Vector3(52.5f, 0f, -23.0f), new Vector3(6f, 2.5f, 3f));

            var sorting = SceneSetupMinigames.CopyMinigame<RuneInvadersMinigame>("Easter", scene, Gameplay(scene), "MG_SortingRush", Marker(scene, "Marker_M_W1"));
            if (sorting != null)
            {
                SceneSetupMinigames.Common(sorting, "MG_D2_1_SortingRush", null, K.Item("CoreFlame_Wisdom"));
                K.SetField(sorting, "minigameDisplayName", "Sorting Rush");
            }

            Battle(scene, "Marker_B_W2", "N3_W2 Shadow Warden");
            Battle(scene, "Marker_B_E1", "N3_E1 Elite");

            HalmActor(scene, new Vector3(129.5f, 0f, -70.1f));
            StoryCutsceneDirector find = Cutscene(scene, "N3_04_FindHalm", 3, new[] { "N3_03_Shelves" });
            K.SetPoint(scene, find, 1, new Vector3(126.0f, 0f, -70.1f));
            K.SetPoint(scene, find, 2, new Vector3(128.5f, 0f, -71.5f));
            K.SetPoint(scene, find, 7, new Vector3(128.5f, 0f, -68.8f));
            K.EnsureArea(scene, find, new Vector3(119.0f, 0f, -70.1f), new Vector3(3f, 2.5f, 6f));
            ExpeditionGoal goal = K.EnsureGoal(scene, Gameplay(scene), "Goal_Malam3", Marker(scene, "Marker_C_E2"), "Cari jejak Halm di Simpang Rak.", 2, 3);
            K.Listen(find, "onCutsceneFinished", goal, "ReachGoal");

            LockedDoor(scene, "Door_locked_Kunci Rak Selatan", K.Item("SouthShelfKey"), "Door_D2_1_SouthShelf");
            PortalStage(scene, "Dungeon 3.1", 3);
            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }

    // Halm di dungeon hanya tampil pada Malam III (stage 2).
    private static void HalmActor(Scene scene, Vector3 approx)
    {
        Transform existing = Story(scene).Find("Actor_Halm");
        if (existing == null)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/NPC/NPC_1.prefab");
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, UnityEditor.InteractionMode.AutomatedAction);
            go.name = "Actor_Halm";
            go.transform.SetParent(Story(scene), true);
            foreach (TownNPC npc in go.GetComponentsInChildren<TownNPC>(true)) Object.DestroyImmediate(npc);
            foreach (WanderingNPC wander in go.GetComponentsInChildren<WanderingNPC>(true)) Object.DestroyImmediate(wander);
            existing = go.transform;
        }

        existing.position = K.Ground(scene, approx.x, approx.y, approx.z);
        var actor = K.Get<StoryNPCActor>(existing.gameObject);
        K.SetField(actor, "actorId", "halm");
        K.SetField(actor, "useStoryStageVisibility", true);
        K.SetField(actor, "visibleFromStage", 2);
        K.SetField(actor, "hiddenFromStage", 3);
        K.SetField(actor, "defaultVisible", false);
        SpriteRenderer sprite = existing.GetComponentInChildren<SpriteRenderer>(true);
        Animator animator = existing.GetComponentInChildren<Animator>(true);
        if (sprite != null)
        {
            K.SetField(actor, "spriteRenderer", sprite);
            K.SetField(actor, "visualRoot", sprite.gameObject);
        }
        if (animator != null) K.SetField(actor, "animator", animator);
        K.Log.AppendLine("Aktor Halm (Malam III) @ " + existing.position);
    }

    // -------------------
    // Dungeon 3.1 (Ruang Basah, Malam IV)
    // -------------------
    private static void Dungeon31()
    {
        Scene scene = K.Open("Dungeon 3.1");
        try
        {
            StoryCutsceneDirector wet = Cutscene(scene, "N4_05_WetRoom", 4, new[] { "N4_04_CartUp" });
            K.SetPoint(scene, wet, 1, new Vector3(11.3f, 0f, -29.5f));
            K.EnsureArea(scene, wet, new Vector3(11.3f, 0f, -24.5f), new Vector3(5f, 2.5f, 3f));

            Battle(scene, "Marker_B_B1", "N4_B1 Snowolf");
            Battle(scene, "Marker_B_B3", "N4_B3 Snowolf");
            Battle(scene, "Marker_B_B4", "N4_B4 Snowolf");

            WorldItemPickup shield = K.PlacePickup(scene, Gameplay(scene), "Pickup_WindShield", "Pickup_D3_1_WindShield", K.Item("CoreFlame_Death"), Marker(scene, "Marker_I_B4"), new Color(0.6f, 0.85f, 1f));
            ExpeditionGoal goal = K.EnsureGoal(scene, Gameplay(scene), "Goal_Malam4", Marker(scene, "Marker_I_B4"), "Temukan bagian lentera di Ruang Basah.", 3, 4);
            K.Listen(shield, "onItemPickedUp", goal, "ReachGoal");
            K.PlacePickup(scene, Gameplay(scene), "Pickup_SouthShelfKey", "Pickup_D3_1_SouthShelfKey", K.Item("SouthShelfKey"), Marker(scene, "Marker_I_D2"), new Color(0.8f, 0.55f, 0.3f));

            PortalStage(scene, "Dungeon 4.1", 4);
            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }

    // -------------------
    // Dungeon 4.1 (Rak Windhaven, Malam V)
    // -------------------
    private static void Dungeon41()
    {
        Scene scene = K.Open("Dungeon 4.1");
        try
        {
            Adopt(scene, "Dungeon 3.1", "N5_03_Map");

            Battle(scene, "Marker_B_K1", "N5_K1 Shadow Warden");
            Battle(scene, "Marker_B_K4", "N5_K4 Shadow Warden");
            Battle(scene, "Marker_B_K5", "N5_K5 Elite");
            Battle(scene, "Marker_B_K7", "N5_K7 Shadow Warden", 0f, 3f);

            var clue = CopyClue(scene, Marker(scene, "Marker_P_K3") + new Vector3(0f, 0f, 3f));
            K.PlacePickup(scene, Gameplay(scene), "Pickup_ReflectorPlate", "Pickup_D4_1_ReflectorPlate", K.Item("CoreFlame_Time"), Marker(scene, "Marker_I_K3"), new Color(1f, 0.85f, 0.45f));
            K.PlacePickup(scene, Gameplay(scene), "Pickup_LedgerPage", "Pickup_D4_1_LedgerPage", K.Item("LedgerPage"), Marker(scene, "Marker_I_K7"), new Color(0.9f, 0.88f, 0.75f));

            StoryCutsceneDirector map = Cutscene(scene, "N5_03_Map", 5, new[] { "N5_02_CartUp" });
            K.SetPoint(scene, map, 1, new Vector3(135.0f, 0f, -36.0f));
            K.SetPoint(scene, map, 4, new Vector3(138.5f, 0f, -31.5f));
            K.SetPoint(scene, map, 5, new Vector3(137.0f, 0f, -32.5f));
            K.EnsureArea(scene, map, new Vector3(125.0f, 0f, -33.0f), new Vector3(3f, 2.5f, 6f));

            ExpeditionGoal goal = K.EnsureGoal(scene, Gameplay(scene), "Goal_Malam5", Marker(scene, "Marker_C_K6"), "Cari jalan menuju Ruang Bakar.", 4, 5);
            var picture = SceneSetupMinigames.CopyMinigame<PictureRearrangeMinigame>("1", scene, Gameplay(scene), "MG_StationMap", Marker(scene, "Marker_P_K6"));
            if (picture != null)
            {
                SceneSetupMinigames.Common(picture, "MG_D4_1_StationMap", null, null);
                K.SetField(picture, "minigameDisplayName", "Station Map");
                SceneSetupMinigames.Gate(picture, "MG_D4_1_StationMap", map);
                K.Listen(picture, "onMinigameCompleted", goal, "ReachGoal");
            }

            PortalStage(scene, "Dungeon 5.1", 5);
            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }

    private static HiddenClueReveal CopyClue(Scene scene, Vector3 at)
    {
        Transform existing = Gameplay(scene).Find("Puzzle_HiddenClue");
        if (existing != null)
        {
            existing.position = K.Ground(scene, at.x, at.y, at.z);
            return existing.GetComponent<HiddenClueReveal>();
        }

        Scene source = EditorSceneManager.OpenScene("Assets/Scenes/4.unity", OpenSceneMode.Additive);
        try
        {
            HiddenClueReveal original = K.All<HiddenClueReveal>(source).FirstOrDefault();
            if (original == null) return null;
            GameObject[] pasted = K.CopyObjects(scene, original.gameObject);
            HiddenClueReveal copy = pasted.SelectMany(p => p.GetComponentsInChildren<HiddenClueReveal>(true)).FirstOrDefault();
            if (copy == null) return null;
            copy.name = "Puzzle_HiddenClue";
            copy.transform.SetParent(Gameplay(scene), true);
            copy.transform.position = K.Ground(scene, at.x, at.y, at.z);
            K.SetField(copy, "clueId", "Clue_D4_1_FadedBoard");
            K.Log.AppendLine("Hidden Clue Reveal disalin dari scene 4");
            return copy;
        }
        finally
        {
            EditorSceneManager.CloseScene(source, true);
        }
    }

    // -------------------
    // Dungeon 5.1 (Ruang Bakar dan Ujung, Malam VI)
    // -------------------
    private static void Dungeon51()
    {
        Scene scene = K.Open("Dungeon 5.1");
        try
        {
            Adopt(scene, "Dungeon 4.1", "N6_03_Furnace", "N6_04_Nest", "N6_05_Letters");

            StoryCutsceneDirector furnace = Cutscene(scene, "N6_03_Furnace", 6, new[] { "N5_04_CartDown" });
            K.SetPoint(scene, furnace, 1, new Vector3(12.5f, 0f, -37.5f));
            K.EnsureArea(scene, furnace, new Vector3(18.8f, 0f, -24.0f), new Vector3(5f, 2.5f, 3f));

            Battle(scene, "Marker_B_F1", "N6_F1 Furnace");
            Battle(scene, "Marker_B_L8", "N6_L8 Snowolf");
            K.PlacePickup(scene, Gameplay(scene), "Pickup_WickSet", "Pickup_D5_1_WickSet", K.Item("CoreFlame_World"), Marker(scene, "Marker_I_L6"), new Color(1f, 0.7f, 0.35f));

            RoamingEnemy boss = K.All<RoamingEnemy>(scene).FirstOrDefault(r => r.name == "Boss_DreamDragon");
            StoryCutsceneDirector nest = Cutscene(scene, "N6_04_Nest", 6, new[] { "N6_03_Furnace" });
            K.SetPoint(scene, nest, 1, new Vector3(172.0f, 0f, -31.0f));
            K.SetPoint(scene, nest, 3, new Vector3(174.0f, 0f, -31.0f));
            K.EnsureArea(scene, nest, new Vector3(168.0f, 0f, -30.0f), new Vector3(3f, 2.5f, 6f));
            if (boss != null) K.Listen(nest, "onCutsceneFinished", boss, "StartBattleNow");

            StoryCutsceneDirector letters = Cutscene(scene, "N6_05_Letters", 6, new[] { "N6_04_Nest" });
            K.SetPoint(scene, letters, 1, new Vector3(181.0f, 0f, -33.0f));
            K.SetPoint(scene, letters, 2, new Vector3(186.0f, 0f, -36.0f));
            ExpeditionGoal goal = K.EnsureGoal(scene, Gameplay(scene), "Goal_Malam6", Marker(scene, "Marker_C_U"), "Sampai ke Ujung.", 5, 6);
            K.Listen(letters, "onCutsceneFinished", goal, "ReachGoal");

            K.Save(scene);
        }
        finally
        {
            K.CloseIfNotActive(scene);
        }
    }
}

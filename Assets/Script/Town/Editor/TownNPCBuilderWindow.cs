using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Membangun NPC kota dan objek quest dari
/// Resources/Story/NoctisAlba_TownNPCs.json, satu per satu.
/// </summary>
public sealed class TownNPCBuilderWindow : EditorWindow
{
    private const string CatalogPath =
        "Assets/Resources/Story/NoctisAlba_TownNPCs.json";

    private TownNPCCatalog catalog;
    private string loadError;
    private Vector2 scroll;
    private string search = string.Empty;
    private readonly HashSet<string> expanded = new HashSet<string>();

    [MenuItem("Tools/Town/NPC Builder")]
    public static void Open()
    {
        TownNPCBuilderWindow window = GetWindow<TownNPCBuilderWindow>("NPC Builder");
        window.minSize = new Vector2(420f, 480f);
        window.Show();
    }

    [MenuItem("Tools/Town/Reset Semua Quest (Testing)")]
    private static void ResetQuests()
    {
        if (EditorUtility.DisplayDialog(
            "Reset quest",
            "Hapus status semua quest kota, progres objektif, obrolan harian, minyak, dan EXP?",
            "Reset",
            "Batal"))
        {
            QuestManager.ResetAllForTesting();
            Debug.Log("[NPC Builder] Semua quest kota direset.");
        }
    }

    private void OnEnable()
    {
        Load();
    }

    private void Load()
    {
        catalog = null;
        loadError = null;

        TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath);

        if (asset == null)
        {
            loadError = "File tidak ditemukan: " + CatalogPath;
            return;
        }

        try
        {
            catalog = JsonUtility.FromJson<TownNPCCatalog>(asset.text);
            QuestManager.LoadCatalog(asset);
        }
        catch (System.Exception exception)
        {
            loadError = "JSON gagal dibaca: " + exception.Message;
        }
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4f);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Muat Ulang", GUILayout.Width(100f)))
            {
                Load();
            }

            if (GUILayout.Button("Buka JSON", GUILayout.Width(100f)))
            {
                AssetDatabase.OpenAsset(AssetDatabase.LoadAssetAtPath<TextAsset>(CatalogPath));
            }

            GUILayout.FlexibleSpace();

            EditorGUILayout.LabelField(
                "Scene: " + EditorSceneManager.GetActiveScene().name,
                EditorStyles.miniLabel
            );
        }

        if (catalog?.npcs == null)
        {
            EditorGUILayout.HelpBox(loadError ?? "Belum dimuat.", MessageType.Warning);
            return;
        }

        EditorGUILayout.HelpBox(
            "Bangun NPC membuat objek baru di tengah Scene view. Pasang ke Terpilih " +
            "menambahkan komponen ke objek NPC yang sudah ada (mis. prefab sprite). " +
            "Objek quest dibuat terpisah di bawah TownQuestObjectives.",
            MessageType.Info
        );

        if (GUILayout.Button("Buka Party Builder (Wren dan Corin)")) PartyBuilderWindow.Open();
        if (GUILayout.Button("Jalur Desa Bersama / NPC Pulang Sendiri")) TownPathNetworkWindow.Open();
        using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            if (GUILayout.Button("Perbarui Rigidbody + Area Ngobrol Semua NPC di Scene")) TownNPCPhysicsTools.UpgradeScene();
        search = EditorGUILayout.TextField("Cari", search);

        scroll = EditorGUILayout.BeginScrollView(scroll);

        foreach (TownNPCEntry npc in catalog.npcs)
        {
            if (npc == null || !Matches(npc)) continue;

            DrawNpc(npc);
        }

        EditorGUILayout.EndScrollView();
    }

    private bool Matches(TownNPCEntry npc)
    {
        if (string.IsNullOrWhiteSpace(search)) return true;

        string needle = search.ToLowerInvariant();

        return (npc.name ?? string.Empty).ToLowerInvariant().Contains(needle) ||
               (npc.id ?? string.Empty).ToLowerInvariant().Contains(needle) ||
               (npc.role ?? string.Empty).ToLowerInvariant().Contains(needle);
    }

    private void DrawNpc(TownNPCEntry npc)
    {
        TownNPC existing = FindExisting(npc.id);

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(npc.name, EditorStyles.boldLabel, GUILayout.Width(130f));
                EditorGUILayout.LabelField(npc.role, EditorStyles.miniLabel);
            }

            EditorGUILayout.LabelField(
                "Hadir hari: " + PresentDays(npc) +
                "  |  Quest: " + (npc.quests != null ? npc.quests.Length : 0) +
                (WandersAnyDay(npc) ? "  |  mondar-mandir" : string.Empty),
                EditorStyles.miniLabel
            );

            if (npc.id == "wren" || npc.id == "corin")
                EditorGUILayout.HelpBox("Anggota party. Tidak perlu dibuat ulang. NPC Builder hanya untuk versi kota yang bisa diajak bicara; pendamping perjalanan dibuat oleh Party Builder dari prefab yang sama. Versi kota disembunyikan saat ikut party.", MessageType.Info);
            GameObject prefab = GetPrefab(npc);
            GameObject picked = (GameObject)EditorGUILayout.ObjectField("Prefab visual", prefab, typeof(GameObject), false);

            if (picked != prefab)
            {
                EditorPrefs.SetString(PrefabPrefKey(npc.id), picked != null ? AssetDatabase.GetAssetPath(picked) : string.Empty);
            }

            bool open = expanded.Contains(npc.id);
            bool nowOpen = EditorGUILayout.Foldout(open, "Posisi per hari", true);

            if (nowOpen != open)
            {
                if (nowOpen) expanded.Add(npc.id); else expanded.Remove(npc.id);
            }

            if (nowOpen && npc.days != null)
            {
                foreach (TownNPCDay day in npc.days)
                {
                    EditorGUILayout.LabelField(
                        "Hari " + day.day + ": " +
                        (day.present ? day.spot : "tidak hadir") +
                        (string.IsNullOrEmpty(day.cutscene) ? string.Empty : "  [cutscene " + day.cutscene + "]"),
                        EditorStyles.wordWrappedMiniLabel
                    );
                }
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (existing == null)
                {
                    if (GUILayout.Button("Bangun NPC"))
                    {
                        BuildNew(npc);
                    }

                    using (new EditorGUI.DisabledScope(Selection.activeGameObject == null))
                    {
                        if (GUILayout.Button("Pasang ke Terpilih"))
                        {
                            AttachTo(Selection.activeGameObject, npc);
                        }
                    }
                }
                else
                {
                    if (GUILayout.Button("Pilih"))
                    {
                        Selection.activeGameObject = existing.gameObject;
                        EditorGUIUtility.PingObject(existing.gameObject);
                    }

                    if (GUILayout.Button("Rigidbody + Area Ngobrol"))
                    {
                        TownNPCPhysicsTools.Configure(existing.gameObject);
                        EditorSceneManager.MarkSceneDirty(existing.gameObject.scene);
                    }
                    if (GUILayout.Button("Rute Masuk + Patroli")) TownNPCRouteTools.BuildRoutes(existing);
                    if (GUILayout.Button("Titik per Hari"))
                    {
                        BuildDaySpots(existing, npc);
                    }
                }

                using (new EditorGUI.DisabledScope(!HasWorldObjectives(npc)))
                {
                    if (GUILayout.Button("Objek Quest"))
                    {
                        BuildObjectives(npc);
                    }
                }
            }
        }
    }

    private static string PresentDays(TownNPCEntry npc)
    {
        List<string> days = new List<string>();

        for (int day = 1; day <= 7; day++)
        {
            TownNPCDay best = null;

            if (npc.days != null)
            {
                foreach (TownNPCDay item in npc.days)
                {
                    if (item != null && item.day <= day && (best == null || item.day > best.day))
                    {
                        best = item;
                    }
                }
            }

            if (best != null && best.present)
            {
                days.Add(day.ToString());
            }
        }

        return days.Count == 0 ? "-" : string.Join(",", days);
    }

    private static bool WandersAnyDay(TownNPCEntry npc)
    {
        if (npc.days == null) return false;

        foreach (TownNPCDay day in npc.days)
        {
            if (day != null && day.wander) return true;
        }

        return false;
    }

    private static bool HasWorldObjectives(TownNPCEntry npc)
    {
        if (npc.quests == null) return false;

        foreach (TownQuest quest in npc.quests)
        {
            if (quest != null && (quest.type == "collect" || quest.type == "event")) return true;
        }

        return false;
    }

    private static TownNPC FindExisting(string npcId)
    {
        foreach (TownNPC npc in Object.FindObjectsByType<TownNPC>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (npc.npcId == npcId && npc.gameObject.scene == EditorSceneManager.GetActiveScene()) return npc;
        }

        return null;
    }

    private static Vector3 Pivot()
    {
        SceneView view = SceneView.lastActiveSceneView;
        return view != null ? view.pivot : Vector3.zero;
    }

    private static string PrefabPrefKey(string npcId)
    {
        return "NoctisAlba.NPCPrefab." + npcId;
    }

    /// <summary>
    /// Prefab visual NPC: pilihan di jendela ini didahulukan, lalu field
    /// prefab di JSON.
    /// </summary>
    private static GameObject GetPrefab(TownNPCEntry npc)
    {
        string path = EditorPrefs.GetString(PrefabPrefKey(npc.id), null);

        if (string.IsNullOrEmpty(path))
        {
            path = npc.prefab;
        }

        return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }

    private static string SceneName(TownNPCEntry npc)
    {
        return "NPC_" + npc.name.Replace(" ", string.Empty).Replace(".", string.Empty);
    }

    private void BuildNew(TownNPCEntry npc)
    {
        GameObject prefab = GetPrefab(npc);

        if (prefab != null)
        {
            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            Undo.RegisterCreatedObjectUndo(instance, "Bangun NPC");
            instance.name = SceneName(npc);
            instance.transform.position = Pivot();

            AttachTo(instance, npc);

            Selection.activeGameObject = instance;
            Debug.Log("[NPC Builder] " + npc.name + " dibuat dari prefab " + prefab.name + ".", instance);
            return;
        }

        GameObject root = new GameObject(SceneName(npc));
        Undo.RegisterCreatedObjectUndo(root, "Bangun NPC");
        root.transform.position = Pivot();

        GameObject visual = new GameObject("Visual");
        Undo.RegisterCreatedObjectUndo(visual, "Bangun NPC");
        visual.transform.SetParent(root.transform, false);

        AttachTo(root, npc);

        TownNPC townNpc = root.GetComponent<TownNPC>();
        townNpc.visualRoot = visual;

        Selection.activeGameObject = root;
        Debug.Log(
            "[NPC Builder] " + npc.name + " dibuat. Taruh sprite dan Animator NPC di child Visual.",
            root
        );
    }

    private static void AttachTo(GameObject target, TownNPCEntry npc)
    {
        if (target == null) return;

        TownNPC townNpc = target.GetComponent<TownNPC>();

        if (townNpc == null)
        {
            townNpc = Undo.AddComponent<TownNPC>(target);
        }

        Undo.RecordObject(townNpc, "Pasang NPC");
        townNpc.npcId = npc.id;

        if (target.GetComponent<WanderingNPC>() == null)
        {
            WanderingNPC wanderer = Undo.AddComponent<WanderingNPC>(target);
            wanderer.mode = WanderMode.RandomInRadius;
        }

        if (npc.quests != null && npc.quests.Length > 0)
        {
            townNpc.questAvailableMarker = CreateMarker(target.transform, "Marker_QuestAvailable", "!", new Color(1f, 0.85f, 0.2f));
            townNpc.questReadyMarker = CreateMarker(target.transform, "Marker_QuestReady", "?", new Color(0.45f, 0.85f, 1f));
        }

        if (target.GetComponent<StoryNPCActor>() == null) Undo.AddComponent<StoryNPCActor>(target);
        TidyLegacyComponents(target);
        TownNPCPhysicsTools.Configure(target);

        EditorUtility.SetDirty(townNpc);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }

    /// <summary>
    /// Prefab lama seperti Female (Wren) dan Male (Corin) masih membawa
    /// pengaturan cerita tavern. Semua diubah hanya pada objek di scene ini
    /// (override instance), jadi file prefab dan scene lain tidak tersentuh.
    /// </summary>
    private static void TidyLegacyComponents(GameObject target)
    {
        List<string> changes = new List<string>();

        // Kehadiran sekarang diatur jadwal TownNPC, bukan rentang stage lama.
        StoryNPCActor actor = target.GetComponent<StoryNPCActor>();

        if (actor != null)
        {
            SerializedObject serialized = new SerializedObject(actor);
            SerializedProperty useStage = serialized.FindProperty("useStoryStageVisibility");
            SerializedProperty defaultVisible = serialized.FindProperty("defaultVisible");

            if (useStage != null && (useStage.boolValue || (defaultVisible != null && !defaultVisible.boolValue)))
            {
                useStage.boolValue = false;

                if (defaultVisible != null)
                {
                    defaultVisible.boolValue = true;
                }

                serialized.ApplyModifiedProperties();
                changes.Add("aturan tampil per stage di StoryNPCActor dimatikan");
            }
        }

        // Dialog lama juga merespons tombol E, jadi percakapan bisa dobel.
        foreach (MonoBehaviour behaviour in target.GetComponents<MonoBehaviour>())
        {
            if ((behaviour is ProgressiveNPCDialogue || behaviour is NPCDialogueInteractable) && behaviour.enabled)
            {
                Undo.RecordObject(behaviour, "Pasang NPC");
                behaviour.enabled = false;
                changes.Add(behaviour.GetType().Name + " dimatikan");
            }
        }

        // Rigidbody bergravitasi dengan collider trigger membuat NPC jatuh
        // menembus lantai. NPC digerakkan skrip, jadi cukup kinematic.
        Rigidbody body = target.GetComponent<Rigidbody>();

        if (body != null && (!body.isKinematic || body.useGravity))
        {
            Undo.RecordObject(body, "Pasang NPC");
            body.isKinematic = true;
            body.useGravity = false;
            changes.Add("Rigidbody dijadikan kinematic tanpa gravitasi");
        }

        if (changes.Count > 0)
        {
            Debug.Log("[NPC Builder] " + target.name + ": " + string.Join(", ", changes) + ".", target);
        }
    }

    /// <summary>
    /// Membuat satu titik untuk tiap tempat berbeda di jadwal JSON, lalu
    /// menghubungkannya ke TownNPC. Hari berurutan dengan tempat yang sama
    /// digabung menjadi satu titik.
    /// </summary>
    private static void BuildDaySpots(TownNPC townNpc, TownNPCEntry npc)
    {
        if (npc.days == null || npc.days.Length == 0)
        {
            return;
        }

        if (townNpc.daySpots.Count > 0 && !EditorUtility.DisplayDialog(
                "Titik per hari",
                townNpc.name + " sudah punya " + townNpc.daySpots.Count + " titik. Ganti dengan titik baru dari JSON?",
                "Ganti",
                "Batal"))
        {
            return;
        }

        GameObject spotsRoot = GameObject.Find("TownNPCSpots");

        if (spotsRoot == null)
        {
            spotsRoot = new GameObject("TownNPCSpots");
            Undo.RegisterCreatedObjectUndo(spotsRoot, "Titik per Hari");
        }

        string groupName = townNpc.name + "_Titik";
        Transform oldGroup = spotsRoot.transform.Find(groupName);

        if (oldGroup != null)
        {
            Undo.DestroyObjectImmediate(oldGroup.gameObject);
        }

        GameObject group = new GameObject(groupName);
        Undo.RegisterCreatedObjectUndo(group, "Titik per Hari");
        group.transform.SetParent(spotsRoot.transform, false);

        Undo.RecordObject(townNpc, "Titik per Hari");
        townNpc.daySpots.Clear();

        List<TownNPCDay> ordered = new List<TownNPCDay>(npc.days);
        ordered.Sort((a, b) => a.day.CompareTo(b.day));

        string lastSpot = null;
        int index = 0;

        foreach (TownNPCDay day in ordered)
        {
            if (day == null || !day.present || day.spot == lastSpot)
            {
                continue;
            }

            lastSpot = day.spot;

            GameObject point = new GameObject("Hari " + day.day + " - " + day.spot);
            Undo.RegisterCreatedObjectUndo(point, "Titik per Hari");
            point.transform.SetParent(group.transform, false);

            // Titik pertama di posisi NPC sekarang, sisanya berjajar di
            // sampingnya supaya mudah dicari lalu digeser.
            point.transform.position = townNpc.transform.position + new Vector3(index * 1.5f, 0f, 0f);

            townNpc.daySpots.Add(new TownNPCDaySpot { fromDay = day.day, point = point.transform, note = day.spot });
            index++;
        }

        EditorUtility.SetDirty(townNpc);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        Selection.activeGameObject = group;

        Debug.Log("[NPC Builder] " + index + " titik dibuat untuk " + npc.name + ". Geser tiap titik ke tempat yang ditulis di namanya.", group);
    }

    private static GameObject CreateMarker(Transform parent, string name, string symbol, Color color)
    {
        Transform existing = parent.Find(name);

        if (existing != null) return existing.gameObject;

        GameObject marker = NPCPrefabBuilder.CreateMarker(parent, name, symbol, color, 2.2f);
        Undo.RegisterCreatedObjectUndo(marker, "Bangun NPC");

        return marker;
    }

    private static void BuildObjectives(TownNPCEntry npc)
    {
        GameObject root = GameObject.Find("TownQuestObjectives");

        if (root == null)
        {
            root = new GameObject("TownQuestObjectives");
            Undo.RegisterCreatedObjectUndo(root, "Objek Quest");
            root.transform.position = Pivot();
        }

        int built = 0;

        foreach (TownQuest quest in npc.quests)
        {
            if (quest == null || (quest.type != "collect" && quest.type != "event")) continue;

            if (root.transform.Find(quest.id) != null)
            {
                Debug.Log("[NPC Builder] Objek untuk " + quest.id + " sudah ada, dilewati.");
                continue;
            }

            GameObject group = new GameObject(quest.id);
            Undo.RegisterCreatedObjectUndo(group, "Objek Quest");
            group.transform.SetParent(root.transform, false);
            group.transform.localPosition = new Vector3(built * 3f, 0f, 0f);

            int count = Mathf.Max(1, quest.count);

            QuestTriggerMode mode =
                quest.type == "collect" ? QuestTriggerMode.Interact :
                string.IsNullOrEmpty(quest.cutscene) ? QuestTriggerMode.EnterArea :
                QuestTriggerMode.Manual;

            for (int i = 0; i < count; i++)
            {
                GameObject item = new GameObject(quest.id + "_" + (i + 1));
                Undo.RegisterCreatedObjectUndo(item, "Objek Quest");
                item.transform.SetParent(group.transform, false);
                item.transform.localPosition = new Vector3(0f, 0f, i * 1.5f);

                QuestObjectiveTrigger trigger = item.AddComponent<QuestObjectiveTrigger>();
                trigger.questId = quest.id;
                trigger.objectiveId = "Obj" + (i + 1);
                trigger.mode = mode;
                trigger.hideWhenQuestInactive = quest.type == "collect";
            }

            built++;

            Debug.Log(
                "[NPC Builder] " + quest.id + ": " + count + " objek " + mode + ". " + quest.setup,
                group
            );
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
    }
}

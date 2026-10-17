using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Langkah 1 pemasangan: aset dan pengaturan proyek (item cerita, encounter
/// per battle, perbaikan JSON cutscene, Build Settings, teks notifikasi HUD,
/// panel Lock Picking, referensi rig di Mainmenu). Bridge: setup-assets.
/// </summary>
public static class SceneSetupAssets
{
    private const string Keroco = "Assets/Battle/Keroco.prefab";
    private const string Snowolf = "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab";
    private const string Monarch = "Assets/Battle/Monster/prefabs/Grotesque Monster.prefab";
    private const string Tyrannodrake = "Assets/Battle/Monster/prefabs/Tyrannodrake.prefab";

    public static string Run()
    {
        SceneSetupKit.Log.Clear();
        Items();
        Encounters();
        FixCutsceneJson();
        BuildSettings();
        NotificationText();
        LockPickCanvas();
        MainMenuRig();
        AssetDatabase.SaveAssets();
        return SceneSetupKit.Log.ToString();
    }

    // -------------------
    // Item
    // -------------------
    private static void Items()
    {
        Rename("BrokenKey", "Rusty Key", "A bent key from a chest in the Reception Hall. Too warped to turn any lock.");
        Rename("RepairedKey", "Repaired Key", "The rusty key, hammered straight again on Wren's cart.");
        Rename("CoreFlame_Wisdom", "Brass Lens", "A Lantern Part. Opens the Lens Frame.");
        Rename("CoreFlame_Death", "Wind Shield", "A Lantern Part. The flame no longer gutters in the drafts. Opens the Shield Frame.");
        Rename("CoreFlame_Time", "Reflector Plate", "A Lantern Part. Throws the light further. Opens the Reflector Frame.");
        Rename("CoreFlame_World", "Wick Set", "The last Lantern Part. The lantern is whole again.");

        Create("VaultKey", "Vault Key", "Found in the sorting desk drawer. Opens the barred door deeper in the Vault.", true);
        Create("HalmHat", "Halm's Hat", "Halm's hat, found below the iron door. He came this way.", true);
        Create("SouthShelfKey", "South Shelf Key", "A key from the pump room. Opens the South Shelf in the Shelf Junction.", true);
        Create("LedgerPage", "Ledger Page", "A page torn from the station's big ledger.", true);
        Create("SunBread", "Sun Bread", "Five for one coin at the stall. Free for family.", false);
        Create("OldIronKey", "Old Iron Key", "Tobin's old key. It fits a door that was locked from the inside.", true);
    }

    private static void Rename(string id, string name, string description)
    {
        InventoryItemData item = SceneSetupKit.Item(id);
        if (item == null)
        {
            SceneSetupKit.Log.AppendLine("Item tidak ditemukan: " + id);
            return;
        }

        item.itemName = name;
        item.description = description;
        item.isQuestItem = true;
        EditorUtility.SetDirty(item);
        SceneSetupKit.Log.AppendLine($"Item {id} -> {name}");
    }

    private static void Create(string id, string name, string description, bool quest)
    {
        if (SceneSetupKit.Item(id) != null)
        {
            SceneSetupKit.Log.AppendLine("Item sudah ada: " + id);
            return;
        }

        var item = ScriptableObject.CreateInstance<InventoryItemData>();
        item.itemId = id;
        item.itemName = name;
        item.description = description;
        item.isQuestItem = quest;
        item.canStack = !quest;
        AssetDatabase.CreateAsset(item, "Assets/Item/" + name.Replace("'", "") + ".asset");
        SceneSetupKit.Log.AppendLine("Item dibuat: " + id);
    }

    // -------------------
    // Encounter
    // -------------------
    private static void Encounters()
    {
        Directory.CreateDirectory("Assets/Battle/Encounters");
        Make("N2_R3 Shadow Warden", "FestivalFlag", "", Keroco, Keroco);
        Make("N2_R4 Shadow Warden", "", "", Keroco, Keroco);
        Make("N2_R5 Shadow Warden", "", "N2_06_Hat", Keroco, Keroco);
        Make("N3_W2 Shadow Warden", "", "", Keroco, Keroco);
        Make("N3_E1 Elite", "SunsetPoem", "", Keroco, Keroco, Snowolf);
        Make("N4_B1 Snowolf", "", "", Snowolf, Snowolf);
        Make("N4_B3 Snowolf", "HildesNote", "", Snowolf, Snowolf);
        Make("N4_B4 Snowolf", "PaperLantern", "", Snowolf, Snowolf);
        Make("N5_K1 Shadow Warden", "", "", Keroco, Keroco);
        Make("N5_K4 Shadow Warden", "", "", Keroco, Keroco);
        Make("N5_K5 Elite", "PostStamp", "", Keroco, Keroco, Monarch);
        Make("N5_K7 Shadow Warden", "", "", Keroco, Keroco);
        Make("N6_F1 Furnace", "FestivalLantern", "", Monarch, Tyrannodrake, Keroco);
        Make("N6_L8 Snowolf", "", "", Snowolf);

        var dragon = AssetDatabase.LoadAssetAtPath<BattleEncounterData>("Assets/Battle/Monster/encounters/Dream Dragon.asset");
        if (dragon != null)
        {
            dragon.cutsceneAfterVictory = "N6_05_Letters";
            EditorUtility.SetDirty(dragon);
            SceneSetupKit.Log.AppendLine("Dream Dragon: Cutscene After Victory = N6_05_Letters");
        }

        AssetDatabase.SaveAssets();
        SceneSetupKit.Log.AppendLine(BattleFormationBuilder.ArrangeAll(false).Split('\n').Count(l => l.Contains("skala")) + " formasi baru disusun");
    }

    private static void Make(string name, string charm, string afterVictory, params string[] prefabs)
    {
        string path = "Assets/Battle/Encounters/" + name + ".asset";
        var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(path);
        bool created = encounter == null;
        if (created) encounter = ScriptableObject.CreateInstance<BattleEncounterData>();

        encounter.encounterName = name;
        encounter.enemyPrefabs = prefabs.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
        encounter.rewardCharmId = charm;
        encounter.cutsceneAfterVictory = afterVictory;
        encounter.recommendedLevel = 0;

        if (created) AssetDatabase.CreateAsset(encounter, path);
        else EditorUtility.SetDirty(encounter);
        SceneSetupKit.Log.AppendLine($"Encounter {name}: {prefabs.Length} musuh, charm {(charm == "" ? "-" : charm)}");
    }

    // -------------------
    // JSON cutscene: tidur sudah menaikkan stage, cutscene pulang tidak boleh ikut.
    // -------------------
    private static void FixCutsceneJson()
    {
        const string path = "Assets/Story/NoctisAlba_Cutscenes.json";
        string text = File.ReadAllText(path);
        int fixedCount = 0;
        foreach (string id in new[] { "N2_07_CartDown", "N3_05_CartDown", "N4_06_CartDown", "N5_04_CartDown", "N6_06_CartDown" })
        {
            var regex = new Regex("(\"id\": \"" + id + "\"[\\s\\S]*?\"storyStageAfter\": )(\\d+)");
            if (regex.IsMatch(text))
            {
                text = regex.Replace(text, "${1}-1", 1);
                fixedCount++;
            }
        }

        File.WriteAllText(path, text);
        AssetDatabase.ImportAsset(path);
        SceneSetupKit.Log.AppendLine($"JSON: storyStageAfter CartDown -> -1 ({fixedCount} cutscene)");
    }

    private static void BuildSettings()
    {
        List<EditorBuildSettingsScene> scenes = EditorBuildSettings.scenes.Where(s => File.Exists(s.path)).ToList();
        int removed = EditorBuildSettings.scenes.Length - scenes.Count;
        EditorBuildSettings.scenes = scenes.ToArray();
        SceneSetupKit.Log.AppendLine($"Build Settings: {removed} entri file hilang dihapus");
    }

    // -------------------
    // Teks notifikasi HUD di prefab PersistentGameSystems
    // -------------------
    // Teks notifikasi HUD di Canvas sistem persisten (prefab atau salinan di scene).
    public static TMP_Text EnsureNotificationText(Transform canvas)
    {
        Transform existing = canvas.Find("Notification Text");
        TextMeshProUGUI text = existing != null ? existing.GetComponent<TextMeshProUGUI>() : null;
        if (text == null)
        {
            var go = new GameObject("Notification Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(canvas, false);
            text = go.GetComponent<TextMeshProUGUI>();
        }

        TMP_Text interaction = canvas.Find("Interaction Text")?.GetComponent<TMP_Text>();
        if (interaction != null)
        {
            text.font = interaction.font;
            text.fontSharedMaterial = interaction.fontSharedMaterial;
        }

        var rect = (RectTransform)text.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = new Vector2(0f, -150f);
        rect.sizeDelta = new Vector2(1000f, 60f);
        text.fontSize = 26;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.96f, 0.93f, 0.84f);
        text.raycastTarget = false;
        text.text = string.Empty;
        text.gameObject.SetActive(false);

        return text;
    }

    private static void NotificationText()
    {
        const string path = "Assets/Character/PersistentGameSystems.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            GameHUD hud = root.GetComponentInChildren<GameHUD>(true);
            Transform canvas = root.GetComponentsInChildren<Canvas>(true).Select(c => c.transform).FirstOrDefault(c => c.name == "Canvas");
            if (hud == null || canvas == null)
            {
                SceneSetupKit.Log.AppendLine("PersistentGameSystems: GameHUD/Canvas tidak ditemukan");
                return;
            }

            TMP_Text text = EnsureNotificationText(canvas);
            SceneSetupKit.SetField(hud, "notificationText", text);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            SceneSetupKit.Log.AppendLine("PersistentGameSystems: Notification Text dipasang");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    // -------------------
    // Panel Lock Picking (belum ada di proyek)
    // -------------------
    private static void LockPickCanvas()
    {
        const string path = "Assets/Prefab/Canvas/CanvasLockPick.prefab";
        if (AssetDatabase.LoadAssetAtPath<GameObject>(path) != null)
        {
            SceneSetupKit.Log.AppendLine("CanvasLockPick sudah ada");
            return;
        }

        Sprite ring = CircleSprite("wn_ring", true);
        Sprite dot = CircleSprite("wn_dot", false);
        TMP_FontAsset font = MedievalUITheme.Current != null ? MedievalUITheme.Current.bodyFont : null;

        var root = new GameObject("CanvasLockPick", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        try
        {
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;
            var scaler = root.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform panel = UI("Lock Picking Panel", root.transform, null, new Color(0f, 0f, 0f, 0.75f));
            Stretch(panel);
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            group.interactable = false;
            group.blocksRaycasts = false;

            RectTransform window = UI("Window", panel, MedievalUITheme.Resolve("ui_panel"), Color.white);
            window.sizeDelta = new Vector2(900f, 800f);

            Text(window, "Title", "Lock Picking", 44, new Vector2(0f, 340f), new Vector2(800f, 70f), font);
            TMP_Text time = Text(window, "Time", "Time 10", 26, new Vector2(-300f, 270f), new Vector2(260f, 40f), font);
            TMP_Text score = Text(window, "Score", "Score 0", 26, new Vector2(300f, 270f), new Vector2(260f, 40f), font);

            RectTransform wheel = UI("Wheel", window, ring, new Color(0.85f, 0.7f, 0.4f));
            wheel.sizeDelta = new Vector2(520f, 520f);
            wheel.anchoredPosition = new Vector2(0f, -10f);

            RectTransform needle = UI("Needle", wheel, null, new Color(1f, 0.86f, 0.5f));
            needle.pivot = new Vector2(0.5f, 0f);
            needle.sizeDelta = new Vector2(10f, 235f);
            needle.anchoredPosition = Vector2.zero;

            RectTransform hub = UI("Hub", wheel, dot, new Color(0.3f, 0.22f, 0.12f));
            hub.sizeDelta = new Vector2(44f, 44f);

            RectTransform pin = UI("PinMarker", wheel, dot, Color.white);
            pin.sizeDelta = new Vector2(40f, 40f);
            pin.gameObject.SetActive(false);

            TMP_Text countdown = Text(window, "Countdown", "3", 120, new Vector2(0f, -10f), new Vector2(300f, 160f), font);
            TMP_Text feedback = Text(window, "Feedback", "Press Space or E when the needle crosses a pin.", 24, new Vector2(0f, -300f), new Vector2(820f, 60f), font);

            RectTransform buttonRect = UI("PickButton", window, MedievalUITheme.Resolve("ui_button"), Color.white);
            buttonRect.sizeDelta = new Vector2(240f, 64f);
            buttonRect.anchoredPosition = new Vector2(0f, -360f);
            var button = buttonRect.gameObject.AddComponent<Button>();
            Text(buttonRect, "Label", "Pick", 30, Vector2.zero, new Vector2(240f, 64f), font);

            // Referensi untuk LockPickingMinigame disimpan di komponen penanda.
            var refs = root.AddComponent<LockPickCanvasRefs>();
            refs.group = group;
            refs.wheel = wheel;
            refs.needle = needle;
            refs.pin = pin.GetComponent<Image>();
            refs.countdown = countdown;
            refs.time = time;
            refs.score = score;
            refs.feedback = feedback;
            refs.pickButton = button;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            SceneSetupKit.Log.AppendLine("CanvasLockPick dibuat: " + path);
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static RectTransform UI(string name, Transform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var image = go.GetComponent<Image>();
        image.sprite = sprite;
        image.color = color;
        if (sprite != null && sprite.border != Vector4.zero) image.type = Image.Type.Sliced;
        var rect = (RectTransform)go.transform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        return rect;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
    }

    private static TMP_Text Text(Transform parent, string name, string value, float size, Vector2 position, Vector2 box, TMP_FontAsset font)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var text = go.GetComponent<TextMeshProUGUI>();
        if (font != null) text.font = font;
        text.text = value;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(0.96f, 0.93f, 0.84f);
        text.raycastTarget = false;
        var rect = (RectTransform)go.transform;
        rect.anchoredPosition = position;
        rect.sizeDelta = box;
        return text;
    }

    private static Sprite CircleSprite(string name, bool ring)
    {
        string path = "Assets/UI/WhiteNights/Sprites/" + name + ".png";
        if (!File.Exists(path))
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            float r = size / 2f;
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float outer = Mathf.Clamp01(r - d);
                float inner = ring ? Mathf.Clamp01(d - (r - 18f)) : 1f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, outer * inner));
            }

            File.WriteAllBytes(path, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Sprite;
            importer.alphaIsTransparency = true;
            importer.SaveAndReimport();
        }

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    // -------------------
    // Mainmenu masih menunjuk prefab rig lama (GUID lama).
    // -------------------
    private static void MainMenuRig()
    {
        var rig = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/PersistentPlayerRig.prefab");
        PersistentPlayerRig component = rig != null ? rig.GetComponent<PersistentPlayerRig>() : null;
        if (component == null)
        {
            SceneSetupKit.Log.AppendLine("PersistentPlayerRig.prefab tidak punya komponen PersistentPlayerRig");
            return;
        }

        Scene scene = SceneSetupKit.Open("Mainmenu");
        try
        {
            MainMenuController menu = SceneSetupKit.All<MainMenuController>(scene).FirstOrDefault();
            if (menu == null) return;
            SceneSetupKit.SetField(menu, "persistentPlayerRigPrefab", component);
            SceneSetupKit.Save(scene);
            SceneSetupKit.Log.AppendLine("Mainmenu: Persistent Player Rig Prefab = prefab baru");
        }
        finally
        {
            SceneSetupKit.CloseIfNotActive(scene);
        }
    }
}

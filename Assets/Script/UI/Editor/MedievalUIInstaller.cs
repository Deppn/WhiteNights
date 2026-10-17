using System;
using System.IO;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Installs the pack into existing UI, without recreating gameplay controllers.</summary>
public static class MedievalUIInstaller
{
    const string Pack = "Assets/Pixelart_Medieval_UI_Pack/";
    const string Output = "Artifacts/MedievalUI";
    const string ThemePath = "Assets/Resources/MedievalUITheme.asset";

    // White Nights kit: pixel frames in the pack's gold style with night-navy
    // interiors (generator in Assets/UI/WhiteNights/Source~/make_wn_kit.py).
    const string Kit = "Assets/UI/WhiteNights/Sprites/";
    const string Fonts = "Assets/UI/WhiteNights/Fonts/";

    public static void InstallAndCapture()
    {
        Install();
        MedievalUIPreview.Capture();
    }

    public static void Report()
    {
        Directory.CreateDirectory(Output);
        var report = new StringBuilder();
        foreach (string path in new[] { "Assets/Scenes/Mainmenu.unity", "Assets/Character/PersistentGameSystems.prefab", "Assets/Character/InventorySlot.prefab" })
        {
            report.AppendLine("\n" + path);
            if (path.EndsWith(".unity"))
            {
                Scene scene = EditorSceneManager.OpenScene(path);
                foreach (GameObject root in scene.GetRootGameObjects()) Describe(root, report);
            }
            else Describe(AssetDatabase.LoadAssetAtPath<GameObject>(path), report);
        }
        File.WriteAllText(Output + "/hierarchy.txt", report.ToString());
    }

    static void Describe(GameObject root, StringBuilder report)
    {
        foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            Image image = rect.GetComponent<Image>();
            TMP_Text text = rect.GetComponent<TMP_Text>();
            report.AppendLine($"{PathOf(rect)} | pos {rect.anchoredPosition} size {rect.sizeDelta} anchor {rect.anchorMin}/{rect.anchorMax} pivot {rect.pivot} | {(image != null && image.sprite != null ? "Image=" + image.sprite.name : "")} {(text != null ? "Text=" + text.text + " font=" + text.fontSize : "")}");
        }
    }

    static string PathOf(Transform t) => t.parent == null ? t.name : PathOf(t.parent) + "/" + t.name;

    [MenuItem("Tools/UI/Apply Medieval UI Pack")]
    public static void Install()
    {
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Output);
        SceneSetup[] setup = EditorSceneManager.GetSceneManagerSetup();
        var report = new StringBuilder();
        try
        {
            BuildTheme();
            string[] folders = { "Assets/Character", "Assets/Prefab", "Assets/Battle" };
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", folders))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (source.GetComponentInChildren<RectTransform>(true) == null) continue;
                Backup(path);
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    MedievalUITheme.Apply(root);
                    Polish(root);
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    report.AppendLine("Prefab: " + path);
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Scenes" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                Backup(path);
                Scene scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
                int count = 0;
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponentInChildren<Canvas>(true) == null) continue;
                    MedievalUITheme.Apply(root);
                    Polish(root);
                    count += root.GetComponentsInChildren<Image>(true).Length;
                }
                if (count == 0) continue;
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                report.AppendLine($"Scene: {path} ({count} UI images inspected)");
            }
            AssetDatabase.SaveAssets();
            report.AppendLine("Theme installed. See binding-validation.txt and validation.txt for verification.");
            File.WriteAllText(Output + "/installation.txt", report.ToString());
        }
        finally
        {
            if (setup.Any(s => s.isActive)) EditorSceneManager.RestoreSceneManagerSetup(setup);
            else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        }
    }

    static void Backup(string path)
    {
        string backup = "Backups/MedievalUI/" + path;
        if (File.Exists(backup)) return;
        Directory.CreateDirectory(Path.GetDirectoryName(backup));
        File.Copy(path, backup);
    }

    public static void BuildTheme()
    {
        Directory.CreateDirectory("Assets/Resources");
        var theme = AssetDatabase.LoadAssetAtPath<MedievalUITheme>(ThemePath);
        if (theme == null)
        {
            theme = ScriptableObject.CreateInstance<MedievalUITheme>();
            AssetDatabase.CreateAsset(theme, ThemePath);
        }
        var entries = new List<MedievalUITheme.Entry>();
        Sprite ImportAt(string full, Vector4 border, bool backup)
        {
            var importer = AssetImporter.GetAtPath(full) as TextureImporter;
            if (importer == null) throw new FileNotFoundException(full);
            if (backup) Backup(full + ".meta");
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100;
            importer.spriteBorder = border;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Point;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(full);
        }
        Sprite Import(string path, Vector4 border = default) => ImportAt(Pack + path + ".png", border, true);
        Sprite KitSprite(string name, float border) => ImportAt(Kit + name + ".png", Vector4.one * border, false);
        void Add(string key, Sprite sprite) => entries.Add(new MedievalUITheme.Entry { key = key, sprite = sprite });

        // Spriteborder order is (left, bottom, right, top).
        // Ribbon: thin gold top (3 texels) so the blue body stretches; tails stay in the bottom 12.
        Sprite banner = Import("Name Headers/blue_header", new Vector4(12, 12, 12, 3));
        Sprite frame = Import("Frames/Generic UI/standing_frame", new Vector4(8, 10, 8, 16));
        Sprite checkbox = Import("Gauge/Completion Gauge/checkbox", new Vector4(3, 3, 3, 3));
        // Sub-sprites from the first install stay in the theme asset so existing references
        // keep resolving; Apply remaps them to the kit through the aliases below.
        SubSprite(theme, "medieval_panel", frame.texture, new Rect(0, 9, 134, 26), new Vector4(7, 5, 7, 5));
        SubSprite(theme, "medieval_fill", checkbox.texture, new Rect(1, 1, 1, 1), Vector4.zero);

        Sprite panel = KitSprite("wn_panel", 8), slot = KitSprite("wn_slot", 4), button = KitSprite("wn_button", 5);
        Sprite chip = KitSprite("wn_chip", 4), rim = KitSprite("wn_rim", 5), barBack = KitSprite("wn_bar_back", 3);
        Sprite fill = KitSprite("wn_bar_fill", 0), tooltip = KitSprite("wn_tooltip", 4);
        Sprite divider = ImportAt(Kit + "wn_divider.png", new Vector4(6, 0, 6, 0), false);
        Add("ui_panel", panel); Add("ui_slot", slot); Add("ui_button", button);
        Add("ui_button_hover", KitSprite("wn_button_hover", 5));
        Add("ui_button_pressed", KitSprite("wn_button_pressed", 5));
        Add("ui_button_disabled", KitSprite("wn_button_disabled", 5));
        Add("ui_banner", banner); Add("ui_banner_red", Import("Name Headers/red_banner", new Vector4(12, 12, 12, 3)));
        Add("ui_chip_fill", chip); Add("ui_chip_rim", rim);
        Add("ui_bar_back", barBack); Add("ui_bar_fill", fill); Add("ui_divider", divider);
        Add("ui_tooltip", tooltip); Add("parchment", tooltip); Add("standing_frame", panel);
        Add("timer_fill", fill);
        Add("health_frame", Import("Frames/Health/health_frame", new Vector4(30, 7, 8, 8)));
        Add("health_fill", Import("Frames/Health/health_bar"));
        Add("ui_cursor_down", Import("Buttons/Regular/down_arrow"));
        Add("ui_cursor", Import("Buttons/Regular/arrow_button_right_red"));

        // 16x16 pack icons for battle commands, plus kit icons the pack lacks.
        Sprite sword = Import("PNG/Sword_1"), tome = Import("PNG/Tome_1_1"), shield = Import("PNG/Medium_Shield_1");
        Add("icon_attack", sword);
        Add("icon_skill", tome);
        Add("icon_defend", shield);
        Add("icon_install", Import("PNG/Necklace_2"));
        Add("icon_brighten", KitSprite("wn_icon_lantern", 0));
        Add("icon_endturn", KitSprite("wn_icon_hourglass", 0));
        Add("icon_mage", Import("Icons/warning_mage"));
        Add("icon_back", Import("Buttons/Regular/back_button(1)"));
        Add("icon_inventory", Import("Icons/chest_icon"));
        Add("icon_quest", Import("Buttons/Regular/quests_button"));
        Add("icon_play", Import("Buttons/Regular/play_button"));
        Add("icon_home", Import("Buttons/Regular/home_button"));
        Add("icon_coin", Import("Icons/gold_icon"));
        Add("icon_up", Import("Buttons/Regular/up_arrow"));
        Add("icon_down", entries.First(e => e.key == "ui_cursor_down").sprite);
        Add("icon_left", Import("Buttons/Regular/arrow_button_left_blue"));

        // Aliases: sprite names written by the first install, mapped to their kit role.
        Add("medieval_panel", panel); Add("small_gauge", button); Add("medieval_fill", fill);
        Add("checkbox", rim); Add("normal_name_header", tooltip); Add("timer_bar", fill);
        Add("sword_icon", sword); Add("gem_icon", tome); Add("zone_icon_shield", shield);

        theme.bodyFont = FontAsset("Roboto-Medium");
        theme.headingFont = FontAsset("vinque");
        TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
        if (theme.bodyFont != null && fallback != null)
            theme.bodyFont.fallbackFontAssetTable = new List<TMP_FontAsset> { fallback };
        if (theme.headingFont != null)
            theme.headingFont.fallbackFontAssetTable = new List<TMP_FontAsset> { theme.bodyFont, fallback }.Where(f => f != null).ToList();
        theme.pixelScale = 3f;
        theme.sprites = entries.ToArray();
        EditorUtility.SetDirty(theme);
        AssetDatabase.SaveAssets();
    }

    // Dynamic TMP font asset next to the TTF (glyphs are added as text needs them).
    static TMP_FontAsset FontAsset(string name)
    {
        string path = Fonts + name + " SDF.asset";
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
        if (existing != null) return existing;
        Font source = AssetDatabase.LoadAssetAtPath<Font>(Fonts + name + ".ttf");
        if (source == null) return null;
        TMP_FontAsset asset = TMP_FontAsset.CreateFontAsset(source, 64, 6, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
        asset.name = name + " SDF";
        AssetDatabase.CreateAsset(asset, path);
        asset.atlasTextures[0].name = name + " SDF Atlas";
        AssetDatabase.AddObjectToAsset(asset.atlasTextures[0], asset);
        asset.material.name = name + " SDF Material";
        AssetDatabase.AddObjectToAsset(asset.material, asset);
        EditorUtility.SetDirty(asset);
        AssetDatabase.SaveAssets();
        return asset;
    }

    static Sprite SubSprite(MedievalUITheme theme, string name, Texture2D texture, Rect rect, Vector4 border)
    {
        Sprite existing = AssetDatabase.LoadAllAssetsAtPath(ThemePath).OfType<Sprite>().FirstOrDefault(s => s.name == name);
        if (existing != null && existing.rect == rect && existing.border == border) return existing;
        Sprite sprite = Sprite.Create(texture, rect, new Vector2(0.5f, 0.5f), 100, 0, SpriteMeshType.FullRect, border);
        sprite.name = name;
        if (existing != null)
        {
            // Update the sprite data while preserving its local file ID in authored canvases.
            EditorUtility.CopySerialized(sprite, existing);
            Object.DestroyImmediate(sprite);
            EditorUtility.SetDirty(existing);
            return existing;
        }
        AssetDatabase.AddObjectToAsset(sprite, theme);
        return sprite;
    }

    // Same as Install for one root, without saving (used by preview captures).
    public static void PreviewTheme(GameObject root)
    {
        MedievalUITheme.Apply(root);
        Polish(root);
    }

    static void Polish(GameObject root)
    {
        MedievalMinigameUIEditor.Apply(root);
        foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
        {
            if (canvas.renderMode == RenderMode.WorldSpace) continue;
            canvas.pixelPerfect = true;
            CanvasScaler scaler = canvas.GetComponent<CanvasScaler>();
            if (scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize)
                scaler.matchWidthOrHeight = 0.5f;
        }
        Transform menu = Find(root, "MainMenuCanvas");
        if (menu != null) PolishMenu(menu);
        foreach (RectTransform rect in root.GetComponentsInChildren<RectTransform>(true))
        {
            switch (rect.name.Trim())
            {
                case "ConfirmationWindow":
                    MedievalUITheme.SetImage(EnsureImage(rect), MedievalUITheme.Resolve("ui_panel"));
                    rect.sizeDelta = new Vector2(760, 340);
                    break;
                case "Inventory Window":
                    MedievalUITheme.SetImage(EnsureImage(rect), MedievalUITheme.Resolve("ui_panel"));
                    TMP_Text title = Find(rect.gameObject, "Tittle Text")?.GetComponent<TMP_Text>();
                    if (title != null)
                    {
                        title.text = "Inventory";
                        title.enableAutoSizing = false;
                        title.fontSize = 32;
                        title.color = MedievalUITheme.Gold;
                        Place(title.rectTransform, new Vector2(0.5f, 1), new Vector2(0.5f, 0.5f), new Vector2(0, -45), new Vector2(600, 52));
                    }
                    Decorate(rect, "InventoryEmblem", "icon_inventory", new Vector2(-500, 302), new Vector2(60, 48));
                    break;
                case "DialoguePanel":
                    rect.sizeDelta = new Vector2(1200, 210);
                    rect.anchoredPosition = new Vector2(0, 44);
                    Transform speaker = Find(rect.gameObject, "SpeakerText");
                    if (speaker != null)
                    {
                        Place((RectTransform)speaker, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -18), new Vector2(1000, 36));
                        speaker.GetComponent<TMP_Text>().color = MedievalUITheme.Gold;
                    }
                    Transform dialogue = Find(rect.gameObject, "DialogueText");
                    if (dialogue != null)
                    {
                        var text = dialogue.GetComponent<TMP_Text>();
                        text.fontSize = 27;
                        text.color = MedievalUITheme.Parchment;
                        Place((RectTransform)dialogue, new Vector2(0, 1), new Vector2(0, 1), new Vector2(32, -62), new Vector2(1136, 98));
                    }
                    TMP_Text hint = rect.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == "Text (TMP)");
                    if (hint != null)
                    {
                        hint.fontSize = 18;
                        hint.alignment = TextAlignmentOptions.Right;
                        Place(hint.rectTransform, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-30, 16), new Vector2(200, 28));
                        var presenter = rect.GetComponent<CutsceneSubtitlePresenter>();
                        if (presenter != null)
                        {
                            var serialized = new SerializedObject(presenter);
                            serialized.FindProperty("continueIndicatorText").objectReferenceValue = hint;
                            serialized.ApplyModifiedPropertiesWithoutUndo();
                        }
                    }
                    break;
                case "InventorySlot":
                    MedievalUITheme.SetImage(rect.GetComponent<Image>(), MedievalUITheme.Resolve("ui_slot"));
                    break;
                case "SelectedFrame":
                case "SymbolFrame":
                    MedievalUITheme.SetImage(rect.GetComponent<Image>(), MedievalUITheme.Resolve("ui_chip_rim"));
                    if (rect.GetComponent<Image>() != null) rect.GetComponent<Image>().raycastTarget = false;
                    break;
                case "Interaction Text":
                    TMP_Text prompt = rect.GetComponent<TMP_Text>();
                    if (prompt != null) { prompt.color = MedievalUITheme.Parchment; prompt.fontSize = 26; }
                    break;
                case "LoadingSlider":
                    Slider loading = rect.GetComponent<Slider>();
                    if (loading != null)
                    {
                        loading.interactable = false;
                        if (loading.handleRect != null) loading.handleRect.gameObject.SetActive(false);
                    }
                    break;
            }
        }
    }

    static void PolishMenu(Transform menu)
    {
        Transform background = menu.Find("Background");
        if (background != null)
        {
            Image image = EnsureImage((RectTransform)background);
            image.color = new Color32(11, 15, 28, 255);
        }
        TMP_Text title = menu.Find("GameTitle")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            title.text = "White Nights";
            title.enableAutoSizing = false;
            title.fontSize = 104;
            title.fontStyle = FontStyles.Normal;
            title.lineSpacing = 8;
            title.color = MedievalUITheme.Gold;
            title.alignment = TextAlignmentOptions.Center;
            Place(title.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, 250), new Vector2(1000, 180));
        }
        Decorate(menu, "MenuCrest", "icon_brighten", new Vector2(0, 404), new Vector2(96, 96));
        Image plate = Decorate(menu, "MenuFrame", "standing_frame", new Vector2(0, -65), new Vector2(540, 432));
        plate.transform.SetSiblingIndex(background != null ? background.GetSiblingIndex() + 1 : 0);
        Transform buttons = menu.Find("MainButtons");
        if (buttons != null)
        {
            Place((RectTransform)buttons, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, -65), new Vector2(408, 282));
            VerticalLayoutGroup layout = buttons.GetComponent<VerticalLayoutGroup>();
            if (layout != null)
            {
                layout.spacing = 18;
                layout.padding = new RectOffset(0, 0, 0, 0);
                layout.childControlWidth = layout.childControlHeight = true;
                layout.childForceExpandWidth = true;
                layout.childForceExpandHeight = false;
            }
            foreach (Button button in buttons.GetComponentsInChildren<Button>(true))
            {
                LayoutElement element = button.GetComponent<LayoutElement>() ?? button.gameObject.AddComponent<LayoutElement>();
                element.preferredHeight = element.minHeight = 82;
                TMP_Text label = button.GetComponentInChildren<TMP_Text>(true);
                if (label != null)
                {
                    label.fontSize = 28;
                    label.fontStyle = FontStyles.Bold;
                    if (label.text == "EXIT") label.text = "Exit";
                }
            }
        }
        Transform save = menu.Find("SaveInfoText");
        if (save != null) Place((RectTransform)save, Vector2.one * 0.5f, Vector2.one * 0.5f, new Vector2(0, -342), new Vector2(860, 64));
    }

    static Image EnsureImage(RectTransform rect) => rect.GetComponent<Image>() ?? rect.gameObject.AddComponent<Image>();

    static Transform Find(GameObject root, string name) => root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

    static void Place(RectTransform rect, Vector2 anchor, Vector2 pivot, Vector2 position, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = pivot;
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        rect.localScale = Vector3.one;
    }

    static Image Decorate(Transform parent, string name, string sprite, Vector2 position, Vector2 size)
    {
        Transform existing = parent.Find("Medieval_" + name);
        Image image;
        if (existing != null) image = existing.GetComponent<Image>();
        else
        {
            var go = new GameObject("Medieval_" + name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            image = go.GetComponent<Image>();
        }
        MedievalUITheme.SetImage(image, MedievalUITheme.Resolve(sprite));
        image.raycastTarget = false;
        image.preserveAspect = image.type == Image.Type.Simple;
        Place(image.rectTransform, Vector2.one * 0.5f, Vector2.one * 0.5f, position, size);
        return image;
    }
}

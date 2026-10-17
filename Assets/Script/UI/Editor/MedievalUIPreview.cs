using System;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

/// <summary>Render actual installed canvases in disposable scenes, without touching saves.</summary>
public static class MedievalUIPreview
{
    const string Folder = "Artifacts/MedievalUI/Preview";

    // ON: tema dan polish installer diterapkan ke salinan pratinjau sebelum dirender,
    // jadi tampilan baru bisa dicek tanpa menyimpan scene atau prefab.
    public static bool ThemeCopies;

    static void Themed(GameObject root)
    {
        if (ThemeCopies) MedievalUIInstaller.PreviewTheme(root);
    }

    [MenuItem("Tools/UI/Capture Medieval UI Previews")]
    public static void Capture()
    {
        Directory.CreateDirectory(Folder);
        CaptureMenu(1920, 1080);
        CaptureMenu(1280, 960);
        CapturePersistent("inventory", 1920, 1080);
        CapturePersistent("dialogue", 1920, 1080);
        CapturePersistent("pickup", 1920, 1080);
        CapturePersistent("inventory", 1280, 960);
        foreach (string path in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefab/Canvas" }).Select(AssetDatabase.GUIDToAssetPath))
            CapturePrefab(path);
        File.WriteAllText("Artifacts/MedievalUI/battle-previews.txt", BattleCanvasPreview.Capture(Folder + "/Battle"));
        File.WriteAllText("Artifacts/MedievalUI/satchel-preview.txt", LanternworksTools.CaptureSatchel(Folder));
        File.WriteAllText("Artifacts/MedievalUI/results-preview.txt", LevelingTools.CaptureResults(Folder));
        Validate();
    }

    static void CaptureMenu(int width, int height)
    {
        Scene scene = EditorSceneManager.OpenPreviewScene("Assets/Scenes/Mainmenu.unity");
        try
        {
            GameObject root = scene.GetRootGameObjects().First(r => r.name == "MainMenuCanvas");
            Themed(root);
            root.transform.Find("NewGameConfirmationPanel").gameObject.SetActive(false);
            root.transform.Find("ExitConfirmationPanel").gameObject.SetActive(false);
            foreach (GameObject other in scene.GetRootGameObjects()) if (other != root) other.SetActive(false);
            Render(scene, root, "menu-" + width + "x" + height, width, height);
            if (width == 1920)
            {
                root.transform.Find("NewGameConfirmationPanel").gameObject.SetActive(true);
                Render(scene, root, "confirmation", width, height);
            }
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void CapturePersistent(string state, int width, int height)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/PersistentGameSystems.prefab"), scene);
            Themed(root);
            Transform canvas = root.transform.Find("Canvas");
            foreach (Transform child in canvas) child.gameObject.SetActive(false);
            string panelName = state == "inventory" ? "Inventory Panel" : state == "dialogue" ? "DialoguePanel" : "Item Pickup Popup";
            Transform panel = canvas.Find(panelName);
            panel.gameObject.SetActive(true);
            foreach (CanvasGroup group in panel.GetComponentsInChildren<CanvasGroup>(true)) group.alpha = 1;
            if (state == "dialogue")
            {
                SetText(panel, "SpeakerText", "Wren");
                SetText(panel, "DialogueText", "Malam belum berakhir. Kita masih punya satu cerita untuk dibawa pulang.");
            }
            else if (state == "pickup")
            {
                SetText(panel, "Item Name Text", "Bekal Perjalanan");
                SetText(panel, "Item Description", "Simpan baik-baik. Perjalanan kita masih panjang.");
                SetText(panel, "Item Amount", "x 2");
                Image icon = panel.GetComponentsInChildren<Image>(true).First(i => i.name == "Item Icon");
                icon.sprite = MedievalUITheme.Resolve("icon_inventory"); icon.preserveAspect = true;
            }
            else
            {
                Transform grid = panel.GetComponentsInChildren<Transform>(true).First(t => t.name == "Item Grid");
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/InventorySlot.prefab");
                string[] icons = { "icon_inventory", "icon_skill", "icon_attack", "icon_defend", "icon_quest", "icon_coin" };
                for (int i = 0; i < icons.Length; i++)
                {
                    GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                    slot.transform.SetParent(grid, false);
                    Image icon = slot.transform.Find("Icon").GetComponent<Image>();
                    icon.sprite = MedievalUITheme.Resolve(icons[i]); icon.preserveAspect = true;
                    slot.transform.Find("SelectedFrame").gameObject.SetActive(i == 0);
                    SetText(slot.transform, "Amount", i == 0 ? "2" : "");
                }
            }
            Render(scene, canvas.gameObject, state + "-" + width + "x" + height, width, height);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void CapturePrefab(string path)
    {
        Scene scene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject root = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            Themed(root);
            root.SetActive(true);
            foreach (Transform child in root.transform) child.gameObject.SetActive(true);
            foreach (CanvasGroup group in root.GetComponentsInChildren<CanvasGroup>(true)) group.alpha = 1;
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                if (t.name.Trim() == "HintOverlay" && t.GetComponent<CanvasGroup>() != null) t.GetComponent<CanvasGroup>().alpha = 0;
            PreviewMinigameContent(root, scene);
            // Slots spawned by the preview content (dials, tiles) get the theme too.
            Themed(root);
            Render(scene, root, Path.GetFileNameWithoutExtension(path), 1920, 1080);
        }
        finally { EditorSceneManager.ClosePreviewScene(scene); }
    }

    static void SetText(Transform root, string name, string value)
    {
        TMP_Text text = root.GetComponentsInChildren<TMP_Text>(true).FirstOrDefault(t => t.name == name);
        if (text != null) { text.text = value; text.maxVisibleCharacters = int.MaxValue; }
    }

    static void PreviewMinigameContent(GameObject root, Scene scene)
    {
        RectTransform Find(string name) => root.GetComponentsInChildren<RectTransform>(true).FirstOrDefault(t => t.name.Trim() == name);
        RectTransform prompts = Find("QTE Icons Parent");
        if (prompts != null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/QTE Prompt Icon.prefab");
            string[] keys = { "icon_up", "icon_left", "icon_down", "ui_cursor" };
            for (int i = 0; i < keys.Length; i++)
            {
                GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                slot.transform.SetParent(prompts, false);
                QTEPromptIconUI prompt = slot.GetComponent<QTEPromptIconUI>();
                prompt.Setup(MedievalUITheme.Resolve(keys[i]), "WASD"[i].ToString());
                if (i == 0) prompt.SetCurrent();
            }
            Find("Countdown Text")?.gameObject.SetActive(false);
            SetText(root.transform, "Progress Text", "QTE 1 / 4");
            SetText(root.transform, "Timer Text", "2.4s");
            Slider timer = Find("Timer Slider")?.GetComponent<Slider>();
            if (timer != null) timer.normalizedValue = 0.8f;
        }
        RectTransform dials = Find("DialParent");
        if (dials != null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/DialSlot.prefab");
            string[] keys = { "icon_skill", "icon_attack", "icon_defend", "icon_coin" };
            for (int i = 0; i < keys.Length; i++)
            {
                GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                slot.transform.SetParent(dials, false);
                Image symbol = slot.GetComponentsInChildren<Image>(true).FirstOrDefault(image => image.name == "SymbolImage");
                if (symbol != null) { symbol.sprite = MedievalUITheme.Resolve(keys[i]); symbol.color = Color.white; symbol.preserveAspect = true; }
            }
        }
        RectTransform grid = Find("GridArea");
        if (grid != null)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/PuzzlePieceSlot.prefab");
            for (int i = 0; i < 9; i++)
            {
                GameObject slot = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                slot.transform.SetParent(grid, false);
                // Sample tiles only; the real scene's clue sprites are deliberately unchanged.
                Image tile = slot.GetComponent<Image>();
                if (tile != null) { tile.sprite = MedievalUITheme.Resolve("ui_panel"); tile.type = Image.Type.Sliced; tile.color = Color.white; }
            }
        }
    }

    static void Render(Scene scene, GameObject root, string name, int width, int height)
    {
        var cameraObject = new GameObject("MedievalPreviewCamera", typeof(Camera));
        SceneManager.MoveGameObjectToScene(cameraObject, scene);
        Camera camera = cameraObject.GetComponent<Camera>();
        camera.scene = scene;
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color32(23, 31, 39, 255);
        camera.orthographic = true;
        camera.transform.position = new Vector3(0, 0, -10);
        camera.nearClipPlane = 0.1f;
        camera.farClipPlane = 100;
        camera.aspect = width / (float)height;
        foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
        }
        var target = new RenderTexture(width, height, 24);
        var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        camera.targetTexture = target;
        try
        {
            Canvas.ForceUpdateCanvases();
            foreach (TMP_Text text in root.GetComponentsInChildren<TMP_Text>(true)) text.ForceMeshUpdate(true);
            foreach (Canvas canvas in root.GetComponentsInChildren<Canvas>(true))
                LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)canvas.transform);
            Canvas.ForceUpdateCanvases();
            var request = new RenderPipeline.StandardRequest { destination = target };
            if (RenderPipeline.SupportsRenderRequest(camera, request)) RenderPipeline.SubmitRenderRequest(camera, request);
            else camera.Render();
            RenderTexture.active = target;
            texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            texture.Apply();
            File.WriteAllBytes(Folder + "/" + name + ".png", texture.EncodeToPNG());
        }
        finally
        {
            RenderTexture.active = previous;
            camera.targetTexture = null;
            target.Release();
            Object.DestroyImmediate(texture);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(cameraObject);
        }
    }

    public static void Validate()
    {
        var report = new StringBuilder();
        MedievalUITheme theme = MedievalUITheme.Current;
        if (theme == null) throw new InvalidOperationException("Theme resource is missing.");
        foreach (MedievalUITheme.Entry entry in theme.sprites)
        {
            if (entry.sprite == null) throw new InvalidOperationException("Missing sprite " + entry.key);
            string path = AssetDatabase.GetAssetPath(entry.sprite.texture);
            // Pack sprites, or the White Nights kit drawn in the pack's style.
            if (!path.StartsWith("Assets/Pixelart_Medieval_UI_Pack/") && !path.StartsWith("Assets/UI/WhiteNights/"))
                throw new InvalidOperationException("Sprite not from pack or kit: " + entry.key);
            if (entry.sprite.texture.filterMode != FilterMode.Point) throw new InvalidOperationException("Non-pixel import: " + entry.key);
        }
        report.AppendLine($"PASS: {theme.sprites.Length} theme bindings reference pack/kit textures, with Point filtering.");
        foreach (string path in new[] { "Assets/Character/InventorySlot.prefab", "Assets/Battle/Arrow.prefab" })
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException("Missing prefab " + path);
            foreach (QTEArrowUI arrow in prefab.GetComponentsInChildren<QTEArrowUI>(true))
                if (arrow.upSprite == null || arrow.downSprite == null || arrow.leftSprite == null || arrow.rightSprite == null)
                    throw new InvalidOperationException("Incomplete QTE direction sprites.");
            report.AppendLine("PASS: " + path);
        }
        report.AppendLine("Previews render actual authored assets in disposable preview scenes; no save-game progress is changed.");
        Scene testScene = EditorSceneManager.NewPreviewScene();
        try
        {
            GameObject dial = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefab/DialSlot.prefab"), testScene);
            DialSlotUI controller = dial.GetComponent<DialSlotUI>();
            var symbols = new System.Collections.Generic.List<Sprite> { theme.Get("icon_skill"), theme.Get("icon_attack") };
            int changes = 0;
            // Exercise runtime listener registration directly in the disposable editor scene.
            // SendMessage dispatches native lifecycle messages too and asserts in edit mode.
            typeof(DialSlotUI).GetMethod("Awake", System.Reflection.BindingFlags.Instance |
                System.Reflection.BindingFlags.NonPublic).Invoke(controller, null);
            controller.Setup(symbols, 0, () => changes++);
            var serialized = new SerializedObject(controller);
            Button up = (Button)serialized.FindProperty("upButton").objectReferenceValue;
            Button down = (Button)serialized.FindProperty("downButton").objectReferenceValue;
            Image symbol = (Image)serialized.FindProperty("symbolImage").objectReferenceValue;
            up.onClick.Invoke();
            if (controller.SymbolIndex != 1 || symbol.sprite != symbols[1]) throw new InvalidOperationException("Dial Up binding failed.");
            up.onClick.Invoke();
            if (controller.SymbolIndex != 0) throw new InvalidOperationException("Dial wrap failed.");
            down.onClick.Invoke();
            if (controller.SymbolIndex != 1 || changes != 3) throw new InvalidOperationException("Dial Down binding failed.");
            if (symbol.transform.parent.name != "SymbolFrame") throw new InvalidOperationException("Dial icon escaped its frame.");
            report.AppendLine("PASS: dial Up/Down clicks, symbol refresh, wrap-around and change callbacks after prefab styling.");
        }
        finally { EditorSceneManager.ClosePreviewScene(testScene); }
        File.WriteAllText("Artifacts/MedievalUI/validation.txt", report.ToString());
    }
}

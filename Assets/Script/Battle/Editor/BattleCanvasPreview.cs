using System.Collections.Generic;
using System.IO;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Render scene Battle + Battle Canvas baru dengan data contoh (tanpa Play mode)
/// untuk mengecek tampilan UI. Canvas dibangun di preview scene dengan
/// BattleCanvasBuilder.Create, jadi scene yang terbuka tidak berubah.
/// Hasil: command.png (giliran Wren), skill.png (daftar skill + banner
/// sergapan), target.png (memilih musuh), victory.png.
/// </summary>
public static class BattleCanvasPreview
{
    const string BattleScene = "Assets/Scenes/Battle.unity";
    const int Width = 1920, Height = 1080;

    static readonly string[] DefaultLineup =
    {
        "Assets/Battle/Monster/prefabs/Forest Moth.prefab",
        "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab",
        "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab",
    };

    public static string Capture(string folder, BattleEncounterData encounter = null)
    {
        Directory.CreateDirectory(folder);
        var log = new System.Text.StringBuilder();

        foreach (string variant in new[] { "command", "skill", "target", "victory" })
        {
            Scene scene = EditorSceneManager.OpenPreviewScene(BattleScene);
            try
            {
                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (root.GetComponent<Canvas>() != null && root.name.StartsWith("BattleCanvas")) Object.DestroyImmediate(root);
                }

                BattleSetup setup = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<BattleSetup>(true)).First();
                Camera camera = setup.battleCamera;
                camera.scene = scene;

                var party = new List<GameObject>();
                for (int i = 0; i < setup.playerPrefabs.Length && i < setup.playerSpawns.Length; i++)
                    party.Add(Place(setup.playerPrefabs[i], setup.playerSpawns[i].position, scene));

                if (encounter == null)
                {
                    // Contoh 3 musuh campur dengan formasi otomatis (tidak disimpan).
                    encounter = ScriptableObject.CreateInstance<BattleEncounterData>();
                    encounter.hideFlags = HideFlags.DontSave;
                    encounter.enemyPrefabs = DefaultLineup.Select(AssetDatabase.LoadAssetAtPath<GameObject>).ToList();
                    BattleFormationBuilder.Arrangement arrangement = BattleFormationBuilder.AutoArrange(setup, encounter.enemyPrefabs);
                    encounter.formation = arrangement.positions;
                    encounter.formationScale = arrangement.scale;
                }

                List<GameObject> enemyPrefabs = encounter.enemyPrefabs;
                var enemies = new List<GameObject>();
                for (int i = 0; i < enemyPrefabs.Count; i++)
                {
                    GameObject enemy = Place(enemyPrefabs[i], BattleFormation.SpawnPosition(setup, encounter, i), scene);
                    BattleFormation.ApplyScale(enemy, BattleFormation.Scale(encounter));
                    enemies.Add(enemy);
                }

                GameObject canvasObject = BattleCanvasBuilder.Create(scene, null);
                var canvas = canvasObject.GetComponent<Canvas>();
                // Di game canvas-nya Overlay (selalu di atas); di preview dirender
                // lewat kamera, jadi diberi sorting order tertinggi supaya tidak
                // tertimpa sprite.
                canvas.renderMode = RenderMode.ScreenSpaceCamera;
                canvas.worldCamera = camera;
                canvas.planeDistance = camera.nearClipPlane + 0.5f;
                canvas.sortingOrder = 32000;
                camera.aspect = Width / (float)Height;

                var ui = canvasObject.GetComponent<BattleUIController>();
                Mock(ui, variant, enemies, camera, canvas);

                string file = Path.Combine(folder, variant + ".png");
                Render(camera, canvasObject, file);
                log.AppendLine(file);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        return log.ToString();
    }

    static GameObject Place(GameObject prefab, Vector3 position, Scene scene)
    {
        if (prefab == null) return null;
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        return go;
    }

    // Mengisi canvas seperti saat battle berjalan (BattleUIController tidak
    // berjalan di mode edit, jadi nilainya ditulis langsung).
    static void Mock(BattleUIController ui, string variant, List<GameObject> enemies, Camera camera, Canvas canvas)
    {
        string[] enemyNames = enemies.Select(e => e != null && e.GetComponent<EnemyBattle>() != null
            ? e.GetComponent<EnemyBattle>().characterName : "Enemy").ToArray();

        ui.roundLabelText.text = variant == "skill" ? "Round 1 - First Strike!" : "Round 2";
        ui.turnLabelText.text = "Turn: Wren";

        var timeline = new List<(string name, bool enemy)> { ("MC", false), ("Wren", false) };
        for (int i = 0; i < enemyNames.Length; i++) timeline.Add((enemyNames[i], true));
        timeline.Insert(3, ("Corin", false));
        FillChips(ui, ui.turnOrderSlots, timeline, 1);
        var next = new List<(string name, bool enemy)>(timeline);
        (next[0], next[2]) = (next[2], next[0]);
        FillChips(ui, ui.nextTurnOrderSlots, next, -1);

        string[] names = { "MC", "Wren", "Corin" };
        int[] hp = { 0, 74, 131 }, maxHp = { 0, 120, 150 };
        float[] trail = { 0f, 0.82f, 0.87f };
        for (int i = 0; i < ui.partyHud.Count; i++)
        {
            BattleUIController.PartyHudSlot slot = ui.partyHud[i];
            slot.nameText.text = names[i];
            bool mc = i == 0;
            slot.hpRoot.SetActive(!mc);
            slot.cooldownText.gameObject.SetActive(mc);
            slot.cooldownText.text = "Heal 2   Tactical Order 1";
            if (!mc)
            {
                float fill = (float)hp[i] / maxHp[i];
                slot.hpFillImage.fillAmount = fill;
                slot.hpFillImage.color = Color.Lerp(ui.partyHpLowColor, ui.partyHpColor, Mathf.InverseLerp(0.15f, 0.45f, fill));
                slot.hpTrailImage.fillAmount = trail[i];
                slot.hpText.text = hp[i] + "/" + maxHp[i];
            }
            slot.turnIndicator.SetActive(i == 1 && variant != "victory");
        }

        int[] enemyHp = { 96, 214, 200, 150, 120 }, enemyMax = { 160, 260, 200, 150, 120 };
        for (int i = 0; i < ui.enemyHud.Count; i++)
        {
            BattleUIController.EnemyHudSlot slot = ui.enemyHud[i];
            bool present = i < enemies.Count && variant != "victory";
            slot.slotRoot.SetActive(present);
            if (!present) continue;
            slot.nameText.text = enemyNames[i];
            slot.hpFillImage.fillAmount = (float)enemyHp[i] / enemyMax[i];
            slot.hpTrailImage.fillAmount = i == 0 ? 0.78f : slot.hpFillImage.fillAmount;
            slot.hpText.text = enemyHp[i] + "/" + enemyMax[i];
            slot.selectedIndicator.SetActive(variant == "target" && i == 1);
        }

        ui.commandPanel.SetActive(variant == "command");
        ui.skillPanel.SetActive(variant == "skill");
        ui.targetPanel.SetActive(variant == "target");
        ui.victoryPanel.SetActive(variant == "victory");
        ui.turnBanner.GetComponent<CanvasGroup>().alpha = variant == "victory" ? 0f : 1f;
        ui.turnBanner.gameObject.SetActive(variant != "target");

        if (variant == "command")
        {
            ui.attackButton.image.sprite = ui.attackButton.spriteState.highlightedSprite;
        }

        if (variant == "skill")
        {
            string[] skills = { "Firebolt", "Frost Lance", "Twin Bolt", "Chain Lightning", "Meteor" };
            string[] status = { "", "", "", "QTE", "CD 2" };
            for (int i = 0; i < ui.skillButtons.Count; i++)
            {
                ui.skillButtons[i].label.text = skills[i];
                ui.skillButtons[i].statusLabel.text = status[i];
                ui.skillButtons[i].button.interactable = i != 4;
                if (i == 4) ui.skillButtons[i].button.image.sprite = ui.skillButtons[i].button.spriteState.disabledSprite;
            }
            ui.skillButtons[1].button.image.sprite = ui.skillButtons[1].button.spriteState.highlightedSprite;
            ui.skillDescriptionText.text = "<color=#F2D48A>Frost Lance</color>\nDamage x1,8 ke satu musuh.";
            ui.advantageBanner.alpha = 1f;
            ui.advantageBannerText.text = "FIRST STRIKE!";
        }

        if (variant == "target" && enemies.Count > 1 && enemies[1] != null)
        {
            ui.targetPromptText.text = "Select an enemy";
            Bounds bounds = enemies[1].GetComponentsInChildren<SpriteRenderer>()
                .Select(r => r.bounds).Aggregate((a, b) => { a.Encapsulate(b); return a; });
            Vector3 top = new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.55f, bounds.center.z);
            Vector3 screen = Vector3.Scale(camera.WorldToViewportPoint(top), new Vector3(Width, Height, 1f));
            screen.y += 26f;
            // Render 16:9 = canvas tepat 1920x1080 (reference resolution).
            ui.targetCursor.gameObject.SetActive(true);
            ui.targetCursor.anchoredPosition = new Vector2(screen.x - Width / 2f, screen.y - Height / 2f);
        }
    }

    static void FillChips(BattleUIController ui, List<TMP_Text> slots, List<(string name, bool enemy)> order, int current)
    {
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

            bool isCurrent = i == current, done = current >= 0 && i < current;
            slots[i].text = BattleUIController.ShortName(order[i].name);
            slots[i].color = isCurrent ? ui.turnOrderActiveColor : done ? ui.turnOrderDoneColor :
                order[i].enemy ? ui.turnOrderEnemyColor : ui.turnOrderIdleColor;
            box.GetComponent<Image>().color = isCurrent ? ui.turnChipActiveColor : done ? ui.turnChipDoneColor :
                order[i].enemy ? ui.turnChipEnemyColor : ui.turnChipPartyColor;
            box.transform.localScale = Vector3.one * (isCurrent ? 1.12f : 1f);
            box.transform.Find("Marker").gameObject.SetActive(isCurrent);
        }
    }

    static void Render(Camera camera, GameObject canvasObject, string file)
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

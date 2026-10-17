using System.Globalization;

/// <summary>
/// Perintah bridge berargumen (format nama|arg1|arg2) untuk pemasangan isi scene.
/// </summary>
public static class SceneSetupCommands
{
    private static float F(string value) => float.Parse(value, CultureInfo.InvariantCulture);

    private static string CheckPlacement(string sceneName)
    {
        UnityEngine.SceneManagement.Scene scene = SceneSetupKit.Open(sceneName);
        var log = new System.Text.StringBuilder();
        try
        {
            var points = new System.Collections.Generic.List<(string, UnityEngine.Vector3)>();
            foreach (var b in SceneSetupKit.All<UnityEngine.MonoBehaviour>(scene))
            {
                if (b == null) continue;
                if (b is RoamingEnemy || b is WorldItemPickup || b is PuzzleItemSocket || b is ExpeditionGoal || b is CutsceneAreaTrigger ||
                    b is QuestObjectiveTrigger || b is HiddenClueReveal || b is StoryNPCActor || b.GetType().Name.EndsWith("Minigame"))
                    points.Add((b.GetType().Name + " " + b.name, b.transform.position));
                if (b is StoryCutsceneDirector director)
                {
                    var so = new UnityEditor.SerializedObject(director);
                    string id = so.FindProperty("cutsceneId").stringValue;
                    var steps = so.FindProperty("steps");
                    for (int i = 0; i < steps.arraySize; i++)
                    {
                        var p = steps.GetArrayElementAtIndex(i).FindPropertyRelative("destinationPoint").objectReferenceValue as UnityEngine.Transform;
                        if (p != null) points.Add((id + "#" + (i + 1), p.position));
                    }
                }
            }

            foreach (var (label, at) in points)
            {
                var hits = UnityEngine.Physics.RaycastAll(at + UnityEngine.Vector3.up * 1.5f, UnityEngine.Vector3.down, 3f, ~0, UnityEngine.QueryTriggerInteraction.Ignore);
                var hit = System.Linq.Enumerable.FirstOrDefault(System.Linq.Enumerable.OrderBy(System.Linq.Enumerable.Where(hits, h => h.collider.gameObject.scene == scene), h => h.distance));
                string floor = hit.collider == null ? "TIDAK ADA LANTAI" : Path(hit.collider.transform);
                // Apakah ada dinding/benda padat menempati titik ini?
                var overlaps = UnityEngine.Physics.OverlapCapsule(at + UnityEngine.Vector3.up * 0.4f, at + UnityEngine.Vector3.up * 1.4f, 0.3f, ~0, UnityEngine.QueryTriggerInteraction.Ignore);
                string blocked = string.Join(", ", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(overlaps, o => o.gameObject.scene == scene && o.GetComponentInParent<RoamingEnemy>() == null && o.GetComponentInParent<TownNPC>() == null), o => o.name));
                log.AppendLine($"{label} @ ({at.x:0.0},{at.y:0.0},{at.z:0.0}) lantai={floor}{(blocked.Length > 0 ? "  TERHALANG: " + blocked : "")}");
            }
        }
        finally
        {
            SceneSetupKit.CloseIfNotActive(scene);
        }

        return log.ToString();
    }

    private static string Path(UnityEngine.Transform t)
    {
        var parts = new System.Collections.Generic.List<string>();
        for (; t != null; t = t.parent) parts.Insert(0, t.name);
        return parts.Count > 3 ? parts[0] + "/" + parts[1] + "/…/" + parts[parts.Count - 1] : string.Join("/", parts);
    }

    public static string Run(string name, string[] args)
    {
        switch (name)
        {
            // capture-topdown|Scene|cx|cz|half|yTop|depth|size|file
            case "capture-topdown":
                return SceneSetupInspect.CaptureTopDown(args[0], F(args[1]), F(args[2]), F(args[3]), F(args[4]), F(args[5]), int.Parse(args[6]), args[7]);

            // check-placement|Scene : lantai di bawah setiap titik pasang.
            case "check-placement":
                return CheckPlacement(args[0]);

            // probe|Scene|x|y|z|step : grid 7x7 titik bebas halangan di sekitar (x, z).
            case "probe":
            {
                var scene = SceneSetupKit.Open(args[0]);
                float x = F(args[1]), y = F(args[2]), z = F(args[3]), step = F(args[4]);
                var log = new System.Text.StringBuilder();
                for (int j = 3; j >= -3; j--)
                {
                    for (int i = -3; i <= 3; i++)
                    {
                        var at = SceneSetupKit.Ground(scene, x + i * step, y, z + j * step);
                        var hits = UnityEngine.Physics.OverlapCapsule(at + UnityEngine.Vector3.up * 0.4f, at + UnityEngine.Vector3.up * 1.4f, 0.35f, ~0, UnityEngine.QueryTriggerInteraction.Ignore);
                        bool blocked = System.Linq.Enumerable.Any(hits, h => h.gameObject.scene == scene && h.GetComponentInParent<TownNPC>() == null && h.GetComponentInParent<RoamingEnemy>() == null && !h.name.StartsWith("MG_"));
                        log.Append(blocked ? " X " : (UnityEngine.Mathf.Abs(at.y - y) > 0.8f ? " ^ " : " . "));
                    }
                    log.AppendLine($"   z={z + j * step:0.0}");
                }
                log.AppendLine($"x dari {x - 3 * step:0.0} ke {x + 3 * step:0.0} (X=terhalang, ^=beda tinggi)");
                return log.ToString();
            }

            // canvas-report|Scene : canvas minigame, panel yang dikendalikan, dan grafik di luar panel.
            case "canvas-report":
            {
                var scene = SceneSetupKit.Open(args[0]);
                var log = new System.Text.StringBuilder();
                foreach (var b in SceneSetupKit.All<UnityEngine.MonoBehaviour>(scene))
                {
                    if (b == null || !b.GetType().Name.EndsWith("Minigame")) continue;
                    var group = new UnityEditor.SerializedObject(b).FindProperty("minigameCanvasGroup")?.objectReferenceValue as UnityEngine.CanvasGroup;
                    log.AppendLine($"{b.GetType().Name} {b.name} enabled={b.enabled} active={b.gameObject.activeInHierarchy} group={(group != null ? Path(group.transform) + " alpha=" + group.alpha : "NULL")}");
                    if (group == null) continue;
                    var canvas = group.GetComponentInParent<UnityEngine.Canvas>(true);
                    var root = canvas != null ? canvas.rootCanvas.transform : group.transform.root;
                    foreach (var graphic in root.GetComponentsInChildren<UnityEngine.UI.Graphic>(true))
                    {
                        if (graphic.transform.IsChildOf(group.transform)) continue;
                        if (!graphic.gameObject.activeInHierarchy || !graphic.enabled) continue;
                        log.AppendLine($"   DI LUAR PANEL & TAMPIL: {Path(graphic.transform)} ({graphic.GetType().Name})");
                    }
                    foreach (var otherGroup in root.GetComponentsInChildren<UnityEngine.CanvasGroup>(true))
                        if (otherGroup != group) log.AppendLine($"   CanvasGroup lain: {Path(otherGroup.transform)} alpha={otherGroup.alpha}");
                }
                SceneSetupKit.CloseIfNotActive(scene);
                return log.ToString();
            }

            // tree|Scene|rootName|depth : hierarki objek root (aktif, komponen UI).
            case "tree":
            {
                var scene = SceneSetupKit.Open(args[0]);
                int depth = int.Parse(args[2]);
                var log = new System.Text.StringBuilder();
                foreach (var root in scene.GetRootGameObjects())
                {
                    if (!root.name.StartsWith(args[1])) continue;
                    void Walk(UnityEngine.Transform t, int level)
                    {
                        var comps = string.Join(",", System.Linq.Enumerable.Select(System.Linq.Enumerable.Where(t.GetComponents<UnityEngine.Component>(), c => c != null && !(c is UnityEngine.Transform)), c => c.GetType().Name));
                        var group = t.GetComponent<UnityEngine.CanvasGroup>();
                        log.AppendLine($"{new string(' ', level * 2)}{t.name} [{(t.gameObject.activeSelf ? "on" : "OFF")}] {comps}{(group != null ? " alpha=" + group.alpha : "")}");
                        if (level < depth) foreach (UnityEngine.Transform c in t) Walk(c, level + 1);
                    }
                    Walk(root.transform, 0);
                }
                SceneSetupKit.CloseIfNotActive(scene);
                return log.ToString();
            }

            // popups|count atau popups|clean : Battle Popup di semua scene yang terbuka.
            case "popups":
            {
                var log = new System.Text.StringBuilder();
                log.AppendLine("Playing: " + UnityEditor.EditorApplication.isPlaying);
                var all = UnityEngine.Resources.FindObjectsOfTypeAll<BattlePopup>();
                foreach (var group in System.Linq.Enumerable.GroupBy(all, p => p.gameObject.scene.IsValid() ? p.gameObject.scene.name : "(tanpa scene)"))
                    log.AppendLine($"{group.Key}: {System.Linq.Enumerable.Count(group)} popup, contoh flags={System.Linq.Enumerable.First(group).gameObject.hideFlags}");
                if (args.Length > 0 && args[0] == "clean" && !UnityEditor.EditorApplication.isPlaying)
                {
                    foreach (var popup in all) if (popup != null && popup.gameObject.scene.IsValid()) UnityEngine.Object.DestroyImmediate(popup.gameObject);
                    log.AppendLine("Dihapus.");
                }
                return log.ToString();
            }

            // vfx-clean : hapus sisa BattleVfxInstance dari semua scene game, lalu simpan.
            case "vfx-clean":
            {
                var log = new System.Text.StringBuilder();
                foreach (string sceneName in new[] { "Village Day", "Forest", "Dungeon 1.1", "Dungeon 1.2", "Dungeon 2.1", "Dungeon 3.1", "Dungeon 4.1", "Dungeon 5.1", "Battle", "Mainmenu" })
                {
                    var scene = SceneSetupKit.Open(sceneName);
                    try
                    {
                        int count = 0;
                        foreach (var vfx in System.Linq.Enumerable.ToList(SceneSetupKit.All<BattleVfxInstance>(scene)))
                        {
                            UnityEngine.Object.DestroyImmediate(vfx.gameObject);
                            count++;
                        }
                        foreach (var popup in System.Linq.Enumerable.ToList(SceneSetupKit.All<BattlePopup>(scene)))
                        {
                            UnityEngine.Object.DestroyImmediate(popup.gameObject);
                            count++;
                        }
                        if (count > 0)
                        {
                            SceneSetupKit.Save(scene);
                            log.AppendLine($"{sceneName}: {count} sisa VFX/popup dihapus");
                        }
                    }
                    finally
                    {
                        SceneSetupKit.CloseIfNotActive(scene);
                    }
                }
                return log.Length > 0 ? log.ToString() : "Tidak ada sisa VFX/popup.";
            }

            case "flow-check":
                return StoryFlowCheck.Run();

            default:
                return "Perintah berargumen tidak dikenal: " + name;
        }
    }
}

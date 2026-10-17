using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pemeriksaan sebelum memasang isi scene: scene yang terbuka/kotor di editor,
/// lalu peta isi tiap scene (director + titik + trigger area, NPC + titik
/// harian, spawn, portal, landmark) untuk menilai apakah penempatannya benar.
/// Hanya membaca. Bridge: editor-state, inspect-story-scenes.
/// </summary>
public static class SceneSetupInspect
{
    private const string Folder = "Artifacts/SceneSetup";

    public static string EditorState()
    {
        var log = new StringBuilder();
        log.AppendLine("Playing: " + EditorApplication.isPlaying);
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            Scene scene = SceneManager.GetSceneAt(i);
            log.AppendLine($"Open: {scene.path} loaded={scene.isLoaded} dirty={scene.isDirty} active={scene == SceneManager.GetActiveScene()}");
        }

        return log.ToString();
    }

    public static string InspectAll(string names)
    {
        Directory.CreateDirectory(Folder);
        var log = new StringBuilder();

        foreach (string name in names.Split(','))
        {
            string path = "Assets/Scenes/" + name.Trim() + ".unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = false;

            if (!scene.IsValid() || !scene.isLoaded)
            {
                scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                opened = true;
            }

            try
            {
                string text = Inspect(scene);
                string file = Path.Combine(Folder, "inspect_" + name.Trim().Replace(' ', '_') + ".txt");
                File.WriteAllText(file, text);
                log.AppendLine(file);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        return log.ToString();
    }

    // Render ortografis tampak atas: x/z pusat, setengah lebar, batas tinggi
    // kamera (yTop) dan kedalaman (depth) supaya scene lain yang terbuka tidak
    // ikut terlihat. Menulis PNG dan daftar label (posisi piksel) untuk dianotasi.
    public static string CaptureTopDown(string sceneName, float cx, float cz, float half, float yTop, float depth, int size, string file)
    {
        string path = "Assets/Scenes/" + sceneName + ".unity";
        Scene scene = SceneManager.GetSceneByPath(path);
        bool opened = false;
        if (!scene.IsValid() || !scene.isLoaded)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            opened = true;
        }

        var cameraObject = new GameObject("TopDownCaptureCamera");
        try
        {
            SceneManager.MoveGameObjectToScene(cameraObject, scene);
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = half;
            camera.aspect = 1f;
            camera.transform.SetPositionAndRotation(new Vector3(cx, yTop, cz), Quaternion.Euler(90f, 0f, 0f));
            camera.nearClipPlane = 0.1f;
            camera.farClipPlane = depth;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.12f, 0.12f, 0.14f);

            var texture = new RenderTexture(size, size, 24);
            camera.targetTexture = texture;
            camera.Render();
            RenderTexture.active = texture;
            var image = new Texture2D(size, size, TextureFormat.RGB24, false);
            image.ReadPixels(new Rect(0, 0, size, size), 0, 0);
            image.Apply();
            RenderTexture.active = null;
            camera.targetTexture = null;
            Directory.CreateDirectory(Path.GetDirectoryName(file));
            File.WriteAllBytes(file, image.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(image);
            texture.Release();

            // Label: NPC, spawn, director, interaksi, landmark bernama penting.
            var labels = new StringBuilder();
            void Label(string kind, string text, Vector3 world)
            {
                Vector3 viewport = camera.WorldToViewportPoint(world);
                if (viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return;
                labels.AppendLine($"{kind}\t{text}\t{viewport.x * size:0}\t{(1f - viewport.y) * size:0}\t{world.y:0.0}");
            }

            GameObject[] roots = scene.GetRootGameObjects();
            foreach (TownNPC npc in roots.SelectMany(r => r.GetComponentsInChildren<TownNPC>(true))) Label("npc", npc.npcId, npc.transform.position);
            foreach (SceneSpawnPoint spawn in roots.SelectMany(r => r.GetComponentsInChildren<SceneSpawnPoint>(true)))
                Label("spawn", new SerializedObject(spawn).FindProperty("spawnId").stringValue, spawn.transform.position);
            foreach (MonoBehaviour b in roots.SelectMany(r => r.GetComponentsInChildren<MonoBehaviour>(true)))
            {
                if (b is PartyDepartureInteraction || b is SleepInteraction || b is ScenePortal || b is ExpeditionGoal || b is RoamingEnemy || b.GetType().Name.EndsWith("Minigame"))
                    Label("int", b.GetType().Name.Replace("Interaction", "").Replace("Minigame", "MG"), b.transform.position);
                if (b is StoryCutsceneDirector director)
                {
                    var dso = new SerializedObject(director);
                    string cid = dso.FindProperty("cutsceneId").stringValue;
                    SerializedProperty steps = dso.FindProperty("steps");
                    for (int i = 0; steps != null && i < steps.arraySize; i++)
                    {
                        var point = steps.GetArrayElementAtIndex(i).FindPropertyRelative("destinationPoint").objectReferenceValue as Transform;
                        if (point != null) Label("pt", cid.Substring(0, Math.Min(6, cid.Length)) + "#" + (i + 1), point.position);
                    }
                }
                if (b is CutsceneAreaTrigger area && area.director != null)
                    Label("area", "AREA " + new SerializedObject(area.director).FindProperty("cutsceneId").stringValue.Substring(0, 6), area.transform.position);
                if (b is QuestObjectiveTrigger quest)
                    Label("q", "Q:" + quest.objectiveId, quest.transform.position);
                if (b is TownNPC townNpc)
                    foreach (TownNPCDaySpot spot in townNpc.daySpots.Where(s => s.point != null))
                        Label("day", townNpc.npcId + ":D" + spot.fromDay, spot.point.position);
                if (b is WorldItemPickup || b is PuzzleItemSocket || b is DoorHingeFixed || b is HiddenClueReveal || b is MinigameUnlockGate)
                    Label("int", b.GetType().Name.Replace("WorldItemPickup", "Item").Replace("MinigameUnlockGate", "Gate") + ":" + b.name, b.transform.position);
                if (b is DungeonMarker marker)
                    Label("mk", marker.type.ToString()[0] + ":" + (marker.note.Length > 24 ? marker.note.Substring(0, 24) : marker.note), marker.transform.position);
            }

            foreach (Transform t in roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)))
            {
                string n = t.name;
                if (n.StartsWith("O_WoodJobBoard") || n.StartsWith("O_Well") || n.StartsWith("O_Chariot") || n.StartsWith("A_Door") ||
                    n.StartsWith("O_Signpost") || n.StartsWith("O_WoodStand") || n.StartsWith("A_Stairs") || n.StartsWith("A_Bridge") || n.StartsWith("Path_"))
                    Label("lm", n, t.position);
            }

            File.WriteAllText(Path.ChangeExtension(file, ".tsv"), labels.ToString());
            return file;
        }
        finally
        {
            UnityEngine.Object.DestroyImmediate(cameraObject);
            if (opened) EditorSceneManager.CloseScene(scene, true);
        }
    }

    private static string V(Vector3 v) => $"({v.x:0.0}, {v.y:0.0}, {v.z:0.0})";

    private static string PathOf(Transform t)
    {
        var parts = new List<string>();
        for (; t != null; t = t.parent) parts.Insert(0, t.name);
        return string.Join("/", parts);
    }

    private static string Inspect(Scene scene)
    {
        var log = new StringBuilder();
        GameObject[] roots = scene.GetRootGameObjects();
        T[] All<T>() where T : Component => roots.SelectMany(r => r.GetComponentsInChildren<T>(true)).ToArray();

        log.AppendLine("# " + scene.path);
        log.AppendLine("Roots: " + string.Join(", ", roots.Select(r => r.name)));

        log.AppendLine("\n## Directors");
        var areas = All<CutsceneAreaTrigger>();
        foreach (StoryCutsceneDirector director in All<StoryCutsceneDirector>())
        {
            var so = new SerializedObject(director);
            string id = so.FindProperty("cutsceneId").stringValue;
            log.AppendLine($"- {id} @ {PathOf(director.transform)} {V(director.transform.position)} active={director.gameObject.activeInHierarchy}");
            log.AppendLine($"  auto={so.FindProperty("playAutomaticallyOnSceneStart").boolValue} once={so.FindProperty("playOnlyOncePerNewGame").boolValue} " +
                           $"stage=[{so.FindProperty("playAtOrAfterStoryStage").intValue},{so.FindProperty("doNotPlayAtOrAfterStoryStage").intValue}) " +
                           $"afterReturn={so.FindProperty("playAfterExpeditionReturn").boolValue} setStage={so.FindProperty("setStoryStageWhenFinished").boolValue}:{so.FindProperty("storyStageAfterCutscene").intValue} " +
                           $"required=[{string.Join(",", director.requiredCutsceneIds ?? Array.Empty<string>())}]");

            SerializedProperty finished = so.FindProperty("onCutsceneFinished.m_PersistentCalls.m_Calls");
            if (finished != null)
            {
                for (int i = 0; i < finished.arraySize; i++)
                {
                    SerializedProperty call = finished.GetArrayElementAtIndex(i);
                    UnityEngine.Object target = call.FindPropertyRelative("m_Target").objectReferenceValue;
                    log.AppendLine($"  onFinished -> {(target != null ? target.name : "null")}.{call.FindPropertyRelative("m_MethodName").stringValue}");
                }
            }

            foreach (CutsceneAreaTrigger area in areas.Where(a => a.director == director))
            {
                var box = area.GetComponent<BoxCollider>();
                log.AppendLine($"  area {PathOf(area.transform)} center={V(area.transform.TransformPoint(box.center))} size={V(Vector3.Scale(box.size, area.transform.lossyScale))}");
            }

            SerializedProperty steps = so.FindProperty("steps");
            for (int i = 0; steps != null && i < steps.arraySize; i++)
            {
                SerializedProperty step = steps.GetArrayElementAtIndex(i);
                var point = step.FindPropertyRelative("destinationPoint")?.objectReferenceValue as Transform;
                if (point == null) continue;
                string actor = step.FindPropertyRelative("actor")?.enumDisplayNames[step.FindPropertyRelative("actor").enumValueIndex] ?? "?";
                string npc = step.FindPropertyRelative("npcId")?.stringValue;
                log.AppendLine($"  step {i + 1} {actor}{(string.IsNullOrEmpty(npc) ? "" : ":" + npc)} -> {point.name} {V(point.position)}");
            }
        }

        log.AppendLine("\n## TownNPC");
        foreach (TownNPC npc in All<TownNPC>())
        {
            log.AppendLine($"- {npc.npcId} @ {PathOf(npc.transform)} {V(npc.transform.position)}");
            foreach (TownNPCDaySpot spot in npc.daySpots)
            {
                log.AppendLine($"  day>={spot.fromDay} {(spot.point != null ? spot.point.name + " " + V(spot.point.position) : "none")} {spot.note}");
            }
        }

        log.AppendLine("\n## Spawn / portal / interaksi");
        foreach (SceneSpawnPoint spawn in All<SceneSpawnPoint>())
            log.AppendLine($"- spawn {new SerializedObject(spawn).FindProperty("spawnId").stringValue} {V(spawn.transform.position)}");
        foreach (ScenePortal portal in All<ScenePortal>())
        {
            var so = new SerializedObject(portal);
            log.AppendLine($"- portal {PathOf(portal.transform)} {V(portal.transform.position)} -> {so.FindProperty("targetSceneName").stringValue}/{so.FindProperty("targetSpawnId").stringValue} minStage={portal.minimumStoryStage}");
        }
        foreach (MonoBehaviour behaviour in All<MonoBehaviour>().Where(b => b != null && (b is PartyDepartureInteraction || b is SleepInteraction || b is ExpeditionGoal || b is StoryStageBarrier || b is ReturnToVillageInteraction || b is RoamingEnemy || b.GetType().Name.EndsWith("Minigame") || b is QuestObjectiveTrigger)))
            log.AppendLine($"- {behaviour.GetType().Name} {PathOf(behaviour.transform)} {V(behaviour.transform.position)}");

        log.AppendLine("\n## DungeonMarker");
        foreach (DungeonMarker marker in All<DungeonMarker>())
            log.AppendLine($"- {marker.type} \"{marker.note}\" {PathOf(marker.transform)} {V(marker.transform.position)}");

        log.AppendLine("\n## Landmark (nama objek level 1-3)");
        foreach (GameObject root in roots)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                int depth = 0;
                for (Transform t = child; t.parent != null; t = t.parent) depth++;
                if (depth > 2) continue;
                if (child.GetComponent<Renderer>() != null && child.childCount == 0) continue;
                log.AppendLine($"  {new string(' ', depth * 2)}{child.name} {V(child.position)} ({child.childCount})");
            }
        }

        return log.ToString();
    }
}

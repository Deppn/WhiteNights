using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

/// <summary>
/// Membuat Animator Controller dan prefab NPC dari satu folder animasi yang
/// berisi enam clip: idle depan, idle belakang, idle samping, jalan depan,
/// jalan belakang, dan jalan samping. Susunan controller sama dengan MC:
/// satu state Locomotion berisi blend tree arah (MoveX, MoveY), dan tiap
/// arah berisi blend tree Speed (0 = idle, 0.5 = jalan).
/// Cara pakai: pilih satu atau beberapa folder di Project window, lalu
/// klik kanan > Noctis > Buat Prefab NPC dari Folder.
/// </summary>
public static class NPCPrefabBuilder
{
    private const string PrefabFolder = "Assets/Prefab/NPC";
    private const string PlayerPrefabPath = "Assets/Character/Char Prefab/Player 1.prefab";

    private enum Slot { IdleFront, IdleBack, IdleSide, WalkFront, WalkBack, WalkSide }

    // Nama clip yang dikenali, setelah huruf kecil dan tanpa spasi, _ atau -.
    private static readonly Dictionary<Slot, string[]> ClipNames = new Dictionary<Slot, string[]>
    {
        { Slot.IdleFront, new[] { "idlef", "idlefront", "idledown", "idlebawah" } },
        { Slot.IdleBack,  new[] { "idleb", "idleback", "idleup", "idleatas" } },
        { Slot.IdleSide,  new[] { "idles", "idleside", "idlesamping" } },
        { Slot.WalkFront, new[] { "front", "walkfront", "walkdown", "walkbawah", "jalanbawah" } },
        { Slot.WalkBack,  new[] { "back", "walkback", "walkup", "walkatas", "jalanatas" } },
        { Slot.WalkSide,  new[] { "side", "walkside", "walksamping", "jalansamping" } }
    };

    [MenuItem("Assets/Noctis/Buat Prefab NPC dari Folder", false, 30)]
    [MenuItem("Tools/Town/Buat Prefab NPC dari Folder Terpilih")]
    private static void BuildFromSelection()
    {
        List<string> folders = SelectedFolders();

        if (folders.Count == 0)
        {
            EditorUtility.DisplayDialog(
                "Pilih folder",
                "Pilih folder animasi NPC di Project window dulu, misalnya " +
                "Assets/Character/Animation/NPC/1. Boleh pilih beberapa folder sekaligus.",
                "OK"
            );

            return;
        }

        int built = 0;

        foreach (string folder in folders)
        {
            if (BuildFolder(folder))
            {
                built++;
            }
        }

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        Debug.Log("[NPC Prefab] Selesai. " + built + " dari " + folders.Count + " folder berhasil dibuat.");
    }

    [MenuItem("Assets/Noctis/Buat Prefab NPC dari Folder", true)]
    private static bool ValidateSelection()
    {
        return SelectedFolders().Count > 0;
    }

    private static List<string> SelectedFolders()
    {
        List<string> folders = new List<string>();

        foreach (Object item in Selection.GetFiltered<Object>(SelectionMode.Assets))
        {
            string path = AssetDatabase.GetAssetPath(item);

            if (AssetDatabase.IsValidFolder(path))
            {
                folders.Add(path);
            }
        }

        return folders;
    }

    private static bool BuildFolder(string folder)
    {
        string folderName = Path.GetFileName(folder);
        Dictionary<Slot, AnimationClip> clips = FindClips(folder, out List<string> missing);

        if (missing.Count > 0)
        {
            Debug.LogError(
                "[NPC Prefab] Folder " + folder + " belum lengkap. Clip yang tidak ditemukan: " +
                string.Join(", ", missing) + ". Nama yang dikenali mis. Idlef, Idleb, Idles, Front, Back, Side."
            );

            return false;
        }

        foreach (AnimationClip clip in clips.Values)
        {
            EnsureLooping(clip);
        }

        AnimatorController controller = BuildController(folder, folderName, clips);

        if (controller == null)
        {
            return false;
        }

        Sprite firstSprite = FirstSprite(clips[Slot.IdleFront]);

        if (firstSprite == null)
        {
            Debug.LogError("[NPC Prefab] Clip " + clips[Slot.IdleFront].name + " tidak berisi sprite.");
            return false;
        }

        return BuildPrefab(folderName, controller, firstSprite);
    }

    private static Dictionary<Slot, AnimationClip> FindClips(string folder, out List<string> missing)
    {
        Dictionary<Slot, AnimationClip> result = new Dictionary<Slot, AnimationClip>();

        foreach (string guid in AssetDatabase.FindAssets("t:AnimationClip", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            // Hanya clip di folder itu sendiri, bukan subfolder.
            if (Path.GetDirectoryName(path).Replace('\\', '/') != folder)
            {
                continue;
            }

            AnimationClip clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
            string key = Normalize(clip.name);

            foreach (KeyValuePair<Slot, string[]> pair in ClipNames)
            {
                if (!result.ContainsKey(pair.Key) && System.Array.IndexOf(pair.Value, key) >= 0)
                {
                    result[pair.Key] = clip;
                }
            }
        }

        missing = new List<string>();

        foreach (Slot slot in ClipNames.Keys)
        {
            if (!result.ContainsKey(slot))
            {
                missing.Add(slot.ToString());
            }
        }

        return result;
    }

    private static string Normalize(string name)
    {
        return name.ToLowerInvariant().Replace(" ", string.Empty).Replace("_", string.Empty).Replace("-", string.Empty);
    }

    private static void EnsureLooping(AnimationClip clip)
    {
        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);

        if (settings.loopTime)
        {
            return;
        }

        settings.loopTime = true;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        Debug.Log("[NPC Prefab] Loop Time dinyalakan pada clip " + clip.name + ".");
    }

    private static AnimatorController BuildController(
        string folder,
        string folderName,
        Dictionary<Slot, AnimationClip> clips)
    {
        AnimatorController controller = null;

        foreach (string guid in AssetDatabase.FindAssets("t:AnimatorController", new[] { folder }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (Path.GetDirectoryName(path).Replace('\\', '/') == folder)
            {
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
                break;
            }
        }

        if (controller == null)
        {
            controller = AnimatorController.CreateAnimatorControllerAtPath(
                folder + "/NPC_" + folderName + ".controller"
            );
        }

        AnimatorStateMachine machine = controller.layers[0].stateMachine;

        if (machine.states.Length > 0)
        {
            bool rebuild = EditorUtility.DisplayDialog(
                "Controller sudah berisi",
                controller.name + " sudah punya " + machine.states.Length +
                " state. Susun ulang dengan blend tree NPC? State lama akan dihapus.",
                "Susun ulang",
                "Lewati folder ini"
            );

            if (!rebuild)
            {
                return null;
            }

            foreach (ChildAnimatorState child in machine.states)
            {
                machine.RemoveState(child.state);
            }
        }

        EnsureParameter(controller, "MoveX", 0f);
        EnsureParameter(controller, "MoveY", -1f);
        EnsureParameter(controller, "Speed", 0f);

        AnimatorState locomotion = controller.CreateBlendTreeInController("Locomotion", out BlendTree root, 0);
        machine.defaultState = locomotion;

        root.blendType = BlendTreeType.SimpleDirectional2D;
        root.blendParameter = "MoveX";
        root.blendParameterY = "MoveY";

        // Arah sama dengan MC: bawah (0,-1), atas (0,1), samping kanan dan kiri
        // memakai clip samping yang sama. Sprite dibalik oleh skrip.
        AddDirection(controller, root, "Front", new Vector2(0f, -1f), clips[Slot.IdleFront], clips[Slot.WalkFront]);
        AddDirection(controller, root, "Back", new Vector2(0f, 1f), clips[Slot.IdleBack], clips[Slot.WalkBack]);
        AddDirection(controller, root, "Side Right", new Vector2(1f, 0f), clips[Slot.IdleSide], clips[Slot.WalkSide]);
        AddDirection(controller, root, "Side Left", new Vector2(-1f, 0f), clips[Slot.IdleSide], clips[Slot.WalkSide]);

        EditorUtility.SetDirty(controller);
        Debug.Log("[NPC Prefab] Controller " + AssetDatabase.GetAssetPath(controller) + " disusun.", controller);

        return controller;
    }

    private static void EnsureParameter(AnimatorController controller, string name, float defaultValue)
    {
        AnimatorControllerParameter[] parameters = controller.parameters;

        for (int i = 0; i < parameters.Length; i++)
        {
            if (parameters[i].name == name)
            {
                parameters[i].type = AnimatorControllerParameterType.Float;
                parameters[i].defaultFloat = defaultValue;
                controller.parameters = parameters;
                return;
            }
        }

        controller.AddParameter(new AnimatorControllerParameter
        {
            name = name,
            type = AnimatorControllerParameterType.Float,
            defaultFloat = defaultValue
        });
    }

    private static void AddDirection(
        AnimatorController controller,
        BlendTree root,
        string name,
        Vector2 position,
        AnimationClip idle,
        AnimationClip walk)
    {
        BlendTree tree = new BlendTree
        {
            name = name,
            blendType = BlendTreeType.Simple1D,
            blendParameter = "Speed",
            useAutomaticThresholds = false,
            hideFlags = HideFlags.HideInHierarchy
        };

        AssetDatabase.AddObjectToAsset(tree, controller);

        tree.AddChild(idle, 0f);
        tree.AddChild(walk, 0.5f);

        // Belum ada animasi lari, jadi nilai 1 tetap memakai animasi jalan.
        tree.AddChild(walk, 1f);

        root.AddChild(tree, position);
    }

    private static Sprite FirstSprite(AnimationClip clip)
    {
        foreach (EditorCurveBinding binding in AnimationUtility.GetObjectReferenceCurveBindings(clip))
        {
            if (binding.propertyName != "m_Sprite")
            {
                continue;
            }

            ObjectReferenceKeyframe[] keys = AnimationUtility.GetObjectReferenceCurve(clip, binding);

            if (keys.Length > 0 && keys[0].value is Sprite sprite)
            {
                return sprite;
            }
        }

        return null;
    }

    private static bool BuildPrefab(string folderName, AnimatorController controller, Sprite sprite)
    {
        if (!AssetDatabase.IsValidFolder(PrefabFolder))
        {
            Directory.CreateDirectory(PrefabFolder);
            AssetDatabase.Refresh();
        }

        string prefabPath = PrefabFolder + "/NPC_" + folderName + ".prefab";

        if (File.Exists(prefabPath) && !EditorUtility.DisplayDialog(
                "Prefab sudah ada",
                prefabPath + " sudah ada. Timpa? Pengaturan yang kamu ubah di prefab itu akan hilang.",
                "Timpa",
                "Lewati"))
        {
            return false;
        }

        GameObject root = new GameObject("NPC_" + folderName);

        try
        {
            float spriteHeight = sprite.bounds.size.y;

            // Tubuh NPC: collider supaya tidak ditembus pemain, dan Rigidbody
            // kinematic karena collider ini bergerak saat NPC berjalan.
            CapsuleCollider body = root.AddComponent<CapsuleCollider>();
            body.radius = Mathf.Clamp(sprite.bounds.size.x * 0.35f, 0.15f, 0.4f);
            body.height = Mathf.Max(spriteHeight, body.radius * 2f);
            body.center = new Vector3(0f, body.height * 0.5f, 0f);

            Rigidbody rigidbody = root.AddComponent<Rigidbody>();
            rigidbody.isKinematic = true;
            rigidbody.useGravity = false;

            // Visual: sprite dan Animator di objek yang sama, karena clip
            // menganimasikan m_Sprite pada objek itu sendiri.
            GameObject visual = new GameObject("Visual");
            visual.transform.SetParent(root.transform, false);

            // Menaikkan sprite supaya kaki menapak di posisi root,
            // karena pivot sprite berada di tengah.
            visual.transform.localPosition = new Vector3(0f, -sprite.bounds.min.y, 0f);

            SpriteRenderer spriteRenderer = visual.AddComponent<SpriteRenderer>();
            spriteRenderer.sprite = sprite;

            Material playerMaterial = PlayerSpriteMaterial();

            if (playerMaterial != null)
            {
                spriteRenderer.sharedMaterial = playerMaterial;
            }

            Animator animator = visual.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;

            visual.AddComponent<CameraFacingBillboard>();

            WanderingNPC wanderer = root.AddComponent<WanderingNPC>();
            wanderer.animator = animator;
            wanderer.spriteRenderer = spriteRenderer;
            wanderer.mode = WanderMode.RandomInRadius;

            TownNPC townNpc = root.AddComponent<TownNPC>();
            townNpc.visualRoot = visual;

            float markerHeight = -sprite.bounds.min.y + spriteHeight + 0.35f;
            townNpc.questAvailableMarker = CreateMarker(root.transform, "Marker_QuestAvailable", "!", new Color(1f, 0.85f, 0.2f), markerHeight);
            townNpc.questReadyMarker = CreateMarker(root.transform, "Marker_QuestReady", "?", new Color(0.45f, 0.85f, 1f), markerHeight);

            TownNPCPhysicsTools.Configure(root, false);
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Debug.Log("[NPC Prefab] Prefab dibuat: " + prefabPath, prefab);
            return prefab != null;
        }
        finally
        {
            Object.DestroyImmediate(root);
        }
    }

    private static Material PlayerSpriteMaterial()
    {
        GameObject player = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);

        if (player == null)
        {
            return null;
        }

        SpriteRenderer renderer = player.GetComponentInChildren<SpriteRenderer>(true);
        return renderer != null ? renderer.sharedMaterial : null;
    }

    /// <summary>Tanda seru atau tanya di atas kepala NPC.</summary>
    public static GameObject CreateMarker(Transform parent, string name, string symbol, Color color, float height)
    {
        GameObject marker = new GameObject(name);
        marker.transform.SetParent(parent, false);
        marker.transform.localPosition = new Vector3(0f, height, 0f);

        TextMesh text = marker.AddComponent<TextMesh>();
        text.text = symbol;
        text.characterSize = 0.08f;
        text.fontSize = 64;
        text.fontStyle = FontStyle.Bold;
        text.anchor = TextAnchor.MiddleCenter;
        text.alignment = TextAlignment.Center;
        text.color = color;

        // TextMesh yang dibuat lewat script tidak otomatis punya font.
        Font font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        if (font != null)
        {
            text.font = font;
            marker.GetComponent<MeshRenderer>().sharedMaterial = font.material;
        }

        marker.AddComponent<CameraFacingBillboard>();
        marker.SetActive(false);

        return marker;
    }
}

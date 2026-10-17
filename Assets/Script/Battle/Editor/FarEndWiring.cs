using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Memasang pertarungan Far End: simbol Dream Dragon yang diam di sarang
/// (room U, titik Point_Boss_DreamDragon di Dungeon 5.1). Menyentuh simbol
/// memulai battle Dream Dragon; menebasnya dengan R memberi First Strike;
/// setelah menang simbol hilang permanen (RoamingEnemy).
/// Dipanggil juga oleh DungeonBuilder saat Area 5 dibangun ulang.
/// Bridge: wire-far-end.
/// </summary>
public static class FarEndWiring
{
    public const string SymbolName = "Boss_DreamDragon";
    public const string BossPoint = "Point_Boss_DreamDragon";

    const string SymbolPrefab = "Assets/Battle/Monster/prefabs/Dream Dragon Symbol.prefab";
    const string RoamingPrefab = "Assets/Battle/Monster/prefabs/Roaming Monster.prefab";
    const string BossVisualPrefab = "Assets/Battle/Monster/prefabs/Grotesque Monster.prefab";
    const string EncounterPath = "Assets/Battle/Monster/encounters/Dream Dragon.asset";

    // Tinggi gambar simbol di field (meter); simbol biasa sekitar 1,5 m.
    const float SymbolHeight = 3.6f;

    [MenuItem("Tools/Battle/Intents/Wire Far End (Dream Dragon Symbol)")]
    public static void WireMenu() => Debug.Log(Wire());

    public static string BuildSymbolPrefab()
    {
        var encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(EncounterPath);
        if (encounter == null)
        {
            IntentTools.BuildDreamDragon();
            encounter = AssetDatabase.LoadAssetAtPath<BattleEncounterData>(EncounterPath);
        }

        GameObject roaming = AssetDatabase.LoadAssetAtPath<GameObject>(RoamingPrefab);
        GameObject boss = AssetDatabase.LoadAssetAtPath<GameObject>(BossVisualPrefab);
        if (roaming == null || boss == null || encounter == null)
        {
            return "Missing Roaming Monster, Grotesque Monster, or the Dream Dragon encounter";
        }

        SpriteRenderer bossSprite = boss.GetComponentInChildren<SpriteRenderer>(true);
        Animator bossAnimator = boss.GetComponentInChildren<Animator>(true);

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(roaming);
        try
        {
            instance.name = "Dream Dragon Symbol";

            RoamingEnemy symbol = instance.GetComponent<RoamingEnemy>();
            symbol.encounter = encounter;
            symbol.roam = false;
            symbol.battleOnTouch = true;
            symbol.respawnAfterVictory = false;

            // Gambar dan animasi idle naga (boss.controller hanya mengganti frame sprite).
            SpriteRenderer renderer = symbol.spriteRenderer != null ? symbol.spriteRenderer : instance.GetComponentInChildren<SpriteRenderer>(true);
            Animator animator = symbol.animator != null ? symbol.animator : instance.GetComponentInChildren<Animator>(true);
            // Controller dulu: mengganti controller di edit mode mengembalikan
            // properti yang dianimasikan (m_Sprite) ke nilai lamanya.
            animator.runtimeAnimatorController = bossAnimator.runtimeAnimatorController;
            renderer.sprite = bossSprite.sprite;
            renderer.sharedMaterial = bossSprite.sharedMaterial;

            Bounds local = renderer.sprite.bounds;
            float scale = SymbolHeight / Mathf.Max(0.01f, local.size.y);
            Transform visual = renderer.transform;
            visual.localScale = Vector3.one * scale;
            visual.localPosition = new Vector3(0f, -local.min.y * scale, 0f);

            SphereCollider touch = instance.GetComponent<SphereCollider>();
            if (touch != null)
            {
                touch.radius = 1.6f;
                touch.center = new Vector3(0f, 1.2f, 0f);
            }

            if (symbol.alertMarker != null)
            {
                symbol.alertMarker.transform.localPosition = new Vector3(0f, SymbolHeight + 0.3f, 0f);
            }

            PrefabUtility.SaveAsPrefabAsset(instance, SymbolPrefab);
        }
        finally
        {
            Object.DestroyImmediate(instance);
        }

        return SymbolPrefab;
    }

    // Menaruh simbol bos di posisi titik sarang (dipakai DungeonBuilder dan Wire).
    public static GameObject PlaceSymbol(Transform parent, Vector3 position)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SymbolPrefab);
        if (prefab == null)
        {
            BuildSymbolPrefab();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SymbolPrefab);
        }

        if (prefab == null || parent == null)
        {
            return null;
        }

        var symbol = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
        symbol.name = SymbolName;
        symbol.transform.SetParent(parent, true);
        symbol.transform.position = position;
        return symbol;
    }

    // Memasang ulang simbol di scene Dungeon 5.1 yang sudah ada.
    public static string Wire()
    {
        string built = BuildSymbolPrefab();
        string path = DungeonBuilder.Area5ScenePath;

        Scene scene = SceneManager.GetSceneByPath(path);
        bool openedHere = !scene.isLoaded;
        if (openedHere)
        {
            scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        try
        {
            Transform point = null;
            var stale = new System.Collections.Generic.List<GameObject>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name == SymbolName) stale.Add(t.gameObject);
                    else if (t.name == BossPoint) point = t;
                }
            }

            foreach (GameObject old in stale)
            {
                Object.DestroyImmediate(old);
            }

            if (point == null)
            {
                return BossPoint + " not found in " + path;
            }

            GameObject symbol = PlaceSymbol(point.parent, point.position);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return built + " placed at " + point.position.ToString("F1") + " in " + path + (symbol != null ? string.Empty : " (FAILED)");
        }
        finally
        {
            if (openedHere)
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}

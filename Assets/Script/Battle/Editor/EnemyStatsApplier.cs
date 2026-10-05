using UnityEditor;
using UnityEngine;

// Editor tool kecil: isi nama, HP, ATK, dan DEF musuh sesuai Tabel 3.7
// proposal berdasarkan field Role-nya, supaya angkanya tidak perlu
// diketik ulang satu per satu di tiap prefab.
//
// Pakai: pilih prefab/objek musuh di Project atau Hierarchy, set Role-nya
// (Shadow Warden / Monarch / Snowolf / Dream Dragon), lalu jalankan
// Tools > Battle > Terapkan Statistik Musuh (Tabel 3.7).
public static class EnemyStatsApplier
{
    [MenuItem("Tools/Battle/Terapkan Statistik Musuh (Tabel 3.7)")]
    public static void ApplyStatsToSelection()
    {
        GameObject[] selection = Selection.gameObjects;

        if (selection == null || selection.Length == 0)
        {
            EditorUtility.DisplayDialog(
                "Tidak ada yang dipilih",
                "Pilih dulu prefab atau objek musuh (yang punya komponen " +
                "EnemyBattle) di Project atau Hierarchy.",
                "OK"
            );
            return;
        }

        int applied = 0;
        int skipped = 0;

        foreach (GameObject target in selection)
        {
            EnemyBattle enemy = target.GetComponent<EnemyBattle>();

            if (enemy == null)
            {
                skipped++;
                continue;
            }

            bool known = EnemyBattle.TryGetRoleStats(
                enemy.role,
                out string displayName,
                out int hp,
                out int atk,
                out int def
            );

            if (!known)
            {
                Debug.LogWarning(
                    $"[EnemyStatsApplier] '{target.name}' memakai Role " +
                    $"{enemy.role} yang tidak ada di Tabel 3.7 -- dilewati. " +
                    "Set Role-nya ke Shadow Warden / Monarch / Snowolf / " +
                    "Dream Dragon dulu.",
                    target
                );

                skipped++;
                continue;
            }

            Undo.RecordObject(enemy, "Terapkan Statistik Musuh");

            enemy.characterName = displayName;
            enemy.maxHP = hp;
            enemy.baseAtk = atk;
            enemy.baseDef = def;

            EditorUtility.SetDirty(enemy);

            // Prefab asset perlu disimpan eksplisit; objek di scene ikut
            // tersimpan lewat scene-nya sendiri.
            if (PrefabUtility.IsPartOfPrefabAsset(target))
            {
                PrefabUtility.SavePrefabAsset(target.transform.root.gameObject);
            }

            Debug.Log(
                $"[EnemyStatsApplier] {target.name} -> {displayName}: " +
                $"HP {hp}, ATK {atk}, DEF {def}.",
                target
            );

            applied++;
        }

        AssetDatabase.SaveAssets();

        EditorUtility.DisplayDialog(
            "Statistik Musuh",
            $"{applied} musuh diperbarui, {skipped} dilewati.\n\n" +
            "Shadow Warden 100/15/5, Monarch 140/20/8, " +
            "Snowolf 80/18/3, Dream Dragon 300/30/10.",
            "OK"
        );
    }
}

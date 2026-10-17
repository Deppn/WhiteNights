using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Mengisi SPD awal pada prefab party dan musuh. Hanya prefab yang SPD-nya
/// masih bawaan (10) yang diubah, jadi nilai yang sudah diatur tangan aman.
/// </summary>
public static class BattleSpeedDefaults
{
    // Titik awal balancing: MC (dukungan) paling awal di party, Wren lincah,
    // Corin lebih berat. Musuh terbang/serigala cepat, naga dan boss lambat.
    static readonly Dictionary<string, int> Speeds = new Dictionary<string, int>
    {
        { "Assets/Battle/MC.prefab", 12 },
        { "Assets/Battle/Female.prefab", 11 },
        { "Assets/Battle/Male.prefab", 9 },
        { "Assets/Battle/Keroco.prefab", 11 },
        { "Assets/Battle/Enemy.prefab", 8 },
        { "Assets/Battle/Monster/prefabs/Cateracta.prefab", 10 },
        { "Assets/Battle/Monster/prefabs/Heavenwing.prefab", 14 },
        { "Assets/Battle/Monster/prefabs/Tyrannodrake.prefab", 7 },
        { "Assets/Battle/Monster/prefabs/Emerald Direwolf.prefab", 15 },
        { "Assets/Battle/Monster/prefabs/Grotesque Monster.prefab", 8 },
        { "Assets/Battle/Monster/prefabs/Lajackal of the Sorrowful Moon.prefab", 13 },
        { "Assets/Battle/Monster/prefabs/Forest Moth.prefab", 12 },
    };

    [MenuItem("Tools/Battle/Isi SPD Awal Party dan Musuh")]
    public static void ApplyFromMenu() => Debug.Log("[Battle] " + Apply());

    public static string Apply()
    {
        var log = new StringBuilder();
        foreach (KeyValuePair<string, int> entry in Speeds)
        {
            GameObject root = PrefabUtility.LoadPrefabContents(entry.Key);
            try
            {
                var player = root.GetComponent<PlayerBattle>();
                var enemy = root.GetComponent<EnemyBattle>();
                int current = player != null ? player.speed : enemy != null ? enemy.speed : -1;
                if (current != 10)
                {
                    log.AppendLine(System.IO.Path.GetFileNameWithoutExtension(entry.Key) + ": SPD " + current + " (tidak diubah)");
                    continue;
                }

                if (player != null) player.speed = entry.Value;
                if (enemy != null) enemy.speed = entry.Value;
                PrefabUtility.SaveAsPrefabAsset(root, entry.Key);
                log.AppendLine(System.IO.Path.GetFileNameWithoutExtension(entry.Key) + ": SPD " + entry.Value);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        return log.ToString();
    }
}

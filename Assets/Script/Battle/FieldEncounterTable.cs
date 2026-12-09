using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Daftar encounter acak untuk simbol musuh yang dimunculkan EnemySpawnZone.
/// Tiap baris berlaku dari malam tertentu sampai malam tertentu, sehingga
/// kelompok musuh makin besar dan makin berat di malam-malam akhir. Kekuatan
/// musuhnya sendiri ikut naik lewat EnemyScaling (level saran malam itu).
/// </summary>
[CreateAssetMenu(fileName = "FieldEncounterTable", menuName = "Battle/Field Encounter Table")]
public sealed class FieldEncounterTable : ScriptableObject
{
    [Serializable]
    public sealed class Entry
    {
        public BattleEncounterData encounter;

        [Tooltip("Mulai muncul di malam ini (1 = Malam I).")]
        [Range(1, 7)] public int fromNight = 1;

        [Tooltip("Terakhir muncul di malam ini.")]
        [Range(1, 7)] public int untilNight = 7;

        [Tooltip("Peluang relatif dipilih.")]
        [Min(0f)] public float weight = 1f;
    }

    public List<Entry> entries = new List<Entry>();

    public BattleEncounterData Pick(int night, System.Random random)
    {
        float total = 0f;
        foreach (Entry entry in entries)
        {
            if (Allowed(entry, night)) total += entry.weight;
        }

        if (total <= 0f)
        {
            return null;
        }

        double roll = random.NextDouble() * total;
        foreach (Entry entry in entries)
        {
            if (!Allowed(entry, night)) continue;
            roll -= entry.weight;
            if (roll <= 0) return entry.encounter;
        }

        return null;
    }

    private static bool Allowed(Entry entry, int night) =>
        entry != null && entry.encounter != null && entry.weight > 0f &&
        night >= entry.fromNight && night <= entry.untilNight;
}

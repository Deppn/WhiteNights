using UnityEngine;

/*
 * Struktur data NPC kota yang dibaca dari JSON
 * (Assets/Resources/Story/NoctisAlba_TownNPCs.json).
 *
 * Format baris dialog:
 * - "Teks biasa"          -> diucapkan NPC pemilik baris.
 * - "Ivo: Teks"           -> diucapkan tokoh yang namanya ditulis di depan.
 * - "* Teks"              -> narasi, tanpa nama pembicara.
 */

[System.Serializable]
public sealed class TownNPCDay
{
    [Tooltip("Hari 1 sampai 7.")]
    public int day = 1;

    [Tooltip("OFF: NPC disembunyikan pada hari ini.")]
    public bool present = true;

    [Tooltip("Catatan posisi NPC di kota, untuk penempatan di scene.")]
    public string spot;

    [Tooltip("Catatan apakah NPC mondar-mandir pada hari ini.")]
    public bool wander;

    [Tooltip(
        "Id cutscene yang diputar saat NPC diajak bicara pada hari ini, " +
        "selama cutscene itu belum pernah selesai. Kosong bila tidak ada."
    )]
    public string cutscene;

    [Tooltip("Dialog saat pertama kali diajak bicara pada hari ini.")]
    public string[] first;

    [Tooltip("Dialog berikutnya pada hari yang sama, diputar bergiliran.")]
    public string[] repeat;
}

[System.Serializable]
public sealed class TownQuestReward
{
    [Tooltip("Jumlah minyak lampu.")]
    public int oil;

    [Tooltip("Experience point.")]
    public int exp;

    [Tooltip(
        "Penerima EXP: Ivo, Wren, Corin, atau All untuk ketiganya " +
        "(Tabel 3.72). Kosong = Ivo."
    )]
    public string expTo;

    [Tooltip("ID InventoryItemData yang diberikan. Boleh kosong.")]
    public string itemId;

    public int itemAmount = 1;

    [Tooltip("Keterangan hadiah untuk notifikasi.")]
    public string note;
}

[System.Serializable]
public sealed class TownQuest
{
    public string id;
    public string title;

    [Tooltip("Hari paling awal quest bisa diambil.")]
    public int day = 1;

    [Tooltip("talk, collect, atau event.")]
    public string type = "talk";

    [Tooltip("Untuk talk: id NPC tujuan.")]
    public string target;

    [Tooltip("Untuk collect: jumlah yang harus dikumpulkan.")]
    public int count = 1;

    [Tooltip(
        "ON: setelah tujuan tercapai, pemain harus kembali ke pemberi " +
        "quest. OFF: quest selesai langsung di tujuan (khusus talk)."
    )]
    public bool returnToGiver;

    [Tooltip(
        "Quest pencarian (mis. cari bendera, kacamata, tempat tertinggi): " +
        "Wayfinding tidak menunjuk objektifnya, pemain mencari sendiri. " +
        "Quest collect selalu dianggap pencarian."
    )]
    public bool search;

    /// <summary>Objektif dicari sendiri oleh pemain, tanpa Wayfinding.</summary>
    public bool IsSearch => search || type == "collect";

    [Tooltip("Teks tujuan singkat untuk notifikasi dan jurnal.")]
    public string objective;

    [Tooltip("Petunjuk untuk pemain di jurnal: di mana/bagaimana menyelesaikan quest. Kosong bila tidak perlu.")]
    public string hint;

    [Tooltip("Catatan pemasangan di Unity untuk quest ini.")]
    public string setup;

    [Tooltip(
        "Id cutscene yang diputar otomatis begitu quest diterima, " +
        "mis. cutscene yang membuka minigame. Kosong bila tidak ada."
    )]
    public string cutscene;

    public string[] offer;
    public string[] progress;

    [Tooltip("Untuk talk: dialog yang diucapkan NPC tujuan.")]
    public string[] targetLines;

    public string[] complete;

    public TownQuestReward reward;
}

[System.Serializable]
public sealed class TownNPCEntry
{
    public string id;
    public string name;

    [Tooltip("Peran singkat NPC.")]
    public string role;

    [Tooltip("Catatan sifat dan gaya bicara.")]
    public string personality;

    [Tooltip(
        "Path prefab visual NPC, mis. Assets/Prefab/NPC/NPC_3.prefab. " +
        "Dipakai NPC Builder saat membangun NPC. Boleh kosong."
    )]
    public string prefab;

    public TownNPCDay[] days;
    public TownQuest[] quests;
}

[System.Serializable]
public sealed class TownNPCCatalog
{
    public TownNPCEntry[] npcs;

    public TownNPCEntry Find(string npcId)
    {
        if (npcs == null || string.IsNullOrEmpty(npcId))
        {
            return null;
        }

        for (int i = 0; i < npcs.Length; i++)
        {
            if (npcs[i] != null && npcs[i].id == npcId)
            {
                return npcs[i];
            }
        }

        return null;
    }

    public TownQuest FindQuest(string questId, out TownNPCEntry giver)
    {
        giver = null;

        if (npcs == null || string.IsNullOrEmpty(questId))
        {
            return null;
        }

        for (int i = 0; i < npcs.Length; i++)
        {
            TownNPCEntry npc = npcs[i];

            if (npc == null || npc.quests == null)
            {
                continue;
            }

            for (int j = 0; j < npc.quests.Length; j++)
            {
                if (npc.quests[j] != null && npc.quests[j].id == questId)
                {
                    giver = npc;
                    return npc.quests[j];
                }
            }
        }

        return null;
    }
}

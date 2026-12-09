using System;
using System.Collections.Generic;
using UnityEngine;

// Status Lanternworks di luar battle.
//
// Koleksi: charm village dimiliki kalau side quest-nya sudah Completed;
// charm Vault dimiliki setelah battle-nya pertama kali dimenangkan.
// Run: satu malam ekspedisi. Satchel (maks. 3 charm) dipilih sebelum
// berangkat, charm yang di-Install saat battle tetap terpasang sampai malam
// itu selesai, dan sisa Glow (Afterglow, maks. 2) terbawa ke battle
// berikutnya. Kuncinya memakai hari cerita, jadi otomatis kosong lagi saat
// hari berganti -- itulah reset per malam.
public static class Lanternworks
{
    public const int SatchelSize = 3;
    public const int MaxAfterglowHalves = 4;

    // Frame selain Base terbuka lewat Lantern Part. Di proyek ini Lantern
    // Part masih memakai item relik lama, jadi frame juga terbuka begitu
    // story stage berikut tercapai (malam setelah part itu didapat).
    private static readonly string[] FrameItem =
    {
        null,
        SkillDatabase.RelicWisdom,
        SkillDatabase.RelicDeath,
        SkillDatabase.RelicTime
    };

    private static readonly int[] FrameStage = { 0, 3, 4, 5 };
    private static readonly int[] FrameSlots = { 3, 2, 2, 2 };

    private const string DebugAllCharmsKey = "Lanternworks_Debug_AllCharms";

    public static event Action Changed;

    [Serializable]
    public sealed class RunState
    {
        public bool satchelChosen;
        // true kalau isinya dipilih pemain di panel satchel; false kalau
        // diisi otomatis oleh EnsureSatchel.
        public bool pickedByPlayer;
        public List<string> satchel = new List<string>();
        public List<string> installed = new List<string>();
        public List<CharmTokens> tokens = new List<CharmTokens>();
        public int afterglowHalves;
    }

    // Token di satu charm terpasang (Spark maks. 1, Flame 0-2, Blaze).
    [Serializable]
    public sealed class CharmTokens
    {
        public string id;
        public int sparks;
        public int flames;
        public bool blaze;

        // Flame dihitung 1, Blaze 3; dipakai efek yang menguat oleh token.
        public int Heat => flames + (blaze ? 3 : 0);
    }

    private static RunState cached;
    private static string cachedKey;
    private static string cachedJson;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        cached = null;
        cachedKey = null;
        Changed = null;
    }

    public static string RunKey =>
        "Lanternworks_Run_" + QuestManager.Generation + "_" + QuestManager.CurrentDay;

    public const string DebugKey = DebugAllCharmsKey;

    // Untuk tes editor: buang cache supaya Run dibaca ulang dari PlayerPrefs.
    public static void ReloadForTesting()
    {
        cached = null;
        cachedKey = null;
    }

    // -------------------
    // Koleksi dan frame
    // -------------------
    public static bool DebugOwnAllCharms
    {
        get => PlayerPrefs.GetInt(DebugAllCharmsKey, 0) == 1;
        set
        {
            PlayerPrefs.SetInt(DebugAllCharmsKey, value ? 1 : 0);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }
    }

    public static bool IsOwned(LanternCharm charm)
    {
        if (charm == null)
        {
            return false;
        }

        if (DebugOwnAllCharms)
        {
            return true;
        }

        if (IsCheatOwned(charm.id))
        {
            return true;
        }

        return charm.FromBattle
            ? IsFound(charm)
            : QuestManager.GetState(charm.questId) == TownQuestState.Completed;
    }

    // Cheat Tester Controls: charm tertentu dianggap dimiliki tanpa quest atau battle.
    private static string CheatKey(string charmId) => "Lanternworks_Cheat_" + charmId;

    public static bool IsCheatOwned(string charmId) =>
        !string.IsNullOrEmpty(charmId) && PlayerPrefs.GetInt(CheatKey(charmId), 0) == 1;

    public static void SetCheatOwned(string charmId, bool owned)
    {
        if (string.IsNullOrEmpty(charmId)) return;
        if (owned) PlayerPrefs.SetInt(CheatKey(charmId), 1);
        else PlayerPrefs.DeleteKey(CheatKey(charmId));
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Charm battle yang sudah ditemukan. Kuncinya ikut Generation, jadi
    // New Game mengosongkannya bersama status quest.
    private static string FoundKey(LanternCharm charm) =>
        "Lanternworks_Found_" + QuestManager.Generation + "_" + charm.id;

    public static bool IsFound(LanternCharm charm) =>
        charm != null && PlayerPrefs.GetInt(FoundKey(charm), 0) == 1;

    // Hadiah battle (BattleEncounterData.rewardCharmId), hanya saat pertama
    // kali menang. Charm battle dimiliki permanen dan SELALU ikut di satchel,
    // di luar 3 charm desa yang dibawa dari town (mulai battle berikutnya
    // malam itu juga). Mengembalikan charm yang baru ditemukan, atau null.
    public static LanternCharm GrantBattleCharm(string charmId)
    {
        LanternCharm charm = LanternCharmCatalog.Find(charmId);

        if (charm == null || !charm.FromBattle || IsFound(charm))
        {
            return null;
        }

        PlayerPrefs.SetInt(FoundKey(charm), 1);
        Save();
        return charm;
    }

    public static void SetFoundForTesting(string charmId, bool found)
    {
        LanternCharm charm = LanternCharmCatalog.Find(charmId);

        if (charm == null)
        {
            return;
        }

        if (found) PlayerPrefs.SetInt(FoundKey(charm), 1);
        else PlayerPrefs.DeleteKey(FoundKey(charm));
    }

    // Charm desa (hadiah quest) yang bisa dipilih untuk dibawa dari town, maks 3.
    public static List<LanternCharm> OwnedTownCharms() => OwnedCharms().FindAll(c => !c.FromBattle);

    // Charm battle yang sudah ditemukan: selalu dibawa, tidak memakai jatah 3.
    public static List<LanternCharm> FoundBattleCharms() => OwnedCharms().FindAll(c => c.FromBattle);

    public static List<LanternCharm> OwnedCharms()
    {
        var owned = new List<LanternCharm>();

        foreach (LanternCharm charm in LanternCharmCatalog.All)
        {
            if (IsOwned(charm))
            {
                owned.Add(charm);
            }
        }

        return owned;
    }

    public static bool IsFrameUnlocked(LanternFrame frame)
    {
        int index = (int)frame;

        if (index == 0)
        {
            return true;
        }

        if (StoryProgressManager.HasReachedStage(FrameStage[index]))
        {
            return true;
        }

        return InventoryManager.Instance != null &&
            InventoryManager.Instance.HasItemById(FrameItem[index], 1);
    }

    public static int SlotCount(LanternFrame frame) =>
        FrameSlots[(int)frame] +
        (frame == LanternFrame.Base && PartyProgress.Level(PartyMemberId.Ivo) >= BattleLantern.ExtraSlotLevel ? 1 : 0);

    // -------------------
    // Run per malam
    // -------------------
    public static RunState Run
    {
        get
        {
            string key = RunKey;

            string json = PlayerPrefs.GetString(key, string.Empty);

            // Dibaca ulang juga kalau simpanannya berubah dari luar (New Game
            // memanggil PlayerPrefs.DeleteAll dengan kunci yang sama).
            if (cached == null || cachedKey != key || cachedJson != json)
            {
                cachedKey = key;
                cachedJson = json;
                cached = string.IsNullOrEmpty(json)
                    ? new RunState()
                    : JsonUtility.FromJson<RunState>(json) ?? new RunState();
            }

            return cached;
        }
    }

    public static bool NeedsSatchelChoice =>
        !Run.satchelChosen && OwnedTownCharms().Count > SatchelSize;

    public static void ChooseSatchel(IEnumerable<string> charmIds)
    {
        RunState run = Run;
        run.satchel.Clear();

        foreach (string id in charmIds)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);

            if (charm != null && !charm.FromBattle && IsOwned(charm) && !run.satchel.Contains(id) &&
                run.satchel.Count < SatchelSize)
            {
                run.satchel.Add(id);
            }
        }

        run.satchelChosen = true;
        run.pickedByPlayer = true;
        Save();
    }

    // Bekal latihan pemain baru (SatchelCharms): tiga charm Base, frame yang sudah terbuka.
    public static readonly string[] StarterCharms = { "LunchboxCharm", "FestivalFlag", "OilFlask" };

    // Dipanggil saat berangkat dan saat battle mulai. run.satchel hanya
    // berisi charm desa yang dibawa dari town (maks 3); charm battle yang
    // sudah ditemukan ditambahkan oleh SatchelCharms. Kalau pemain belum
    // memilih (koleksi <= 3, atau scene dungeon dites langsung), satchel
    // diisi charm desa yang dimiliki. Satchel yang diisi otomatis juga
    // ditambah charm yang baru dimiliki (sampai 3).
    public static void EnsureSatchel()
    {
        RunState run = Run;

        // Simpanan lama menaruh charm battle di run.satchel; sekarang charm
        // battle selalu ikut tanpa memakai jatah 3.
        bool changed = run.satchel.RemoveAll(id => LanternCharmCatalog.Find(id)?.FromBattle ?? false) > 0;

        if (run.pickedByPlayer)
        {
            if (changed) Save();
            return;
        }

        changed |= !run.satchelChosen;
        run.satchelChosen = true;

        // Charm yang frame-nya sudah terbuka didahulukan (urutan katalog tetap).
        List<LanternCharm> owned = OwnedTownCharms();
        var ordered = owned.FindAll(c => IsFrameUnlocked(c.frame));
        ordered.AddRange(owned.FindAll(c => !IsFrameUnlocked(c.frame)));

        foreach (LanternCharm charm in ordered)
        {
            if (run.satchel.Count >= SatchelSize)
            {
                break;
            }

            if (!run.satchel.Contains(charm.id))
            {
                run.satchel.Add(charm.id);
                changed = true;
            }
        }

        if (changed)
        {
            Save();
        }
    }

    // Charm yang bisa dipasang malam ini: 3 charm desa dari town, ditambah
    // semua charm battle yang sudah ditemukan.
    public static List<LanternCharm> SatchelCharms()
    {
        var list = new List<LanternCharm>();

        foreach (string id in Run.satchel)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);

            if (charm != null && !list.Contains(charm))
            {
                list.Add(charm);
            }
        }

        foreach (LanternCharm charm in FoundBattleCharms())
        {
            if (!list.Contains(charm)) list.Add(charm);
        }

        // Pemain baru (belum punya charm): 3 charm Base bawaan untuk mencoba Install
        // dan Brighten; tidak masuk koleksi dan hilang begitu charm pertama didapat.
        if (list.Count == 0)
        {
            foreach (string id in StarterCharms)
            {
                LanternCharm charm = LanternCharmCatalog.Find(id);
                if (charm != null) list.Add(charm);
            }
        }

        return list;
    }

    // Disimpan hanya saat battle dimenangkan, jadi Retry setelah kalah
    // otomatis memakai keadaan sebelum battle itu.
    public static void CommitBattle(IEnumerable<string> installed, IEnumerable<CharmTokens> tokens, int afterglowHalves)
    {
        RunState run = Run;
        run.installed = new List<string>(installed);
        run.tokens = new List<CharmTokens>(tokens);
        run.afterglowHalves = Mathf.Clamp(afterglowHalves, 0, MaxAfterglowHalves);
        Save();
    }

    public static void Save()
    {
        if (cached == null)
        {
            return;
        }

        cachedJson = JsonUtility.ToJson(cached);
        PlayerPrefs.SetString(cachedKey, cachedJson);
        PlayerPrefs.Save();
        Changed?.Invoke();
    }

    // Saran pembimbing: Glow tampil sebagai bilangan bulat. Satuan internal (halves)
    // kini sama dengan angka yang dilihat pemain: 1 half = 1 Glow.
    public static string FormatGlow(int halves) => halves.ToString();
}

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

        return charm.FromBattle
            ? IsFound(charm)
            : QuestManager.GetState(charm.questId) == TownQuestState.Completed;
    }

    // Charm battle yang sudah ditemukan. Kuncinya ikut Generation, jadi
    // New Game mengosongkannya bersama status quest.
    private static string FoundKey(LanternCharm charm) =>
        "Lanternworks_Found_" + QuestManager.Generation + "_" + charm.id;

    public static bool IsFound(LanternCharm charm) =>
        charm != null && PlayerPrefs.GetInt(FoundKey(charm), 0) == 1;

    // Hadiah battle (BattleEncounterData.rewardCharmId), hanya saat pertama
    // kali menang. Charm-nya dimiliki permanen dan langsung masuk satchel
    // malam itu sebagai bonus di luar jatah 3. Mengembalikan charm yang baru
    // ditemukan, atau null.
    public static LanternCharm GrantBattleCharm(string charmId)
    {
        LanternCharm charm = LanternCharmCatalog.Find(charmId);

        if (charm == null || !charm.FromBattle || IsFound(charm))
        {
            return null;
        }

        PlayerPrefs.SetInt(FoundKey(charm), 1);

        RunState run = Run;
        run.satchelChosen = true;

        if (!run.satchel.Contains(charm.id))
        {
            run.satchel.Add(charm.id);
        }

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
        !Run.satchelChosen && OwnedCharms().Count > SatchelSize;

    public static void ChooseSatchel(IEnumerable<string> charmIds)
    {
        RunState run = Run;
        run.satchel.Clear();

        foreach (string id in charmIds)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);

            if (charm != null && IsOwned(charm) && !run.satchel.Contains(id) &&
                run.satchel.Count < SatchelSize)
            {
                run.satchel.Add(id);
            }
        }

        run.satchelChosen = true;
        run.pickedByPlayer = true;
        Save();
    }

    // Dipanggil saat berangkat dan saat battle mulai. Kalau pemain belum
    // memilih (koleksi <= 3, atau scene dungeon dites langsung), satchel
    // diisi charm yang dimiliki. Satchel yang diisi otomatis juga ditambah
    // charm yang baru dimiliki (sampai 3), jadi satchel kosong dari battle
    // sebelum charm pertama (mis. tutorial) tidak terkunci kosong.
    public static void EnsureSatchel()
    {
        RunState run = Run;

        if (run.pickedByPlayer)
        {
            return;
        }

        bool changed = !run.satchelChosen;
        run.satchelChosen = true;

        // Charm yang frame-nya sudah terbuka didahulukan (urutan katalog tetap).
        List<LanternCharm> owned = OwnedCharms();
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

    public static List<LanternCharm> SatchelCharms()
    {
        var list = new List<LanternCharm>();

        foreach (string id in Run.satchel)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);

            if (charm != null)
            {
                list.Add(charm);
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

    public static string FormatGlow(int halves)
    {
        int whole = halves / 2;
        bool half = halves % 2 != 0;

        if (whole == 0 && half)
        {
            return "½";
        }

        return half ? whole + "½" : whole.ToString();
    }
}

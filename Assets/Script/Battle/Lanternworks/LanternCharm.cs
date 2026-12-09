using System.Collections.Generic;

// Lanternworks (proposal subbab 3.1.2.2.3): lentera Ivo punya beberapa
// frame, tiap frame punya slot untuk Lantern Charm hadiah side quest atau
// battle.
//
// Gaya Finspan: frame = kolom dive. Brighten menyalakan satu frame dari slot
// paling atas ke bawah; tiap slot yang berisi charm memicu charm Pulse di
// situ lalu bonus slot yang tercetak di frame (Glow, Spark, Ignite). Nyala
// pertama setiap frame dalam satu battle juga memberi Flare (bonus dasar
// frame). Charm mengumpulkan token seperti telur -> anak ikan -> school:
// Spark (maks. 1 per charm) -> Ignite jadi Flame -> 3 Flame jadi Blaze
// (+1/2 Glow setiap awal ronde). Token ikut charm-nya sepanjang malam.
public enum LanternFrame
{
    Base = 0,
    Lens = 1,
    Shield = 2,
    Reflector = 3
}

// Kindle: aktif saat battle dimulai (dan saat baru dipasang).
// Pulse: aktif saat frame-nya dinyalakan dengan Brighten.
// Echo: reaksi otomatis, paling banyak sekali per ronde.
// Steady: selalu aktif selama terpasang.
// Vigil: aktif setiap kali battle dimenangkan (persiapan battle berikutnya).
public enum CharmPower
{
    Kindle = 0,
    Pulse = 1,
    Echo = 2,
    Steady = 3,
    Vigil = 4
}

// Satu efek per charm; angkanya ada di BattleLantern.Apply dan cocok dengan
// description di katalog. "Heat" = Flame + 3 untuk Blaze.
public enum CharmEffect
{
    LunchboxGlow = 0,     // +1/2 Glow, Spark charm ini
    FlagGlow = 1,         // +1/2 Glow, +1/2 lagi kalau charm ini punya Flame/Blaze
    CapacityUp = 2,       // kapasitas +1, +1/2 per Blaze di lentera
    LanternHarvest = 3,   // +1/2 Glow per Flame, +1 per Blaze di lentera
    RevealEnemies = 4,    // dua intent berikutnya terlihat, Spark charm ini
    EnemyDefDown = 5,     // DEF musuh -10%, -10% lagi per Heat charm ini (maks. 40%)
    SparkFrame = 6,       // Spark setiap charm di frame ini
    FreeDefend = 7,       // Defend pertama tiap ronde gratis dan Spark charm ini
    GuardedHitGlow = 8,   // sekutu Defend terkena: +1/2 Glow, Ignite charm ini
    HealLowestAlly = 9,   // pulihkan HP terendah 10% +5% per Heat di frame ini (maks. 30%)
    AttackBoost = 10,     // Attack x1,2, +0,1 per Blaze di lentera (maks. 1,5)
    RefundLastSkill = 11, // kembalikan 1/2 harga skill terakhir, Spark charm ini
    AllyFallGlow = 12,    // sekali per battle: sekutu tumbang, +2 Glow, Ignite semua Spark
    StampVictory = 13     // Spark setiap charm di frame ini, lalu Ignite charm ini
}

// Bonus yang tercetak di slot frame (seperti bonus dive site di Finspan),
// hanya didapat kalau slot itu berisi charm.
public enum SlotBonus
{
    None = 0,
    Glow = 1,   // +1/2 Glow
    Spark = 2,  // Spark charm di slot ini
    Ignite = 3  // Ignite setiap Spark di frame ini
}

public sealed class LanternCharm
{
    public string id;
    public string name;

    // Charm village: dimiliki begitu side quest ini Completed.
    // Kosong untuk charm battle.
    public string questId;

    // Charm battle: di mana charm ini ditemukan (keterangan saja; yang
    // memberi charm adalah BattleEncounterData.rewardCharmId).
    public string foundIn;

    public LanternFrame frame;
    public CharmPower power;
    public CharmEffect effect;

    // Harga Install dalam setengah Glow. Charm boleh dipasang menimpa charm
    // yang lebih murah di frame penuh (seperti ikan memakan ikan yang lebih
    // pendek); token di slot itu pindah ke charm baru.
    public int costHalves;
    public bool oncePerBattle;
    public string description;

    public bool FromBattle => string.IsNullOrEmpty(questId);

    // Ikon charm dari Resources/CharmIcons/Charm_<id> (juga dipakai Quest Journal).
    private UnityEngine.Sprite icon;
    private bool iconLoaded;

    public UnityEngine.Sprite Icon
    {
        get
        {
            if (!iconLoaded) { icon = UnityEngine.Resources.Load<UnityEngine.Sprite>("CharmIcons/Charm_" + id); iconLoaded = true; }
            return icon;
        }
    }
}

// Field string berisi id charm Vault; di Inspector tampil sebagai dropdown.
public sealed class LanternCharmIdAttribute : UnityEngine.PropertyAttribute
{
}

// Bonus slot dan Flare tiap frame.
public static class LanternFrameInfo
{
    private static readonly SlotBonus[][] Slots =
    {
        new[] { SlotBonus.Glow, SlotBonus.Spark, SlotBonus.Ignite, SlotBonus.Glow },
        new[] { SlotBonus.Spark, SlotBonus.Ignite },
        new[] { SlotBonus.Spark, SlotBonus.Ignite },
        new[] { SlotBonus.Spark, SlotBonus.Ignite }
    };

    private static readonly string[] Flares =
    {
        "+2 Glow",
        "every enemy's DEF -10% this round",
        "heal the lowest-HP ally for 10%",
        "refund half of the last skill's cost"
    };

    public static SlotBonus SlotBonusAt(LanternFrame frame, int slot)
    {
        SlotBonus[] bonuses = Slots[(int)frame];
        return slot >= 0 && slot < bonuses.Length ? bonuses[slot] : SlotBonus.None;
    }

    public static string FlareText(LanternFrame frame) => Flares[(int)frame];

    public static string Describe(SlotBonus bonus)
    {
        switch (bonus)
        {
            case SlotBonus.Glow: return "+1 Glow";
            case SlotBonus.Spark: return "Spark";
            case SlotBonus.Ignite: return "Ignite all";
            default: return "-";
        }
    }
}

// Daftar 14 charm (Tabel 3.12 proposal). Tujuh dari side quest kota
// (dimiliki begitu quest-nya selesai) dan tujuh dari battle di Vault
// (dimiliki saat battle-nya pertama kali dimenangkan, lalu langsung ikut
// satchel malam itu sebagai bonus di luar jatah 3).
public static class LanternCharmCatalog
{
    private static List<LanternCharm> all;

    public static IReadOnlyList<LanternCharm> All
    {
        get
        {
            if (all == null)
            {
                all = Build();
            }

            return all;
        }
    }

    public static LanternCharm Find(string id)
    {
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        foreach (LanternCharm charm in All)
        {
            if (charm.id == id)
            {
                return charm;
            }
        }

        return null;
    }

    private static List<LanternCharm> Build()
    {
        // Urutan = nomor Tabel 3.12. questId terisi: charm village (side
        // quest). foundIn terisi: charm Vault (hadiah battle).
        return new List<LanternCharm>
        {
            Make("LunchboxCharm", "Lunchbox Charm", "Q_D1_MaraLunchbox", null, LanternFrame.Base, CharmPower.Kindle,
                CharmEffect.LunchboxGlow, 1, "+1 Glow and Spark this charm."),
            Make("SunsetPoem", "Sunset Poem", null, "Night III · Shelf Junction battle", LanternFrame.Lens, CharmPower.Pulse,
                CharmEffect.SparkFrame, 2, "Spark every charm in this frame."),
            Make("FestivalFlag", "Festival Flag", null, "Night II · Reception Hall, 1st battle", LanternFrame.Base, CharmPower.Pulse,
                CharmEffect.FlagGlow, 2, "+1 Glow, +1 more if this charm has a Flame or Blaze."),
            Make("GossipNotebook", "Gossip Notebook", "Q_D2_LotteIntel", null, LanternFrame.Lens, CharmPower.Kindle,
                CharmEffect.RevealEnemies, 2, "Shows the next two intents of every enemy. Spark this charm."),
            Make("PostStamp", "Post Stamp", null, "Night V · Windhaven Shelves, 3rd battle", LanternFrame.Reflector, CharmPower.Vigil,
                CharmEffect.StampVictory, 2, "Spark every charm in this frame, then Ignite this charm."),
            Make("FennsSpareGlasses", "Fenn's Spare Glasses", "Q_D3_FennGlasses", null, LanternFrame.Lens, CharmPower.Pulse,
                CharmEffect.EnemyDefDown, 2, "Every enemy's DEF -10% this round, -10% more per Flame here (Blaze = 3, max -40%)."),
            Make("BramsWristband", "Bram's Wristband", "Q_D4_BramDrums", null, LanternFrame.Reflector, CharmPower.Steady,
                CharmEffect.AttackBoost, 3, "Attack hits for 1.2x ATK, +0.1x per Blaze in the lantern (max 1.5x)."),
            Make("LuckyHorseshoe", "Lucky Horseshoe", "Q_D4_HalmShoe", null, LanternFrame.Shield, CharmPower.Steady,
                CharmEffect.FreeDefend, 2, "The first Defend each round costs no Glow and Sparks this charm."),
            Make("HildesNote", "Hilde's Thank-You Note", null, "Night IV · Wet Room, 2nd battle", LanternFrame.Shield, CharmPower.Echo,
                CharmEffect.GuardedHitGlow, 2, "A defending ally is hit: +1 Glow and Ignite this charm (once per round)."),
            Make("OilFlask", "Oil Flask", null, "Night I · Tutorial battle", LanternFrame.Base, CharmPower.Steady,
                CharmEffect.CapacityUp, 1, "Glow capacity +2, +1 more per Blaze in the lantern."),
            Make("TobinsLock", "Tobin's Lock", "Q_D5_TobinDoor", null, LanternFrame.Reflector, CharmPower.Pulse,
                CharmEffect.RefundLastSkill, 2, "Refunds half the cost of the last skill used. Spark this charm."),
            Make("PaperLantern", "Paper Lantern", null, "Night IV · Wet Room, 3rd battle", LanternFrame.Shield, CharmPower.Pulse,
                CharmEffect.HealLowestAlly, 3, "Heals the lowest-HP ally for 10% of max HP, +5% per Flame in this frame (Blaze = 3, max 30%)."),
            Make("FennsOldMedal", "Fenn's Old Medal", "Q_D6_FennLetter", null, LanternFrame.Reflector, CharmPower.Echo,
                CharmEffect.AllyFallGlow, 2, "Once per battle: an ally falls, +4 Glow and Ignite every Spark in the lantern.", oncePerBattle: true),
            Make("FestivalLantern", "Festival Lantern", null, "Night VI · Furnace Room battle", LanternFrame.Base, CharmPower.Kindle,
                CharmEffect.LanternHarvest, 4, "+1 Glow per Flame and +2 Glow per Blaze in the lantern.")
        };
    }

    private static LanternCharm Make(
        string id,
        string name,
        string questId,
        string foundIn,
        LanternFrame frame,
        CharmPower power,
        CharmEffect effect,
        int costHalves,
        string description,
        bool oncePerBattle = false
    )
    {
        return new LanternCharm
        {
            id = id,
            name = name,
            questId = questId,
            foundIn = foundIn,
            frame = frame,
            power = power,
            effect = effect,
            costHalves = costHalves,
            description = description,
            oncePerBattle = oncePerBattle
        };
    }
}

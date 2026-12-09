using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

// Mesin Glow dan Lanternworks selama satu pertarungan. Semua jumlah Glow
// disimpan dalam satuan setengah (1 = 1/2 Glow) supaya harga 1/2 tetap bulat.
//
// Alur: BattleManager memanggil BeginBattle sekali, BeginRound di awal tiap
// ronde (pemasukan Glow), lalu Spend/Brighten/Install selama giliran party.
// Charm yang terpasang, token-nya, dan sisa Glow (Afterglow) baru disimpan ke
// Lanternworks saat menang, jadi Retry setelah kalah memakai keadaan lama.
//
// Mesin ala Finspan (lihat LanternCharm.cs): Brighten menyusuri satu frame
// dari slot atas ke bawah (Pulse charm + bonus slot), sekali per frame per
// ronde; nyala pertama frame dalam battle memberi Flare. Spark -> Flame ->
// Blaze menumpuk di charm sepanjang malam; tiap Blaze +1/2 Glow per ronde.
[DisallowMultipleComponent]
public sealed class BattleLantern : MonoBehaviour
{
    public static int IncomeHalves => BattleRules.Current.incomeHalves;
    public static int DimmedIncomeHalves => BattleRules.Current.dimmedIncomeHalves;
    public static int BaseCapacityHalves => BattleRules.Current.baseCapacityHalves;
    public static int AttackCostHalves => BattleRules.Current.attackCostHalves;
    public static int DefendCostHalves => BattleRules.Current.defendCostHalves;
    public static int BrightenCostHalves => BattleRules.Current.brightenCostHalves;
    public static int FlamesPerBlaze => BattleRules.Current.flamesPerBlaze;
    public static int BlazeIncomeHalves => BattleRules.Current.blazeIncomeHalves;
    public static int WarmthFull => BattleRules.Current.warmthFull;
    public static float ChainStepDelay => BattleRules.Current.chainStepDelay;

    // Milestone level Ivo (proposal subbab 3.1.2.2.3): Base Frame +1 slot,
    // kapasitas 7, Brighten 1/2 Glow, lalu kapasitas 8 dan +1 Glow tiap battle.
    public static int ExtraSlotLevel => BattleRules.Current.extraSlotLevel;
    public static int CapacityLevel => BattleRules.Current.capacityLevel;
    public static int CheapBrightenLevel => BattleRules.Current.cheapBrightenLevel;
    public static int MasterLevel => BattleRules.Current.masterLevel;

    // Urutan di list = urutan slot dalam frame-nya (atas ke bawah).
    private readonly List<LanternCharm> installed = new List<LanternCharm>();
    private readonly List<LanternCharm> satchel = new List<LanternCharm>();
    private readonly Dictionary<LanternCharm, Lanternworks.CharmTokens> tokens = new Dictionary<LanternCharm, Lanternworks.CharmTokens>();
    private readonly HashSet<LanternCharm> echoUsedThisRound = new HashSet<LanternCharm>();
    private readonly HashSet<LanternCharm> usedThisBattle = new HashSet<LanternCharm>();
    private readonly HashSet<LanternFrame> brightenedThisRound = new HashSet<LanternFrame>();
    private readonly HashSet<LanternFrame> flaredThisBattle = new HashSet<LanternFrame>();

    private readonly Dictionary<PlayerBattle, int> spentByActor = new Dictionary<PlayerBattle, int>();

    private BattleManager manager;
    private int ivoLevel = 1;
    private int spentHalves;
    private int warmthSpentHalves;
    private int lastSkillCostHalves;
    private bool freeDefendUsedThisRound;

    public event Action Changed;

    public int GlowHalves { get; private set; }

    // Gossip Notebook: dua intent berikutnya setiap musuh terlihat.
    public bool RevealIntents { get; private set; }

    public int CapacityHalves
    {
        get
        {
            int capacity = ivoLevel >= MasterLevel ? BaseCapacityHalves + 4
                : ivoLevel >= CapacityLevel ? BaseCapacityHalves + 2
                : BaseCapacityHalves;

            if (HasInstalled(CharmEffect.CapacityUp))
            {
                capacity += 2 + BlazeCount;
            }

            return capacity;
        }
    }

    public int BrightenCost => ivoLevel >= CheapBrightenLevel ? BrightenCostHalves - 1 : BrightenCostHalves;

    // Glow yang dibayar seorang karakter selama battle ini (untuk Glow Share).
    public int SpentBy(PlayerBattle member) =>
        member != null && spentByActor.TryGetValue(member, out int halves) ? halves : 0;

    public int Warmth => Mathf.Min(WarmthFull, warmthSpentHalves / 2);
    public bool WarmthReady => Warmth >= WarmthFull;
    public IReadOnlyList<LanternCharm> Installed => installed;

    public PlayerBattle Bearer
    {
        get
        {
            if (manager == null)
            {
                return null;
            }

            return manager.party.Find(p => p != null && p.role == PartyRole.MC);
        }
    }

    public bool BearerStanding => Bearer != null && !Bearer.IsDead;

    // Bram's Wristband: 1,2x, +0,1x per Blaze (maks. 1,5x).
    public float AttackMultiplier =>
        HasInstalled(CharmEffect.AttackBoost) ? Mathf.Min(1.5f, 1.2f + 0.1f * BlazeCount) : 1f;

    // -------------------
    // Token
    // -------------------
    public Lanternworks.CharmTokens TokensOf(LanternCharm charm)
    {
        if (charm == null)
        {
            return new Lanternworks.CharmTokens();
        }

        if (!tokens.TryGetValue(charm, out Lanternworks.CharmTokens state))
        {
            state = new Lanternworks.CharmTokens { id = charm.id };
            tokens[charm] = state;
        }

        return state;
    }

    public int Heat(LanternCharm charm) => installed.Contains(charm) ? TokensOf(charm).Heat : 0;

    /// <summary>Glow yang didapat di awal ronde berikutnya (pemasukan dasar + Blaze), untuk meter Glow.</summary>
    public int NextRoundIncomeHalves => (BearerStanding ? IncomeHalves : DimmedIncomeHalves) + BlazeCount * BlazeIncomeHalves;

    public int SparkCount => Count(t => t.sparks);
    public int FlameCount => Count(t => t.flames);
    public int BlazeCount => Count(t => t.blaze ? 1 : 0);

    private int Count(Func<Lanternworks.CharmTokens, int> pick)
    {
        int total = 0;
        foreach (LanternCharm charm in installed)
        {
            total += pick(TokensOf(charm));
        }

        return total;
    }

    // Spark: maks. 1 per charm; charm yang sudah Blaze tidak menampung token lagi.
    private bool Spark(LanternCharm charm)
    {
        Lanternworks.CharmTokens state = TokensOf(charm);
        if (state.blaze || state.sparks > 0)
        {
            return false;
        }

        state.sparks = 1;
        return true;
    }

    // Ignite: Spark jadi Flame; Flame ketiga membentuk Blaze.
    private bool Ignite(LanternCharm charm)
    {
        Lanternworks.CharmTokens state = TokensOf(charm);
        if (state.blaze || state.sparks == 0)
        {
            return false;
        }

        state.sparks = 0;
        state.flames++;

        if (state.flames >= FlamesPerBlaze)
        {
            state.flames = 0;
            state.blaze = true;
            Say(charm.name + ": BLAZE! (+1 Glow every round)", Lantern);
        }

        return true;
    }

    private int IgniteAll(IEnumerable<LanternCharm> charms)
    {
        int lit = 0;
        foreach (LanternCharm charm in new List<LanternCharm>(charms))
        {
            if (Ignite(charm)) lit++;
        }

        return lit;
    }

    // -------------------
    // Awal battle / ronde
    // -------------------
    public void BeginBattle(BattleManager owner)
    {
        manager = owner;
        ivoLevel = PartyProgress.Level(PartyMemberId.Ivo);
        spentByActor.Clear();
        Lanternworks.EnsureSatchel();

        satchel.Clear();
        satchel.AddRange(Lanternworks.SatchelCharms());

        installed.Clear();
        tokens.Clear();
        foreach (string id in Lanternworks.Run.installed)
        {
            LanternCharm charm = LanternCharmCatalog.Find(id);

            if (charm != null && !installed.Contains(charm) && Lanternworks.IsFrameUnlocked(charm.frame) &&
                InstalledIn(charm.frame).Count < Lanternworks.SlotCount(charm.frame))
            {
                installed.Add(charm);
            }
        }

        foreach (Lanternworks.CharmTokens saved in Lanternworks.Run.tokens)
        {
            LanternCharm charm = LanternCharmCatalog.Find(saved.id);
            if (charm != null && installed.Contains(charm))
            {
                tokens[charm] = new Lanternworks.CharmTokens
                {
                    id = saved.id,
                    sparks = Mathf.Clamp(saved.sparks, 0, 1),
                    flames = Mathf.Clamp(saved.flames, 0, FlamesPerBlaze - 1),
                    blaze = saved.blaze
                };
            }
        }

        GlowHalves = Mathf.Clamp(Lanternworks.Run.afterglowHalves, 0, Lanternworks.MaxAfterglowHalves);
        spentHalves = 0;
        warmthSpentHalves = 0;
        lastSkillCostHalves = 0;
        echoUsedThisRound.Clear();
        usedThisBattle.Clear();
        brightenedThisRound.Clear();
        flaredThisBattle.Clear();
        RevealIntents = false;

        if (GlowHalves > 0)
        {
            Say("Afterglow +" + Lanternworks.FormatGlow(GlowHalves) + " Glow", Lantern);
        }

        if (ivoLevel >= MasterLevel)
        {
            Gain(2);
            Say("Lamplighter Lv " + MasterLevel + ": +2 Glow", Lantern);
        }

        foreach (LanternCharm charm in new List<LanternCharm>(installed))
        {
            if (charm.power == CharmPower.Kindle)
            {
                Apply(charm);
            }
        }

        NotifyChanged();
    }

    public void BeginRound(int round, BattleAdvantage advantage)
    {
        int income = BearerStanding ? IncomeHalves : DimmedIncomeHalves;

        if (round == 1 && advantage == BattleAdvantage.EnemyFirst)
        {
            income = DimmedIncomeHalves;
        }
        else if (round == 1 && advantage == BattleAdvantage.PlayerFirst)
        {
            income += 2;
        }

        Gain(income);

        if (!BearerStanding)
        {
            Say("The lantern dims: +" + Lanternworks.FormatGlow(income) + " Glow", Dim);
        }

        // Blaze: pemasukan tambahan, inti dari mesin yang dibangun semalaman.
        int blazes = BlazeCount;
        if (blazes > 0)
        {
            Gain(blazes * BlazeIncomeHalves);
            Say("Blaze x" + blazes + ": +" + Lanternworks.FormatGlow(blazes * BlazeIncomeHalves) + " Glow", Lantern);
        }

        echoUsedThisRound.Clear();
        brightenedThisRound.Clear();
        freeDefendUsedThisRound = false;
        NotifyChanged();
    }

    // -------------------
    // Harga dan pembayaran
    // -------------------
    public int CostOf(SkillData skill) => skill == null ? 0 : skill.GlowCostHalves;

    public int DefendCost =>
        !freeDefendUsedThisRound && HasInstalled(CharmEffect.FreeDefend) ? 0 : DefendCostHalves;

    public bool CanAfford(int halves) => GlowHalves >= halves;

    public void PaySkill(SkillData skill)
    {
        int cost = CostOf(skill);

        if (!skill.isBasicAttack)
        {
            lastSkillCostHalves = cost;
        }

        Spend(cost);

        if (skill.requiresFullWarmth)
        {
            warmthSpentHalves = 0;
        }
    }

    public void PayDefend()
    {
        int cost = DefendCost;

        if (cost == 0)
        {
            freeDefendUsedThisRound = true;
            LanternCharm horseshoe = installed.Find(c => c.effect == CharmEffect.FreeDefend);
            bool sparked = Spark(horseshoe);
            Say(horseshoe.name + ": free Defend" + (sparked ? " · Spark" : string.Empty), Lantern);
        }

        Spend(cost);
    }

    // Tanpa pembayar eksplisit, Glow dihitung milik karakter yang sedang giliran.
    public void Spend(int halves) => Spend(halves, manager != null ? manager.CurrentActor : null);

    public void Spend(int halves, PlayerBattle payer)
    {
        if (halves <= 0)
        {
            NotifyChanged();
            return;
        }

        int paid = Mathf.Min(halves, GlowHalves);
        if (payer != null)
        {
            spentByActor[payer] = SpentBy(payer) + paid;
        }

        GlowHalves = Mathf.Max(0, GlowHalves - halves);
        spentHalves += halves;
        warmthSpentHalves += halves;
        // Cheat Infinite Glow (Tester Controls): Glow selalu kembali penuh.
        if (BattleCheats.InfiniteGlow) GlowHalves = CapacityHalves;
        NotifyChanged();
    }

    public void Gain(int halves)
    {
        if (halves <= 0)
        {
            return;
        }

        GlowHalves = Mathf.Min(CapacityHalves, GlowHalves + halves);
        NotifyChanged();
    }

    // Aksi termurah yang masih mungkin; dipakai untuk mengakhiri giliran
    // otomatis saat Glow habis.
    public bool CanAffordAnything(PlayerBattle actor)
    {
        if (actor == null)
        {
            return false;
        }

        if (CanAfford(AttackCostHalves) || CanAfford(DefendCost))
        {
            return true;
        }

        foreach (SkillData skill in actor.GetUnlockedSkills())
        {
            if (skill != null && CanAfford(CostOf(skill)) && IsSkillUsable(actor, skill))
            {
                return true;
            }
        }

        return false;
    }

    public bool IsSkillUsable(PlayerBattle actor, SkillData skill)
    {
        if (actor == null || skill == null || !actor.IsSkillAvailable(skill))
        {
            return false;
        }

        // Rekindle butuh sekutu yang pingsan; Double Wick butuh frame yang bisa dinyalakan.
        if (skill.effectType == SkillEffectType.Revive &&
            (manager == null || !manager.party.Exists(p => p != null && p.HasOwnHp && p.IsDead)))
        {
            return false;
        }

        if (skill.effectType == SkillEffectType.DoubleWick && BrightenableFrames().Count == 0)
        {
            return false;
        }

        return !skill.requiresFullWarmth || WarmthReady;
    }

    // -------------------
    // Lanternworks: Install
    // -------------------
    public List<LanternCharm> InstalledIn(LanternFrame frame) =>
        installed.FindAll(c => c.frame == frame);

    public IReadOnlyList<LanternCharm> Satchel => satchel;

    public int InstallCost(LanternCharm charm) => charm != null ? charm.costHalves : 0;

    // Frame penuh: charm yang akan ditimpa = yang termurah dan lebih murah
    // dari charm baru (seri: slot paling atas). Null kalau tidak ada.
    public LanternCharm ReplaceTarget(LanternCharm charm)
    {
        if (charm == null)
        {
            return null;
        }

        List<LanternCharm> frame = InstalledIn(charm.frame);
        if (frame.Count < Lanternworks.SlotCount(charm.frame))
        {
            return null;
        }

        LanternCharm cheapest = null;
        foreach (LanternCharm other in frame)
        {
            if (other.costHalves < charm.costHalves && (cheapest == null || other.costHalves < cheapest.costHalves))
            {
                cheapest = other;
            }
        }

        return cheapest;
    }

    public bool CanInstall(LanternCharm charm)
    {
        if (charm == null || !satchel.Contains(charm) || installed.Contains(charm) ||
            !Lanternworks.IsFrameUnlocked(charm.frame))
        {
            return false;
        }

        return InstalledIn(charm.frame).Count < Lanternworks.SlotCount(charm.frame) || ReplaceTarget(charm) != null;
    }

    public List<LanternCharm> InstallableCharms() => new List<LanternCharm>(satchel).FindAll(CanInstall);

    public void Install(LanternCharm charm)
    {
        if (charm == null || installed.Contains(charm))
        {
            return;
        }

        LanternCharm replaced = ReplaceTarget(charm);

        if (replaced != null)
        {
            // Charm baru mengambil slot yang sama; token di slot itu ikut pindah,
            // charm lama kembali ke satchel.
            installed[installed.IndexOf(replaced)] = charm;
            Lanternworks.CharmTokens moved = TokensOf(replaced);
            tokens.Remove(replaced);
            moved.id = charm.id;
            tokens[charm] = moved;
            Say("Installed " + charm.name + " over " + replaced.name, Lantern);
        }
        else
        {
            installed.Add(charm);
            Say("Installed " + charm.name + " (" + charm.frame + " Frame)", Lantern);
        }

        if (charm.power == CharmPower.Kindle)
        {
            Apply(charm);
        }

        NotifyChanged();
    }

    // -------------------
    // Lanternworks: Brighten (dive satu frame)
    // -------------------
    public bool BrightenedThisRound(LanternFrame frame) => brightenedThisRound.Contains(frame);

    public bool FlareReady(LanternFrame frame) => !flaredThisBattle.Contains(frame);

    public bool CanBrighten(LanternFrame frame) =>
        BearerStanding && Lanternworks.IsFrameUnlocked(frame) &&
        InstalledIn(frame).Count > 0 && !brightenedThisRound.Contains(frame);

    // Frame yang bisa dinyalakan, paling banyak charm lebih dulu
    // (seri: urutan frame Base, Lens, Shield, Reflector).
    public List<LanternFrame> BrightenableFrames()
    {
        var frames = new List<LanternFrame>();
        foreach (LanternFrame frame in Enum.GetValues(typeof(LanternFrame)))
        {
            if (CanBrighten(frame))
            {
                frames.Add(frame);
            }
        }

        frames.Sort((a, b) =>
        {
            int count = InstalledIn(b).Count.CompareTo(InstalledIn(a).Count);
            return count != 0 ? count : a.CompareTo(b);
        });

        return frames;
    }

    // Double Wick (skill Ivo): Brighten dua frame sekaligus, tanpa biaya Brighten.
    public IEnumerator DoubleWickRoutine()
    {
        List<LanternFrame> frames = BrightenableFrames();

        for (int i = 0; i < frames.Count && i < 2; i++)
        {
            yield return BrightenRoutine(frames[i]);
        }
    }

    // Cahaya turun dari slot paling atas: Pulse charm di slot itu, lalu
    // bonus slot frame (hanya kalau slot berisi). Setelah slot terakhir,
    // Flare kalau ini nyala pertama frame tersebut di battle ini.
    public IEnumerator BrightenRoutine(LanternFrame frame)
    {
        brightenedThisRound.Add(frame);

        PlayerBattle bearer = Bearer;
        if (bearer != null)
        {
            BattleCamera.Action(bearer, false);
        }

        Say("Brighten: " + frame + " Frame", Lantern);
        yield return new WaitForSeconds(ChainStepDelay);

        List<LanternCharm> slots = InstalledIn(frame);
        for (int i = 0; i < slots.Count; i++)
        {
            LanternCharm charm = slots[i];

            if (charm.power == CharmPower.Pulse)
            {
                Apply(charm);
                NotifyChanged();
                yield return new WaitForSeconds(ChainStepDelay);
            }

            if (ApplySlotBonus(frame, i, charm))
            {
                NotifyChanged();
                yield return new WaitForSeconds(ChainStepDelay);
            }
        }

        if (flaredThisBattle.Add(frame))
        {
            ApplyFlare(frame);
            NotifyChanged();
            yield return new WaitForSeconds(ChainStepDelay);
        }

        BattleCamera.Home();
    }

    private bool ApplySlotBonus(LanternFrame frame, int slot, LanternCharm charm)
    {
        switch (LanternFrameInfo.SlotBonusAt(frame, slot))
        {
            case SlotBonus.Glow:
                Gain(1);
                Say("Slot " + (slot + 1) + ": +1 Glow", Lantern);
                return true;

            case SlotBonus.Spark:
                if (!Spark(charm)) return false;
                Say("Slot " + (slot + 1) + ": Spark " + charm.name, Lantern);
                return true;

            case SlotBonus.Ignite:
                int lit = IgniteAll(InstalledIn(frame));
                if (lit == 0) return false;
                Say("Slot " + (slot + 1) + ": Ignite x" + lit, Lantern);
                return true;

            default:
                return false;
        }
    }

    private void ApplyFlare(LanternFrame frame)
    {
        switch (frame)
        {
            case LanternFrame.Base:
                Gain(2);
                break;

            case LanternFrame.Lens:
                DebuffEnemies(10f);
                break;

            case LanternFrame.Shield:
                HealLowest(10f);
                break;

            case LanternFrame.Reflector:
                Gain(lastSkillCostHalves / 2);
                break;
        }

        Say(frame + " Flare: " + LanternFrameInfo.FlareText(frame), Lantern);
    }

    // -------------------
    // Echo
    // -------------------
    // Belum ada charm Echo untuk musuh tumbang (Post Stamp sekarang Vigil).
    public void OnEnemyDefeated()
    {
    }

    public void OnAllyFell() => TriggerEcho(CharmEffect.AllyFallGlow);

    public void OnGuardedHit() => TriggerEcho(CharmEffect.GuardedHitGlow);

    private void TriggerEcho(CharmEffect effect)
    {
        foreach (LanternCharm charm in new List<LanternCharm>(installed))
        {
            if (charm.power != CharmPower.Echo || charm.effect != effect)
            {
                continue;
            }

            if (echoUsedThisRound.Contains(charm) || (charm.oncePerBattle && usedThisBattle.Contains(charm)))
            {
                continue;
            }

            echoUsedThisRound.Add(charm);
            usedThisBattle.Add(charm);
            Apply(charm);
        }
    }

    // -------------------
    // Efek charm
    // -------------------
    private void Apply(LanternCharm charm)
    {
        switch (charm.effect)
        {
            case CharmEffect.LunchboxGlow:
                Gain(1);
                Say(charm.name + ": +1 Glow" + (Spark(charm) ? " · Spark" : string.Empty), Lantern);
                break;

            case CharmEffect.FlagGlow:
                int flag = Heat(charm) > 0 ? 2 : 1;
                Gain(flag);
                Say(charm.name + ": +" + Lanternworks.FormatGlow(flag) + " Glow", Lantern);
                break;

            case CharmEffect.LanternHarvest:
                int harvest = FlameCount + 2 * BlazeCount;
                Gain(harvest);
                Say(charm.name + ": +" + (harvest > 0 ? Lanternworks.FormatGlow(harvest) : "0") + " Glow", Lantern);
                break;

            case CharmEffect.RevealEnemies:
                RevealIntents = true;
                Say(charm.name + ": next 2 intents" + (Spark(charm) ? " · Spark" : string.Empty), Lantern);
                break;

            case CharmEffect.EnemyDefDown:
                float percent = Mathf.Min(40f, 10f + 10f * Heat(charm));
                DebuffEnemies(percent);
                Say(charm.name + ": enemy DEF -" + Mathf.RoundToInt(percent) + "%", Lantern);
                break;

            case CharmEffect.SparkFrame:
                int sparked = 0;
                foreach (LanternCharm other in InstalledIn(charm.frame))
                {
                    if (Spark(other)) sparked++;
                }

                Say(charm.name + ": Spark x" + sparked, Lantern);
                break;

            case CharmEffect.GuardedHitGlow:
                Gain(1);
                Say(charm.name + ": +1 Glow" + (Ignite(charm) ? " · Ignite" : string.Empty), Lantern);
                break;

            case CharmEffect.HealLowestAlly:
                int frameHeat = 0;
                foreach (LanternCharm other in InstalledIn(charm.frame)) frameHeat += Heat(other);
                float heal = Mathf.Min(30f, 10f + 5f * frameHeat);
                HealLowest(heal);
                Say(charm.name + ": heal " + Mathf.RoundToInt(heal) + "%", Lantern);
                break;

            case CharmEffect.RefundLastSkill:
                int refund = lastSkillCostHalves / 2;
                Gain(refund);
                Say(charm.name + ": +" + (refund > 0 ? Lanternworks.FormatGlow(refund) : "0") + " Glow" +
                    (Spark(charm) ? " · Spark" : string.Empty), Lantern);
                break;

            case CharmEffect.AllyFallGlow:
                Gain(4);
                int ignited = IgniteAll(installed);
                Say(charm.name + ": +4 Glow · Ignite x" + ignited, Lantern);
                break;

            case CharmEffect.StampVictory:
                foreach (LanternCharm other in InstalledIn(charm.frame)) Spark(other);
                Ignite(charm);
                Say(charm.name + ": Spark the frame · Ignite", Lantern);
                break;
        }
    }

    private void DebuffEnemies(float percent)
    {
        if (manager == null) return;

        foreach (EnemyBattle enemy in manager.enemies)
        {
            if (enemy != null && !enemy.IsDead)
            {
                enemy.ApplyDefDebuff(percent, 1);
            }
        }
    }

    private void HealLowest(float percent)
    {
        if (manager == null) return;

        PlayerBattle lowest = null;
        foreach (PlayerBattle member in manager.party)
        {
            if (member != null && member.HasOwnHp && !member.IsDead &&
                (lowest == null || member.HpPercent < lowest.HpPercent))
            {
                lowest = member;
            }
        }

        if (lowest != null)
        {
            lowest.Heal(Mathf.CeilToInt(lowest.maxHP * percent / 100f));
        }
    }

    private bool HasInstalled(CharmEffect effect) => installed.Exists(c => c.effect == effect);

    // -------------------
    // Menang
    // -------------------
    public void CommitVictory()
    {
        // Vigil: persiapan untuk battle berikutnya malam ini.
        foreach (LanternCharm charm in new List<LanternCharm>(installed))
        {
            if (charm.power == CharmPower.Vigil)
            {
                Apply(charm);
            }
        }

        var ids = new List<string>();
        var saved = new List<Lanternworks.CharmTokens>();

        foreach (LanternCharm charm in installed)
        {
            ids.Add(charm.id);
            Lanternworks.CharmTokens state = TokensOf(charm);
            saved.Add(new Lanternworks.CharmTokens { id = charm.id, sparks = state.sparks, flames = state.flames, blaze = state.blaze });
        }

        Lanternworks.CommitBattle(ids, saved, Mathf.Min(GlowHalves, Lanternworks.MaxAfterglowHalves));
    }

    // -------------------
    // Tampilan
    // -------------------
    private static readonly Color Lantern = new Color(1f, 0.84f, 0.45f);
    private static readonly Color Dim = new Color(0.7f, 0.66f, 0.6f);

    private void Say(string text, Color color)
    {
        PlayerBattle bearer = Bearer;

        if (bearer != null)
        {
            BattleHitReaction.For(bearer).Label(text, color);
        }
        else
        {
            Debug.Log("[Lanternworks] " + text);
        }
    }

    private void NotifyChanged() => Changed?.Invoke();
}

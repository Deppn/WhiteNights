using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Dua mode urutan giliran (Turn Order Mode di Inspector):
//
// Speed (gaya Octopath): tiap ronde semua yang masih hidup -- MC, kedua
//   teman, dan musuh -- diurutkan menurut SPD (ditambah sedikit acak).
//   Urutan ronde berikutnya sudah diketahui sejak awal ronde (Next Turn).
//   Defend membuat karakter itu jalan paling awal di ronde berikutnya.
//
// Role Phases (subbab 2.2.6 proposal): giliran dukungan karakter utama ->
//   dua karakter aktif -> tindakan musuh; urutan ditentukan peran, bukan
//   kecepatan, dan tetap sama di setiap ronde.
//
// Kedua mode memakai BattleState.activeAdvantage di ronde 1: PlayerFirst
// (MC menebas simbol di field) membuat party jalan lebih dulu, EnemyFirst
// (disergap) membuat musuh jalan lebih dulu.
//
// Glow dan Lanternworks (proposal subbab 3.1.2.2.2-3.1.2.2.3): party berbagi
// satu persediaan Glow (BattleLantern). Pada gilirannya seorang karakter
// boleh beraksi berkali-kali selama Glow cukup, lalu menekan End Turn;
// giliran juga berakhir sendiri kalau Glow tidak cukup untuk aksi apa pun.
public enum TurnOrderMode
{
    Speed = 0,
    RolePhases = 1
}

// Satu giliran di urutan ronde: anggota party ATAU musuh.
public sealed class BattleTurn
{
    public PlayerBattle member;
    public EnemyBattle enemy;
    public float roll;

    public bool IsEnemy => enemy != null;

    public string Name =>
        member != null ? member.characterName :
        enemy != null ? enemy.characterName : string.Empty;

    public int Speed => member != null ? member.speed : enemy != null ? enemy.speed : 0;

    public bool CanAct =>
        member != null ? !member.HasOwnHp || !member.IsDead :
        enemy != null && !enemy.IsDead;
}

public class BattleManager : MonoBehaviour
{
    public static BattleManager instance;

    private enum ActorTurnState
    {
        WaitingForInput,
        Resolving,
        Done
    }

    [Header("Urutan Giliran")]
    [Tooltip(
        "Speed: gaya Octopath, semua (party dan musuh) diurutkan menurut " +
        "SPD tiap ronde. Role Phases: sesuai proposal, MC -> teman -> musuh."
    )]
    public TurnOrderMode turnOrderMode = TurnOrderMode.Speed;

    [Tooltip(
        "Acakan SPD tiap ronde (0,1 = +/-10%), supaya yang SPD-nya mirip " +
        "kadang bertukar urutan seperti di Octopath."
    )]
    [Range(0f, 0.3f)]
    public float speedVariance = 0.1f;

    [Header("Party dan Musuh (diisi otomatis oleh BattleSetup)")]
    public List<PlayerBattle> party = new List<PlayerBattle>();
    public List<EnemyBattle> enemies = new List<EnemyBattle>();

    // Alias untuk kompatibilitas script lama yang masih memakai
    // BattleManager.instance.player / .enemy (mis. fallback lunge target).
    public PlayerBattle player => party.Count > 0 ? party[0] : null;
    public EnemyBattle enemy => enemies.Count > 0 ? enemies[0] : null;

    [Header("Settings")]
    [Tooltip(
        "Jeda setelah aksi selesai (animasi habis dan karakter kembali ke " +
        "tempat) sebelum giliran berikutnya. Damage sendiri masuk tepat di " +
        "frame benturan animasi (AnimationEvent OnBattleImpact)."
    )]
    [Min(0f)]
    public float afterActionDelay = 0.35f;

    [Tooltip("Jeda sebelum musuh mulai menyerang di gilirannya (banner giliran tampil dulu).")]
    [Min(0f)]
    public float enemyTurnLeadIn = 0.45f;

    [Tooltip("Lama aksi bersiap musuh (intent Charging) sebelum giliran berikutnya.")]
    [Min(0f)]
    public float enemyChargeDuration = 0.9f;

    public int baseAttackDamage = 10;

    [Tooltip("Jeda sebelum scene kembali ke room setelah menang.")]
    public float victoryReturnDelay = 3f;

    [Header("Cutscene Setelah Menang (Opsional)")]
    [Tooltip(
        "Cutscene yang dimainkan DI SCENE BATTLE ini sesaat setelah " +
        "menang, sebelum pemain dikembalikan ke room. Dipakai untuk " +
        "adegan penutup setelah Dream Dragon kalah.\n\n" +
        "Kosongkan kalau tidak ada. Director yang diisi di sini harus " +
        "dimatikan Play Automatically On Scene Start-nya, supaya tidak " +
        "ikut jalan begitu scene battle dimuat."
    )]
    public StoryCutsceneDirector victoryCutscene;

    [Tooltip(
        "Hanya mainkan Victory Cutscene kalau encounter yang baru " +
        "dimenangkan adalah pertarungan terakhir. Dicocokkan dengan " +
        "Encounter Name pada aset Battle Encounter. Kosongkan untuk " +
        "memainkannya setiap kali menang."
    )]
    public string victoryCutsceneEncounterName = "";

    public QTEManager qteManager;

    [Header("Event Opsional")]
    public UnityEvent onEnemiesDefeated;

    [Tooltip(
        "Dipanggil kalau kedua bayangan teman gugur. BattleUIController " +
        "memakai ini untuk memunculkan panel Game Over (Retry / Main Menu)."
    )]
    public UnityEvent onPartyDefeated;

    [Tooltip(
        "Dipanggil setiap kali giliran berpindah ke anggota party baru. " +
        "UI panel skill/attack/defend dengarkan event ini untuk refresh " +
        "tombol -- bukan tiap frame, supaya tidak boros."
    )]
    public UnityEvent<PlayerBattle> onActorTurnStarted;

    [Tooltip(
        "Dipanggil begitu Player Phase selesai dan giliran pindah ke " +
        "musuh. UI bisa dengarkan ini untuk menyembunyikan/menonaktifkan " +
        "panel aksi selama musuh menyerang."
    )]
    public UnityEvent onEnemyPhaseStarted;

    [Tooltip(
        "Dipanggil di awal tiap ronde, dengan nomor ronde (mulai dari 1). " +
        "Dipakai bar urutan giliran di UI."
    )]
    public UnityEvent<int> onRoundStarted;

    [Tooltip("Mode Speed: dipanggil saat giliran berpindah ke seorang musuh.")]
    public UnityEvent<EnemyBattle> onEnemyTurnStarted;

    [Tooltip(
        "Dipanggil saat karakter yang sama boleh beraksi lagi di giliran " +
        "yang sama (Glow masih cukup). UI memunculkan panel perintah lagi."
    )]
    public UnityEvent<PlayerBattle> onActorActionReady = new UnityEvent<PlayerBattle>();

    private ActorTurnState turnState = ActorTurnState.Done;

    // Mode Speed: urutan ronde ini dan ronde berikutnya.
    private readonly List<BattleTurn> timeline = new List<BattleTurn>();
    private readonly List<BattleTurn> nextTimeline = new List<BattleTurn>();
    private bool endTurnRequested;
    private int currentTurnIndex = -1;
    private int currentActorIndex = -1;
    private bool battleEnded;
    private bool battleStarted;
    private int roundNumber;

    private EnemyBattle selectedEnemyTarget;
    private PlayerBattle selectedAllyTarget;

    // Urutan giliran ronde ini: karakter pendukung (MC) lebih dulu, baru
    // anggota party aktif. Dibangun ulang tiap ronde supaya anggota yang
    // gugur langsung hilang dari bar urutan di UI.
    private readonly List<PlayerBattle> turnOrder = new List<PlayerBattle>();

    // Seluruh anggota party (termasuk yang sudah gugur) dalam urutan
    // tetap MC -> teman perempuan -> teman laki-laki. Dipakai HUD supaya
    // slot di layar sejajar dengan urutan giliran, bukan dengan urutan
    // Player Prefabs di BattleSetup.
    private readonly List<PlayerBattle> orderedParty = new List<PlayerBattle>();

    // Skill yang sedang menunggu hasil QTE. Efeknya baru diterapkan
    // kalau QTE berhasil -- kalau gagal, skill tidak menghasilkan efek
    // sama sekali dan giliran itu terbuang (proposal subbab 2.2.8).
    private SkillData pendingQteSkill;
    private PlayerBattle pendingQteActor;

    public int CurrentRound => roundNumber;

    public IReadOnlyList<PlayerBattle> TurnOrder => turnOrder;

    public IReadOnlyList<PlayerBattle> PartyInOrder => orderedParty;

    public PlayerBattle CurrentActor =>
        currentActorIndex >= 0 && currentActorIndex < turnOrder.Count
            ? turnOrder[currentActorIndex]
            : null;

    public bool IsWaitingForPlayerInput =>
        !battleEnded && turnState == ActorTurnState.WaitingForInput;

    public bool IsBattleEnded => battleEnded;

    // Mode Speed: seluruh urutan ronde ini (party + musuh) dan ronde berikutnya.
    public IReadOnlyList<BattleTurn> Timeline => timeline;
    public IReadOnlyList<BattleTurn> NextTimeline => nextTimeline;

    public BattleTurn CurrentTurn =>
        currentTurnIndex >= 0 && currentTurnIndex < timeline.Count
            ? timeline[currentTurnIndex]
            : null;

    public BattleAdvantage Advantage => BattleState.activeAdvantage;

    // Persediaan Glow, Warmth, dan charm Lanternworks untuk battle ini.
    public BattleLantern Lantern { get; private set; }

    void Awake()
    {
        if (instance == null) instance = this;
        else if (instance != this) Destroy(gameObject);

        Lantern = GetComponent<BattleLantern>();
        if (Lantern == null) Lantern = gameObject.AddComponent<BattleLantern>();
    }

    // -------------------
    // Registration API
    // Dipanggil oleh BattleSetup setelah spawn
    // -------------------
    public void RegisterPartyMember(PlayerBattle p)
    {
        if (p != null && !party.Contains(p))
        {
            party.Add(p);
        }
    }

    public void RegisterEnemyMember(EnemyBattle e)
    {
        if (e != null && !enemies.Contains(e))
        {
            enemies.Add(e);
        }
    }

    // Nama lama, dipertahankan supaya BattleSetup versi 1v1 lama masih kompilasi.
    public void RegisterPlayer(PlayerBattle p) => RegisterPartyMember(p);
    public void RegisterEnemy(EnemyBattle e) => RegisterEnemyMember(e);

    // Panggil setelah semua party/enemy selesai di-spawn (BattleSetup
    // memanggil ini otomatis).
    public void BeginBattle()
    {
        if (battleStarted) return;

        battleStarted = true;
        battleEnded = false;
        roundNumber = 0;

        // Disusun di sini juga, bukan cuma saat ronde pertama mulai,
        // supaya HUD sudah menampilkan slot yang benar sejak frame awal.
        RebuildOrderedParty();

        // SkillData dari SkillDatabase itu instance statis yang dipakai
        // ulang antar battle -- cooldown dan batas once-per-battle harus
        // dibersihkan, kalau tidak sisa battle sebelumnya ikut terbawa.
        for (int i = 0; i < party.Count; i++)
        {
            party[i]?.ResetForNewBattle();
        }

        // Statistik level Ivo/Wren/Corin (PartyProgress).
        PartyProgress.PrepareBattle(party);

        Lantern.BeginBattle(this);

        // Tanpa satu pun anggota ber-HP, syarat kalah tidak akan pernah
        // terpenuhi dan ronde akan berputar terus tanpa akhir. Ini selalu
        // salah setting scene, jadi lebih baik keras-keras di console.
        if (!party.Exists(p => p != null && p.CountsForPartyDefeat))
        {
            Debug.LogError(
                "[BattleManager] Tidak ada anggota party yang punya status " +
                "HP. Player Prefabs di BattleSetup harus berisi kedua " +
                "bayangan teman (Role = Female Friend / Male Friend), " +
                "bukan hanya karakter utama.",
                this
            );
        }

        AnnounceAdvantage();
        AudioDirector.Play("battle_start");
        StartCoroutine(BeginRoundsRoutine());
    }

    // First Strike (MC menyerang simbol di field): musuh biasa langsung kena
    // pukulan pembuka sebesar persentase HP maksimumnya, tidak sampai kalah.
    // Bos (punya fase) hanya kena keuntungan giliran dan Glow.
    public static float FirstStrikeOpeningDamage => BattleRules.Current.firstStrikeOpeningDamage;

    private IEnumerator BeginRoundsRoutine()
    {
        if (Advantage == BattleAdvantage.PlayerFirst)
        {
            yield return new WaitForSeconds(0.6f);
            bool any = false;
            foreach (EnemyBattle enemy in enemies)
            {
                if (enemy == null || enemy.IsDead || enemy.HasPhases) continue;
                int damage = Mathf.Min(Mathf.Max(1, Mathf.CeilToInt(enemy.maxHP * FirstStrikeOpeningDamage)), enemy.CurrentHP - 1);
                if (damage <= 0) continue;
                enemy.TakeDamage(damage);
                any = true;
            }

            if (any)
            {
                AudioDirector.Play("hit_heavy");
                yield return new WaitForSeconds(0.5f);
            }
        }

        yield return turnOrderMode == TurnOrderMode.Speed ? SpeedRoundRoutine() : RoundRoutine();
    }

    private void AnnounceAdvantage()
    {
        string text =
            Advantage == BattleAdvantage.PlayerFirst ? "First Strike! The party moves first and lands an opening blow." :
            Advantage == BattleAdvantage.EnemyFirst ? "Ambushed! The enemies move first." :
            null;

        if (text != null && GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(text);
        }
    }

    // -------------------
    // Target Selection
    // Hubungkan ke tombol/portrait UI: klik musuh -> SelectEnemyTarget,
    // klik ally -> SelectAllyTarget, sebelum menekan tombol skill.
    // -------------------
    public void SelectEnemyTarget(EnemyBattle target)
    {
        selectedEnemyTarget = target;
    }

    public void SelectAllyTarget(PlayerBattle target)
    {
        selectedAllyTarget = target;
    }

    // -------------------
    // UI / Button API -- semua beraksi atas CurrentActor
    // -------------------
    public void PlayerAttack()
    {
        if (!CanAct()) return;

        SkillData basic = BasicAttackFor(CurrentActor);
        if (!Lantern.CanAfford(Lantern.CostOf(basic))) return;

        Lantern.PaySkill(basic);
        turnState = ActorTurnState.Resolving;
        StartCoroutine(ActorAttackRoutine(basic));
    }

    // Skill lama berbasis QTE generik (tanpa SkillData spesifik).
    public void UseSkill()
    {
        if (!CanAct()) return;

        turnState = ActorTurnState.Resolving;
        StartCoroutine(SkillRoutine());
    }

    // Skill berbasis SkillData. Hubungkan tiap tombol skill (Slash,
    // Heavy Strike, Heal, dst) ke method ini.
    public void UseSpecificSkill(SkillData skill)
    {
        if (!CanAct() || skill == null) return;

        // Syarat unlock, batas once-per-battle, Warmth, dan harga Glow
        // diperiksa di sini juga, bukan cuma di UI -- supaya tombol yang
        // telanjur ter-klik dua kali tidak menembus batas pemakaian.
        if (!Lantern.IsSkillUsable(CurrentActor, skill)) return;
        if (!Lantern.CanAfford(Lantern.CostOf(skill))) return;

        Lantern.PaySkill(skill);
        turnState = ActorTurnState.Resolving;
        StartCoroutine(SpecificSkillRoutine(skill));
    }

    public void Defend()
    {
        if (!CanAct()) return;
        if (!Lantern.CanAfford(Lantern.DefendCost)) return;

        Lantern.PayDefend();
        turnState = ActorTurnState.Resolving;
        StartCoroutine(DefendRoutine());
    }

    // Menutup giliran karakter yang sedang aktif (sisa Glow disimpan).
    public void EndTurn()
    {
        if (!battleEnded && turnState == ActorTurnState.WaitingForInput && CurrentActor != null)
        {
            endTurnRequested = true;
        }
    }

    // -------------------
    // Fury: battle yang berlarut membuat musuh makin ganas
    // -------------------
    public static int FuryFromRound => BattleRules.Current.furyFromRound;
    public static float FuryPerRound => BattleRules.Current.furyPerRound;
    public static float FuryMax => BattleRules.Current.furyMax;

    // Pengali damage musuh: x1 sampai ronde 4, lalu +10% tiap ronde (maks x2).
    public float EnemyFury => FuryAt(roundNumber);

    public static float FuryAt(int round) =>
        round < FuryFromRound ? 1f : 1f + Mathf.Min(FuryMax, FuryPerRound * (round - FuryFromRound + 1));

    private void AnnounceFury()
    {
        // Bos berfase (Dream Dragon) punya Enrage/Frenzy sendiri dan tidak ikut Fury.
        if (roundNumber < FuryFromRound || !enemies.Exists(e => e != null && !e.IsDead && !e.HasPhases)) return;

        int percent = Mathf.RoundToInt((EnemyFury - 1f) * 100f);
        AudioDirector.Play("fury", roundNumber == FuryFromRound ? 1f : 0.6f);
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(roundNumber == FuryFromRound
                ? $"The enemies grow furious! Damage +{percent}% and rising each round."
                : $"Fury: enemy damage +{percent}%");
        }

        foreach (EnemyBattle e in enemies)
        {
            if (e != null && !e.IsDead && !e.HasPhases) BattleHitReaction.For(e).Label($"Fury +{percent}%", new Color(1f, 0.45f, 0.35f));
        }
    }

    // -------------------
    // Flee: kabur dari simbol musuh biasa (BattleState.canFlee)
    // -------------------
    private int fleeAttempts;

    public bool CanFlee => BattleState.canFlee && !battleEnded;

    // 45% dasar, +15% tiap percobaan gagal, +/-5% per selisih level rata-rata
    // party dengan musuh terkuat; First Strike di ronde 1 +25%, Ambushed -15%.
    public static float FleeBaseChance => BattleRules.Current.fleeBaseChance;
    public float FleeChance
    {
        get
        {
            float partyLevel = 0f;
            int counted = 0;
            foreach (PlayerBattle member in party)
            {
                if (member == null || member.Level <= 0) continue;
                partyLevel += member.Level;
                counted++;
            }

            int enemyLevel = 0;
            foreach (EnemyBattle e in enemies)
            {
                if (e != null && !e.IsDead) enemyLevel = Mathf.Max(enemyLevel, e.Level);
            }

            float chance = FleeBaseChance + 0.15f * fleeAttempts;
            if (counted > 0 && enemyLevel > 0) chance += 0.05f * (partyLevel / counted - enemyLevel);
            if (roundNumber <= 1 && Advantage == BattleAdvantage.PlayerFirst) chance += 0.25f;
            if (roundNumber <= 1 && Advantage == BattleAdvantage.EnemyFirst) chance -= 0.15f;
            return Mathf.Clamp(chance, 0.2f, 0.95f);
        }
    }

    public void TryFlee()
    {
        if (!CanAct() || !CanFlee) return;

        turnState = ActorTurnState.Resolving;
        StartCoroutine(FleeRoutine());
    }

    private IEnumerator FleeRoutine()
    {
        PlayerBattle actor = CurrentActor;
        bool escaped = Random.value < FleeChance;
        fleeAttempts++;

        if (!escaped)
        {
            BattleHitReaction.For(actor).Label("Couldn't escape!", new Color(0.95f, 0.55f, 0.45f));
            yield return new WaitForSeconds(0.8f);
            endTurnRequested = true;
            turnState = ActorTurnState.Done;
            yield break;
        }

        battleEnded = true;
        BattleHitReaction.For(actor).Label("Escaped!", new Color(0.65f, 0.85f, 1f));
        AudioDirector.Play("flee");
        FindAnyObjectByType<BattleUIController>()?.HideCommandPanels();

        // HP tetap seperti saat kabur; tidak ada EXP, charm, maupun Afterglow.
        PartyProgress.SaveHp(party);
        AreaVisit.MarkFled(BattleState.currentTriggerID);
        yield return new WaitForSeconds(0.9f);

        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;
        BattleState.activeAdvantage = BattleAdvantage.Normal;
        BattleState.canFlee = false;
        BattleState.activeLevelBonus = 0;
        LoadReturnScene();
    }

    // -------------------
    // Lanternworks: hanya Ivo (karakter utama, pembawa lentera)
    // -------------------
    public bool CanUseLanternworks =>
        CanAct() && CurrentActor.role == PartyRole.MC;

    public void Brighten(LanternFrame frame)
    {
        if (!CanUseLanternworks || !Lantern.CanBrighten(frame)) return;
        if (!Lantern.CanAfford(Lantern.BrightenCost)) return;

        Lantern.Spend(Lantern.BrightenCost);
        turnState = ActorTurnState.Resolving;
        StartCoroutine(BrightenRoutine(frame));
    }

    public void InstallCharm(LanternCharm charm)
    {
        if (!CanUseLanternworks || !Lantern.CanInstall(charm)) return;
        if (!Lantern.CanAfford(Lantern.InstallCost(charm))) return;

        Lantern.Spend(Lantern.InstallCost(charm));
        turnState = ActorTurnState.Resolving;
        StartCoroutine(InstallRoutine(charm));
    }

    private IEnumerator BrightenRoutine(LanternFrame frame)
    {
        AudioDirector.Play("brighten");
        yield return Lantern.BrightenRoutine(frame);
        yield return new WaitForSeconds(afterActionDelay);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    private IEnumerator InstallRoutine(LanternCharm charm)
    {
        AudioDirector.Play("install");
        Lantern.Install(charm);
        yield return new WaitForSeconds(afterActionDelay + 0.4f);

        turnState = ActorTurnState.Done;
    }

    // Rekindle: karakter yang bangun ikut lagi di urutan ronde berikutnya
    // (urutan itu sudah disusun di awal ronde, saat ia masih pingsan).
    public void NotifyAllyRevived(PlayerBattle member)
    {
        if (turnOrderMode == TurnOrderMode.Speed && roundNumber > 0)
        {
            BuildTimeline(nextTimeline, BattleAdvantage.Normal, true);
        }
    }

    public void NotifyAllyFell(PlayerBattle member)
    {
        Lantern.OnAllyFell();
    }

    private bool CanAct()
    {
        return
            !battleEnded &&
            turnState == ActorTurnState.WaitingForInput &&
            CurrentActor != null &&
            !CurrentActor.IsDead;
    }

    // Dipanggil QTEManager ketika QTE selesai.
    public void OnQTEResult(bool success, int successCount)
    {
        // Kalau QTE ini dimulai untuk sebuah SkillData, hasilnya
        // menentukan skill itu berlaku atau tidak.
        if (pendingQteSkill != null)
        {
            StartCoroutine(ResolveQteSkillRoutine(success));
            return;
        }

        StartCoroutine(QTEAttackRoutine(success, successCount));
    }

    // Dipanggil EnemyBattle begitu HP-nya habis.
    public void NotifyEnemyDefeated()
    {
        Lantern.OnEnemyDefeated();
        CheckEnemiesDefeated();
    }

    // -------------------
    // Target list builder
    // -------------------
    private List<EnemyBattle> BuildEnemyTargetList()
    {
        List<EnemyBattle> alive = enemies.FindAll(
            e => e != null && !e.IsDead
        );

        if (
            selectedEnemyTarget != null &&
            alive.Contains(selectedEnemyTarget)
        )
        {
            alive.Remove(selectedEnemyTarget);
            alive.Insert(0, selectedEnemyTarget);
        }

        return alive;
    }

    private List<PlayerBattle> BuildAllyTargetList()
    {
        // Sertakan yang sudah kalah juga supaya Revive bisa menargetnya.
        List<PlayerBattle> allies = party.FindAll(p => p != null);

        if (
            selectedAllyTarget != null &&
            allies.Contains(selectedAllyTarget)
        )
        {
            allies.Remove(selectedAllyTarget);
            allies.Insert(0, selectedAllyTarget);
        }

        return allies;
    }

    // Musuh hanya boleh menyasar anggota yang punya status HP. Karakter
    // utama tidak pernah masuk daftar ini.
    private List<PlayerBattle> BuildEnemyVictimList()
    {
        List<PlayerBattle> targetable = party.FindAll(
            p => p != null && p.IsTargetable
        );

        // Acak supaya serangan single-target musuh tidak selalu mengenai
        // anggota party yang sama.
        for (int i = 0; i < targetable.Count; i++)
        {
            int swapIndex = Random.Range(i, targetable.Count);
            (targetable[i], targetable[swapIndex]) =
                (targetable[swapIndex], targetable[i]);
        }

        // Night Watch: serangan satu sasaran diarahkan ke Corin.
        PlayerBattle watcher = targetable.Find(p => p.IsNightWatching);
        if (watcher != null)
        {
            targetable.Remove(watcher);
            targetable.Insert(0, watcher);
        }

        return targetable;
    }

    // -------------------
    // Urutan giliran
    // -------------------
    // Susun ulang orderedParty jadi MC -> teman perempuan -> teman
    // laki-laki. Peran yang tidak dikenali ditaruh paling belakang dengan
    // urutan Inspector-nya dipertahankan.
    private void RebuildOrderedParty()
    {
        orderedParty.Clear();

        for (int priority = 0; priority <= 3; priority++)
        {
            for (int i = 0; i < party.Count; i++)
            {
                if (
                    party[i] != null &&
                    party[i].TurnPriority == priority
                )
                {
                    orderedParty.Add(party[i]);
                }
            }
        }
    }

    // Urutan giliran satu ronde: karakter utama lebih dulu (giliran
    // dukungan di awal ronde), lalu kedua karakter aktif yang masih
    // hidup. Tidak ada atribut Speed -- urutannya ditentukan peran dan
    // tetap sama di setiap ronde.
    private void RebuildTurnOrder()
    {
        RebuildOrderedParty();

        turnOrder.Clear();

        for (int i = 0; i < orderedParty.Count; i++)
        {
            PlayerBattle member = orderedParty[i];

            // Karakter pendukung tidak punya HP, jadi tidak pernah gugur
            // dan selalu ikut. Anggota aktif hanya ikut kalau masih hidup.
            if (!member.HasOwnHp || !member.IsDead)
            {
                turnOrder.Add(member);
            }
        }
    }

    // -------------------
    // Satu ronde penuh
    // -------------------
    private IEnumerator RoundRoutine()
    {
        while (!battleEnded)
        {
            roundNumber++;
            RebuildTurnOrder();
            Lantern.BeginRound(roundNumber, roundNumber == 1 ? Advantage : BattleAdvantage.Normal);
            onRoundStarted?.Invoke(roundNumber);
            AnnounceFury();

            // Disergap: di ronde pertama musuh bertindak sebelum party.
            bool enemiesFirst = roundNumber == 1 && Advantage == BattleAdvantage.EnemyFirst;

            if (enemiesFirst)
            {
                onEnemyPhaseStarted?.Invoke();
                yield return EnemyPhaseRoutine();
                if (battleEnded) yield break;
            }

            yield return PlayerPhaseRoutine();

            if (battleEnded) yield break;
            if (CheckEnemiesDefeated()) yield break;

            if (!enemiesFirst)
            {
                onEnemyPhaseStarted?.Invoke();
                yield return EnemyPhaseRoutine();
                if (battleEnded) yield break;
            }

            TickStatuses();
        }
    }

    // Durasi buff/debuff dan cooldown berkurang satu di akhir ronde, bukan
    // di tengah -- supaya "1 giliran" pada Tactical Order berarti satu ronde.
    private void TickStatuses()
    {
        for (int i = 0; i < party.Count; i++)
        {
            party[i]?.TickStatusTurn();
        }

        for (int i = 0; i < enemies.Count; i++)
        {
            enemies[i]?.TickStatusTurn();
        }
    }

    // -------------------
    // Mode Speed (gaya Octopath)
    // -------------------
    private IEnumerator SpeedRoundRoutine()
    {
        BuildTimeline(nextTimeline, Advantage, false);

        while (!battleEnded)
        {
            roundNumber++;

            timeline.Clear();
            timeline.AddRange(nextTimeline);
            timeline.RemoveAll(turn => !turn.CanAct);
            BuildTimeline(nextTimeline, BattleAdvantage.Normal, false);
            RebuildPartyOrderFromTimeline();
            Lantern.BeginRound(roundNumber, roundNumber == 1 ? Advantage : BattleAdvantage.Normal);
            onRoundStarted?.Invoke(roundNumber);
            AnnounceFury();

            for (currentTurnIndex = 0; currentTurnIndex < timeline.Count; currentTurnIndex++)
            {
                if (battleEnded) yield break;

                BattleTurn turn = timeline[currentTurnIndex];
                if (!turn.CanAct) continue;

                if (turn.member != null)
                {
                    yield return PartyTurnRoutine(turn.member);
                    if (battleEnded || CheckEnemiesDefeated()) yield break;
                }
                else
                {
                    onEnemyPhaseStarted?.Invoke();
                    onEnemyTurnStarted?.Invoke(turn.enemy);
                    yield return EnemyTurnRoutine(turn.enemy);
                    if (battleEnded || CheckPartyDefeated()) yield break;
                }

                nextTimeline.RemoveAll(next => !next.CanAct);
            }

            currentTurnIndex = -1;
            TickStatuses();
        }
    }

    // Urutan: pihak yang mendapat keuntungan (ronde 1), lalu SPD tertinggi.
    // keepRolls = urutkan ulang tanpa mengocok SPD lagi.
    private void BuildTimeline(List<BattleTurn> into, BattleAdvantage advantage, bool keepRolls)
    {
        var previous = new Dictionary<Object, float>();
        if (keepRolls)
        {
            foreach (BattleTurn turn in into)
                previous[turn.member != null ? (Object)turn.member : turn.enemy] = turn.roll;
        }

        into.Clear();
        RebuildOrderedParty();

        foreach (PlayerBattle member in orderedParty)
        {
            if (member != null && (!member.HasOwnHp || !member.IsDead))
                into.Add(new BattleTurn { member = member, roll = Roll(previous, member) });
        }

        foreach (EnemyBattle enemy in enemies)
        {
            if (enemy != null && !enemy.IsDead)
                into.Add(new BattleTurn { enemy = enemy, roll = Roll(previous, enemy) });
        }

        into.Sort((a, b) =>
        {
            int group = Group(a, advantage).CompareTo(Group(b, advantage));
            if (group != 0) return group;
            int speed = (b.Speed * b.roll).CompareTo(a.Speed * a.roll);
            if (speed != 0) return speed;
            if (a.IsEnemy != b.IsEnemy) return a.IsEnemy ? 1 : -1;
            return a.member != null ? a.member.TurnPriority.CompareTo(b.member.TurnPriority) : 0;
        });
    }

    private float Roll(Dictionary<Object, float> previous, Object combatant)
    {
        if (previous.TryGetValue(combatant, out float roll)) return roll;
        return 1f + Random.Range(-speedVariance, speedVariance);
    }

    private int Group(BattleTurn turn, BattleAdvantage advantage)
    {
        if (advantage == BattleAdvantage.PlayerFirst) return turn.IsEnemy ? 2 : 1;
        if (advantage == BattleAdvantage.EnemyFirst) return turn.IsEnemy ? 1 : 2;
        return 1;
    }

    // turnOrder (dipakai CurrentActor dan UI lama) = anggota party menurut
    // urutan SPD ronde ini.
    private void RebuildPartyOrderFromTimeline()
    {
        turnOrder.Clear();
        foreach (BattleTurn turn in timeline)
        {
            if (turn.member != null) turnOrder.Add(turn.member);
        }
    }

    private IEnumerator PartyTurnRoutine(PlayerBattle member)
    {
        yield return ActorTurnLoop(member);
    }

    private IEnumerator PlayerPhaseRoutine()
    {
        for (int i = 0; i < turnOrder.Count; i++)
        {
            if (battleEnded) yield break;
            if (turnOrder[i] == null || turnOrder[i].IsDead) continue;

            yield return ActorTurnLoop(turnOrder[i]);
        }

        currentActorIndex = -1;
    }

    // Satu giliran karakter: beraksi berkali-kali selama Glow cukup, sampai
    // End Turn ditekan atau Glow tidak cukup untuk aksi apa pun.
    private IEnumerator ActorTurnLoop(PlayerBattle member)
    {
        currentActorIndex = turnOrder.IndexOf(member);
        selectedEnemyTarget = null;
        selectedAllyTarget = null;
        endTurnRequested = false;

        member.OnTurnStart();
        bool first = true;

        while (!battleEnded && !member.IsDead)
        {
            if (!Lantern.CanAffordAnything(member))
            {
                BattleHitReaction.For(member).Label(member.characterName + ": Out of Glow", new Color(0.75f, 0.72f, 0.66f));
                var ui = FindAnyObjectByType<BattleUIController>();
                if (ui != null && ui.turnLabelText != null)
                    ui.turnLabelText.text = member.characterName + " - no Glow. End Turn earlier to save energy for allies.";
                yield return new WaitForSeconds(first ? 2f : 0.5f);
                break;
            }

            turnState = ActorTurnState.WaitingForInput;

            if (first)
            {
                onActorTurnStarted?.Invoke(member);
            }
            else
            {
                onActorActionReady?.Invoke(member);
            }

            BattleCamera.Command(member);
            first = false;

            while (turnState == ActorTurnState.WaitingForInput && !battleEnded && !endTurnRequested)
            {
                yield return null;
            }

            if (endTurnRequested || battleEnded)
            {
                break;
            }

            while (turnState == ActorTurnState.Resolving && !battleEnded)
            {
                yield return null;
            }

            // Gagal kabur menghabiskan giliran karakter ini.
            if (endTurnRequested)
            {
                break;
            }
        }

        turnState = ActorTurnState.Done;
        endTurnRequested = false;
        currentActorIndex = -1;
    }

    private IEnumerator ActorAttackRoutine(SkillData basicSkill)
    {
        PlayerBattle actor = CurrentActor;

        List<EnemyBattle> enemyTargets = BuildEnemyTargetList();
        List<PlayerBattle> allyTargets = BuildAllyTargetList();

        actor.UseSkill(basicSkill, allyTargets, enemyTargets);

        yield return WaitForAction(() => actor.IsActing);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    // Menunggu aksi (maju, animasi sampai benturan terakhir, kembali)
    // selesai, lalu jeda singkat. Batas 8 dtk hanya pengaman Animator macet.
    private IEnumerator WaitForAction(System.Func<bool> acting)
    {
        for (float waited = 0f; acting() && waited < 8f; waited += Time.deltaTime)
        {
            yield return null;
        }

        yield return new WaitForSeconds(afterActionDelay);
    }

    // Skill yang diwakili tombol Attack: skill bertanda Basic Attack milik
    // karakter itu (Firebolt, Slash), atau Attack umum untuk Ivo.
    public SkillData BasicAttackFor(PlayerBattle actor)
    {
        if (actor != null)
        {
            List<SkillData> unlocked = actor.GetUnlockedSkills();

            for (int i = 0; i < unlocked.Count; i++)
            {
                if (unlocked[i].isBasicAttack && unlocked[i].effectType == SkillEffectType.Damage)
                {
                    return unlocked[i];
                }
            }
        }

        return SkillDatabase.GetBasicAttack();
    }

    private IEnumerator SpecificSkillRoutine(SkillData skill)
    {
        PlayerBattle actor = CurrentActor;
        if (skill != null && !skill.isBasicAttack)
        {
            AudioDirector.Play(actor != null && actor.role == PartyRole.MC ? "lantern_skill" : "skill");
        }

        // Batas once-per-battle dicatat begitu skill dipakai. Skill tidak
        // memakai QTE lagi; QTE hanya untuk bertahan dari serangan musuh.
        actor.NotifySkillUsed(skill);

        // Double Wick menyalakan dua frame Lanternworks, bukan aksi animasi.
        if (skill.effectType == SkillEffectType.DoubleWick)
        {
            yield return Lantern.DoubleWickRoutine();
            turnState = ActorTurnState.Done;
            yield break;
        }

        actor.UseSkill(
            skill,
            BuildAllyTargetList(),
            BuildEnemyTargetList()
        );

        yield return WaitForAction(() => actor.IsActing);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    private IEnumerator ResolveQteSkillRoutine(bool success)
    {
        SkillData skill = pendingQteSkill;
        PlayerBattle actor = pendingQteActor;

        pendingQteSkill = null;
        pendingQteActor = null;

        if (success && actor != null && !actor.IsDead)
        {
            actor.UseSkill(
                skill,
                BuildAllyTargetList(),
                BuildEnemyTargetList()
            );

            yield return WaitForAction(() => actor.IsActing);
        }
        else
        {
            // Gagal: skill tidak menghasilkan efek sama sekali dan
            // giliran itu terbuang.
            if (GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(
                    (skill != null ? skill.skillName : "Skill") + " failed!"
                );
            }

            yield return new WaitForSeconds(afterActionDelay + 0.4f);
        }

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    private IEnumerator DefendRoutine()
    {
        // Defend: damage masuk -30% sampai giliran karakter ini berikutnya.
        AudioDirector.Play("defend");
        CurrentActor.Defend();

        yield return new WaitForSeconds(afterActionDelay + 0.4f);

        turnState = ActorTurnState.Done;
    }

    private IEnumerator SkillRoutine()
    {
        PlayerBattle actor = CurrentActor;

        // putar animasi skill dulu (Skill triggers animator)
        actor.Skill();

        // tunggu animasi skill selesai (sesuaikan)
        yield return new WaitForSeconds(1f);

        if (qteManager != null)
        {
            qteManager.StartQTE(4); // QTEManager akan memanggil OnQTEResult saat selesai
        }
        else
        {
            Debug.LogWarning("QTEManager not assigned in BattleManager inspector.");
            turnState = ActorTurnState.Done;
        }
    }

    private IEnumerator QTEAttackRoutine(bool success, int successCount)
    {
        PlayerBattle actor = CurrentActor;

        if (actor == null)
        {
            turnState = ActorTurnState.Done;
            yield break;
        }

        // contoh rumus damage: setiap sukses +5, bonus if success (perfect) +10
        int damage = successCount * 5 + (success ? 10 : 0);

        List<EnemyBattle> enemyTargets = BuildEnemyTargetList();

        actor.AttackTarget(
            enemyTargets.Count > 0 ? enemyTargets[0] : null,
            damage
        );

        yield return WaitForAction(() => actor.IsActing);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    // -------------------
    // Enemy Phase -- tiap musuh bergiliran satu per satu
    // -------------------
    private IEnumerator EnemyPhaseRoutine()
    {
        for (int i = 0; i < enemies.Count; i++)
        {
            if (battleEnded) yield break;
            if (enemies[i] == null || enemies[i].IsDead) continue;

            yield return EnemyTurnRoutine(enemies[i]);

            if (CheckPartyDefeated()) yield break;
        }
    }

    private IEnumerator EnemyTurnRoutine(EnemyBattle actor)
    {
        yield return new WaitForSeconds(enemyTurnLeadIn);

        List<PlayerBattle> victims = BuildEnemyVictimList();

        if (victims.Count == 0)
        {
            yield break;
        }

        // Aksi yang tampil sebagai intent: jurus berikutnya di pola, atau
        // aksi bersiap sebelum jurus wind-up.
        EnemyAction action = actor.TakeNextAction();

        if (action.IsPhaseShift)
        {
            yield return PhaseShiftRoutine(actor, action);
            yield break;
        }

        if (!action.HasMove)
        {
            actor.AttackTarget(victims[0], Random.Range(5, 12));
            yield return WaitForAction(() => actor.IsActing);
            yield break;
        }

        // Quench: aksi ini batal, giliran musuh habis.
        if (action.cancelled)
        {
            BattleHitReaction.For(actor).Label("Quenched", EnemyAction.ColorOf(IntentKind.Cancelled));
            yield return new WaitForSeconds(enemyChargeDuration * 0.7f);
            yield break;
        }

        if (action.charge)
        {
            actor.Charge(action.move);
            yield return new WaitForSeconds(enemyChargeDuration);
            BattleCamera.Home();
            yield break;
        }

        // Bos dengan serangan khusus (Darius): giliran ini mungkin minigame, bukan QTE.
        if (actor.HasSpecials)
        {
            BossSpecial special = actor.NextSpecial();
            if (special != BossSpecial.HammerQte && BossSpecialUI.Active != null)
            {
                yield return BossSpecialRoutine(actor, special);
                yield break;
            }
        }

        // Bos rahasia: QTE beruntun dalam satu giliran, tiap QTE satu serangan.
        if (actor.qteBarrage > 1 && action.HasQte && DefensiveQteUI.Active != null)
        {
            for (int strike = 0; strike < actor.qteBarrage; strike++)
            {
                victims = BuildEnemyVictimList();
                if (victims.Count == 0 || actor.IsDead) yield break;

                bool guarded = false;
                yield return DefensiveQteUI.Active.Run(action.move, actor, success => guarded = success);
                actor.UseMove(action.move, victims, guarded ? PlayerBattle.QteGuardMultiplier : 1f);
                yield return WaitForAction(() => actor.IsActing);
            }

            yield break;
        }

        // QTE bertahan sebelum serangan mengenai sasaran; satu hasil berlaku
        // untuk semua hit dan sasaran serangan ini.
        float damageTaken = 1f;
        if (action.HasQte && DefensiveQteUI.Active != null)
        {
            bool guarded = false;
            yield return DefensiveQteUI.Active.Run(action.move, actor, success => guarded = success);
            if (guarded) damageTaken = PlayerBattle.QteGuardMultiplier;
        }

        actor.UseMove(action.move, victims, damageTaken);

        yield return WaitForAction(() => actor.IsActing);

        // Watchman's Counter: Corin membalas sekali penyerangnya.
        foreach (PlayerBattle member in party)
        {
            EnemyBattle counterTarget = member != null ? member.TakeCounterTarget() : null;
            if (counterTarget == null) continue;

            member.Counter(counterTarget);
            yield return WaitForAction(() => member.IsActing);

            if (CheckEnemiesDefeated()) yield break;
        }
    }

    // Falling Shelves (proposal subbab 3.1.2.5.1): tiap benturan dalam
    // minigame mengurangi HP semua yang berdiri 10% HP maksimum (dibulatkan
    // ke atas); HP boleh mencapai 0.
    public static float FallingShelfPercent => BattleRules.Current.fallingShelfPercent;

    // Dream Dragon berganti fase (FSM Gambar 3.18): giliran ini dipakai untuk
    // raungan, dan saat pertama masuk fase 2 rak di sekitar arena runtuh.
    private IEnumerator PhaseShiftRoutine(EnemyBattle actor, EnemyAction action)
    {
        actor.ShiftPhase(action);
        yield return new WaitForSeconds(enemyChargeDuration);

        if (action.fallingShelves)
        {
            yield return FallingShelvesRoutine();
        }

        BattleCamera.Home();
    }

    private IEnumerator FallingShelvesRoutine()
    {
        if (FallingShelvesUI.Active != null)
        {
            yield return FallingShelvesUI.Active.Play(ApplyFallingShelfHit, null);
        }
    }

    // Serangan besar bos: judulnya muncul di atas bos, lalu minigame (Deadline Swarm / Pop Quiz).
    // Tiap kena di minigame hanya mengurangi sedikit HP (EnemyBattle.specialHitPercent).
    private IEnumerator BossSpecialRoutine(EnemyBattle actor, BossSpecial special)
    {
        BattleCamera.Action(actor, true);
        BattleHitReaction.For(actor).Label(BossSpecialUI.TitleOf(special) + "!", new Color(1f, 0.47f, 0.42f));
        AudioDirector.Play("enemy_charge");
        yield return new WaitForSeconds(enemyChargeDuration * 0.6f);

        // Potret cut-in memakai sprite bos yang sedang tampil.
        SpriteRenderer bossSprite = actor.GetComponentInChildren<SpriteRenderer>();
        yield return BossSpecialUI.Active.Play(special, bossSprite != null ? bossSprite.sprite : null, () => ApplyBossSpecialHit(actor));
        BattleCamera.Home();
    }

    // Satu kena di minigame serangan khusus. False = seluruh tim sudah ber-HP 0.
    public bool ApplyBossSpecialHit(EnemyBattle actor)
    {
        float percent = actor != null ? actor.specialHitPercent : 4f;
        foreach (PlayerBattle member in party)
        {
            if (member != null && member.HasOwnHp && !member.IsDead)
            {
                member.LoseHp(Mathf.Max(1, Mathf.CeilToInt(member.maxHP * percent / 100f)));
            }
        }

        return party.Exists(p => p != null && p.HasOwnHp && !p.IsDead);
    }

    // Satu benturan rak/berkas. False = seluruh tim sudah ber-HP 0.
    public bool ApplyFallingShelfHit()
    {
        foreach (PlayerBattle member in party)
        {
            if (member != null && member.HasOwnHp && !member.IsDead)
            {
                member.LoseHp(Mathf.CeilToInt(member.maxHP * FallingShelfPercent / 100f));
            }
        }

        return party.Exists(p => p != null && p.HasOwnHp && !p.IsDead);
    }

    // -------------------
    // Victory / Defeat
    // -------------------
    private bool CheckEnemiesDefeated()
    {
        if (enemies.Count == 0 || battleEnded) return false;

        bool allDead = enemies.TrueForAll(e => e == null || e.IsDead);

        if (allDead)
        {
            battleEnded = true;
            Lantern.CommitVictory();
            LastExpResult = AwardVictoryExp();
            LastCharmFound = Lanternworks.GrantBattleCharm(BattleState.activeEncounter?.rewardCharmId);
            // Popup "New Lantern Charm" muncul begitu kembali ke field.
            ItemPickupPopup.QueueCharmAfterBattle(LastCharmFound);
            onEnemiesDefeated?.Invoke();
            StartCoroutine(HandleVictoryRoutine());
        }

        return allDead;
    }

    // Pertarungan hanya dianggap kalah kalau KEDUA bayangan teman gugur.
    // Karakter utama tidak punya HP, jadi tidak ikut dihitung -- kalau
    // ikut dihitung, party tidak akan pernah dianggap kalah.
    private bool CheckPartyDefeated()
    {
        if (battleEnded) return false;

        List<PlayerBattle> counted = party.FindAll(
            p => p != null && p.CountsForPartyDefeat
        );

        if (counted.Count == 0) return false;

        bool allDead = counted.TrueForAll(p => p.IsDead);

        if (allDead)
        {
            battleEnded = true;
            onPartyDefeated?.Invoke();
        }

        return allDead;
    }

    // EXP kemenangan terakhir (pool musuh dibagi dengan Glow Share).
    public BattleExpResult LastExpResult { get; private set; }

    // Charm Vault yang baru ditemukan di kemenangan terakhir (null = tidak ada).
    public LanternCharm LastCharmFound { get; private set; }

    private BattleExpResult AwardVictoryExp()
    {
        int pool = 0;
        foreach (EnemyBattle enemy in enemies)
        {
            if (enemy != null) pool += enemy.ExpValue;
        }

        var inputs = new List<ExpShareInput>();
        foreach (PlayerBattle member in party)
        {
            if (member == null || !PartyProgress.TryGetMember(member.role, out PartyMemberId memberId)) continue;

            inputs.Add(new ExpShareInput
            {
                member = memberId,
                standing = !member.IsDead,
                glowSpentHalves = Lantern.SpentBy(member)
            });
        }

        // HP disimpan persis seperti akhir battle (subbab 3.1.2.2.4), lalu
        // EXP. Naik level hanya menaikkan HP maksimum; HP saat ini tetap.
        PartyProgress.SaveHp(party);
        BattleExpResult result = PartyProgress.AwardBattle(
            pool, inputs, PartyProgress.RecommendedLevel(BattleState.activeEncounter));

        foreach (PlayerBattle member in party)
        {
            PartyProgress.ApplyTo(member);
        }

        return result;
    }

    private IEnumerator HandleVictoryRoutine()
    {
        Debug.Log("Semua musuh kalah.");
        AudioDirector.Play("victory");

        // Biarkan benturan terakhir terlihat, lalu kamera berputar mengelilingi party.
        yield return new WaitForSeconds(0.8f);
        BattleCamera.Victory(PartyCenter());

        BattleState.MarkTriggerCleared(BattleState.currentTriggerID);

        BattleEncounterData encounter = BattleState.activeEncounter;

        // Naikkan Story Stage sesuai encounter yang BARU dimenangkan.
        // Inilah yang membuat cutscene di room tujuan ikut terbuka,
        // karena StoryCutsceneDirector di sana menunggu stage tertentu.
        if (encounter != null && encounter.storyStageAfterVictory > 0)
        {
            StoryProgressManager.SetStageAtLeast(
                encounter.storyStageAfterVictory
            );
        }

        // Titipkan permintaan cutscene untuk room tujuan. Jalur ini
        // tidak menyentuh Story Stage, jadi dipakai untuk cutscene yang
        // memang cuma buntut pertarungan.
        if (
            encounter != null &&
            !string.IsNullOrWhiteSpace(encounter.cutsceneAfterVictory)
        )
        {
            BattleState.pendingCutsceneId =
                encounter.cutsceneAfterVictory.Trim();
        }

        // Panel EXP menunggu pemain menekan Continue; tanpa panel, jeda biasa.
        BattleResultsUI results = BattleResultsUI.Active;
        if (results != null && results.IsShowing)
        {
            while (results != null && results.Holding)
            {
                yield return null;
            }
        }
        else
        {
            yield return new WaitForSeconds(victoryReturnDelay);
        }

        yield return PlayVictoryCutsceneRoutine(encounter);

        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;
        BattleState.activeAdvantage = BattleAdvantage.Normal;
        BattleState.canFlee = false;
        BattleState.activeLevelBonus = 0;

        LoadReturnScene();
    }

    private Vector3 PartyCenter()
    {
        Vector3 sum = Vector3.zero;
        int count = 0;
        foreach (PlayerBattle member in party)
        {
            if (member == null) continue;
            sum += member.transform.position;
            count++;
        }

        return count > 0 ? sum / count : transform.position;
    }

    // Cutscene yang berjalan di scene battle sendiri, dipakai untuk
    // adegan penutup setelah pertarungan akhir. Kalau tidak diisi,
    // langkah ini dilewati tanpa jeda tambahan.
    private IEnumerator PlayVictoryCutsceneRoutine(
        BattleEncounterData encounter
    )
    {
        if (victoryCutscene == null)
        {
            yield break;
        }

        if (!string.IsNullOrWhiteSpace(victoryCutsceneEncounterName))
        {
            string wonName = encounter != null
                ? encounter.encounterName
                : string.Empty;

            if (
                !string.Equals(
                    wonName.Trim(),
                    victoryCutsceneEncounterName.Trim(),
                    System.StringComparison.OrdinalIgnoreCase
                )
            )
            {
                yield break;
            }
        }

        victoryCutscene.PlayCutscene();

        // Beri satu frame supaya IsPlaying sempat menyala sebelum
        // ditunggu, kalau tidak loop di bawah langsung terlewat.
        yield return null;

        while (victoryCutscene != null && victoryCutscene.IsPlaying)
        {
            yield return null;
        }
    }

    // -------------------
    // Tombol Game Over
    // -------------------

    // Ulangi pertarungan yang sama tanpa menghapus progres sebelum
    // battle. Encounter-nya diambil lagi dari BattleState.activeEncounter
    // saat scene ini dimuat ulang.
    public void RetryBattle()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // Kalah lalu mundur dengan HP penuh (Rest), mencegah buntu saat HP party habis
    // (tidak ada heal setelah menang). Dari Forest/Vault: keluar ke pintu masuk Vault,
    // ekspedisi dan party tetap berjalan sehingga bisa langsung masuk lagi. Di tempat
    // lain: pulang ke rumah Ivo, malam ini belum selesai.
    // Kembali ke scene field asal battle. Bila asalnya tidak diketahui (mis. Continue
    // dari save lama yang menunjuk scene battle), pulang ke tujuan Retreat supaya
    // pemain tidak tertahan di layar battle.
    private static void LoadReturnScene()
    {
        string scene = BattleState.returnScene;
        if (string.IsNullOrWhiteSpace(scene) || BattleState.IsBattleScene(scene) || !Application.CanStreamedLevelBeLoaded(scene))
        {
            BattleState.hasPendingReturnPosition = false;
            BattleState.hasCameraView = false;
            if (PersistentPlayerRig.Instance != null) PersistentPlayerRig.Instance.QueueSpawn(RetreatSpawnId);
            scene = RetreatScene;
        }

        SceneManager.LoadScene(scene);
    }

    public static string RetreatScene => BattleRules.Current.retreatScene;
    public static string RetreatSpawnId => BattleRules.Current.retreatSpawnId;

    public static bool RetreatsToEntrance => FloorChoiceMenu.IsExpeditionScene(BattleState.returnScene);

    public void Retreat()
    {
        Time.timeScale = 1f;
        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;
        BattleState.activeAdvantage = BattleAdvantage.Normal;
        BattleState.pendingCutsceneId = null;
        BattleState.canFlee = false;
        BattleState.activeLevelBonus = 0;
        BattleState.hasPendingReturnPosition = false;

        PartyProgress.RestAll();
        string scene = RetreatScene, spawnId = RetreatSpawnId;
        if (RetreatsToEntrance)
        {
            scene = FloorChoiceMenu.EntranceScene;
            spawnId = FloorChoiceMenu.EntranceSpawn;
        }
        else
        {
            ExpeditionFlow.Retreat();
        }

        if (!ScenePortal.TravelTo(scene, spawnId, null, this))
        {
            SceneManager.LoadScene(scene);
        }
    }

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;
        BattleState.activeAdvantage = BattleAdvantage.Normal;
        BattleState.pendingCutsceneId = null;
        BattleState.canFlee = false;
        BattleState.activeLevelBonus = 0;

        SceneManager.LoadScene("Mainmenu");
    }
}

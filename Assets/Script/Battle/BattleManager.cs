using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

// Alur satu ronde mengikuti subbab 2.2.6 proposal:
//   giliran dukungan karakter utama -> pemilihan aksi dua karakter aktif
//   -> penyelesaian efek -> tindakan musuh -> pemeriksaan kondisi akhir.
//
// Tidak ada atribut Speed di mana pun: urutan giliran ditentukan peran,
// bukan kecepatan, dan tetap sama di setiap ronde.
public class BattleManager : MonoBehaviour
{
    public static BattleManager instance;

    private enum ActorTurnState
    {
        WaitingForInput,
        Resolving,
        Done
    }

    [Header("Party dan Musuh (diisi otomatis oleh BattleSetup)")]
    public List<PlayerBattle> party = new List<PlayerBattle>();
    public List<EnemyBattle> enemies = new List<EnemyBattle>();

    // Alias untuk kompatibilitas script lama yang masih memakai
    // BattleManager.instance.player / .enemy (mis. fallback lunge target).
    public PlayerBattle player => party.Count > 0 ? party[0] : null;
    public EnemyBattle enemy => enemies.Count > 0 ? enemies[0] : null;

    [Header("Settings")]
    public float playerAttackDelay = 0.8f;
    public float postAttackDelay = 1f;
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

    private ActorTurnState turnState = ActorTurnState.Done;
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

    void Awake()
    {
        if (instance == null) instance = this;
        else if (instance != this) Destroy(gameObject);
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

        StartCoroutine(RoundRoutine());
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

        turnState = ActorTurnState.Resolving;
        StartCoroutine(ActorAttackRoutine());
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

        // Cooldown, batas once-per-battle, dan syarat unlock diperiksa di
        // sini juga, bukan cuma di UI -- supaya tombol yang telanjur
        // ter-klik dua kali tidak menembus batas pemakaian.
        if (!CurrentActor.IsSkillAvailable(skill)) return;

        turnState = ActorTurnState.Resolving;
        StartCoroutine(SpecificSkillRoutine(skill));
    }

    public void Defend()
    {
        if (!CanAct()) return;

        turnState = ActorTurnState.Resolving;
        StartCoroutine(DefendRoutine());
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
            onRoundStarted?.Invoke(roundNumber);

            yield return PlayerPhaseRoutine();

            if (battleEnded) yield break;
            if (CheckEnemiesDefeated()) yield break;

            onEnemyPhaseStarted?.Invoke();

            yield return EnemyPhaseRoutine();

            if (battleEnded) yield break;

            // Durasi buff/debuff dan cooldown berkurang satu di akhir
            // ronde, bukan di tengah -- supaya "1 giliran" pada Tactical
            // Order berarti satu ronde penuh.
            for (int i = 0; i < party.Count; i++)
            {
                party[i]?.TickStatusTurn();
            }

            for (int i = 0; i < enemies.Count; i++)
            {
                enemies[i]?.TickStatusTurn();
            }
        }
    }

    private IEnumerator PlayerPhaseRoutine()
    {
        for (int i = 0; i < turnOrder.Count; i++)
        {
            if (battleEnded) yield break;
            if (turnOrder[i] == null || turnOrder[i].IsDead) continue;

            currentActorIndex = i;
            selectedEnemyTarget = null;
            selectedAllyTarget = null;
            turnState = ActorTurnState.WaitingForInput;

            onActorTurnStarted?.Invoke(turnOrder[i]);

            while (
                turnState != ActorTurnState.Done &&
                !battleEnded
            )
            {
                yield return null;
            }
        }

        currentActorIndex = -1;
    }

    private IEnumerator ActorAttackRoutine()
    {
        PlayerBattle actor = CurrentActor;

        List<EnemyBattle> enemyTargets = BuildEnemyTargetList();
        List<PlayerBattle> allyTargets = BuildAllyTargetList();

        // Pakai skill pertama yang SUDAH TERBUKA (bukan skills[0] mentah)
        // supaya basic attack tidak pernah memakai skill yang masih
        // terkunci -- dan tidak pernah memakai skill ber-QTE, karena
        // Attack harus selalu jadi aksi yang pasti.
        SkillData basicSkill = FindBasicAttackSkill(actor);

        if (basicSkill != null)
        {
            actor.UseSkill(basicSkill, allyTargets, enemyTargets);
        }
        else
        {
            actor.Attack();

            if (enemyTargets.Count > 0)
            {
                enemyTargets[0].TakeDamage(baseAttackDamage);
            }
        }

        yield return new WaitForSeconds(playerAttackDelay);
        yield return new WaitForSeconds(postAttackDelay);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    // Skill pertama yang terbuka, tanpa QTE, tanpa cooldown, dan bukan
    // skill dukungan -- itulah yang diwakili tombol Attack.
    private SkillData FindBasicAttackSkill(PlayerBattle actor)
    {
        if (actor == null) return null;

        List<SkillData> unlocked = actor.GetUnlockedSkills();

        for (int i = 0; i < unlocked.Count; i++)
        {
            SkillData skill = unlocked[i];

            if (
                skill.effectType == SkillEffectType.Damage &&
                !skill.UsesQte &&
                skill.cooldownTurns <= 0 &&
                actor.IsSkillAvailable(skill)
            )
            {
                return skill;
            }
        }

        return null;
    }

    private IEnumerator SpecificSkillRoutine(SkillData skill)
    {
        PlayerBattle actor = CurrentActor;

        // Giliran tetap terpakai walau QTE-nya nanti gagal, jadi cooldown
        // dicatat di sini -- bukan setelah efeknya berhasil.
        actor.NotifySkillUsed(skill);

        if (skill.UsesQte && qteManager != null)
        {
            pendingQteSkill = skill;
            pendingQteActor = actor;

            // Animasi skill sengaja belum diputar di sini: karakter baru
            // benar-benar melancarkan skill-nya kalau QTE berhasil, jadi
            // UseSkill() di ResolveQteSkillRoutine yang memicu animator.
            qteManager.StartQTE(skill.qteLength);

            // Sisa giliran diselesaikan di ResolveQteSkillRoutine begitu
            // QTEManager mengirim hasilnya lewat OnQTEResult.
            yield break;
        }

        if (skill.UsesQte && qteManager == null)
        {
            Debug.LogWarning(
                "[BattleManager] Skill " + skill.skillName + " butuh QTE " +
                "tapi QTE Manager belum diisi di Inspector. Skill " +
                "dijalankan tanpa QTE."
            );
        }

        actor.UseSkill(
            skill,
            BuildAllyTargetList(),
            BuildEnemyTargetList()
        );

        yield return new WaitForSeconds(playerAttackDelay);
        yield return new WaitForSeconds(postAttackDelay);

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

            yield return new WaitForSeconds(playerAttackDelay);
        }
        else if (GameHUD.Instance != null)
        {
            // Gagal: skill tidak menghasilkan efek sama sekali dan
            // giliran itu terbuang.
            GameHUD.Instance.ShowNotification(
                (skill != null ? skill.skillName : "Skill") + " gagal!"
            );
        }

        yield return new WaitForSeconds(postAttackDelay);

        turnState = ActorTurnState.Done;
        CheckEnemiesDefeated();
    }

    private IEnumerator DefendRoutine()
    {
        CurrentActor.Defend();

        yield return new WaitForSeconds(postAttackDelay);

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

        actor.Attack();

        yield return new WaitForSeconds(playerAttackDelay);

        // contoh rumus damage: setiap sukses +5, bonus if success (perfect) +10
        int damage = successCount * 5 + (success ? 10 : 0);

        List<EnemyBattle> enemyTargets = BuildEnemyTargetList();

        if (enemyTargets.Count > 0)
        {
            enemyTargets[0].TakeDamage(damage);
        }

        yield return new WaitForSeconds(postAttackDelay);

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

            yield return new WaitForSeconds(0.5f);

            SkillData move = enemies[i].ChooseMove();
            List<PlayerBattle> victims = BuildEnemyVictimList();

            if (victims.Count == 0)
            {
                break;
            }

            if (move != null)
            {
                enemies[i].UseMove(move, victims);
            }
            else
            {
                enemies[i].Attack();

                int damage = Random.Range(5, 12);
                victims[0].TakeDamage(damage);
            }

            yield return new WaitForSeconds(playerAttackDelay);
            yield return new WaitForSeconds(postAttackDelay);

            if (CheckPartyDefeated()) yield break;
        }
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

    private IEnumerator HandleVictoryRoutine()
    {
        Debug.Log("Semua musuh kalah.");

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

        yield return new WaitForSeconds(victoryReturnDelay);

        yield return PlayVictoryCutsceneRoutine(encounter);

        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;

        SceneManager.LoadScene(BattleState.returnScene);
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

    public void ReturnToMainMenu()
    {
        Time.timeScale = 1f;
        BattleState.battleStarting = false;
        BattleState.activeEncounter = null;
        BattleState.pendingCutsceneId = null;

        SceneManager.LoadScene("Mainmenu");
    }
}

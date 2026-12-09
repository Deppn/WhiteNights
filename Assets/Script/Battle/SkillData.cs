using UnityEngine;

public enum SkillTargetType
{
    SingleEnemy = 0,
    AllEnemies = 1,
    SingleAlly = 2,
    AllAllies = 3,
    Self = 4,
    LowestHpAlly = 5,

    // Tiap hit memilih musuh hidup secara acak (Spark Shower).
    RandomEnemies = 6
}

public enum SkillEffectType
{
    Damage = 0,
    Heal = 1,
    BuffAtk = 2,
    DebuffDef = 3,
    DamageReduction = 4,
    Revive = 5,
    Analyze = 6,
    CoreflameResonance = 7,

    // Skill tambahan proposal (Tabel 3.3-3.5).
    DoubleWick = 8,
    StokeTheBellows = 9,
    Temper = 10,
    NightWatch = 11,
    HoldTheLine = 12,
    WatchmansCounter = 13,
    LastPatrol = 14,

    // ATK musuh turun beberapa ronde (Frost Lance, Ashen Veil milik Wren).
    DebuffAtk = 15
}

// Pola QTE proposal (subbab 2.2.8): Timing (menekan tombol saat penanda
// masuk area sasaran) dan Sequence (mengikuti urutan tombol). Skill party
// tidak memakai QTE; pada jurus musuh, pola ini menandai QTE bertahan.
// HoldRelease sudah tidak dipakai proposal dan diperlakukan seperti Timing.
public enum QteTemplate
{
    None = 0,
    Timing = 1,
    Sequence = 2,
    HoldRelease = 3
}

[CreateAssetMenu(
    fileName = "NewSkill",
    menuName = "Battle/Skill Data"
)]
public class SkillData : ScriptableObject
{
    [Header("Identitas")]
    public string skillId;
    public string skillName;

    [TextArea(2, 4)]
    public string description;

    public Sprite icon;

    [Header("Target dan Efek")]
    public SkillTargetType targetType = SkillTargetType.SingleEnemy;
    public SkillEffectType effectType = SkillEffectType.Damage;

    [Tooltip(
        "Nama parameter Trigger di Animator Controller yang dipicu saat " +
        "skill ini dipakai. Isi sesuai state yang ada, mis. \"Attack\", " +
        "\"Attack2\", atau \"Skill\". Kosongkan untuk pakai \"Skill\"."
    )]
    public string animationTrigger = "Skill";

    [Header("Damage (untuk effectType = Damage)")]
    [Range(0f, 5f)]
    public float damageMultiplier = 1f;

    [Range(1, 5)]
    public int hitCount = 1;

    [Range(0, 100)]
    public int accuracy = 100;

    [Header("Finishing Blow (opsional)")]
    [Tooltip(
        "Kalau HP target (dalam persen) di bawah atau sama dengan angka " +
        "ini, damage dikali Execute Damage Multiplier. Isi 0 untuk " +
        "menonaktifkan efek ini."
    )]
    [Range(0f, 100f)]
    public float executeHpThresholdPercent = 0f;

    [Range(1f, 10f)]
    public float executeDamageMultiplier = 1f;

    [Header("Heal / Revive (untuk effectType = Heal/Revive)")]
    [Tooltip(
        "Pemulihan HP dalam angka tetap, sesuai Tabel 3.3 proposal " +
        "(mis. Heal 40 HP, Emergency Support 15 HP). Dipakai duluan " +
        "kalau diisi > 0. Karakter utama tidak punya HP sendiri, jadi " +
        "skill heal miliknya HARUS memakai angka tetap ini, bukan " +
        "Heal Multiplier yang berbasis maxHP si pemakai."
    )]
    [Min(0)]
    public int healFlatAmount = 0;

    [Tooltip(
        "Alternatif Heal Flat Amount: pemulihan sebesar persentase " +
        "maxHP si PEMAKAI skill. Hanya dipakai kalau Heal Flat Amount = 0."
    )]
    [Range(0f, 5f)]
    public float healMultiplier = 0f;

    [Range(0f, 100f)]
    public float reviveHpPercent = 30f;

    [Header("Buff / Debuff (untuk BuffAtk/DebuffDef/DamageReduction)")]
    [Range(0f, 200f)]
    public float statModifierPercent = 0f;

    [Range(1, 5)]
    public int statModifierDuration = 3;

    [Header("Quick Time Event")]
    [Tooltip(
        "Jurus musuh: pola QTE bertahan (Tabel 3.15). Sebelum serangan " +
        "mengenai sasaran, pemain menjawab QTE; berhasil = damage seluruh " +
        "hit dan sasaran -50%. None = tanpa QTE. Skill party tidak memakai QTE."
    )]
    public QteTemplate qteTemplate = QteTemplate.None;

    [Tooltip(
        "Jumlah input untuk template Sequence. Diabaikan template lain."
    )]
    [Range(1, 8)]
    public int qteLength = 4;

    [Tooltip("Tampilan QTE palu Forge Rhythm (ikon W/A/S/D) untuk template Sequence.")]
    public bool qteForgeStyle = false;

    [Tooltip("Pengali waktu QTE: 1 = normal, 0.5 = waktu tinggal separuh (lebih cepat).")]
    [Range(0.2f, 2f)]
    public float qteTimeScale = 1f;

    [Header("Jurus Musuh")]
    [Tooltip(
        "Musuh menghabiskan satu aksi bersiap dulu (intent Charging), lalu " +
        "melepas jurus ini pada giliran berikutnya (Freezing Howl, Drake Charge)."
    )]
    public bool windUp = false;

    [Header("Batas Pemakaian")]
    [Tooltip(
        "Jeda pemakaian dalam giliran karakter itu sendiri. 0 = tanpa " +
        "cooldown. Sesuai Tabel 3.3: Heal 3, Tactical Order 2, Guard " +
        "Order 3, Emergency Support 4."
    )]
    [Min(0)]
    public int cooldownTurns = 0;

    [Tooltip(
        "Kalau dicentang, skill ini hanya bisa dipakai satu kali dalam " +
        "satu pertarungan (mis. Coreflame Resonance)."
    )]
    public bool oncePerBattle = false;

    [Tooltip("Hanya sekali dalam satu giliran karakter (Stoke the Bellows).")]
    public bool oncePerTurn = false;

    [Tooltip("Membatalkan aksi berikutnya musuh yang terkena (Quench).")]
    public bool cancelsNextAction = false;

    [Header("Glow (Lanternworks)")]
    [Tooltip(
        "Harga skill dalam satuan lama (kelipatan 0,5); di game tampil dikali 2, mis. 1 = 2 Glow. Party berbagi satu " +
        "persediaan Glow; giliran boleh berisi beberapa aksi selama Glow " +
        "cukup, lalu ditutup dengan End Turn."
    )]
    [Min(0f)]
    public float glowCost = 1f;

    [Tooltip("Dipakai tombol Attack (harga 1 Glow, ikut bonus Bram's Wristband).")]
    public bool isBasicAttack = false;

    [Tooltip("Dibayar dengan Warmth penuh, bukan Glow (Coreflame Resonance).")]
    public bool requiresFullWarmth = false;

    public int GlowCostHalves => Mathf.Max(0, Mathf.RoundToInt(glowCost * 2f));

    [Header("Syarat Unlock (opsional)")]
    [Tooltip(
        "0 = selalu tersedia sejak awal. Isi untuk mengunci skill ini " +
        "sampai Story Stage tertentu tercapai."
    )]
    [Min(0)]
    public int requiredStoryStage = 0;

    [Tooltip(
        "Opsional. Isi Item Id (bukan asset) kalau skill ini juga butuh " +
        "item tertentu dimiliki (mis. \"CoreFlame4\" untuk Coreflame " +
        "terakhir) baru bisa dipakai. Dipakai lewat itemId supaya " +
        "SkillDatabase yang membuat SkillData langsung di kode (tanpa " +
        "asset .asset) tetap bisa mengisi syarat ini. Bisa dipakai " +
        "bersamaan dengan Required Story Stage di atas."
    )]
    public string requiredItemId;

    [Tooltip(
        "0 = tanpa syarat level. Selain itu, skill baru terbuka saat level " +
        "pemiliknya (PartyProgress) mencapai angka ini (Tabel 3.6)."
    )]
    [Min(0)]
    public int requiredLevel = 0;

    [Tooltip("Opsional. Id quest kota yang harus Completed (mis. Q_D4_WellStreetLetter).")]
    public string requiredQuestId;

    public bool UsesQte => qteTemplate != QteTemplate.None;

    // Skill yang menimbulkan damage ke musuh (untuk Temper).
    public bool DealsDamage =>
        effectType == SkillEffectType.Damage ||
        ((effectType == SkillEffectType.DebuffDef || effectType == SkillEffectType.DebuffAtk) && damageMultiplier > 0f);

    // Dipakai PlayerBattle/BattleUIController untuk menyaring skill mana
    // yang boleh dipakai/ditampilkan sekarang.
    public bool IsUnlocked()
    {
        if (
            requiredStoryStage > 0 &&
            !StoryProgressManager.HasReachedStage(requiredStoryStage)
        )
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(requiredItemId) &&
            (
                InventoryManager.Instance == null ||
                !InventoryManager.Instance.HasItemById(requiredItemId, 1)
            )
        )
        {
            return false;
        }

        if (
            !string.IsNullOrWhiteSpace(requiredQuestId) &&
            QuestManager.GetState(requiredQuestId) != TownQuestState.Completed
        )
        {
            return false;
        }

        return true;
    }

    // Termasuk syarat level, yang bergantung pada karakter pemiliknya.
    public bool IsUnlockedAt(int ownerLevel) =>
        IsUnlocked() && (requiredLevel <= 0 || ownerLevel >= requiredLevel);
}

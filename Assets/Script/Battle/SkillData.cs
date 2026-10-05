using UnityEngine;

public enum SkillTargetType
{
    SingleEnemy = 0,
    AllEnemies = 1,
    SingleAlly = 2,
    AllAllies = 3,
    Self = 4,
    LowestHpAlly = 5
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
    CoreflameResonance = 7
}

// Tiga template QTE pada proposal (subbab 2.2.8): menekan satu tombol
// pada waktu yang tepat, memasukkan urutan tombol, dan menahan lalu
// melepaskan tombol pada area sasaran. None = skill dasar tanpa QTE.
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
        "None = skill dasar yang selalu berhasil (proposal: skill dasar " +
        "sengaja tanpa QTE supaya pemain tetap punya aksi yang pasti). " +
        "Selain None, skill memicu QTE dan efeknya HANYA berlaku kalau " +
        "QTE berhasil -- kalau gagal, giliran tersebut terbuang."
    )]
    public QteTemplate qteTemplate = QteTemplate.None;

    [Tooltip(
        "Jumlah input untuk template Sequence. Diabaikan template lain."
    )]
    [Range(1, 8)]
    public int qteLength = 4;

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

    public bool UsesQte => qteTemplate != QteTemplate.None;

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

        return true;
    }
}

using UnityEngine;

/// <summary>
/// Angka aturan battle yang bisa diubah di Inspector (Resources/BattleRules).
/// Angka "Halves" sama dengan angka Glow yang tampil di game (4 = +4 Glow). Tanpa aset, nilai bawaan di bawah dipakai.
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Battle Rules")]
public sealed class BattleRules : ScriptableObject
{
    [Header("Glow (angka sama dengan tampilan di game)")]
    [Tooltip("Glow tim di awal setiap ronde.")]
    [Min(0)] public int incomeHalves = 4;
    [Tooltip("Glow per ronde saat Ivo KO.")]
    [Min(0)] public int dimmedIncomeHalves = 2;
    [Tooltip("Kapasitas Glow awal.")]
    [Min(1)] public int baseCapacityHalves = 12;
    [Min(0)] public int attackCostHalves = 1;
    [Min(0)] public int defendCostHalves = 1;
    [Min(0)] public int brightenCostHalves = 2;

    [Header("Token Lanternworks")]
    [Tooltip("Jumlah Flame pada satu charm untuk menjadi Blaze.")]
    [Min(1)] public int flamesPerBlaze = 3;
    [Tooltip("Glow tambahan setiap ronde per Blaze.")]
    [Min(0)] public int blazeIncomeHalves = 1;
    [Tooltip("Warmth penuh untuk Coreflame Resonance.")]
    [Min(1)] public int warmthFull = 12;
    [Tooltip("Jeda antar efek berantai saat Brighten (detik).")]
    [Min(0f)] public float chainStepDelay = 0.4f;

    [Header("Milestone level Ivo")]
    [Tooltip("Level saat Base Frame mendapat slot ke-4.")]
    [Min(1)] public int extraSlotLevel = 7;
    [Tooltip("Level saat kapasitas Glow bertambah.")]
    [Min(1)] public int capacityLevel = 12;
    [Tooltip("Level saat biaya Brighten turun menjadi 1 Glow.")]
    [Min(1)] public int cheapBrightenLevel = 16;
    [Tooltip("Level saat kapasitas bertambah lagi dan +2 Glow tiap battle.")]
    [Min(1)] public int masterLevel = 20;

    [Header("First Strike dan Fury")]
    [Tooltip("Pukulan pembuka First Strike, persentase HP maksimum musuh biasa (0.12 = 12%).")]
    [Range(0f, 1f)] public float firstStrikeOpeningDamage = 0.12f;
    [Tooltip("Ronde pertama musuh biasa memasuki Fury.")]
    [Min(1)] public int furyFromRound = 5;
    [Tooltip("Tambahan damage musuh per ronde Fury (0.1 = 10%).")]
    [Min(0f)] public float furyPerRound = 0.10f;
    [Tooltip("Batas tambahan damage Fury (1 = +100%).")]
    [Min(0f)] public float furyMax = 1.0f;

    [Header("Kemudahan musuh di awal permainan")]
    [Tooltip("Musuh di bawah level ini dibuat lebih lemah; mulai level ini statistiknya normal (8 = Night IV). Isi 1 untuk mematikan.")]
    [Min(1)] public int earlyEaseUntilLevel = 8;
    [Tooltip("Pengali HP musuh level 1 (0.75 = -25%). Naik bertahap sampai 1 di level di atas.")]
    [Range(0.3f, 1f)] public float earlyHpScale = 0.75f;
    [Tooltip("Pengali ATK musuh level 1 (0.7 = -30%). Naik bertahap sampai 1 di level di atas.")]
    [Range(0.3f, 1f)] public float earlyAtkScale = 0.7f;
    [Tooltip("Pengali DEF musuh level 1. Naik bertahap sampai 1 di level di atas.")]
    [Range(0.3f, 1f)] public float earlyDefScale = 0.85f;

    [Header("Flee dan Falling Shelves")]
    [Tooltip("Peluang dasar Flee (0.45 = 45%).")]
    [Range(0f, 1f)] public float fleeBaseChance = 0.45f;
    [Tooltip("Persen HP maksimum yang hilang tiap kali terkena rak di Falling Shelves.")]
    [Min(0f)] public float fallingShelfPercent = 10f;

    [Header("Damage")]
    [Tooltip("Damage yang diterima saat Defend (0.7 = -30%).")]
    [Range(0f, 1f)] public float defendMultiplier = 0.7f;
    [Tooltip("Batas bawah damage yang diterima setelah semua pengurangan (0.4 = maks. -60%).")]
    [Range(0f, 1f)] public float minDamageTaken = 0.4f;
    [Tooltip("Damage yang diterima bila QTE bertahan berhasil (0.5 = -50%).")]
    [Range(0f, 1f)] public float qteGuardMultiplier = 0.5f;
    [Tooltip("Pengali serangan semua musuh ke party.")]
    [Min(0f)] public float enemyDamageScale = 1.5f;

    [Header("Fase bos (persen HP)")]
    [Range(0f, 100f)] public float enragePercent = 50f;
    [Range(0f, 100f)] public float finalPhasePercent = 35f;

    [Header("Popup angka")]
    [Min(0.1f)] public float popupNumberLifetime = 0.95f;
    [Min(0.1f)] public float popupLabelLifetime = 1.6f;
    [Tooltip("Popup lain dianggap di titik yang sama bila sedekat ini (meter).")]
    [Min(0f)] public float popupSameSpotRadius = 0.9f;
    [Min(0f)] public float popupLineSpacing = 0.42f;
    [Min(0f)] public float popupStaggerDelay = 0.22f;
    [Min(1)] public int popupMaxStack = 4;

    [Header("Transisi masuk battle")]
    [Tooltip("Layar field pecah menjadi kepingan bercahaya sebelum scene battle tampil. Matikan untuk langsung pindah.")]
    public bool battleTransition = true;
    [Tooltip("Lama retakan emas muncul sebelum layar pecah (detik).")]
    [Min(0f)] public float transitionCrackTime = 0.3f;
    [Tooltip("Lama kepingan layar beterbangan (detik).")]
    [Min(0.1f)] public float transitionShatterTime = 0.7f;
    [Tooltip("Lama layar hitam memudar saat battle tampil (detik).")]
    [Min(0.1f)] public float transitionRevealTime = 0.55f;
    [Tooltip("Jumlah kolom kepingan (baris menyesuaikan rasio layar).")]
    [Range(4, 16)] public int transitionColumns = 9;
    [Tooltip("Warna cahaya retakan dan bara.")]
    public Color transitionGlow = new Color(1f, 0.78f, 0.36f, 1f);

    [Header("Retreat")]
    [Tooltip("Scene tujuan Retreat bila battle tidak terjadi di Vault/Forest.")]
    public string retreatScene = "Village Day";
    public string retreatSpawnId = "Home_Morning";

    private static BattleRules current;
    private static BattleRules fallback;

    public static BattleRules Current
    {
        get
        {
            if (current == null) current = Resources.Load<BattleRules>("BattleRules");
            if (current != null) return current;
            if (fallback == null) fallback = CreateInstance<BattleRules>();
            return fallback;
        }
    }
}

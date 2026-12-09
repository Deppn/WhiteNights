using UnityEngine;

/// <summary>
/// Animasi serangan MC di field: frame diambil dari animasi Attack battle
/// (Assets/Battle/Player/skill.anim) tanpa bagian berdoa di awal, lalu
/// diputar cepat. Dibuat bridge setup-field-hud di Resources/FieldAttack_MC.
/// Bagian VFX Tebasan mengatur efek serangan di field lewat Inspector (juga saat Play).
/// </summary>
[CreateAssetMenu(menuName = "White Nights/Field Attack Set")]
public sealed class FieldAttackSet : ScriptableObject
{
    [Tooltip("Frame serangan berurutan (sprite battle, menghadap kiri).")]
    public Sprite[] frames = new Sprite[0];

    [Tooltip("Lama tiap frame (detik). Battle memakai sekitar 0,17 detik.")]
    [Min(0.01f)] public float frameTime = 0.05f;

    [Tooltip("Frame (indeks) saat tebasan mengenai simbol musuh.")]
    [Min(0)] public int hitFrame = 2;

    [Tooltip("Skill yang VFX-nya dipakai dari BattleVfxLibrary (Attack = serangan dasar Ivo).")]
    public string vfxSkillId = "Attack";

    [Tooltip("Id suara AudioDirector saat mulai menyerang.")]
    public string swingSound = "field_swing";

    [Header("Jangkauan Serangan")]
    [Tooltip("Simbol musuh dalam jarak ini (meter) dari MC kena tebasan, dari arah mana pun. MC menoleh ke simbol itu; yang di depan didahulukan.")]
    [Min(0.5f)] public float hitRange = 2f;

    [Header("VFX Tebasan")]
    [Tooltip("Kosong = efek hit skill Vfx Skill Id dari BattleVfxLibrary. Diisi = efek ini yang dipakai (prefab, skala, tinggi, rotasi, jeda, durasi).")]
    public BattleVfxEffect[] customHitVfx = new BattleVfxEffect[0];

    [Tooltip("Pengali ukuran semua efek tebasan di field.")]
    [Min(0.05f)] public float vfxScale = 1f;

    [Tooltip("Tinggi titik tebasan pada sprite MC: 0 = kaki, 0,5 = tengah badan, 1 = kepala.")]
    [Range(0f, 1.2f)] public float vfxHeight = 0.5f;

    [Tooltip("Jarak titik tebasan dari MC saat menghadap kiri/kanan layar (meter).")]
    [Min(0f)] public float vfxSideDistance = 1f;

    [Tooltip("Jarak titik tebasan dari MC saat menghadap maju atau ke arah kamera (meter).")]
    [Min(0f)] public float vfxForwardDistance = 0.3f;

    [Tooltip("Geser tambahan menurut layar (meter): X = kanan, Y = atas, Z = ke arah kamera.")]
    public Vector3 vfxScreenOffset;

    [Tooltip("ON: tebasan yang tidak mengenai apa pun tetap memunculkan efek.")]
    public bool vfxOnMiss = true;

    [Tooltip("ON: tebasan yang mengenai simbol musuh memunculkan efek di badan musuh. OFF: di titik tebasan.")]
    public bool vfxOnEnemy = true;

    public float Duration => frames.Length * frameTime;

    /// <summary>Efek tebasan: Custom Hit Vfx bila diisi, selain itu efek hit dari BattleVfxLibrary.</summary>
    public BattleVfxEffect[] HitVfx(BattleVfxEntry library) =>
        customHitVfx != null && customHitVfx.Length > 0 ? customHitVfx : library != null ? library.hit : null;
}

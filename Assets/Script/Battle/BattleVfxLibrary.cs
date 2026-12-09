using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Satu efek partikel: prefab + cara memasangnya pada karakter.</summary>
[Serializable]
public class BattleVfxEffect
{
    public GameObject prefab;

    [Min(0.05f)]
    public float scale = 1f;

    [Tooltip("Tinggi titik muncul pada sprite: 0 = lantai di bawah kaki, 0,5 = tengah badan, 1 = puncak.")]
    [Range(0f, 1.2f)]
    public float height = 0.5f;

    [Tooltip("Rotasi tambahan (derajat), dihitung dari arah menghadap kamera bila Face Camera aktif.")]
    public Vector3 rotation;

    [Tooltip("Hadapkan sumbu Z efek ke kamera (efek datar).")]
    public bool faceCamera;

    [Tooltip("Skala ikut tinggi sasaran: monster besar mendapat efek lebih besar.")]
    public bool scaleWithTarget = true;

    [Tooltip("Jeda (detik) sebelum efek muncul.")]
    [Min(0f)]
    public float delay;

    [Tooltip("Setelah selama ini partikel berhenti dipancarkan lalu efek dihapus.")]
    [Min(0.1f)]
    public float lifetime = 2f;
}

/// <summary>Efek satu skill: di penyerang saat aksi mulai, dan di sasaran tiap benturan.</summary>
[Serializable]
public class BattleVfxEntry
{
    [Tooltip("SkillData.skillId (party di SkillDatabase, musuh di Monster/skills). Kosong untuk entri default.")]
    public string skillId;

    public BattleVfxEffect[] cast = new BattleVfxEffect[0];
    public BattleVfxEffect[] hit = new BattleVfxEffect[0];

    [Tooltip("Efek hit diputar di setiap benturan multi-hit; mati = hanya benturan pertama.")]
    public bool hitEveryStrike = true;

    [Tooltip("Getar kamera tambahan saat benturan (0..1).")]
    [Range(0f, 1f)]
    public float cameraShake;

    [Tooltip("Kamera memakai sudut dramatis (zoom dekat + berputar) untuk skill ini.")]
    public bool special;
}

/// <summary>
/// Daftar efek skill battle. Dimuat dari Resources/BattleVfxLibrary (dibuat Tools > Battle >
/// Pasang VFX Skill). Skill tanpa entri memakai efek default sesuai jenisnya.
/// </summary>
[CreateAssetMenu(fileName = "BattleVfxLibrary", menuName = "Battle/VFX Library")]
public class BattleVfxLibrary : ScriptableObject
{
    public List<BattleVfxEntry> skills = new List<BattleVfxEntry>();

    [Header("Default per jenis")]
    public BattleVfxEntry physicalAttack = new BattleVfxEntry();
    public BattleVfxEntry magicAttack = new BattleVfxEntry();
    public BattleVfxEntry heal = new BattleVfxEntry();
    public BattleVfxEntry buff = new BattleVfxEntry();
    public BattleVfxEntry debuff = new BattleVfxEntry();
    public BattleVfxEntry enemyAttack = new BattleVfxEntry();

    private static BattleVfxLibrary cached;
    private Dictionary<string, BattleVfxEntry> lookup;

    public static BattleVfxLibrary Instance
    {
        get
        {
            if (cached == null) cached = Resources.Load<BattleVfxLibrary>("BattleVfxLibrary");
            return cached;
        }
    }

    private void OnValidate() => lookup = null;

    public BattleVfxEntry For(SkillData skill, bool byEnemy)
    {
        if (lookup == null)
        {
            lookup = new Dictionary<string, BattleVfxEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (BattleVfxEntry entry in skills)
            {
                if (entry != null && !string.IsNullOrWhiteSpace(entry.skillId)) lookup[entry.skillId.Trim()] = entry;
            }
        }

        if (skill != null && !string.IsNullOrEmpty(skill.skillId) && lookup.TryGetValue(skill.skillId, out BattleVfxEntry found))
            return found;

        if (byEnemy) return enemyAttack;
        if (skill == null) return physicalAttack;

        switch (skill.effectType)
        {
            case SkillEffectType.Heal:
            case SkillEffectType.Revive:
                return heal;
            case SkillEffectType.BuffAtk:
            case SkillEffectType.DamageReduction:
                return buff;
            case SkillEffectType.DebuffDef:
            case SkillEffectType.DebuffAtk:
            case SkillEffectType.Analyze:
                return debuff;
            default:
                return skill.animationTrigger == "Attack" || skill.animationTrigger == "Attack2" ? physicalAttack : magicAttack;
        }
    }
}

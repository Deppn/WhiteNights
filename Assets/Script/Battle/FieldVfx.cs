using UnityEngine;

/// <summary>
/// Memutar efek dari BattleVfxLibrary (paket VFX battle) di field, mis. saat MC
/// menyerang simbol musuh. Penempatannya sama dengan di battle
/// (BattleVfx.Placement), tetapi memakai kamera field dan batas sprite.
/// </summary>
public static class FieldVfx
{
    public static BattleVfxEntry Entry(string skillId)
    {
        BattleVfxLibrary library = BattleVfxLibrary.Instance;
        if (library == null) return null;
        return library.For(FindSkill(skillId), false);
    }

    private static SkillData FindSkill(string skillId)
    {
        SkillData basic = SkillDatabase.GetBasicAttack();
        if (string.IsNullOrEmpty(skillId) || basic.skillId == skillId) return basic;

        foreach (var list in new[] { SkillDatabase.GetMcSkills(), SkillDatabase.GetFemaleFriendSkills(), SkillDatabase.GetMaleFriendSkills() })
            foreach (SkillData skill in list)
                if (skill != null && skill.skillId == skillId) return skill;

        return basic;
    }

    public static void Play(BattleVfxEffect[] effects, Renderer anchor, float scaleMultiplier = 1f)
    {
        if (effects == null || anchor == null) return;
        Play(effects, anchor.bounds, scaleMultiplier);
    }

    public static void PlayAt(BattleVfxEffect[] effects, Vector3 point, float scaleMultiplier = 1f)
    {
        if (effects == null) return;
        Play(effects, new Bounds(point, new Vector3(1f, 1.4f, 1f)), scaleMultiplier);
    }

    private static void Play(BattleVfxEffect[] effects, Bounds bounds, float scaleMultiplier)
    {
        if (!Application.isPlaying) return;
        Camera view = Camera.main;
        Vector3 cameraPosition = view != null ? view.transform.position : bounds.center - Vector3.forward * 10f;

        foreach (BattleVfxEffect effect in effects)
        {
            if (effect == null || effect.prefab == null) continue;

            float? floor = null;
            if (effect.height <= 0.01f &&
                Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            {
                floor = hit.point.y;
            }

            BattleVfx.Placement(effect, bounds, floor, cameraPosition, 0, out Vector3 position, out Quaternion rotation, out float scale);
            var holder = new GameObject("Field VFX " + effect.prefab.name);
            holder.transform.SetPositionAndRotation(position, rotation);
            holder.AddComponent<BattleVfxInstance>().Init(effect.prefab, scale * scaleMultiplier, effect.delay, effect.lifetime);
        }
    }
}

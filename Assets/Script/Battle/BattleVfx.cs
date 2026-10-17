using UnityEngine;

/// <summary>
/// Memutar efek skill dari BattleVfxLibrary: efek cast di penyerang saat aksi
/// mulai, efek hit di sasaran tepat di frame benturan (dipanggil dari callback
/// benturan PlayerBattle/EnemyBattle, bersamaan dengan damage).
/// </summary>
public static class BattleVfx
{
    public static BattleVfxEntry EntryFor(SkillData skill, bool byEnemy)
    {
        BattleVfxLibrary library = BattleVfxLibrary.Instance;
        return library != null ? library.For(skill, byEnemy) : null;
    }

    public static void PlayCast(SkillData skill, Component caster, bool byEnemy)
    {
        BattleVfxEntry entry = EntryFor(skill, byEnemy);
        if (entry == null || caster == null) return;
        foreach (BattleVfxEffect effect in entry.cast) Spawn(effect, caster);
    }

    /// <summary>Efek hit di semua sasaran yang masih hidup + getar kamera tambahan sekali.</summary>
    public static void PlayHits(SkillData skill, System.Collections.Generic.IList<Component> targets, bool byEnemy, int strike)
    {
        BattleVfxEntry entry = EntryFor(skill, byEnemy);
        if (entry == null || targets == null || (strike > 0 && !entry.hitEveryStrike)) return;

        bool reviving = skill != null && skill.effectType == SkillEffectType.Revive;
        foreach (Component target in targets)
        {
            if (target == null) continue;
            if (!reviving && target is EnemyBattle enemy && enemy.IsDead) continue;
            if (!reviving && target is PlayerBattle member && member.IsDead) continue;
            foreach (BattleVfxEffect effect in entry.hit) Spawn(effect, target, strike);
        }

        if (entry.cameraShake > 0f) BattleCamera.Shake(entry.cameraShake);
    }

    public static void PlayHit(SkillData skill, Component target, bool byEnemy, int strike)
    {
        BattleVfxEntry entry = EntryFor(skill, byEnemy);
        if (entry == null || target == null || (strike > 0 && !entry.hitEveryStrike)) return;
        foreach (BattleVfxEffect effect in entry.hit) Spawn(effect, target, strike);
    }

    /// <summary>Memasang satu efek pada karakter. strike membalik rotasi tebasan multi-hit.</summary>
    public static void Spawn(BattleVfxEffect effect, Component anchor, int strike = 0)
    {
        if (effect == null || effect.prefab == null || anchor == null) return;

        // Di luar Play mode (tes battle di editor) efek tidak pernah selesai
        // dan bisa ikut tersimpan ke scene. Pratinjau editor memakai Placement.
        if (!Application.isPlaying) return;

        Bounds bounds;
        BattleHitReaction reaction = BattleHitReaction.For(anchor);
        if (reaction == null || !reaction.TryGetSpriteBounds(out bounds))
            bounds = new Bounds(anchor.transform.position + Vector3.up, Vector3.one * 2f);

        // Efek lantai (tinggi 0) diletakkan di lantai sungguhan, juga untuk monster melayang.
        float? floor = null;
        if (effect.height <= 0.01f &&
            Physics.Raycast(bounds.center, Vector3.down, out RaycastHit hit, 8f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
        {
            floor = hit.point.y;
        }

        Camera view = BattleView.Camera;
        Placement(effect, bounds, floor, view != null ? view.transform.position : bounds.center - Vector3.forward * 10f, strike,
            out Vector3 position, out Quaternion rotation, out float scale);

        var holder = new GameObject("VFX " + effect.prefab.name);
        holder.transform.SetPositionAndRotation(position, rotation);
        holder.AddComponent<BattleVfxInstance>().Init(effect.prefab, scale, effect.delay, effect.lifetime);
    }

    /// <summary>Posisi, rotasi, dan skala efek pada karakter (dipakai juga preview editor).</summary>
    public static void Placement(BattleVfxEffect effect, Bounds bounds, float? floorY, Vector3 cameraPosition, int strike,
        out Vector3 position, out Quaternion rotation, out float scale)
    {
        position = new Vector3(bounds.center.x, Mathf.Lerp(bounds.min.y, bounds.max.y, effect.height), bounds.center.z);
        if (effect.height <= 0.01f && floorY.HasValue) position.y = floorY.Value + 0.02f;

        // Sedikit ke arah kamera supaya efek di badan tidak tertutup sprite.
        Vector3 toCamera = cameraPosition - position;
        toCamera.y = 0f;
        if (effect.height > 0.01f && toCamera.sqrMagnitude > 0.001f) position += toCamera.normalized * 0.4f;

        rotation = Quaternion.Euler(effect.rotation);
        if (effect.faceCamera && toCamera.sqrMagnitude > 0.001f) rotation = Quaternion.LookRotation(-toCamera.normalized) * rotation;

        // Tebasan berikutnya pada multi-hit dicerminkan supaya tidak tampak sama.
        if (strike % 2 == 1) rotation *= Quaternion.Euler(0f, 0f, 180f);

        scale = effect.scale;
        if (effect.scaleWithTarget) scale *= Mathf.Clamp(bounds.size.y / 2f, 0.7f, 2.2f);
    }
}

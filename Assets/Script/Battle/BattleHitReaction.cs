using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Umpan balik saat terkena di battle: kilat putih, getar, dan angka melayang.
/// Kilat/getar diterapkan di LateUpdate (setelah Animator) supaya tidak
/// tertimpa clip yang menganimasikan warna, posisi, atau _FlashAmount.
/// Dipasang otomatis oleh PlayerBattle/EnemyBattle.
/// </summary>
[DisallowMultipleComponent]
public sealed class BattleHitReaction : MonoBehaviour
{
    private static readonly int FlashId = Shader.PropertyToID("_FlashAmount");

    private SpriteRenderer[] renderers = new SpriteRenderer[0];
    private readonly Dictionary<SpriteRenderer, Color> tintBase = new Dictionary<SpriteRenderer, Color>();
    private MaterialPropertyBlock block;
    private Transform shakeTarget;
    private Vector3 appliedOffset;
    private float flashUntil, flashStrength;
    private float shakeStart, shakeUntil, shakeMagnitude;
    private bool flashApplied;

    private void Awake()
    {
        block = new MaterialPropertyBlock();
        renderers = GetComponentsInChildren<SpriteRenderer>(true);
        shakeTarget = renderers.Length > 0 ? renderers[0].transform : transform;
    }

    /// <summary>Damage masuk: kilat, getar, dan angka di atas sasaran.</summary>
    public void Hit(int amount, bool heavy)
    {
        Flash(0.85f, heavy ? 0.12f : 0.08f);
        Shake(heavy ? 0.16f : 0.09f, heavy ? 0.3f : 0.2f);
        BattleCamera.Impact(this, heavy ? 1f : 0.55f);
        BattlePopup.Spawn(BodyPoint(), amount.ToString(), new Color(1f, 0.96f, 0.86f), heavy ? 1.3f : 1f);
        AudioDirector.Play(heavy ? "hit_heavy" : "hit");
    }

    public void Heal(int amount)
    {
        BattlePopup.Spawn(BodyPoint(), "+" + amount, new Color(0.55f, 1f, 0.6f), 1f);
        AudioDirector.Play("heal");
    }

    public void Miss()
    {
        BattlePopup.Spawn(BodyPoint(), "Miss", new Color(0.75f, 0.8f, 0.9f), 0.85f);
    }

    public void Label(string text, Color color)
    {
        BattlePopup.Spawn(BodyPoint(), text, color, 0.75f);
    }

    // Angka muncul di badan (sprite besar punya banyak ruang kosong di atas).
    public Vector3 BodyPoint()
    {
        return TryGetSpriteBounds(out Bounds bounds)
            ? new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.15f, bounds.min.z)
            : TopPoint();
    }

    /// <summary>Gabungan bounds sprite yang tampil (dipakai VFX dan kamera).</summary>
    public bool TryGetSpriteBounds(out Bounds bounds)
    {
        bounds = default;
        bool any = false;
        foreach (SpriteRenderer spriteRenderer in renderers)
        {
            if (spriteRenderer == null || !spriteRenderer.enabled || spriteRenderer.sprite == null) continue;
            if (!any) { bounds = spriteRenderer.bounds; any = true; }
            else bounds.Encapsulate(spriteRenderer.bounds);
        }

        return any;
    }

    public void Flash(float strength, float duration)
    {
        flashStrength = strength;
        flashUntil = Time.time + duration;
    }

    public void Shake(float magnitude, float duration)
    {
        shakeMagnitude = magnitude;
        shakeStart = Time.time;
        shakeUntil = Time.time + duration;
    }

    public Vector3 TopPoint()
    {
        Bounds bounds = default;
        bool any = false;
        foreach (SpriteRenderer spriteRenderer in renderers)
        {
            if (spriteRenderer == null || !spriteRenderer.enabled || spriteRenderer.sprite == null) continue;
            if (!any) { bounds = spriteRenderer.bounds; any = true; }
            else bounds.Encapsulate(spriteRenderer.bounds);
        }

        return any
            ? new Vector3(bounds.center.x, bounds.center.y + bounds.extents.y * 0.55f, bounds.center.z)
            : transform.position + Vector3.up;
    }

    private void Update()
    {
        // Lepas getar frame lalu sebelum Animator/gerak menulis posisi baru.
        if (appliedOffset != Vector3.zero && shakeTarget != null)
        {
            shakeTarget.localPosition -= appliedOffset;
            appliedOffset = Vector3.zero;
        }
    }

    private void LateUpdate()
    {
        float now = Time.time;
        bool flashing = now < flashUntil;

        foreach (SpriteRenderer spriteRenderer in renderers)
        {
            if (spriteRenderer == null) continue;

            Material material = spriteRenderer.sharedMaterial;
            if (material != null && material.HasProperty(FlashId))
            {
                if (!flashing && !flashApplied) continue;
                spriteRenderer.GetPropertyBlock(block);
                float animated = flashing ? block.GetFloat(FlashId) : 0f;
                block.SetFloat(FlashId, flashing ? Mathf.Max(animated, flashStrength) : 0f);
                spriteRenderer.SetPropertyBlock(block);
            }
            else if (flashing)
            {
                // Material tanpa kilat (sprite lama): warnai kemerahan sesaat.
                if (!tintBase.ContainsKey(spriteRenderer)) tintBase[spriteRenderer] = spriteRenderer.color;
                spriteRenderer.color = new Color(1f, 0.55f, 0.55f, tintBase[spriteRenderer].a);
            }
        }

        if (!flashing && tintBase.Count > 0)
        {
            foreach (KeyValuePair<SpriteRenderer, Color> entry in tintBase)
            {
                if (entry.Key != null) entry.Key.color = entry.Value;
            }

            tintBase.Clear();
        }

        flashApplied = flashing;

        if (now < shakeUntil && shakeTarget != null)
        {
            float fade = 1f - Mathf.InverseLerp(shakeStart, shakeUntil, now);
            float wave = Mathf.Sin((now - shakeStart) * 70f);
            appliedOffset = new Vector3(wave * shakeMagnitude * fade, 0f, 0f);
            shakeTarget.localPosition += appliedOffset;
        }
    }

    public static BattleHitReaction For(Component owner)
    {
        if (owner == null) return null;
        var reaction = owner.GetComponent<BattleHitReaction>();
        return reaction != null ? reaction : owner.gameObject.AddComponent<BattleHitReaction>();
    }
}

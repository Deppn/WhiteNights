using System.Collections;
using UnityEngine;

/// <summary>
/// Tebasan MC di field (ala Persona). Tekan tombol serang: simbol musuh
/// (RoamingEnemy) di depan MC yang terkena langsung masuk battle dengan
/// keuntungan Serangan Pertama (party bergerak lebih dulu di ronde 1).
/// Dipasang otomatis oleh RoamingEnemy pada objek PlayerWalk, jadi hanya
/// aktif di scene yang punya simbol musuh.
/// </summary>
[DisallowMultipleComponent]
public sealed class FieldStrike : MonoBehaviour
{
    [Tooltip("Tombol tebas di field. Q/E dipakai kamera, F untuk interaksi.")]
    public KeyCode strikeKey = KeyCode.R;

    [Tooltip("Jarak pusat tebasan di depan MC (meter).")]
    [Min(0.1f)] public float reach = 1.1f;

    [Tooltip("Radius area tebasan (meter).")]
    [Min(0.1f)] public float radius = 0.9f;

    [Min(0.1f)] public float cooldown = 0.45f;

    public Color slashColor = new Color(1f, 1f, 1f, 0.95f);

    private PlayerWalk walk;
    private float readyAt;
    private static Sprite slashSprite;

    private void Awake()
    {
        walk = GetComponent<PlayerWalk>();
    }

    private void Update()
    {
        if (!Input.GetKeyDown(strikeKey) || Time.time < readyAt) return;
        if (walk == null || !walk.enabled || BattleState.battleStarting || IsBlockedByGame()) return;

        readyAt = Time.time + cooldown;

        Transform body = walk.spriteRenderer != null ? walk.spriteRenderer.transform : transform;
        Vector3 facing = walk.FacingWorld;
        Vector3 center = body.position + facing * reach + Vector3.up * 0.6f;
        StartCoroutine(SlashEffect(center, facing));

        RoamingEnemy target = null;
        float best = float.MaxValue;
        foreach (Collider hit in Physics.OverlapSphere(center, radius, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide))
        {
            var enemy = hit.GetComponentInParent<RoamingEnemy>();
            if (enemy == null || !enemy.isActiveAndEnabled) continue;

            float distance = Vector3.Distance(hit.ClosestPoint(center), center);
            if (distance < best)
            {
                best = distance;
                target = enemy;
            }
        }

        if (target != null) target.TakeFieldHit();
    }

    public static bool IsBlockedByGame()
    {
        return
            StoryCutsceneDirector.IsAnyCutscenePlaying ||
            PartyDepartureInteraction.Active != null ||
            NPCDialogueInteractable.ActiveConversation != null ||
            TownNPC.ActiveConversation != null ||
            (InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen);
    }

    // Busur putih singkat di depan MC, menghadap kamera.
    private IEnumerator SlashEffect(Vector3 center, Vector3 facing)
    {
        var slash = new GameObject("Field Slash");
        slash.transform.position = center;
        var renderer = slash.AddComponent<SpriteRenderer>();
        renderer.sprite = SlashSprite();
        renderer.color = slashColor;
        if (walk.spriteRenderer != null)
        {
            renderer.sharedMaterial = walk.spriteRenderer.sharedMaterial;
            renderer.sortingOrder = walk.spriteRenderer.sortingOrder + 1;
        }

        Camera view = Camera.main;
        bool toLeft = view != null && Vector3.Dot(facing, view.transform.right) < 0f;
        renderer.flipX = toLeft;

        const float duration = 0.18f;
        for (float t = 0f; t < duration; t += Time.deltaTime)
        {
            float k = t / duration;
            if (view != null) slash.transform.rotation = view.transform.rotation * Quaternion.Euler(0f, 0f, (toLeft ? 1f : -1f) * Mathf.Lerp(-40f, 50f, k));
            slash.transform.localScale = Vector3.one * Mathf.Lerp(0.9f, 1.5f, k);
            renderer.color = new Color(slashColor.r, slashColor.g, slashColor.b, slashColor.a * (1f - k * k));
            yield return null;
        }

        Destroy(slash);
    }

    // Tekstur bulan sabit dibuat sekali saat dibutuhkan, tanpa aset tambahan.
    private static Sprite SlashSprite()
    {
        if (slashSprite != null) return slashSprite;

        const int size = 64;
        var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var center = new Vector2(size * 0.5f, size * 0.35f);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                Vector2 offset = new Vector2(x, y) - center;
                float distance = offset.magnitude / (size * 0.5f);
                float angle = Mathf.Atan2(offset.y, offset.x) * Mathf.Rad2Deg;
                float ring = Mathf.InverseLerp(0.62f, 0.78f, distance) * Mathf.InverseLerp(0.98f, 0.82f, distance);
                float arc = Mathf.Clamp01(Mathf.Min(angle - 10f, 170f - angle) / 40f);
                float alpha = angle > 0f ? Mathf.Clamp01(ring * arc * 1.6f) : 0f;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
        }

        texture.Apply();
        slashSprite = Sprite.Create(texture, new Rect(0, 0, size, size), new Vector2(0.5f, 0.35f), size);
        return slashSprite;
    }
}

using TMPro;
using UnityEngine;

/// <summary>
/// Nama NPC dan tanda quest ("!" quest baru, "?" quest siap/lapor) tepat di atas
/// kepala, selalu menghadap kamera. Dibuat otomatis oleh TownNPC, jadi setiap
/// NPC (termasuk Wren/Corin yang tidak punya objek penanda di scene) punya tanda
/// yang sama. Disembunyikan saat cutscene, saat NPC tidak hadir, dan bila jauh.
/// </summary>
[DisallowMultipleComponent]
public sealed class NPCOverhead : MonoBehaviour
{
    // Jarak tampil dan posisi nama diatur di aset Resources/FieldHudTheme (Inspector).
    private static FieldHudTheme fallbackTheme;
    private static FieldHudTheme Theme => FieldHudTheme.Current != null ? FieldHudTheme.Current : fallbackTheme != null ? fallbackTheme : fallbackTheme = ScriptableObject.CreateInstance<FieldHudTheme>();
    private static float ShowDistance => Theme.npcNameDistance;
    private static float NameGap => Theme.npcNameGap;
    private static float MarkerGap => Theme.npcMarkerGap;

    private TownNPC npc;
    private Transform root;
    private TextMeshPro nameText;
    private TextMeshPro markerText;
    private SpriteRenderer body;

    private void Awake() => Setup();

    /// <summary>Membuat label (dipanggil Awake; pratinjau editor memanggilnya langsung).</summary>
    public void Setup()
    {
        if (root != null) return;
        npc = GetComponent<TownNPC>();
        root = new GameObject("Overhead").transform;
        root.SetParent(transform, false);
        nameText = MakeText("Name", 2.2f, MedievalUITheme.Parchment, false);
        markerText = MakeText("QuestMarker", 6f, MedievalUITheme.Gold, true);
    }

    private TextMeshPro MakeText(string name, float size, Color color, bool heading)
    {
        var text = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
        text.transform.SetParent(root, false);
        TMP_FontAsset font = MedievalUITheme.Current != null ? (heading ? MedievalUITheme.Current.headingFont : MedievalUITheme.Current.bodyFont) : null;
        if (font != null) text.font = font;
        text.fontSize = size;
        text.alignment = TextAlignmentOptions.Bottom;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.color = color;
        text.rectTransform.sizeDelta = new Vector2(6f, 1f);
        text.rectTransform.pivot = new Vector2(0.5f, 0f);
        // Garis gelap supaya terbaca di depan dinding terang.
        text.outlineWidth = 0.22f;
        text.outlineColor = new Color32(20, 14, 8, 255);
        return text;
    }

    private void LateUpdate()
    {
        Camera camera = Camera.main;
        bool show = camera != null && npc != null && npc.IsPresent && !StoryCutsceneDirector.IsAnyCutscenePlaying &&
                    TownNPC.ActiveConversation != npc;
        if (show && (body == null || !body.enabled)) body = FindBody();
        show &= body != null && body.enabled && body.isVisible;
        show &= camera != null && (camera.transform.position - transform.position).sqrMagnitude < ShowDistance * ShowDistance;
        root.gameObject.SetActive(show);
        if (!show) return;

        string marker = npc.QuestReady ? "?" : npc.QuestAvailable ? "!" : string.Empty;
        Refresh(camera, npc.DisplayName, marker);
    }

    /// <summary>Letak dan teks; dipanggil tiap frame (juga oleh pratinjau editor).</summary>
    public void Refresh(Camera camera, string displayName, string marker)
    {
        Setup();
        if (body == null) body = FindBody();
        Bounds bounds = body != null ? body.bounds : new Bounds(transform.position + Vector3.up * 1.5f, Vector3.zero);
        float scale = Mathf.Max(0.01f, transform.lossyScale.x);
        root.localScale = Vector3.one / scale;
        root.position = new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
        // Selalu sejajar layar: tidak miring walau NPC/kamera berputar.
        root.rotation = camera.transform.rotation;

        if (nameText.text != displayName) nameText.text = displayName;
        nameText.transform.localPosition = Vector3.up * NameGap;
        markerText.text = marker;
        markerText.gameObject.SetActive(marker.Length > 0);
        // Sedikit naik-turun supaya tanda quest mudah terlihat.
        markerText.transform.localPosition = Vector3.up * (NameGap + MarkerGap + Mathf.Sin(Time.time * 3f) * 0.05f);
    }

    private SpriteRenderer FindBody()
    {
        SpriteRenderer best = null;
        foreach (SpriteRenderer sprite in GetComponentsInChildren<SpriteRenderer>())
            if (sprite.sprite != null && (best == null || sprite.bounds.size.y > best.bounds.size.y)) best = sprite;
        return best;
    }
}

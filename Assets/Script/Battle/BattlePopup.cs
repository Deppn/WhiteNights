using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Angka/teks melayang di dunia (damage, heal, Miss, efek Lanternworks), selalu
/// menghadap kamera. Beberapa popup di titik yang sama (mis. "Installed ..." lalu
/// efek Kindle charm itu, atau rangkaian slot Brighten) tidak lagi saling tindih:
/// yang baru muncul sedikit menyusul dan satu baris lebih tinggi dari yang masih tampil.
/// </summary>
public sealed class BattlePopup : MonoBehaviour
{
    private static float NumberLifetime => BattleRules.Current.popupNumberLifetime;
    private static float LabelLifetime => BattleRules.Current.popupLabelLifetime;

    // Popup lain dihitung "di titik yang sama" bila sedekat ini (meter, datar).
    private static float SameSpotRadius => BattleRules.Current.popupSameSpotRadius;
    // Jarak antarbaris tumpukan dan jeda kemunculan popup berikutnya.
    private static float LineSpacing => BattleRules.Current.popupLineSpacing;
    private static float StaggerDelay => BattleRules.Current.popupStaggerDelay;
    private static int MaxStack => BattleRules.Current.popupMaxStack;

    private static readonly List<BattlePopup> live = new List<BattlePopup>();

    private TextMeshPro text;
    private Color color;
    private Vector3 anchor;
    private Vector3 start;
    private float scale;
    private float born;
    private float lifetime;

    public static void Spawn(Vector3 position, string message, Color color, float scale)
    {
        // Di luar Play mode (tes/pratinjau editor) Update tidak berjalan, jadi
        // popup tidak pernah hilang dan bisa ikut tersimpan ke scene. Lewati saja.
        if (!Application.isPlaying)
        {
            return;
        }

        // Baris tumpukan: popup yang masih naik di titik ini.
        int line = 0;
        float appearAt = Time.time;
        live.RemoveAll(p => p == null);
        foreach (BattlePopup other in live)
        {
            Vector3 offset = other.anchor - position;
            offset.y = 0f;
            if (offset.magnitude > SameSpotRadius || Time.time - other.born > other.lifetime * 0.6f) continue;
            line++;
            appearAt = Mathf.Max(appearAt, other.born + StaggerDelay);
        }

        line %= MaxStack;

        var popupObject = new GameObject("Battle Popup");
        popupObject.transform.position = position;
        var popup = popupObject.AddComponent<BattlePopup>();
        popup.text = popupObject.AddComponent<TextMeshPro>();
        popup.text.text = message;
        popup.text.fontSize = 4.5f;
        popup.text.fontStyle = FontStyles.Bold;
        popup.text.alignment = TextAlignmentOptions.Center;
        popup.text.outlineWidth = 0.25f;
        popup.text.outlineColor = new Color32(20, 14, 24, 255);
        popup.text.rectTransform.sizeDelta = new Vector2(6f, 2f);
        popup.text.sortingOrder = 100 + line;
        popup.color = color;
        popup.scale = scale;
        popup.anchor = position;
        popup.start = position + Vector3.up * (line * LineSpacing);
        popup.born = appearAt;
        // Angka cepat hilang; teks (efek charm, Afterglow) perlu waktu untuk dibaca.
        popup.lifetime = IsNumber(message) ? NumberLifetime : LabelLifetime;
        popup.Animate(Time.time);
        live.Add(popup);
    }

    private static bool IsNumber(string message)
    {
        if (string.IsNullOrEmpty(message)) return true;
        foreach (char c in message)
            if (!char.IsDigit(c) && c != '+' && c != '-') return false;
        return true;
    }

    private void OnDestroy() => live.Remove(this);

    private void Update()
    {
        // Sisa popup yang terlanjur tersimpan di scene tidak punya teks.
        if (text == null || (Time.time - born) / lifetime >= 1f)
        {
            Destroy(gameObject);
            return;
        }

        Animate(Time.time);
    }

    // Muncul membesar sesaat (pop), naik pelan, lalu memudar di akhir.
    // Sebelum gilirannya muncul (menyusul popup lain) teksnya tidak terlihat.
    private void Animate(float now)
    {
        float age = (now - born) / lifetime;
        if (age < 0f)
        {
            text.color = new Color(color.r, color.g, color.b, 0f);
            return;
        }

        float popTime = 0.12f * NumberLifetime / lifetime;
        float pop = age < popTime ? Mathf.Lerp(1.6f, 1f, age / popTime) : 1f;
        transform.localScale = Vector3.one * scale * pop;
        transform.position = start + Vector3.up * (0.55f * Mathf.Sqrt(age));
        text.color = new Color(color.r, color.g, color.b, age < 0.7f ? 1f : 1f - (age - 0.7f) / 0.3f);

        Camera view = BattleView.Camera;
        if (view != null) transform.rotation = view.transform.rotation;
    }
}

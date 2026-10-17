using TMPro;
using UnityEngine;

/// <summary>Angka/teks melayang di dunia (damage, heal, Miss), selalu menghadap kamera.</summary>
public sealed class BattlePopup : MonoBehaviour
{
    private const float Lifetime = 0.95f;

    private TextMeshPro text;
    private Color color;
    private Vector3 start;
    private float scale;
    private float born;

    public static void Spawn(Vector3 position, string message, Color color, float scale)
    {
        // Di luar Play mode (tes/pratinjau editor) Update tidak berjalan, jadi
        // popup tidak pernah hilang dan bisa ikut tersimpan ke scene. Lewati saja.
        if (!Application.isPlaying)
        {
            return;
        }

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
        popup.text.sortingOrder = 100;
        popup.color = color;
        popup.scale = scale;
        popup.start = position;
        popup.born = Time.time;
        popup.Animate(0f);
    }

    private void Update()
    {
        float age = (Time.time - born) / Lifetime;

        // Sisa popup yang terlanjur tersimpan di scene tidak punya teks.
        if (age >= 1f || text == null)
        {
            Destroy(gameObject);
            return;
        }

        Animate(age);
    }

    // Muncul membesar sesaat (pop), naik pelan, lalu memudar di akhir.
    private void Animate(float age)
    {
        float pop = age < 0.12f ? Mathf.Lerp(1.6f, 1f, age / 0.12f) : 1f;
        transform.localScale = Vector3.one * scale * pop;
        transform.position = start + Vector3.up * (0.55f * Mathf.Sqrt(age));
        text.color = new Color(color.r, color.g, color.b, age < 0.7f ? 1f : 1f - (age - 0.7f) / 0.3f);

        Camera view = BattleView.Camera;
        if (view != null) transform.rotation = view.transform.rotation;
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pelat bingkai pixel (tema UI) di belakang teks HUD: prompt [F], notifikasi,
/// dan tujuan. Ukurannya mengikuti teks yang tampil, dan ikut tersembunyi saat
/// teksnya kosong atau dimatikan. Pasang lewat UiTextPlate.Attach(text).
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(TMP_Text))]
public sealed class UiTextPlate : MonoBehaviour
{
    public Vector2 padding = new Vector2(22f, 10f);

    private TMP_Text text;
    private RectTransform plate;

    public static UiTextPlate Attach(TMP_Text target)
    {
        if (target == null) return null;
        UiTextPlate existing = target.GetComponent<UiTextPlate>();
        return existing != null ? existing : target.gameObject.AddComponent<UiTextPlate>();
    }

    private void Awake()
    {
        text = GetComponent<TMP_Text>();
    }

    private RectTransform Plate()
    {
        if (plate != null || transform.parent == null) return plate;

        var go = new GameObject(name + " Plate", typeof(RectTransform), typeof(Image));
        plate = (RectTransform)go.transform;
        plate.SetParent(transform.parent, false);
        plate.SetSiblingIndex(transform.GetSiblingIndex());
        plate.anchorMin = plate.anchorMax = new Vector2(0.5f, 0.5f);

        Image image = go.GetComponent<Image>();
        image.raycastTarget = false;
        Sprite sprite = MedievalUITheme.Resolve("ui_tooltip") ?? MedievalUITheme.Resolve("ui_panel");
        if (sprite != null) MedievalUITheme.SetImage(image, sprite);
        else image.color = new Color(0.04f, 0.05f, 0.1f, 0.85f);
        return plate;
    }

    private void OnDisable()
    {
        if (plate != null) plate.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        RectTransform target = Plate();
        if (target == null) return;

        bool show = !string.IsNullOrWhiteSpace(text.text) && text.textInfo.characterCount > 0;
        if (target.gameObject.activeSelf != show) target.gameObject.SetActive(show);
        if (!show) return;

        Bounds bounds = text.textBounds;
        target.position = transform.TransformPoint(bounds.center);
        target.sizeDelta = (Vector2)bounds.size + padding * 2f;
    }
}

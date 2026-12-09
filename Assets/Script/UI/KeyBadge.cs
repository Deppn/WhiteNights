using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Lencana gelap (chip segi delapan kit) di belakang huruf tombol QTE, supaya
/// huruf W/A/S/D tetap terbaca di atas ikon panah atau simbol.
/// </summary>
public static class KeyBadge
{
    public static void Ensure(TMP_Text letter)
    {
        Transform parent = letter != null ? letter.transform.parent : null;
        if (parent == null || parent.Find(letter.name + "Badge") != null) return;

        var go = new GameObject(letter.name + "Badge", typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.transform.SetSiblingIndex(letter.transform.GetSiblingIndex());
        var rect = (RectTransform)go.transform;
        RectTransform source = letter.rectTransform;
        rect.anchorMin = source.anchorMin;
        rect.anchorMax = source.anchorMax;
        rect.pivot = source.pivot;
        rect.anchoredPosition = source.anchoredPosition;
        rect.sizeDelta = source.sizeDelta;

        var image = go.GetComponent<Image>();
        Sprite chip = MedievalUITheme.Resolve("ui_chip_fill");
        if (chip != null) MedievalUITheme.SetImage(image, chip, keepTint: true);
        image.color = new Color(0.1f, 0.08f, 0.06f, 0.92f);
        image.raycastTarget = false;
    }
}

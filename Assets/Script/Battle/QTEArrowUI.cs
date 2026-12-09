using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class QTEArrowUI : MonoBehaviour
{
    public Image arrowImage;
    public Sprite upSprite;
    public Sprite downSprite;
    public Sprite leftSprite;
    public Sprite rightSprite;
    [Tooltip("Huruf tombol (W/A/S/D); dibuat otomatis bila kosong.")]
    public TMP_Text keyLabel;

    [HideInInspector]
    public int direction; // 0 up, 1 down, 2 left, 3 right

    private Color normalColor = Color.white;
    private Color highlightColor = new Color(1f, 1f, 0.6f);
    private Color successColor = new Color(0.5f, 1f, 0.5f);
    private Color failColor = new Color(1f, 0.5f, 0.5f);

    private RectTransform rect;

    void Awake()
    {
        rect = GetComponent<RectTransform>();
        if (arrowImage == null) arrowImage = GetComponentInChildren<Image>();
    }

    public void SetDirection(int dir)
    {
        direction = dir;

        if (arrowImage == null) return;

        switch (dir)
        {
            case 0: arrowImage.sprite = upSprite; break;
            case 1: arrowImage.sprite = downSprite; break;
            case 2: arrowImage.sprite = leftSprite; break;
            case 3: arrowImage.sprite = rightSprite; break;
            default: break;
        }

        arrowImage.color = normalColor;

        if (keyLabel == null) keyLabel = CreateKeyLabel();
        if (keyLabel != null) keyLabel.text = dir == 0 ? "W" : dir == 1 ? "S" : dir == 2 ? "A" : "D";
    }

    // Lencana huruf di sudut kanan bawah ikon panah: tombol keyboard yang harus ditekan.
    private TMP_Text CreateKeyLabel()
    {
        var go = new GameObject("KeyLetter", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        RectTransform rect = text.rectTransform;
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
        rect.anchoredPosition = new Vector2(10f, -10f);
        rect.sizeDelta = new Vector2(34f, 34f);
        text.fontSize = 26f;
        text.fontStyle = FontStyles.Bold;
        text.alignment = TextAlignmentOptions.Center;
        text.color = new Color(1f, 0.85f, 0.4f);
        text.raycastTarget = false;
        MedievalUITheme.StyleText(text);
        KeyBadge.Ensure(text);
        return text;
    }

    public void SetHighlight(bool on)
    {
        if (arrowImage == null) return;
        arrowImage.color = on ? highlightColor : normalColor;
        // optional: scale slightly
        if (rect != null)
            rect.localScale = on ? Vector3.one * 1.05f : Vector3.one;
    }

    public void Success()
    {
        if (arrowImage != null)
        {
            arrowImage.color = successColor;
            // kecilkan anim
            if (rect != null) rect.localScale = Vector3.one * 1.1f;
        }
    }

    public void Fail()
    {
        if (arrowImage != null)
        {
            arrowImage.color = failColor;
            if (rect != null) rect.localScale = Vector3.one * 0.9f;
        }
    }
}
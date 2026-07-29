using UnityEngine;
using UnityEngine.UI;

public class QTEArrowUI : MonoBehaviour
{
    public Image arrowImage;
    public Sprite upSprite;
    public Sprite downSprite;
    public Sprite leftSprite;
    public Sprite rightSprite;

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
using TMPro;
using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public class QTEPromptIconUI : MonoBehaviour
{
    [Header("Tampilan")]
    [SerializeField] private Image iconImage;
    [SerializeField] private TMP_Text keyText;
    [SerializeField] private Image stateFrame;

    [Header("Warna Status")]
    [SerializeField] private Color waitingColor = Color.white;
    [SerializeField] private Color currentColor =
        new Color(1f, 0.82f, 0.25f, 1f);
    [SerializeField] private Color completedColor =
        new Color(0.35f, 1f, 0.4f, 1f);
    [SerializeField] private Color wrongColor =
        new Color(1f, 0.3f, 0.3f, 1f);

    public void Setup(Sprite icon, string letter)
    {
        if (iconImage != null)
        {
            iconImage.sprite = icon;
            iconImage.enabled = icon != null;
        }

        if (keyText != null)
        {
            keyText.text = letter;
            keyText.gameObject.SetActive(!string.IsNullOrEmpty(letter));
            // Dengan ikon, huruf tombol tetap terlihat sebagai lencana di sudut kanan bawah.
            if (icon != null)
            {
                RectTransform rect = keyText.rectTransform;
                rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(1f, 0f);
                rect.anchoredPosition = new Vector2(10f, -10f);
                rect.sizeDelta = new Vector2(36f, 36f);
                keyText.fontSize = 28f;
                keyText.fontStyle = FontStyles.Bold;
                keyText.alignment = TextAlignmentOptions.Center;
                keyText.color = new Color(1f, 0.85f, 0.4f);
                KeyBadge.Ensure(keyText);
            }
        }

        SetWaiting();
    }

    public void SetWaiting()
    {
        SetFrameColor(waitingColor);
        transform.localScale = Vector3.one;
    }

    public void SetCurrent()
    {
        SetFrameColor(currentColor);
        transform.localScale = Vector3.one * 1.1f;
    }

    public void SetCompleted()
    {
        SetFrameColor(completedColor);
        transform.localScale = Vector3.one;
    }

    public void SetWrong()
    {
        SetFrameColor(wrongColor);
        transform.localScale = Vector3.one * 1.1f;
    }

    private void SetFrameColor(Color color)
    {
        if (stateFrame != null)
        {
            stateFrame.color = color;
        }
    }
}

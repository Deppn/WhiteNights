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
            keyText.gameObject.SetActive(icon == null);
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

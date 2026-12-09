using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>Bunyi sorot dan klik untuk tombol UI (dipasang otomatis oleh AudioDirector).</summary>
[DisallowMultipleComponent]
public sealed class UiButtonSound : MonoBehaviour, IPointerEnterHandler, IPointerClickHandler, ISubmitHandler
{
    private Button button;

    private bool Usable
    {
        get
        {
            if (button == null) button = GetComponent<Button>();
            return button != null && button.IsInteractable();
        }
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        if (Usable) AudioDirector.PlayUi("ui_hover");
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (Usable && eventData.button == PointerEventData.InputButton.Left) AudioDirector.PlayUi("ui_click");
    }

    public void OnSubmit(BaseEventData eventData)
    {
        if (Usable) AudioDirector.PlayUi("ui_click");
    }
}

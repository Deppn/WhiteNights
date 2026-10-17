using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Penanda referensi di prefab CanvasLockPick, supaya LockPickingMinigame
/// di scene bisa disambungkan ke panel tanpa mencari nama objek satu per satu.
/// </summary>
public sealed class LockPickCanvasRefs : MonoBehaviour
{
    public CanvasGroup group;
    public RectTransform wheel;
    public RectTransform needle;
    public Image pin;
    public TMP_Text countdown;
    public TMP_Text time;
    public TMP_Text score;
    public TMP_Text feedback;
    public Button pickButton;
}

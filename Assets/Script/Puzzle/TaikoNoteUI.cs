using TMPro;
using UnityEngine;
using UnityEngine.UI;

public enum TaikoNoteType
{
    Don,
    Ka
}

[DisallowMultipleComponent]
public class TaikoNoteUI : MonoBehaviour
{
    [Header("Komponen")]
    [SerializeField] private RectTransform noteRect;
    [SerializeField] private Image noteImage;
    [SerializeField] private TMP_Text fallbackText;

    [Header("Warna Note")]
    [SerializeField] private Color donColor =
        new Color(0.92f, 0.20f, 0.17f, 1f);

    [SerializeField] private Color kaColor =
        new Color(0.16f, 0.55f, 0.95f, 1f);

    [Tooltip(
        "Jika aktif, warna Don/Ka tetap diterapkan meskipun " +
        "Don Sprite atau Ka Sprite sudah diisi."
    )]
    [SerializeField]
    private bool tintCustomSprite = true;

    private TaikoRhythmMinigame manager;
    private Sprite originalSprite;
    private float spawnX;
    private float hitX;
    private float approachTime;
    private bool originalSpriteCaptured;

    public TaikoNoteType NoteType { get; private set; }
    public float HitTime { get; private set; }
    public bool IsJudged { get; private set; }

    private void Awake()
    {
        ResolveReferences();
        CaptureOriginalSprite();
    }

    public void Initialize(
        TaikoRhythmMinigame owner,
        TaikoNoteType type,
        float noteHitTime,
        float noteSpawnX,
        float noteHitX,
        float noteApproachTime,
        Sprite customSprite
    )
    {
        manager = owner;
        NoteType = type;
        HitTime = noteHitTime;
        spawnX = noteSpawnX;
        hitX = noteHitX;
        approachTime = Mathf.Max(0.1f, noteApproachTime);
        IsJudged = false;

        ResolveReferences();
        CaptureOriginalSprite();

        if (noteRect != null)
        {
            Vector2 position = noteRect.anchoredPosition;
            position.x = spawnX;
            position.y = 0f;
            noteRect.anchoredPosition = position;
        }

        if (noteImage != null)
        {
            noteImage.sprite =
                customSprite != null
                    ? customSprite
                    : originalSprite;

            Color noteColor =
                type == TaikoNoteType.Don
                    ? donColor
                    : kaColor;

            noteImage.color =
                customSprite == null || tintCustomSprite
                    ? noteColor
                    : Color.white;
        }

        if (fallbackText != null)
        {
            fallbackText.text =
                type == TaikoNoteType.Don
                    ? "DON"
                    : "KA";

            fallbackText.gameObject.SetActive(
                customSprite == null
            );
        }
    }

    private void ResolveReferences()
    {
        if (noteRect == null)
        {
            noteRect = transform as RectTransform;
        }

        if (noteImage == null)
        {
            noteImage = GetComponent<Image>();
        }

        if (noteImage == null)
        {
            noteImage = GetComponentInChildren<Image>(true);
        }

        if (fallbackText == null)
        {
            fallbackText = GetComponentInChildren<TMP_Text>(true);
        }
    }

    private void CaptureOriginalSprite()
    {
        if (originalSpriteCaptured || noteImage == null)
        {
            return;
        }

        originalSprite = noteImage.sprite;
        originalSpriteCaptured = true;
    }

    private void Update()
    {
        if (
            IsJudged ||
            manager == null ||
            !manager.IsSongRunning
        )
        {
            return;
        }

        float timeUntilHit = HitTime - manager.CurrentSongTime;
        float progress = 1f - timeUntilHit / approachTime;

        if (noteRect != null)
        {
            Vector2 position = noteRect.anchoredPosition;
            position.x = Mathf.LerpUnclamped(
                spawnX,
                hitX,
                progress
            );

            noteRect.anchoredPosition = position;
        }

        if (
            manager.CurrentSongTime >
            HitTime + manager.MissWindow
        )
        {
            manager.RegisterMiss(this);
        }
    }

    public void MarkJudged()
    {
        IsJudged = true;
    }
}

using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Intent di atas setiap musuh (proposal subbab 3.1.2.2.2): aksi berikutnya
// sebagai chip kecil (Attack, Heavy, 2 Hits, All, Charging; "QTE" bila
// serangan itu bisa ditahan dengan QTE bertahan). Gossip Notebook
// menampilkan dua intent berikutnya. Dibuat saat runtime oleh
// BattleUIController; posisinya mengikuti sprite musuh tiap frame.
[DisallowMultipleComponent]
public sealed class EnemyIntentUI : MonoBehaviour
{
    [SerializeField] private float ChipHeight = 38f;
    [SerializeField] private float TopMargin = 270f;
    [SerializeField] private float SideMargin = 90f;

    private sealed class Chip
    {
        public RectTransform root;
        public TMP_Text text;
    }

    private BattleUIController controller;
    private RectTransform canvasRect;
    private TMP_FontAsset font;
    private Sprite chipSprite;
    private readonly List<Chip> chips = new List<Chip>();

    // Hanya untuk render pratinjau di editor (BattleManager tidak berjalan).
    [System.NonSerialized] public List<EnemyBattle> previewEnemies;
    [System.NonSerialized] public bool previewReveal;
    [System.NonSerialized] public Camera previewCamera;

    public void Init(BattleUIController owner)
    {
        controller = owner;
        canvasRect = controller.transform as RectTransform;
        font = controller.turnLabelText != null ? controller.turnLabelText.font : null;
        chipSprite = BattleLanternUI.FindSprite(controller.transform, "ui_slot", "ui_chip_fill");
    }

    private Chip MakeChip(int index)
    {
        var go = new GameObject("EnemyIntent" + index, typeof(RectTransform), typeof(Image));
        var rect = (RectTransform)go.transform;
        rect.SetParent(controller.transform, false);
        rect.SetSiblingIndex(0);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.pivot = new Vector2(0.5f, 0f);

        Image background = go.GetComponent<Image>();
        background.sprite = chipSprite;
        background.type = chipSprite != null && chipSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        background.color = chipSprite != null ? Color.white : new Color(0.1f, 0.1f, 0.15f, 0.92f);
        background.raycastTarget = false;
        if (MedievalUITheme.Current != null) background.pixelsPerUnitMultiplier = 0.5f;

        TMP_Text text = BattleLanternUI.MakeText("Text", rect, font, string.Empty, 20, FontStyles.Bold, Color.white);
        text.alignment = TextAlignmentOptions.Center;
        text.textWrappingMode = TextWrappingModes.NoWrap;
        var textRect = text.rectTransform;
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(14f, 2f);
        textRect.offsetMax = new Vector2(-14f, -2f);

        return new Chip { root = rect, text = text };
    }

    private void LateUpdate() => Refresh();

    public void Refresh()
    {
        BattleManager manager = BattleManager.instance;
        IReadOnlyList<EnemyBattle> enemies = previewEnemies != null ? previewEnemies
            : manager != null ? manager.enemies : null;
        bool battleOver = previewEnemies == null && (manager == null || manager.IsBattleEnded);
        bool reveal = previewEnemies != null ? previewReveal : manager != null && manager.Lantern != null && manager.Lantern.RevealIntents;
        Camera view = previewCamera != null ? previewCamera : BattleView.Camera;
        int count = enemies != null ? enemies.Count : 0;

        while (chips.Count < count)
        {
            chips.Add(MakeChip(chips.Count));
        }

        for (int i = 0; i < chips.Count; i++)
        {
            EnemyBattle enemy = i < count ? enemies[i] : null;
            EnemyAction next = enemy != null ? enemy.NextAction() : default;
            bool show = !battleOver && enemy != null && !enemy.IsDead && !enemy.hideIntent && next.IsVisible && view != null;

            if (show && !Place(chips[i], enemy, view))
            {
                show = false;
            }

            chips[i].root.gameObject.SetActive(show);
            if (!show) continue;

            string label = Colored(next);
            if (reveal || enemy.IntentsRevealed)
            {
                label += "  <color=#B5AC98>›</color>  <size=85%>" + Colored(enemy.NextAction(1)) + "</size>";
            }

            Chip chip = chips[i];
            if (chip.text.text != label)
            {
                chip.text.text = label;
                chip.root.sizeDelta = new Vector2(chip.text.GetPreferredValues(label).x + 30f, ChipHeight);
            }
        }
    }

    private static string Colored(EnemyAction action) =>
        "<color=#" + ColorUtility.ToHtmlStringRGB(action.Color) + ">" + action.Label + "</color>";

    // Di atas sprite musuh, dijaga tetap di dalam layar dan di bawah bar urutan giliran.
    private bool Place(Chip chip, EnemyBattle enemy, Camera view)
    {
        // Titik "atas" yang sama dengan kursor sasaran (sprite Octopath punya
        // banyak ruang kosong di atas badannya, jadi bukan batas sprite).
        Vector3 top = BattleHitReaction.For(enemy).TopPoint();

        Vector3 viewport = view.WorldToViewportPoint(top);
        if (viewport.z <= 0f)
        {
            return false;
        }

        Vector2 size = canvasRect.rect.size;
        float x = (viewport.x - 0.5f) * size.x;
        float y = (viewport.y - 0.5f) * size.y + 24f;
        x = Mathf.Clamp(x, -size.x / 2f + SideMargin, size.x / 2f - SideMargin);
        y = Mathf.Clamp(y, -size.y / 2f + 160f, size.y / 2f - TopMargin);
        chip.root.anchoredPosition = new Vector2(x, y);
        return true;
    }
}

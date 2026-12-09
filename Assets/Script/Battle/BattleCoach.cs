using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Petunjuk langsung di battle: gelembung dengan panah di samping tombol yang
/// harus ditekan ("Click Attack, then click an enemy"), satu per satu sampai
/// pemain mencoba Attack, Install, Brighten, Skill, dan End Turn sekali.
/// Tersimpan per New Game (QuestManager.Generation).
/// </summary>
public sealed class BattleCoach : MonoBehaviour
{
    private sealed class Step
    {
        public string id;
        public string buttonName;
        public string text;
    }

    private static readonly Step[] Steps =
    {
        new Step { id = "attack", buttonName = "AttackButton", text = "Click <b>Attack</b>, then click an enemy to hit it." },
        new Step { id = "install", buttonName = "InstallButton", text = "Click <b>Install</b> to put a charm into a lantern frame." },
        new Step { id = "brighten", buttonName = "BrightenButton", text = "Click <b>Brighten</b>: spend Glow to light a frame and fire its charms." },
        new Step { id = "skill", buttonName = "SkillButton", text = "<b>Skill</b>: stronger moves that cost Glow." },
        new Step { id = "endturn", buttonName = "EndTurnButton", text = "<b>End Turn</b> when you are done or out of Glow." }
    };

    private BattleUIController controller;
    private readonly System.Collections.Generic.Dictionary<string, Button> buttons = new System.Collections.Generic.Dictionary<string, Button>();
    private Button pulsing;
    private RectTransform bubble;
    private TMP_Text label;
    private Canvas canvas;

    private static string Key(string id) => "BattleCoach_" + QuestManager.Generation + "_" + id;

    public void Init(BattleUIController owner)
    {
        controller = owner;
        canvas = owner.GetComponentInParent<Canvas>();
        foreach (Step step in Steps)
        {
            Button button = Find(step.buttonName);
            if (button == null) continue;
            buttons[step.id] = button;
            string id = step.id;
            button.onClick.AddListener(() => { PlayerPrefs.SetInt(Key(id), 1); PlayerPrefs.Save(); });
        }

        Build();
    }

    private Button Find(string name)
    {
        if (controller.commandPanel == null) return null;
        foreach (Button button in controller.commandPanel.GetComponentsInChildren<Button>(true))
            if (button.name == name) return button;
        return null;
    }

    private void Build()
    {
        var go = new GameObject("CoachBubble", typeof(RectTransform), typeof(Image));
        bubble = (RectTransform)go.transform;
        bubble.SetParent(controller.transform, false);
        bubble.anchorMin = bubble.anchorMax = new Vector2(0.5f, 0.5f);
        bubble.pivot = new Vector2(0f, 0.5f);
        bubble.sizeDelta = new Vector2(340f, 74f);
        Image back = go.GetComponent<Image>();
        Sprite tooltip = MedievalUITheme.Resolve("ui_tooltip");
        if (tooltip != null) MedievalUITheme.SetImage(back, tooltip);
        else back.color = new Color(0.1f, 0.08f, 0.06f, 0.95f);
        back.raycastTarget = false;

        var arrow = new GameObject("Arrow", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        arrow.rectTransform.SetParent(bubble, false);
        arrow.sprite = MedievalUITheme.Resolve("icon_left");
        arrow.preserveAspect = true;
        arrow.raycastTarget = false;
        arrow.rectTransform.anchorMin = arrow.rectTransform.anchorMax = new Vector2(0f, 0.5f);
        arrow.rectTransform.pivot = new Vector2(1f, 0.5f);
        arrow.rectTransform.anchoredPosition = new Vector2(4f, 0f);
        arrow.rectTransform.sizeDelta = new Vector2(30f, 30f);

        label = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.rectTransform.SetParent(bubble, false);
        label.rectTransform.anchorMin = Vector2.zero;
        label.rectTransform.anchorMax = Vector2.one;
        label.rectTransform.offsetMin = new Vector2(18f, 8f);
        label.rectTransform.offsetMax = new Vector2(-14f, -8f);
        label.fontSize = 20f;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14f;
        label.fontSizeMax = 20f;
        label.color = MedievalUITheme.Parchment;
        label.alignment = TextAlignmentOptions.MidlineLeft;
        label.raycastTarget = false;
        MedievalUITheme.StyleText(label);
        bubble.gameObject.SetActive(false);
    }

    private void LateUpdate()
    {
        string text = null;
        Button target = controller.IsChoosingCommand && !BattleTutorial.IsShowing ? NextTarget(out text) : null;
        bubble.gameObject.SetActive(target != null);
        if (pulsing != null && pulsing != target) pulsing.transform.localScale = Vector3.one;
        pulsing = target;
        if (target == null) return;

        label.text = text;
        // Gelembung di kanan tombol, panah menunjuk tombol; tombolnya berdenyut pelan.
        var rect = (RectTransform)target.transform;
        Vector3 right = rect.TransformPoint(new Vector3(rect.rect.xMax, rect.rect.center.y, 0f));
        Camera uiCamera = canvas != null && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, right);
        var parent = (RectTransform)bubble.parent;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, screen, uiCamera, out Vector2 local))
            bubble.anchoredPosition = local - parent.rect.center + new Vector2(34f, 0f);
        bubble.SetAsLastSibling();
        target.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(Time.unscaledTime * 6f));
    }

    private Button NextTarget(out string text)
    {
        text = null;
        foreach (Step step in Steps)
        {
            if (PlayerPrefs.GetInt(Key(step.id), 0) == 1) continue;
            if (!buttons.TryGetValue(step.id, out Button button) || !button.gameObject.activeInHierarchy || !button.interactable) continue;
            text = step.text;
            return button;
        }

        return null;
    }
}

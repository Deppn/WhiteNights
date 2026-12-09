using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tutorial battle bertahap (kartu bergambar ikon):
/// - battle pertama: urutan giliran, Glow, perintah, End Turn, intent musuh,
///   QTE bertahan, HP yang terbawa;
/// - giliran pertama Ivo: Lanternworks (Install dan Brighten);
/// - pertama kali lentera punya token: Spark, Flame, Blaze dan jenis kekuatan charm;
/// - pertama kali musuh mengisi tenaga (Charging) dan pertama kali Fury.
/// Tiap kartu hanya muncul sekali per New Game; semua bisa dibaca lagi lewat
/// tombol Guide di kiri atas layar battle. Dibuat oleh BattleLanternUI.
/// </summary>
public sealed class BattleTutorial : MonoBehaviour
{
    private const string KeyPrefix = "BattleTutorial_";

    private sealed class Page
    {
        public string id;
        public string icon;
        public string title;
        public string body;
    }

    private static readonly Page[] Intro =
    {
        new Page
        {
            id = "turns", icon = "icon_speed", title = "Turn Order",
            body = "Everyone acts by speed. The bar at the top shows who moves this round and next round, and " +
                   "the gold chip is acting now.\n\nOn your turn you can act again and again while you have Glow, then press <color=#ECD296>End Turn</color>."
        },
        new Page
        {
            id = "glow2", icon = "icon_brighten", title = "Glow",
            body = "Glow is the energy <color=#ECD296>the whole party shares</color>. The meter (bottom right) shows it in flames. One flame holds 2 Glow and a half flame is 1 Glow.\n" +
                   "· <color=#ECD296>+4 Glow</color> at the start of every round (only +2 while Ivo is down). \"Next round\" on the meter shows it.\n" +
                   "· Unused Glow carries over, up to the meter's limit (12 at first).\n" +
                   "· After a battle, up to <color=#ECD296>4 Glow</color> stays as Afterglow for the next fight.\n\n" +
                   "Costs: Attack 1 · Defend 1 · Brighten 2 · Install 1 to 4 · Skills 2 to 10. Stronger skills also rest a few rounds (<color=#ECD296>CD</color>).\n" +
                   "Everyone spends from the same meter: press <color=#ECD296>End Turn</color> to save Glow for allies who act after you."
        },
        new Page
        {
            id = "intents", icon = "icon_attack", title = "Enemy Intents",
            body = "The icon above each enemy shows its next move. <color=#E0A08A>Charging</color> means a heavy blow is coming next turn.\n\n" +
                   "Defend cuts damage by 30%. When a marked attack lands, a prompt appears: hit it in time to halve the damage."
        },
        new Page
        {
            id = "hp", icon = "icon_heal", title = "Wounds Carry Over",
            body = "HP is not restored after a battle. A full Rest is only at Ivo's bed at home.\n\n" +
                   "Battles that drag on make enemies <color=#E0A08A>furious</color> from round 5. Ordinary enemies can be escaped with <color=#ECD296>Flee</color> (top left)."
        }
    };

    // Giliran pertama Ivo: dua halaman Lanternworks.
    private static readonly Page[] Lantern =
    {
        new Page
        {
            id = "lantern_install", icon = "icon_install", title = "Lanternworks: Install",
            body = "Only Ivo carries the lantern. It has <color=#ECD296>frames</color> (Base, Lens, Shield, Reflector), each with slots from top to bottom. " +
                   "Lantern Parts found in the Vault open more frames.\n\n" +
                   "<color=#ECD296>Install</color> puts a charm from tonight's satchel into the next free slot of its frame. It costs the charm's price (1 to 4 Glow) " +
                   "and stays installed for <color=#ECD296>every battle tonight</color>. A full frame can swap out a cheaper charm, and its tokens stay in the slot."
        },
        new Page
        {
            id = "lantern_brighten", icon = "icon_brighten", title = "Lanternworks: Brighten",
            body = "<color=#ECD296>Brighten</color> (2 Glow) lights one frame from the top slot down. At every slot that holds a charm:\n" +
                   "1. a <color=#ECD296>Pulse</color> charm there fires (gold name on the board),\n" +
                   "2. then the bonus printed on the slot: <color=#ECD296>+1 Glow</color>, <color=#F6E7A8>Spark</color> or <color=#F2A65A>Ignite all</color>.\n\n" +
                   "The first Brighten of each frame in a battle also gives its <color=#F2A65A>Flare</color> (Base +2 Glow, Lens enemy DEF -10%, " +
                   "Shield heals 10%, Reflector refunds half a skill's cost). Each frame can be lit once per round."
        }
    };

    // Pertama kali lentera punya token.
    private static readonly Page[] Tokens =
    {
        new Page
        {
            id = "lantern_tokens", icon = "token_flame", title = "Spark, Flame, Blaze",
            body = "Charms collect tokens that stay with them all night:\n" +
                   "· <color=#F6E7A8>Spark</color> (small pale flame): a small ember on a charm. A charm holds 1.\n" +
                   "· <color=#F2A65A>Ignite</color> turns every Spark in that frame into a <color=#F2A65A>Flame</color> (orange flame).\n" +
                   "· <color=#E8746C>Blaze</color> (big red fire): 3 Flames on one charm. Each Blaze gives <color=#ECD296>+1 Glow every round</color> for the rest of the night.\n\n" +
                   "So: Brighten frames to earn Sparks, Ignite them into Flames, and build Blazes for more Glow each round. " +
                   "Some charms also grow stronger with every Flame they hold."
        },
        new Page
        {
            id = "lantern_powers", icon = "wn_icon_lantern", title = "Charm Powers",
            body = "Each charm says when it works:\n" +
                   "· <color=#ECD296>Kindle</color>: when a battle starts and when it is installed.\n" +
                   "· <color=#ECD296>Pulse</color>: when its frame is Brightened.\n" +
                   "· <color=#ECD296>Echo</color>: reacts on its own, at most once per round.\n" +
                   "· <color=#ECD296>Steady</color>: always on while installed.\n" +
                   "· <color=#ECD296>Vigil</color>: after every battle you win.\n\n" +
                   "Hover a charm in Install to read its effect and cost."
        }
    };

    private static readonly Page Charge = new Page
    {
        id = "charge", icon = "icon_defend", title = "Brace Yourself",
        body = "An enemy is <color=#E0A08A>Charging</color>. Its next action is a heavy hit.\n\nDefend with the likely target, or finish the enemy before it acts."
    };

    private static IEnumerable<Page> AllPages()
    {
        foreach (Page page in Intro) yield return page;
        foreach (Page page in Lantern) yield return page;
        foreach (Page page in Tokens) yield return page;
        yield return Charge;
    }

    private GameObject root;
    private Image icon;
    private TMP_Text title;
    private TMP_Text body;
    private TMP_Text pageLabel;
    private Button backButton;
    private TMP_Text nextLabel;
    private readonly List<Page> queue = new List<Page>();
    private int index;

    public static bool IsShowing { get; private set; }

    private static string Key(string id) => KeyPrefix + QuestManager.Generation + "_" + id;

    private static bool Seen(string id) => PlayerPrefs.GetInt(Key(id), 0) == 1;

    private void Start()
    {
        if (Application.isPlaying) Build();
    }

    private void OnDestroy()
    {
        if (IsShowing) IsShowing = false;
    }

    private void Update()
    {
        BattleManager manager = BattleManager.instance;
        if (root == null || IsShowing || manager == null || !manager.IsWaitingForPlayerInput) return;

        var pages = new List<Page>();
        foreach (Page page in Intro)
        {
            if (!Seen(page.id)) pages.Add(page);
        }

        bool ivoTurn = manager.CurrentActor != null && manager.CurrentActor.role == PartyRole.MC;
        if (ivoTurn)
            foreach (Page page in Lantern)
                if (!Seen(page.id)) pages.Add(page);

        BattleLantern lantern = manager.Lantern;
        if (ivoTurn && lantern != null && lantern.SparkCount + lantern.FlameCount + lantern.BlazeCount > 0)
            foreach (Page page in Tokens)
                if (!Seen(page.id)) pages.Add(page);

        if (!Seen(Charge.id))
        {
            foreach (EnemyBattle enemy in manager.enemies)
            {
                if (enemy != null && !enemy.IsDead && enemy.NextAction().Kind == IntentKind.Charging)
                {
                    pages.Add(Charge);
                    break;
                }
            }
        }

        if (pages.Count > 0) Show(pages);
    }

    /// <summary>Buka seluruh panduan (tombol Guide).</summary>
    public void ShowAll()
    {
        if (root == null) Build();
        Show(new List<Page>(AllPages()));
    }

    /// <summary>Buka panduan mulai halaman tertentu (tombol "?" di meter Glow).</summary>
    public void ShowFrom(string id)
    {
        if (root == null) Build();
        var pages = new List<Page>(AllPages());
        Show(pages);
        index = Mathf.Max(0, pages.FindIndex(page => page.id == id));
        Refresh();
    }

    private void Show(List<Page> pages)
    {
        queue.Clear();
        queue.AddRange(pages);
        index = 0;
        IsShowing = true;
        root.SetActive(true);
        AudioDirector.PlayUi("tutorial");
        Refresh();
    }

    private void Refresh()
    {
        Page page = queue[index];
        PlayerPrefs.SetInt(Key(page.id), 1);
        PlayerPrefs.Save();

        Sprite sprite = MedievalUITheme.Resolve(page.icon);
        icon.sprite = sprite;
        icon.enabled = sprite != null;
        title.text = page.title;
        body.text = page.body;
        pageLabel.text = queue.Count > 1 ? $"{index + 1} / {queue.Count}" : string.Empty;
        backButton.gameObject.SetActive(index > 0);
        nextLabel.text = index < queue.Count - 1 ? "Next" : "Got it";
    }

    private void Next()
    {
        if (index < queue.Count - 1)
        {
            index++;
            AudioDirector.PlayUi("journal_tab");
            Refresh();
            return;
        }

        IsShowing = false;
        root.SetActive(false);
    }

    private void Back()
    {
        if (index == 0) return;
        index--;
        Refresh();
    }

    // -------------------
    // Pembuatan UI
    // -------------------
    private void Build()
    {
        if (root != null) return;

        var canvasObject = new GameObject("BattleTutorialCanvas", typeof(RectTransform));
        canvasObject.transform.SetParent(transform, false);
        var canvas = canvasObject.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 400;
        var scaler = canvasObject.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasObject.AddComponent<GraphicRaycaster>();
        root = canvasObject;

        Image backdrop = NewImage("Backdrop", canvasObject.transform, null);
        Stretch(backdrop.rectTransform);
        backdrop.color = new Color(0.02f, 0.02f, 0.05f, 0.72f);

        // Sprite panel tembus pandang: tanpa dasar buram, tombol perintah battle di
        // belakangnya (Attack, Skill, Defend) terlihat menimpa teks panduan.
        Image cardBase = NewImage("TutorialWindowBase", canvasObject.transform, null);
        cardBase.rectTransform.anchorMin = cardBase.rectTransform.anchorMax = cardBase.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        cardBase.rectTransform.sizeDelta = new Vector2(1040f - 28f, 620f - 28f);
        cardBase.rectTransform.anchoredPosition = new Vector2(0f, 40f);
        cardBase.color = new Color(0.075f, 0.06f, 0.05f, 0.97f);
        cardBase.raycastTarget = true;

        Image card = NewImage("TutorialWindow", canvasObject.transform, MedievalUITheme.Resolve("ui_panel"));
        card.rectTransform.anchorMin = card.rectTransform.anchorMax = card.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        card.rectTransform.sizeDelta = new Vector2(1040f, 620f);
        card.rectTransform.anchoredPosition = new Vector2(0f, 40f);

        Image slot = NewImage("IconSlot", card.transform, MedievalUITheme.Resolve("ui_slot"));
        Place(slot.rectTransform, new Vector2(48f, -56f), new Vector2(140f, 140f));
        icon = NewImage("Icon", slot.transform, null);
        icon.preserveAspect = true;
        Stretch(icon.rectTransform);
        icon.rectTransform.offsetMin = new Vector2(22f, 22f);
        icon.rectTransform.offsetMax = new Vector2(-22f, -22f);

        TMP_Text tag = NewText("Tag", card.transform, "BATTLE GUIDE", 20, new Color32(236, 210, 150, 255), TextAlignmentOptions.Left);
        Place(tag.rectTransform, new Vector2(230f, -50f), new Vector2(600f, 30f));
        title = NewText("TutorialTitle", card.transform, string.Empty, 44, MedievalUITheme.Parchment, TextAlignmentOptions.Left);
        Place(title.rectTransform, new Vector2(230f, -82f), new Vector2(760f, 60f));
        Image divider = NewImage("Divider", card.transform, MedievalUITheme.Resolve("ui_divider"));
        divider.type = Image.Type.Sliced;
        Place(divider.rectTransform, new Vector2(230f, -150f), new Vector2(760f, 12f));
        body = NewText("Body", card.transform, string.Empty, 26, MedievalUITheme.Parchment, TextAlignmentOptions.TopLeft);
        body.lineSpacing = 5f;
        body.enableAutoSizing = true;
        body.fontSizeMin = 20f;
        body.fontSizeMax = 26f;
        body.overflowMode = TextOverflowModes.Truncate;
        Place(body.rectTransform, new Vector2(230f, -176f), new Vector2(770f, 320f));

        pageLabel = NewText("Page", card.transform, string.Empty, 22, new Color32(181, 172, 152, 255), TextAlignmentOptions.Left);
        Place(pageLabel.rectTransform, new Vector2(48f, -546f), new Vector2(200f, 40f));
        backButton = NewButton(card.transform, "Back", new Vector2(560f, -532f), new Vector2(200f, 60f), Back, out _);
        NewButton(card.transform, "Next", new Vector2(790f, -532f), new Vector2(200f, 60f), Next, out nextLabel);

        root.SetActive(false);
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var image = go.AddComponent<Image>();
        if (sprite != null)
        {
            MedievalUITheme.SetImage(image, sprite);
            image.type = sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
        }

        return image;
    }

    private static TMP_Text NewText(string name, Transform parent, string value, float size, Color color, TextAlignmentOptions alignment)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var text = go.AddComponent<TextMeshProUGUI>();
        text.text = value;
        text.fontSize = size;
        text.color = color;
        text.alignment = alignment;
        text.raycastTarget = false;
        text.textWrappingMode = TextWrappingModes.Normal;
        MedievalUITheme.StyleText(text);
        return text;
    }

    private static Button NewButton(Transform parent, string label, Vector2 topLeft, Vector2 size, Action onClick, out TMP_Text text)
    {
        Image image = NewImage("Button_" + label, parent, MedievalUITheme.Resolve("ui_button"));
        Place(image.rectTransform, topLeft, size);
        var button = image.gameObject.AddComponent<Button>();
        button.targetGraphic = image;
        button.onClick.AddListener(() => onClick());
        text = NewText("Label", image.transform, label, 26, MedievalUITheme.Parchment, TextAlignmentOptions.Center);
        Stretch(text.rectTransform);
        MedievalUITheme.StyleButton(button);
        return button;
    }

    private static void Place(RectTransform rect, Vector2 topLeft, Vector2 size)
    {
        rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = topLeft;
        rect.sizeDelta = size;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}

using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Tombol "About" di main menu (sebelum Exit) dan jendelanya: logo FTI UNTAR dan
/// Game Development, judul, pengembang, dan dosen pembimbing. Tombol dan jendelanya
/// adalah objek biasa di Canvas scene Mainmenu: dibuat sekali saat scene dibuka di
/// editor (lalu simpan scene), sesudah itu bebas diedit langsung di Hierarchy/Inspector.
/// </summary>
[ExecuteAlways]
public sealed class AboutMenu : MonoBehaviour
{
    [Header("Objek di Canvas")]
    [SerializeField] private Button menuButton;
    [SerializeField] private GameObject panel;
    [SerializeField] private Button backButton;

    private Transform mainButtons;

#if UNITY_EDITOR
    private void OnEnable()
    {
        if (Application.isPlaying || panel != null) return;
        MainMenuController owner = GetComponent<MainMenuController>();
        if (owner == null || owner.ContinueButton == null) return;

        Create(owner);
        UnityEditor.EditorUtility.SetDirty(this);
        if (gameObject.scene.IsValid()) UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
    }
#endif

    public void Init(MainMenuController owner)
    {
        if (panel == null)
        {
            if (owner.ContinueButton == null) return;
            Create(owner);
        }

        mainButtons = menuButton != null ? menuButton.transform.parent : null;
        if (menuButton != null) menuButton.onClick.AddListener(Open);
        if (backButton != null) backButton.onClick.AddListener(Close);
        panel.SetActive(false);
    }

    // Membuat tombol menu dan jendela About di Canvas (sekali), tepat sebelum Exit.
    private void Create(MainMenuController owner)
    {
        Button template = owner.ContinueButton;
        int index = owner.ExitButton != null ? owner.ExitButton.transform.GetSiblingIndex() : template.transform.parent.childCount;
        menuButton = DaySelectMenu.AddMainButton(template, "About", index, owner.MenuFrame, owner.BelowMenu, null);
        Build(template.transform.parent.parent);
    }

    private void Build(Transform canvas)
    {
        panel = new GameObject("AboutPanel", typeof(RectTransform), typeof(Image));
        var root = (RectTransform)panel.transform;
        root.SetParent(canvas, false);
        DaySelectMenu.Stretch(root);
        panel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.72f);

        Image window = DaySelectMenu.NewImage("AboutWindow", root, MedievalUITheme.Resolve("ui_panel"));
        // Di bawah judul game, sama seperti jendela Select Day.
        DaySelectMenu.Place(window.rectTransform, new Vector2(0f, -80f), new Vector2(1000f, 560f));
        Transform w = window.transform;

        DaySelectMenu.Text(w, "AboutTitle", "About", 46f, new Vector2(0f, 222f), new Vector2(900f, 64f), MedievalUITheme.Gold);

        // Teks dan logo diatur di aset Resources/GameInfo (Inspector).
        GameInfo info = GameInfo.Current;
        Logo(w, "FtiUntarLogo", info.FacultyLogo, new Vector2(-330f, 95f));
        Logo(w, "GameDevLogo", info.GameDevLogo, new Vector2(-330f, -95f));

        const string gold = "#FFDB71";
        string body =
            $"<size=120%><color={gold}>{info.title}</color></size>\n" +
            $"<i>{info.tagline}</i>\n\n" +
            $"<color={gold}>Developer</color>\n{info.developer}\n\n" +
            $"<color={gold}>Supervisors</color>\n{info.supervisors}\n\n" +
            info.institution;
        TMP_Text text = DaySelectMenu.Text(w, "AboutBody", body, 24f, new Vector2(150f, 6f), new Vector2(580f, 380f), MedievalUITheme.Parchment);
        text.alignment = TextAlignmentOptions.Left;

        backButton = DaySelectMenu.Button(w, "Back", new Vector2(0f, -232f), new Vector2(240f, 64f), null);
        panel.SetActive(false);
    }

    private static void Logo(Transform parent, string name, Texture2D texture, Vector2 position)
    {
        var logo = new GameObject(name, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
        logo.rectTransform.SetParent(parent, false);
        DaySelectMenu.Place(logo.rectTransform, position, new Vector2(170f, 170f));
        logo.texture = texture;
        logo.raycastTarget = false;
        if (logo.texture == null) logo.gameObject.SetActive(false);
    }

    private void Open()
    {
        panel.SetActive(true);
        panel.transform.SetAsLastSibling();
        if (mainButtons != null) mainButtons.gameObject.SetActive(false);
    }

    private void Close()
    {
        panel.SetActive(false);
        if (mainButtons != null) mainButtons.gameObject.SetActive(true);
    }
}

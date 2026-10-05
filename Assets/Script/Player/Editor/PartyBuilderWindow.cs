using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public sealed class PartyBuilderWindow : EditorWindow
{
    private GameObject wren, corin;
    private StoryCutsceneDirector required, afterConfirm;
    private ScenePortal departurePortal;
    private const string Path = "Assets/Resources/Story/TravelParty.prefab";
    [MenuItem("Tools/Party/Party Builder")]
    public static void Open() { GetWindow<PartyBuilderWindow>("Party Builder").Show(); }
    private void OnEnable()
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        var config = prefab != null ? prefab.GetComponent<PartyTravelController>() : null;
        wren = config != null ? config.wrenPrefab : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/Char Prefab/Female.prefab");
        corin = config != null ? config.corinPrefab : AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Character/Char Prefab/Male.prefab");
    }
    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Gunakan prefab Female dan Male yang sudah ada. Party berjalan Ivo > Wren > Corin setelah tombol Let's go dikonfirmasi. Tidak perlu membuat ulang sprite atau Animator. NPC Builder hanya diperlukan untuk dialog/jadwal mereka di kota.", MessageType.Info);
        wren = (GameObject)EditorGUILayout.ObjectField("Wren / Female", wren, typeof(GameObject), false);
        corin = (GameObject)EditorGUILayout.ObjectField("Corin / Male", corin, typeof(GameObject), false);
        using (new EditorGUI.DisabledScope(wren == null || corin == null || EditorApplication.isPlaying))
            if (GUILayout.Button("1. Simpan Sistem Party")) SaveParty();
        if (GUILayout.Button("2. Hubungkan Wren / Corin di Scene")) BindTownActors();
        required = (StoryCutsceneDirector)EditorGUILayout.ObjectField("Syarat cutscene selesai", required, typeof(StoryCutsceneDirector), true);
        afterConfirm = (StoryCutsceneDirector)EditorGUILayout.ObjectField("Cutscene setelah setuju", afterConfirm, typeof(StoryCutsceneDirector), true);
        departurePortal = (ScenePortal)EditorGUILayout.ObjectField("Portal dungeon (opsional)", departurePortal, typeof(ScenePortal), true);
        if (GUILayout.Button("3. Buat Titik Konfirmasi Berangkat")) BuildDeparture();
        EditorGUILayout.HelpBox("Geser titik konfirmasi ke gerobak/gapura. On Confirmed bisa menjalankan cutscene atau ScenePortal.EnterFromEvent. Pada cutscene pulang, centang Return Party To Town When Finished pada director.", MessageType.Info);
    }
    private void SaveParty()
    {
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        if (!AssetDatabase.IsValidFolder("Assets/Resources/Story")) AssetDatabase.CreateFolder("Assets/Resources", "Story");
        var source = AssetDatabase.LoadAssetAtPath<GameObject>(Path);
        var go = source != null ? (GameObject)PrefabUtility.InstantiatePrefab(source) : new GameObject("TravelParty");
        var config = go.GetComponent<PartyTravelController>() ?? go.AddComponent<PartyTravelController>();
        config.wrenPrefab = wren; config.corinPrefab = corin;
        var saved = PrefabUtility.SaveAsPrefabAsset(go, Path); DestroyImmediate(go);
        var existing = Object.FindAnyObjectByType<PartyTravelController>();
        if (existing == null) { var instance = (GameObject)PrefabUtility.InstantiatePrefab(saved); Undo.RegisterCreatedObjectUndo(instance, "Sistem party"); Selection.activeGameObject = instance; }
        else { Undo.RecordObject(existing, "Sistem party"); existing.wrenPrefab = wren; existing.corinPrefab = corin; PrefabUtility.RecordPrefabInstancePropertyModifications(existing); }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); AssetDatabase.SaveAssets();
        Debug.Log("[Party Builder] Party disimpan; tersedia juga saat memulai Play dari scene dungeon.");
    }
    public static void BindTownActors()
    {
        int count = 0;
        foreach (var actor in Object.FindObjectsByType<StoryNPCActor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (actor.GetComponentInParent<PartyTravelController>() != null || actor.gameObject.scene != EditorSceneManager.GetActiveScene()) continue;
            string name = actor.name.ToLowerInvariant(); var npc = actor.GetComponent<TownNPC>();
            bool isWren = (npc != null && npc.npcId == "wren") || name.Contains("wren") || name.Contains("female");
            bool isCorin = (npc != null && npc.npcId == "corin") || name.Contains("corin") || (!name.Contains("female") && name.Contains("male"));
            if (!isWren && !isCorin) continue;
            var link = actor.GetComponent<PartyTownActor>() ?? Undo.AddComponent<PartyTownActor>(actor.gameObject);
            Undo.RecordObject(link, "Hubungkan anggota party"); link.slot = isWren ? StoryCutsceneActorSlot.FemaleFriend : StoryCutsceneActorSlot.MaleFriend;
            var so = new SerializedObject(actor); so.FindProperty("useStoryStageVisibility").boolValue = false; so.FindProperty("defaultVisible").boolValue = true; so.ApplyModifiedProperties();
            EditorUtility.SetDirty(link); PrefabUtility.RecordPrefabInstancePropertyModifications(link); count++;
        }
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene()); Debug.Log("[Party Builder] " + count + " aktor kota dihubungkan.");
    }
    private void BuildDeparture()
    {
        var root = new GameObject("PartyDeparture_Gerobak"); Undo.RegisterCreatedObjectUndo(root, "Konfirmasi berangkat");
        root.transform.position = SceneView.lastActiveSceneView != null ? SceneView.lastActiveSceneView.pivot : Vector3.zero;
        var interaction = root.AddComponent<PartyDepartureInteraction>(); interaction.requiredCutscene = required;
        var canvasGO = new GameObject("DepartureCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGO.transform.SetParent(root.transform, false); var canvas = canvasGO.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 150;
        var scaler = canvasGO.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920,1080);
        var panel = Rect("Confirmation", canvasGO.transform, new Vector2(560,260), Vector2.zero); panel.gameObject.AddComponent<Image>().color = new Color(.08f,.10f,.14f,.98f);
        Label(panel, "Ready to leave?", new Vector2(0,70), new Vector2(520,45), 30);
        Label(panel, "Wren and Corin will come with you.", new Vector2(0,20), new Vector2(520,40), 22);
        var yes = Button(panel, "Let's go", new Vector2(-125,-65)); var no = Button(panel, "Not yet", new Vector2(125,-65));
        interaction.confirmationPanel = panel.gameObject;
        UnityEventTools.AddPersistentListener(yes.onClick, interaction.Confirm); UnityEventTools.AddPersistentListener(no.onClick, interaction.Cancel);
        if (afterConfirm != null) UnityEventTools.AddPersistentListener(interaction.onConfirmed, afterConfirm.PlayCutscene);
        if (departurePortal != null)
        {
            var portalSettings = new SerializedObject(departurePortal); portalSettings.FindProperty("requireTravelParty").boolValue = true; portalSettings.ApplyModifiedProperties();
            if (afterConfirm == null) UnityEventTools.AddPersistentListener(interaction.onConfirmed, departurePortal.EnterFromEvent);
        }
        panel.gameObject.SetActive(false);
        if (Object.FindAnyObjectByType<EventSystem>() == null)
        {
            var events = new GameObject("EventSystem", typeof(EventSystem)); Undo.RegisterCreatedObjectUndo(events, "Event system");
#if ENABLE_INPUT_SYSTEM
            events.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            events.AddComponent<StandaloneInputModule>();
#endif
        }
        Selection.activeGameObject = root; EditorSceneManager.MarkSceneDirty(root.scene);
    }
    private static RectTransform Rect(string name, Transform parent, Vector2 size, Vector2 position)
    {
        var go = new GameObject(name, typeof(RectTransform)); var rect = (RectTransform)go.transform; rect.SetParent(parent,false); rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f,.5f); rect.sizeDelta = size; rect.anchoredPosition = position; return rect;
    }
    private static void Label(Transform parent, string content, Vector2 position, Vector2 size, int fontSize)
    {
        var rect = Rect(content,parent,size,position); var text = rect.gameObject.AddComponent<Text>(); text.text = content; text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize = fontSize; text.color = Color.white; text.alignment = TextAnchor.MiddleCenter; text.raycastTarget = false;
    }
    private static Button Button(Transform parent, string label, Vector2 position)
    {
        var rect = Rect(label,parent,new Vector2(220,55),position); var image = rect.gameObject.AddComponent<Image>(); image.color = new Color(.25f,.32f,.42f);
        var button = rect.gameObject.AddComponent<Button>(); button.targetGraphic = image; Label(rect,label,Vector2.zero,new Vector2(210,50),24); return button;
    }
}

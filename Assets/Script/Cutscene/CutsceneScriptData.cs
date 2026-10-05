using UnityEngine;

/// <summary>
/// Struktur data naskah cutscene yang dibaca jendela Cutscene Builder dari
/// file JSON. Dipakai hanya sebagai sumber data saat membangun scene,
/// bukan saat permainan berjalan.
/// </summary>
[System.Serializable]
public sealed class CutsceneScriptStep
{
    [Tooltip("MC, Female, Male, atau NPC.")]
    public string actor = "MC";

    [Tooltip("NoChange, Show, atau Hide untuk aktor NPC pada awal step.")]
    public StoryActorVisibilityAction visibility = StoryActorVisibilityAction.NoChange;

    public string speaker;

    [TextArea(2, 6)]
    public string dialogue;

    [Tooltip("Nama titik tujuan. Kosong berarti aktor tidak berpindah.")]
    public string point;

    [Tooltip("Up, Down, Left, atau Right.")]
    public string look;

    public bool run;

    [Tooltip("Nama trigger Animator setelah sampai.")]
    public string anim;

    [Tooltip(
        "Nama titik fokus kamera. Tool membuat penanda kosong yang " +
        "tinggal digeser ke objek yang ingin disorot."
    )]
    public string camera;

    [Tooltip("ON: kamera kembali menyorot MC pada step ini.")]
    public bool cameraBack;

    [Tooltip("Sisi kamera: Front, Right, Back, atau Left.")]
    public string side;

    [Tooltip("Jeda setelah kamera berpindah, dalam detik.")]
    public float cameraWait;

    [Tooltip("Catatan SFX yang perlu dipasang pada step ini.")]
    public string sfx;

    [Tooltip("Catatan event yang perlu dipasang pada step ini.")]
    public string evt;

    public float wait = 0.15f;

    [Tooltip("Keterangan step, dipakai sebagai nama step di Inspector.")]
    public string note;
}

[System.Serializable]
public sealed class CutsceneScriptEntry
{
    public string id;
    public string title;
    public string night;
    public string scene;
    public string trigger;
    [TextArea(5, 18)]
    public string triggerNotes;
    public string[] requiredCutsceneIds;

    [Tooltip("-1 berarti cutscene tidak mengubah story stage.")]
    public int storyStageAfter = -1;

    public bool autoPlay = true;

    [TextArea(2, 5)]
    public string summary;

    public CutsceneScriptStep[] steps;
}

[System.Serializable]
public sealed class CutsceneScriptCatalog
{
    public CutsceneScriptEntry[] cutscenes;
}

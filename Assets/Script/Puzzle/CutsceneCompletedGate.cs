using UnityEngine;

/// <summary>
/// Mengunci interaksi (collider pemicu) sampai cutscene tertentu selesai.
/// Dipakai Litani Gerbang Mimpi (Hari 1): kalau dibaca sebelum N1_04_Opening,
/// N1_05_Corin tidak akan pernah diputar dan Hari 1 buntu. Berbeda dengan
/// MinigameUnlockGate (event), syaratnya dicek dari status cutscene yang
/// tersimpan, jadi save lama yang sudah melewati N1_04 tetap terbuka.
/// </summary>
[DisallowMultipleComponent]
public sealed class CutsceneCompletedGate : MonoBehaviour
{
    public string requiredCutsceneId = "N1_04_Opening";
    public Collider interactionTrigger;

    private bool open;
    private float nextCheck;

    private void Awake()
    {
        if (interactionTrigger == null) interactionTrigger = GetComponent<Collider>();
    }

    private void Update()
    {
        if (open || interactionTrigger == null || Time.unscaledTime < nextCheck) return;
        nextCheck = Time.unscaledTime + 0.25f;

        if (StoryCutsceneDirector.HasCompletedId(requiredCutsceneId))
        {
            // Minigame sendiri tetap menolak pemain kalau sudah selesai.
            open = true;
            interactionTrigger.enabled = true;
            return;
        }

        if (interactionTrigger.enabled) interactionTrigger.enabled = false;
    }
}

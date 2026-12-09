using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Api unggun di Forest: simpan game, istirahatkan party, lalu buka
/// inventory untuk mengatur item sebelum masuk dungeon.
/// </summary>
[DisallowMultipleComponent]
public sealed class CampfireRestPoint : ExpeditionInteractable
{
    public string interactionPrompt = "[F] Rest at the campfire";

    [Tooltip(
        "Opsional: Spawn ID (SceneSpawnPoint) dekat api unggun. Continue akan mulai di sana. " +
        "Kosong = posisi MC saat ini yang disimpan."
    )]
    public string saveSpawnId = "";

    [Tooltip("ON: inventory terbuka setelah menyimpan, untuk mengatur item.")]
    public bool openInventory = true;

    public string restMessage = "Game saved. The party rests at the campfire.";

    [Tooltip(
        "Dipanggil saat beristirahat. Api unggun tidak memulihkan HP: HP party " +
        "tersimpan antar battle dan hanya pulih lewat Rest di kasur rumah Ivo " +
        "(SleepInteraction), sesuai proposal."
    )]
    public UnityEvent onRest;

    protected override string CurrentPrompt => interactionPrompt;

    // Bunyi api unggun berulang yang terdengar makin keras saat didekati.
    private void Start()
    {
        AudioClip crackle = AudioDirector.Clip("campfire");
        if (crackle == null || GetComponent<AudioSource>() != null) return;

        AudioSource source = gameObject.AddComponent<AudioSource>();
        source.clip = crackle;
        source.loop = true;
        source.spatialBlend = 1f;
        source.rolloffMode = AudioRolloffMode.Linear;
        source.minDistance = 2f;
        source.maxDistance = 14f;
        source.volume = 0.6f * GameSettings.SfxVolume;
        source.Play();
    }

    protected override void Use()
    {
        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow(
                string.IsNullOrWhiteSpace(saveSpawnId) ? null : saveSpawnId.Trim()
            );
        }

        onRest?.Invoke();
        Notify(restMessage);

        if (!openInventory)
        {
            return;
        }

        if (InventoryUIController.Instance != null)
        {
            InventoryUIController.Instance.SetInventoryOpen(true);
        }
        else if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ToggleInventory();
        }
    }
}

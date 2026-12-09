using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Satu tempat untuk menjawab "apakah pemain sedang sibuk di UI lain?".
/// Dipakai tombol F (InteractionChoice), Tab (tas), simbol musuh, dan tebasan field
/// supaya dua UI tidak terbuka bertumpuk (mis. bicara dengan NPC di tengah minigame)
/// dan musuh tidak menyerang saat menu terbuka.
/// </summary>
public static class GameUiState
{
    private static readonly List<MonoBehaviour> minigames = new List<MonoBehaviour>();
    private static bool minigamesScanned;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetStatics()
    {
        minigames.Clear();
        minigamesScanned = false;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        minigames.Clear();
        minigamesScanned = false;
        // Tas yang terbuka saat pindah scene (mis. diserang musuh) menutupi UI scene
        // berikutnya dan menyimpan PlayerWalk dalam keadaan mati.
        CloseMenus();
    }

    public static bool InventoryOpen =>
        InventoryUIController.Instance != null && InventoryUIController.Instance.IsOpen;

    public static bool PickupPopupOpen =>
        ItemPickupPopup.Instance != null && ItemPickupPopup.Instance.IsOpen;

    /// <summary>Menu/panel yang menghentikan permainan di field.</summary>
    public static bool IsMenuOpen =>
        PauseMenu.IsOpen ||
        QuestJournal.IsOpen ||
        InventoryOpen ||
        PickupPopupOpen ||
        FloorChoiceMenu.IsOpen ||
        LanternSatchelPanel.IsOpen ||
        InteractionChoice.IsOpen;

    public static bool IsDialogueOpen =>
        NPCDialogueInteractable.ActiveConversation != null ||
        TownNPC.ActiveConversation != null ||
        ProgressiveNPCDialogue.ActiveConversation != null ||
        PartyDepartureInteraction.Active != null ||
        // Hanya berlaku di ruang Darius: status yang tertinggal setelah keluar ke menu
        // tidak boleh mengunci F/Tab di scene lain.
        (DariusEncounter.HoldsPlayer && SceneManager.GetActiveScene().name == "Easter");

    public static bool IsTransitioning =>
        BattleState.battleStarting ||
        BattleTransition.IsPlaying ||
        WhiteGlareTravel.IsTraveling ||
        ScenePortal.IsAnyTravelInProgress;

    public static bool IsMinigamePlaying
    {
        get
        {
            if (!minigamesScanned) ScanMinigames();
            for (int i = minigames.Count - 1; i >= 0; i--)
            {
                MonoBehaviour minigame = minigames[i];
                if (minigame == null)
                {
                    minigames.RemoveAt(i);
                    continue;
                }

                // Minigame yang objeknya dimatikan di tengah permainan tidak boleh mengunci F selamanya.
                if (minigame.isActiveAndEnabled && IsPlaying(minigame)) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// True bila pemain tidak boleh memulai interaksi baru (F), membuka tas (Tab),
    /// atau diserang simbol musuh: ada menu, dialog, minigame, cutscene, atau pindah scene.
    /// </summary>
    public static bool BlocksField =>
        IsMenuOpen ||
        IsDialogueOpen ||
        IsMinigamePlaying ||
        StoryCutsceneDirector.IsAnyCutscenePlaying ||
        IsTransitioning ||
        EndingCredits.IsRolling;

    /// <summary>
    /// Tutup menu field yang tidak ikut tertutup saat scene berganti (tas dan jurnal
    /// hidup di objek persistent). Dipanggil sebelum battle dimulai dan saat scene dimuat.
    /// Menu pilihan F dan menu lantai sudah menutup sendiri saat scene dimuat.
    /// </summary>
    public static void CloseMenus()
    {
        if (InventoryOpen) InventoryUIController.Instance.SetInventoryOpen(false);
        QuestJournal.CloseIfOpen();
    }

    private static void ScanMinigames()
    {
        minigames.Clear();
        minigamesScanned = true;
        foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (IsMinigame(behaviour)) minigames.Add(behaviour);
        }
    }

    private static bool IsMinigame(MonoBehaviour behaviour) =>
        behaviour is ChantTypingMinigame ||
        behaviour is DialComboLockMinigame ||
        behaviour is DreamBulletHellMinigame ||
        behaviour is LockPickingMinigame ||
        behaviour is PictureRearrangeMinigame ||
        behaviour is QTESequenceMinigame ||
        behaviour is RuneInvadersMinigame ||
        behaviour is TaikoRhythmMinigame;

    private static bool IsPlaying(MonoBehaviour behaviour)
    {
        switch (behaviour)
        {
            case ChantTypingMinigame m: return m.IsPlaying;
            case DialComboLockMinigame m: return m.IsPlaying;
            case DreamBulletHellMinigame m: return m.IsPlaying;
            case LockPickingMinigame m: return m.IsPlaying;
            case PictureRearrangeMinigame m: return m.IsPlaying;
            case QTESequenceMinigame m: return m.IsPlaying;
            case RuneInvadersMinigame m: return m.IsPlaying;
            case TaikoRhythmMinigame m: return m.IsPlaying;
            default: return false;
        }
    }
}

using System;
using UnityEngine;

public enum TownQuestState
{
    NotStarted = 0,
    Active = 1,
    ReadyToTurnIn = 2,
    Completed = 3
}

/// <summary>
/// Status quest kota dan hadiah sederhana. Semua disimpan di PlayerPrefs,
/// sama seperti StoryProgressManager, jadi ikut terhapus saat New Game
/// memanggil PlayerPrefs.DeleteAll.
/// </summary>
public static class QuestManager
{
    private const string StatePrefix = "TownQuest_State_";
    private const string ProgressPrefix = "TownQuest_Progress_";

    public const string OilKey = "TownReward_LampOil";

    // Kunci EXP lama (satu angka untuk seluruh tim). EXP quest sekarang
    // masuk ke karakter tertentu lewat PartyProgress; kunci ini hanya
    // dihapus saat reset.
    private const string LegacyExpKey = "TownReward_Exp";

    /// <summary>Dipanggil setiap status atau progres quest berubah.</summary>
    public static event Action<string> QuestChanged;

    /// <summary>Dipanggil setiap minyak atau EXP bertambah.</summary>
    public static event Action RewardsChanged;

    private static TownNPCCatalog catalog;

    /// <summary>Katalog NPC dan quest dari Resources.</summary>
    public static TownNPCCatalog Catalog
    {
        get
        {
            if (catalog == null)
            {
                LoadCatalog(null);
            }

            return catalog;
        }
    }

    public static void LoadCatalog(TextAsset source)
    {
        if (source == null)
        {
            source = Resources.Load<TextAsset>(
                "Story/NoctisAlba_TownNPCs"
            );
        }

        if (source == null)
        {
            Debug.LogError(
                "[QuestManager] Resources/Story/NoctisAlba_TownNPCs.json " +
                "tidak ditemukan."
            );

            catalog = new TownNPCCatalog();
            return;
        }

        catalog = JsonUtility.FromJson<TownNPCCatalog>(source.text) ??
            new TownNPCCatalog();
    }

    /// <summary>Hari cerita 1 sampai 7, dihitung dari story stage.</summary>
    public static int CurrentDay =>
        Mathf.Clamp(StoryProgressManager.CurrentStage + 1, 1, 7);

    private const string GenerationKey = "TownQuest_Generation";

    /// <summary>
    /// Naik setiap reset untuk testing. Kunci simpanan objektif dan obrolan
    /// harian memakai angka ini, jadi kunci lama otomatis tidak terpakai.
    /// </summary>
    public static int Generation => PlayerPrefs.GetInt(GenerationKey, 0);

    public static int LampOil => PlayerPrefs.GetInt(OilKey, 0);

    public static TownQuestState GetState(string questId)
    {
        return (TownQuestState)PlayerPrefs.GetInt(
            StatePrefix + questId,
            (int)TownQuestState.NotStarted
        );
    }

    public static int GetProgress(string questId)
    {
        return PlayerPrefs.GetInt(ProgressPrefix + questId, 0);
    }

    public static bool IsActive(string questId)
    {
        return GetState(questId) == TownQuestState.Active;
    }

    public static void StartQuest(string questId)
    {
        if (GetState(questId) != TownQuestState.NotStarted)
        {
            return;
        }

        SetState(questId, TownQuestState.Active);

        TownQuest quest = Catalog.FindQuest(questId, out _);

        if (quest != null)
        {
            Notify(
                "Quest baru: " + quest.title +
                (string.IsNullOrEmpty(quest.objective)
                    ? string.Empty
                    : " - " + quest.objective)
            );
        }
    }

    /// <summary>
    /// Menambah progres quest collect atau event. Quest berubah menjadi
    /// ReadyToTurnIn saat jumlahnya tercapai.
    /// </summary>
    public static void AddProgress(string questId, int amount = 1)
    {
        if (GetState(questId) != TownQuestState.Active)
        {
            return;
        }

        TownQuest quest = Catalog.FindQuest(questId, out _);
        int required = quest != null ? Mathf.Max(1, quest.count) : 1;

        int progress = Mathf.Min(
            GetProgress(questId) + Mathf.Max(1, amount),
            required
        );

        PlayerPrefs.SetInt(ProgressPrefix + questId, progress);

        if (progress >= required)
        {
            SetState(questId, TownQuestState.ReadyToTurnIn);

            if (quest != null)
            {
                Notify(quest.title + ": selesai, kembali ke pemberi quest.");
            }
        }
        else
        {
            PlayerPrefs.Save();
            QuestChanged?.Invoke(questId);

            if (quest != null)
            {
                Notify(quest.title + ": " + progress + "/" + required);
            }
        }
    }

    public static void MarkReady(string questId)
    {
        if (GetState(questId) == TownQuestState.Active)
        {
            SetState(questId, TownQuestState.ReadyToTurnIn);
        }
    }

    /// <summary>Menyelesaikan quest dan memberikan hadiahnya.</summary>
    public static void CompleteQuest(
        string questId,
        Func<string, InventoryItemData> itemResolver
    )
    {
        TownQuestState state = GetState(questId);

        if (
            state == TownQuestState.Completed ||
            state == TownQuestState.NotStarted
        )
        {
            return;
        }

        SetState(questId, TownQuestState.Completed);

        TownQuest quest = Catalog.FindQuest(questId, out _);

        if (quest == null)
        {
            return;
        }

        GiveReward(quest, itemResolver);
    }

    private static void GiveReward(
        TownQuest quest,
        Func<string, InventoryItemData> itemResolver
    )
    {
        TownQuestReward reward = quest.reward;

        if (reward == null)
        {
            Notify("Quest selesai: " + quest.title + CharmLine(quest.id));
            return;
        }

        if (reward.oil > 0)
        {
            PlayerPrefs.SetInt(OilKey, LampOil + reward.oil);
        }

        // EXP quest untuk satu karakter yang paling terlibat (Tabel 3.72),
        // atau "All" untuk ketiganya.
        var levelUps = new System.Collections.Generic.List<ExpAward>();

        if (reward.exp > 0)
        {
            foreach (ExpAward award in PartyProgress.GiveQuestExp(reward.expTo, reward.exp))
            {
                if (award.LeveledUp)
                {
                    levelUps.Add(award);
                }
            }
        }

        if (
            !string.IsNullOrWhiteSpace(reward.itemId) &&
            InventoryManager.Instance != null
        )
        {
            InventoryItemData item =
                itemResolver != null ? itemResolver(reward.itemId) : null;

            if (item != null)
            {
                InventoryManager.Instance.AddItem(
                    item,
                    Mathf.Max(1, reward.itemAmount)
                );
            }
            else
            {
                Debug.LogWarning(
                    "[QuestManager] Item hadiah '" + reward.itemId +
                    "' untuk quest " + quest.id + " tidak ditemukan. " +
                    "Masukkan InventoryItemData-nya ke Reward Items " +
                    "pada TownNPC, atau ke folder Resources."
                );
            }
        }

        PlayerPrefs.Save();
        RewardsChanged?.Invoke();

        string summary = "Quest selesai: " + quest.title;

        if (!string.IsNullOrEmpty(reward.note))
        {
            summary += " (" + reward.note + ")";
        }

        summary += CharmLine(quest.id);

        // Notifikasi HUD saling menimpa, jadi level up ikut di baris berikutnya.
        foreach (ExpAward award in levelUps)
        {
            summary += "\n" + award.name + " naik ke Lv " + award.newLevel + "!";
        }

        Notify(summary);
    }

    // Lantern Charm dimiliki begitu quest-nya selesai (Tabel 3.12), jadi
    // disebut di notifikasi supaya pemain tahu charm-nya sudah didapat.
    private static string CharmLine(string questId)
    {
        foreach (LanternCharm charm in LanternCharmCatalog.All)
        {
            if (charm.questId == questId)
            {
                return "\nLantern Charm didapat: " + charm.name;
            }
        }

        return string.Empty;
    }

    private static void SetState(string questId, TownQuestState state)
    {
        PlayerPrefs.SetInt(StatePrefix + questId, (int)state);
        PlayerPrefs.Save();
        QuestChanged?.Invoke(questId);
    }

    private static void Notify(string message)
    {
        if (GameHUD.Instance != null)
        {
            GameHUD.Instance.ShowNotification(message);
        }
        else
        {
            Debug.Log("[Quest] " + message);
        }
    }

    /// <summary>Menghapus seluruh status quest, untuk pengujian.</summary>
    public static void ResetAllForTesting()
    {
        TownNPCCatalog data = Catalog;

        if (data.npcs != null)
        {
            foreach (TownNPCEntry npc in data.npcs)
            {
                if (npc?.quests == null)
                {
                    continue;
                }

                foreach (TownQuest quest in npc.quests)
                {
                    PlayerPrefs.DeleteKey(StatePrefix + quest.id);
                    PlayerPrefs.DeleteKey(ProgressPrefix + quest.id);
                }
            }
        }

        PlayerPrefs.DeleteKey(OilKey);
        PlayerPrefs.DeleteKey(LegacyExpKey);
        PlayerPrefs.SetInt(GenerationKey, Generation + 1);
        PlayerPrefs.Save();

        QuestChanged?.Invoke(string.Empty);
        RewardsChanged?.Invoke();
    }
}

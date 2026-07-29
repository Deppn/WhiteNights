using UnityEngine;
using UnityEngine.Events;

[DisallowMultipleComponent]
public sealed class StoryCutsceneItemReward : MonoBehaviour
{
    [Header("Identitas Hadiah")]
    [Tooltip("Harus unik untuk setiap hadiah cutscene.")]
    [SerializeField]
    private string rewardId = "Room3_FemaleLeave_Item1";

    [Header("Item")]
    [SerializeField]
    private InventoryItemData rewardItem;

    [Min(1)]
    [SerializeField]
    private int rewardAmount = 1;

    [Header("Pengaturan")]
    [SerializeField]
    private bool giveOnlyOncePerNewGame = true;

    [SerializeField]
    private bool showItemPopup = true;

    [Header("Event Opsional")]
    [SerializeField]
    private UnityEvent onRewardGranted;

    private string SaveKey
    {
        get
        {
            string finalId = string.IsNullOrWhiteSpace(rewardId)
                ? gameObject.scene.name + "_" + gameObject.name
                : rewardId.Trim();

            return "GrantedCutsceneReward_" + finalId;
        }
    }

    public bool HasGrantedReward =>
        giveOnlyOncePerNewGame &&
        PlayerPrefs.GetInt(SaveKey, 0) == 1;

    public void GiveReward()
    {
        if (HasGrantedReward)
        {
            Debug.Log(
                $"[StoryCutsceneItemReward] Hadiah '{rewardId}' " +
                "sudah pernah diberikan.",
                this
            );

            return;
        }

        if (rewardItem == null)
        {
            Debug.LogError(
                $"[StoryCutsceneItemReward] Reward Item '{rewardId}' " +
                "belum diisi.",
                this
            );

            return;
        }

        if (InventoryManager.Instance == null)
        {
            Debug.LogError(
                "[StoryCutsceneItemReward] InventoryManager tidak ditemukan.",
                this
            );

            return;
        }

        int finalAmount = Mathf.Max(1, rewardAmount);

        bool granted = InventoryManager.Instance.AddItem(
            rewardItem,
            finalAmount
        );

        if (!granted)
        {
            Debug.LogError(
                $"[StoryCutsceneItemReward] Gagal memberikan " +
                $"'{rewardItem.itemName}'.",
                this
            );

            return;
        }

        if (giveOnlyOncePerNewGame)
        {
            PlayerPrefs.SetInt(SaveKey, 1);
            PlayerPrefs.Save();
        }

        if (
            showItemPopup &&
            ItemPickupPopup.Instance != null
        )
        {
            ItemPickupPopup.Instance.ShowItem(
                rewardItem,
                finalAmount
            );
        }

        onRewardGranted?.Invoke();

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    [ContextMenu("Berikan Hadiah untuk Testing")]
    private void GiveRewardForTesting()
    {
        GiveReward();
    }

    [ContextMenu("Reset Hadiah Cutscene")]
    private void ResetRewardForTesting()
    {
        PlayerPrefs.DeleteKey(SaveKey);
        PlayerPrefs.Save();

        Debug.Log(
            $"[StoryCutsceneItemReward] Reset: {SaveKey}",
            this
        );
    }
}

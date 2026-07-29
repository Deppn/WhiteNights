using System;
using UnityEngine;
using UnityEngine.Events;

[DefaultExecutionOrder(-2500)]
[DisallowMultipleComponent]
public sealed class StoryProgressManager : MonoBehaviour
{
    public const string StoryStageSaveKey = "StoryProgress_Stage";

    public static StoryProgressManager Instance { get; private set; }

    public static event Action<int> StoryStageChanged;

    [Header("Debug")]
    [SerializeField]
    private bool showDebugLog = true;

    [Header("Event Saat Stage Berubah")]
    [SerializeField]
    private UnityEvent<int> onStoryStageChanged;

    public static int CurrentStage
    {
        get
        {
            return PlayerPrefs.GetInt(StoryStageSaveKey, 0);
        }
    }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    private void Start()
    {
        onStoryStageChanged?.Invoke(CurrentStage);
    }

    public void SetStoryStage(int newStage)
    {
        SetStage(newStage, true);
    }

    public void SetStoryStageAtLeast(int newStage)
    {
        SetStageAtLeast(newStage);
    }

    public void AdvanceOneStage()
    {
        SetStage(CurrentStage + 1, true);
    }

    public static bool HasReachedStage(int requiredStage)
    {
        return CurrentStage >= requiredStage;
    }

    public static void SetStageAtLeast(int newStage)
    {
        if (newStage <= CurrentStage)
        {
            return;
        }

        SetStage(newStage, true);
    }

    public static void SetStage(
        int newStage,
        bool allowBackward
    )
    {
        newStage = Mathf.Max(0, newStage);

        int oldStage = CurrentStage;

        if (!allowBackward && newStage < oldStage)
        {
            return;
        }

        if (newStage == oldStage)
        {
            return;
        }

        PlayerPrefs.SetInt(StoryStageSaveKey, newStage);
        PlayerPrefs.Save();

        if (
            Instance != null &&
            Instance.showDebugLog
        )
        {
            Debug.Log(
                $"[StoryProgress] Stage {oldStage} -> {newStage}.",
                Instance
            );
        }

        StoryStageChanged?.Invoke(newStage);

        if (Instance != null)
        {
            Instance.onStoryStageChanged?.Invoke(newStage);
        }

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveNow();
        }
    }

    public static void ResetStoryProgress()
    {
        PlayerPrefs.DeleteKey(StoryStageSaveKey);
        PlayerPrefs.Save();

        StoryStageChanged?.Invoke(0);

        if (Instance != null)
        {
            Instance.onStoryStageChanged?.Invoke(0);
        }
    }

    [ContextMenu("Debug Story Stage")]
    private void DebugStoryStage()
    {
        Debug.Log(
            $"[StoryProgress] Current Stage = {CurrentStage}",
            this
        );
    }

    [ContextMenu("Reset Story Stage untuk Testing")]
    private void ResetStoryStageForTesting()
    {
        ResetStoryProgress();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}

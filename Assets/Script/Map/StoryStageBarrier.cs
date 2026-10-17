using UnityEngine;

/// <summary>Penghalang fisik yang terbuka saat progres cerita mencukupi.</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
public sealed class StoryStageBarrier : MonoBehaviour
{
    [Min(0)] public int minimumStoryStage = 1;
    public BoxCollider solidCollider;
    [TextArea] public string blockedMessage =
        "Minyak lentera tidak cukup untuk turun lebih jauh. Kita kembali dulu dan lanjutkan besok.";

    private BoxCollider noticeTrigger;
    private float nextNoticeTime;
    private bool locked;

    private void OnEnable()
    {
        noticeTrigger = GetComponent<BoxCollider>();
        noticeTrigger.isTrigger = true;
        Rigidbody body = GetComponent<Rigidbody>();
        body.isKinematic = true;
        body.useGravity = false;
        StoryProgressManager.StoryStageChanged += ApplyStage;
        ApplyStage(StoryProgressManager.CurrentStage);
    }

    private void OnDisable()
    {
        StoryProgressManager.StoryStageChanged -= ApplyStage;
    }

    private void ApplyStage(int stage)
    {
        locked = stage < minimumStoryStage;
        if (solidCollider != null) solidCollider.enabled = locked;
        if (noticeTrigger != null) noticeTrigger.enabled = locked;
    }

    private void OnTriggerStay(Collider other)
    {
        if (!locked || Time.unscaledTime < nextNoticeTime ||
            StoryCutsceneDirector.IsAnyCutscenePlaying || ScenePortal.IsAnyTravelInProgress) return;
        if (!other.CompareTag("Player") && !other.transform.root.CompareTag("Player") &&
            other.GetComponentInParent<PlayerWalk>() == null) return;
        if (GameHUD.Instance == null) return;
        GameHUD.Instance.ShowNotification(blockedMessage);
        nextNoticeTime = Time.unscaledTime + 4f;
    }

    private void OnDrawGizmosSelected()
    {
        if (solidCollider == null) return;
        Gizmos.matrix = solidCollider.transform.localToWorldMatrix;
        Gizmos.color = new Color(1f, 0.55f, 0.1f, 0.3f);
        Gizmos.DrawCube(solidCollider.center, solidCollider.size);
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(solidCollider.center, solidCollider.size);
    }
}

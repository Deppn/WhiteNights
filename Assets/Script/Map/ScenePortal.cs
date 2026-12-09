using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(Rigidbody))]
public class ScenePortal : MonoBehaviour
{
    [Header("Tujuan Portal")]
    [Tooltip(
        "Nama scene tujuan harus sama persis dengan nama file scene."
    )]
    [SerializeField] private string targetSceneName =
        "Room2";

    public string TargetSceneName => targetSceneName != null ? targetSceneName.Trim() : string.Empty;

    [Tooltip(
        "Harus sama dengan Spawn ID pada SceneSpawnPoint di scene tujuan."
    )]
    [SerializeField] private string targetSpawnId =
        "Spawn_FromRoom1";

    [Header("Konfirmasi Party")]
    [Tooltip("ON: portal hanya bisa dipakai setelah konfirmasi berangkat bersama Wren dan Corin.")]
    [SerializeField] private bool requireTravelParty;

    [Header("Alur Ekspedisi")]
    [Tooltip("ON: portal terkunci sampai objek tujuan di dungeon (ExpeditionGoal) tercapai. Dipakai untuk jalan pulang.")]
    [SerializeField] private bool requireExpeditionGoal;

    [Tooltip("ON: memakai portal ini berarti pulang. Wren/Corin kembali ke kota dan desa masuk mode terbatas sampai MC tidur.")]
    [SerializeField] private bool returnHomeOnUse;

    [SerializeField] private string lockedMessage = "Finish the dungeon objective before heading home.";

    [Header("Batas Progres Cerita")]
    [Tooltip("0 = selalu tersedia; 1 = mulai malam kedua, setelah Ivo tidur.")]
    [Min(0)] public int minimumStoryStage;
    public string storyLockedMessage = "We have to head back. We'll continue the search tomorrow.";

    [Header("Player")]
    [SerializeField] private string playerTag =
        "Player";

    [Header("Fade Scene")]
    [Tooltip(
        "Durasi layar berubah dari transparan menjadi hitam."
    )]
    [Min(0f)]
    [SerializeField] private float fadeToBlackDuration =
        1f;

    [Tooltip(
        "Durasi layar kembali terlihat setelah scene baru dimuat."
    )]
    [Min(0f)]
    [SerializeField] private float fadeFromBlackDuration =
        1f;

    [Tooltip(
        "Waktu layar tetap hitam sebelum scene mulai dimuat."
    )]
    [Min(0f)]
    [SerializeField] private float blackHoldDuration =
        1f;

    [Header("Debug")]
    [SerializeField] private bool showDebugLog =
        true;

    private BoxCollider portalCollider;
    private Rigidbody portalRigidbody;

    private bool isLoading;
    private float nextLockedMessageTime;
    // "Stay here" di menu pilihan lantai: abaikan portal ini sampai pemain keluar dari trigger.
    private bool waitForExit;

    /*
     * Flag statis (bukan per-instance) supaya kalau pemain sempat menyentuh
     * DUA portal berbeda hampir bersamaan (mis. berdiri di area overlap 2
     * collider), portal kedua tidak ikut memulai LoadSceneAsync-nya sendiri.
     * Dua scene load yang tumpang tindih bisa membuat PersistentPlayerRig
     * mencari Spawn ID di scene yang salah ("spawn point tidak ditemukan")
     * dan membuat GameProgressManager menulis save dari state yang belum
     * final (item bisa terlihat "hilang" karena tertimpa write berikutnya).
     */
    private static bool anyPortalLoading;

    /// <summary>Sedang fade/memuat scene lewat portal, konfirmasi berangkat, atau kasur.</summary>
    public static bool IsAnyTravelInProgress => anyPortalLoading;

    public static void ClearGlobalLoadingFlag()
    {
        anyPortalLoading = false;
    }

    private void Reset()
    {
        ConfigureComponents();
    }

    private void Awake()
    {
        ConfigureComponents();
    }

    private void ConfigureComponents()
    {
        portalCollider =
            GetComponent<BoxCollider>();

        if (portalCollider != null)
        {
            portalCollider.isTrigger = true;
        }

        portalRigidbody =
            GetComponent<Rigidbody>();

        if (portalRigidbody != null)
        {
            portalRigidbody.useGravity = false;
            portalRigidbody.isKinematic = true;
            portalRigidbody.detectCollisions = true;

            portalRigidbody.constraints =
                RigidbodyConstraints.FreezeAll;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        TryUsePortal(other);
    }

    private void OnTriggerStay(Collider other)
    {
        TryUsePortal(other);
    }

    private void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other)) waitForExit = false;
    }

    // Connect this to PartyDepartureInteraction.OnConfirmed or a cutscene finish event.
    public void EnterFromEvent()
    {
        if (requireTravelParty && (PartyTravelController.Instance == null || !PartyTravelController.Instance.IsTravelling)) return;
        if (IsLockedByExpedition || !StoryProgressManager.HasReachedStage(minimumStoryStage)) return;
        if (!isLoading && !anyPortalLoading) SceneFadeController.EnsureExists().StartCoroutine(LoadTargetScene());
    }

    private bool IsLockedByExpedition =>
        requireExpeditionGoal &&
        ExpeditionFlow.Phase != ExpeditionPhase.GoalReached &&
        ExpeditionFlow.Phase != ExpeditionPhase.Resting;

    private void TryUsePortal(Collider other)
    {
        // Battle sedang dimulai (mis. disentuh simbol musuh tepat di mulut tangga): jangan
        // ikut memuat lantai lain, nanti pemain kembali dari battle ke titik spawn yang salah.
        if (BattleState.battleStarting || BattleTransition.IsPlaying) return;

        if (isLoading || anyPortalLoading || PartyDepartureInteraction.Active != null || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            (requireTravelParty && (PartyTravelController.Instance == null || !PartyTravelController.Instance.IsTravelling)))
        {
            return;
        }

        if (!IsPlayer(other))
        {
            return;
        }

        bool storyLocked = !StoryProgressManager.HasReachedStage(minimumStoryStage);
        if (storyLocked || IsLockedByExpedition)
        {
            if (Time.unscaledTime >= nextLockedMessageTime && GameHUD.Instance != null)
            {
                GameHUD.Instance.ShowNotification(storyLocked ? storyLockedMessage : lockedMessage);
                nextLockedMessageTime = Time.unscaledTime + 3f;
            }

            return;
        }

        // Naik dari dungeon: pilih lantai atau langsung pulang (turun tetap lantai demi lantai).
        if (waitForExit || FloorChoiceMenu.IsOpen) return;
        if (FloorChoiceMenu.IsUpward(gameObject.scene.name, targetSceneName.Trim()))
        {
            FloorChoiceMenu.Open(gameObject.scene.name, targetSceneName.Trim(),
                () => SceneFadeController.EnsureExists().StartCoroutine(LoadTargetScene()),
                () => waitForExit = true);
            return;
        }

        // Coroutine di SceneFadeController yang persistent: portal ini ikut hancur
        // saat scene lama dibongkar, dan layar loading tidak pernah ditutup.
        SceneFadeController.EnsureExists().StartCoroutine(
            LoadTargetScene()
        );
    }

    private bool IsPlayer(Collider other)
    {
        if (other == null)
        {
            return false;
        }

        if (other.CompareTag(playerTag))
        {
            return true;
        }

        Transform rootTransform =
            other.transform.root;

        return rootTransform != null &&
               rootTransform.CompareTag(playerTag);
    }

    private IEnumerator LoadTargetScene()
    {
        if (isLoading)
        {
            yield break;
        }

        if (!CanTravel(targetSceneName, targetSpawnId, this))
        {
            yield break;
        }

        isLoading = true;

        if (portalCollider != null)
        {
            portalCollider.enabled = false;
        }

        System.Action beforeLoad = null;

        if (returnHomeOnUse)
        {
            beforeLoad = ReturnPartyHome;
        }

        yield return TravelRoutine(
            targetSceneName.Trim(),
            targetSpawnId.Trim(),
            fadeToBlackDuration,
            fadeFromBlackDuration,
            blackHoldDuration,
            showDebugLog,
            this,
            beforeLoad,
            ResetPortal
        );
    }

    private static void ReturnPartyHome()
    {
        PartyTravelController.Instance?.ReturnToTown();
        ExpeditionFlow.ReturnHome();
    }

    /// <summary>
    /// Pindah scene dengan fade yang sama seperti portal, tanpa perlu objek
    /// portal di scene. Dipakai konfirmasi berangkat dan kasur. Coroutine
    /// berjalan di SceneFadeController yang persistent sehingga tidak ikut
    /// berhenti saat scene lama dibongkar.
    /// </summary>
    public static bool TravelTo(
        string sceneName,
        string spawnId,
        System.Action beforeLoad = null,
        Object context = null
    )
    {
        if (anyPortalLoading || BattleState.battleStarting || BattleTransition.IsPlaying ||
            !CanTravel(sceneName, spawnId, context))
        {
            return false;
        }

        SceneFadeController fadeController =
            SceneFadeController.EnsureExists();

        fadeController.StartCoroutine(
            TravelRoutine(
                sceneName.Trim(),
                spawnId.Trim(),
                1f,
                1f,
                0.5f,
                true,
                context,
                beforeLoad,
                null
            )
        );

        return true;
    }

    private static bool CanTravel(
        string sceneName,
        string spawnId,
        Object context
    )
    {
        string cleanSceneName = sceneName != null ? sceneName.Trim() : string.Empty;
        string cleanSpawnId = spawnId != null ? spawnId.Trim() : string.Empty;

        if (string.IsNullOrWhiteSpace(cleanSceneName))
        {
            Debug.LogError(
                "[ScenePortal] Target Scene Name masih kosong.",
                context
            );

            return false;
        }

        if (string.IsNullOrWhiteSpace(cleanSpawnId))
        {
            Debug.LogError(
                "[ScenePortal] Target Spawn ID masih kosong.",
                context
            );

            return false;
        }

        if (
            !Application.CanStreamedLevelBeLoaded(
                cleanSceneName
            )
        )
        {
            Debug.LogError(
                $"[ScenePortal] Scene '{cleanSceneName}' " +
                "tidak dapat dimuat. Pastikan scene sudah " +
                "masuk Build Profiles dan namanya benar.",
                context
            );

            return false;
        }

        if (PersistentPlayerRig.Instance == null)
        {
            Debug.LogError(
                "[ScenePortal] PersistentPlayerRig tidak ditemukan.",
                context
            );

            return false;
        }

        return true;
    }

    private static IEnumerator TravelRoutine(
        string cleanSceneName,
        string cleanSpawnId,
        float fadeToBlackDuration,
        float fadeFromBlackDuration,
        float blackHoldDuration,
        bool showDebugLog,
        Object context,
        System.Action beforeLoad,
        System.Action onFailed
    )
    {
        anyPortalLoading = true;

        SceneFadeController fadeController =
            SceneFadeController.EnsureExists();

        if (showDebugLog)
        {
            Debug.Log(
                $"[ScenePortal] Fade menuju hitam selama " +
                $"{fadeToBlackDuration} detik.",
                context
            );
        }

        yield return fadeController.FadeToBlack(
            fadeToBlackDuration,
            fadeFromBlackDuration
        );

        if (blackHoldDuration > 0f)
        {
            yield return new WaitForSecondsRealtime(
                blackHoldDuration
            );
        }

        // Perubahan status (pulang, ganti hari) terjadi saat layar hitam.
        beforeLoad?.Invoke();

        // Layar loading di atas layar hitam (nama tempat, petunjuk, progres).
        LoadingScreen.Show(cleanSceneName);

        // Siapkan titik spawn sebelum scene dimuat.
        PersistentPlayerRig.Instance.QueueSpawn(
            cleanSpawnId
        );

        if (GameProgressManager.Instance != null)
        {
            GameProgressManager.Instance.SaveDestination(
                cleanSceneName,
                cleanSpawnId
            );
        }

        if (showDebugLog)
        {
            Debug.Log(
                $"[ScenePortal] Memuat scene '{cleanSceneName}'.\n" +
                $"Target Spawn ID: '{cleanSpawnId}'.",
                context
            );
        }

        AsyncOperation loadOperation =
            SceneManager.LoadSceneAsync(
                cleanSceneName,
                LoadSceneMode.Single
            );

        if (loadOperation == null)
        {
            Debug.LogError(
                $"[ScenePortal] Gagal memuat scene " +
                $"'{cleanSceneName}'.",
                context
            );

            LoadingScreen.Hide();
            yield return fadeController.FadeFromBlack(
                fadeFromBlackDuration
            );

            anyPortalLoading = false;
            onFailed?.Invoke();
            yield break;
        }

        while (!loadOperation.isDone)
        {
            LoadingScreen.SetProgress(loadOperation.progress / 0.9f);
            yield return null;
        }

        LoadingScreen.Hide();

        /*
         * Setelah scene dimuat, SceneFadeController yang persistent
         * otomatis melakukan fade dari hitam menuju transparan.
         */
    }

    private void ResetPortal()
    {
        isLoading = false;
        anyPortalLoading = false;

        if (portalCollider != null)
        {
            portalCollider.enabled = true;
        }
    }
}

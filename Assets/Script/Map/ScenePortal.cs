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

    [Tooltip(
        "Harus sama dengan Spawn ID pada SceneSpawnPoint di scene tujuan."
    )]
    [SerializeField] private string targetSpawnId =
        "Spawn_FromRoom1";

    [Header("Konfirmasi Party")]
    [Tooltip("ON: portal hanya bisa dipakai setelah konfirmasi berangkat bersama Wren dan Corin.")]
    [SerializeField] private bool requireTravelParty;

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

    // Connect this to PartyDepartureInteraction.OnConfirmed or a cutscene finish event.
    public void EnterFromEvent()
    {
        if (requireTravelParty && (PartyTravelController.Instance == null || !PartyTravelController.Instance.IsTravelling)) return;
        if (!isLoading && !anyPortalLoading) StartCoroutine(LoadTargetScene());
    }

    private void TryUsePortal(Collider other)
    {
        if (isLoading || anyPortalLoading || PartyDepartureInteraction.Active != null || StoryCutsceneDirector.IsAnyCutscenePlaying ||
            (requireTravelParty && (PartyTravelController.Instance == null || !PartyTravelController.Instance.IsTravelling)))
        {
            return;
        }

        if (!IsPlayer(other))
        {
            return;
        }

        StartCoroutine(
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

        string cleanSceneName =
            targetSceneName.Trim();

        string cleanSpawnId =
            targetSpawnId.Trim();

        if (string.IsNullOrWhiteSpace(cleanSceneName))
        {
            Debug.LogError(
                "[ScenePortal] Target Scene Name masih kosong.",
                this
            );

            yield break;
        }

        if (string.IsNullOrWhiteSpace(cleanSpawnId))
        {
            Debug.LogError(
                "[ScenePortal] Target Spawn ID masih kosong.",
                this
            );

            yield break;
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
                this
            );

            yield break;
        }

        if (PersistentPlayerRig.Instance == null)
        {
            Debug.LogError(
                "[ScenePortal] PersistentPlayerRig tidak ditemukan.",
                this
            );

            yield break;
        }

        isLoading = true;
        anyPortalLoading = true;

        if (portalCollider != null)
        {
            portalCollider.enabled = false;
        }

        SceneFadeController fadeController =
            SceneFadeController.EnsureExists();

        if (showDebugLog)
        {
            Debug.Log(
                $"[ScenePortal] Fade menuju hitam selama " +
                $"{fadeToBlackDuration} detik.",
                this
            );
        }

        // Fade hitam selama 3 detik.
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
                this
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
                this
            );

            yield return fadeController.FadeFromBlack(
                fadeFromBlackDuration
            );

            ResetPortal();
            yield break;
        }

        while (!loadOperation.isDone)
        {
            yield return null;
        }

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

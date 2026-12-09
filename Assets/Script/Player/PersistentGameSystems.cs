using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(-10000)]
[DisallowMultipleComponent]
public class PersistentGameSystems : MonoBehaviour
{
    public static PersistentGameSystems Instance { get; private set; }

    [Header("Debug")]
    [SerializeField] private bool showDebugLog = true;

    private void Awake()
    {
        /*
         * Script ini wajib dipasang pada root GameObject.
         * Bukan pada Canvas, InventorySystem, atau child lainnya.
         */
        if (transform.parent != null)
        {
            Debug.LogError(
                "PersistentGameSystems harus dipasang pada root GameObject. " +
                "Pindahkan object ini agar tidak memiliki parent.",
                this
            );

            transform.SetParent(null);
        }

        /*
         * Mencegah PersistentGameSystems ganda.
         */
        if (Instance != null && Instance != this)
        {
            if (showDebugLog)
            {
                Debug.Log(
                    $"PersistentGameSystems duplikat dihancurkan: {name}",
                    this
                );
            }

            Destroy(gameObject);
            return;
        }

        Instance = this;

        /*
         * Seluruh object ini beserta semua child-nya
         * akan ikut terbawa ke scene berikutnya.
         */
        DontDestroyOnLoad(gameObject);

        if (showDebugLog)
        {
            Debug.Log(
                $"PersistentGameSystems aktif dan tidak akan dihancurkan: {name}",
                this
            );
        }
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void OnSceneLoaded(
        Scene scene,
        LoadSceneMode loadSceneMode
    )
    {
        RemoveDuplicateEventSystems(scene);

        if (!showDebugLog)
        {
            return;
        }

        Debug.Log(
            $"PersistentGameSystems berhasil masuk ke scene: {scene.name}",
            this
        );
    }

    /*
     * EventSystem milik sistem persistent ikut ke setiap scene. Scene yang
     * punya EventSystem sendiri (Battle, Mainmenu) memakai miliknya, dan
     * yang persistent dimatikan selama scene itu aktif. Jangan dibalik:
     * Mainmenu menghapus sistem persistent saat dibuka, jadi kalau EventSystem
     * scene yang dimatikan, menu tidak bisa diklik sama sekali.
     */
    private void RemoveDuplicateEventSystems(Scene scene)
    {
        UnityEngine.EventSystems.EventSystem own =
            GetComponentInChildren<UnityEngine.EventSystems.EventSystem>(true);

        if (own == null)
        {
            return;
        }

        bool sceneHasOwn = false;
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            foreach (UnityEngine.EventSystems.EventSystem other in
                root.GetComponentsInChildren<UnityEngine.EventSystems.EventSystem>(true))
            {
                // Salinan PersistentGameSystems di scene gameplay dihancurkan di Awake-nya,
                // jadi EventSystem di dalamnya tidak dihitung.
                if (other != own && !other.transform.IsChildOf(transform) && other.GetComponentInParent<PersistentGameSystems>(true) == null)
                {
                    other.gameObject.SetActive(true);
                    sceneHasOwn = true;
                }
            }
        }

        own.gameObject.SetActive(!sceneHasOwn);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
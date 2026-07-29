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
        if (!showDebugLog)
        {
            return;
        }

        Debug.Log(
            $"PersistentGameSystems berhasil masuk ke scene: {scene.name}",
            this
        );
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
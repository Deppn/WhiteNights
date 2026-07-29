using UnityEngine;

/// <summary>
/// Script kompatibilitas untuk sistem spawn lama.
/// Spawn antar-scene sekarang ditangani oleh PersistentPlayerRig.
/// Hapus komponen SceneSpawnManager dari seluruh scene.
/// </summary>
public class SceneSpawnManager : MonoBehaviour
{
    private void Awake()
    {
        enabled = false;
    }
}
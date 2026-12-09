using UnityEngine;

/*
 * Compatibility component.
 *
 * Script lama dipertahankan agar scene atau prefab yang masih menyimpan
 * referensinya tidak menampilkan Missing Script. Tombol reset dalam gameplay
 * langsung disembunyikan dan tidak lagi memiliki fungsi reset.
 *
 * Setelah memasang versi ini, GameObject tombol Reset Game boleh dihapus
 * secara manual dari Canvas gameplay.
 */
[DisallowMultipleComponent]
public sealed class ResetAllScenesButton : MonoBehaviour
{
    [SerializeField]
    private bool hideAtRuntime = true;

    private void Awake()
    {
        if (hideAtRuntime)
        {
            gameObject.SetActive(false);
        }
    }
}

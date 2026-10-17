using UnityEngine;

/// <summary>
/// Memutar sprite mengikuti sisi kamera supaya tidak terlihat dari samping
/// ketika sudut pandang berpindah. Rotasi yang diatur di scene tetap
/// dipakai sebagai dasar, jadi kemiringan sprite tidak berubah.
/// </summary>
[DisallowMultipleComponent]
[DefaultExecutionOrder(600)]
public sealed class CameraFacingBillboard : MonoBehaviour
{
    [Tooltip(
        "ON: hanya berputar pada sumbu Y. OFF: sprite juga ikut " +
        "kemiringan kamera, dipakai untuk objek yang benar-benar datar."
    )]
    public bool yawOnly = true;

    private Vector3 baseEuler;
    private float appliedOffset;

    private void Awake()
    {
        /*
         * Bila komponen ini dipasang saat kamera sudah berputar, putaran
         * kamera dikurangkan dulu supaya rotasi dasarnya tetap rotasi
         * sisi Front.
         */
        baseEuler = transform.eulerAngles;
        baseEuler.y -= OctopathCamera.ViewYawOffset;
    }

    private void OnEnable()
    {
        appliedOffset = float.NaN;
        Apply();
    }

    private void LateUpdate()
    {
        Apply();
    }

    private void Apply()
    {
        float offset = OctopathCamera.ViewYawOffset;
        float pitch = yawOnly ? baseEuler.x : 0f;

        Quaternion rotation = Quaternion.Euler(
            pitch,
            baseEuler.y + offset,
            baseEuler.z
        );

        // Diterapkan ulang juga bila rotasinya diubah dari luar, mis. rig
        // pemain menyalin rotasi titik spawn saat pindah scene. Tanpa ini
        // sprite MC terlihat dari samping/terbalik setelah ganti scene.
        if (
            !float.IsNaN(appliedOffset) &&
            Mathf.Abs(offset - appliedOffset) < 0.01f &&
            Quaternion.Angle(transform.rotation, rotation) < 0.1f
        )
        {
            return;
        }

        appliedOffset = offset;

        // Sprite MC berada satu objek dengan Rigidbody, jadi rotasi fisiknya
        // ikut disamakan supaya tidak dikembalikan oleh simulasi.
        if (body == null)
        {
            body = GetComponent<Rigidbody>();
        }

        if (body != null)
        {
            body.rotation = rotation;
        }

        transform.rotation = rotation;
    }

    private Rigidbody body;

    /// <summary>
    /// Dipanggil bila rotasi dasar sprite diubah saat permainan berjalan.
    /// </summary>
    public void RecacheBaseRotation()
    {
        baseEuler = transform.eulerAngles;
        baseEuler.y -= OctopathCamera.ViewYawOffset;
        appliedOffset = float.NaN;
    }
}

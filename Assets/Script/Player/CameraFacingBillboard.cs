using UnityEngine;

/// <summary>
/// Memutar sprite supaya selalu menghadap kamera yang sedang merender
/// (arah putar kamera lapangan), sehingga tidak terlihat dari samping atau
/// miring setelah pindah scene. Kemiringan dan roll yang diatur di scene
/// tetap dipakai, jadi sprite yang sengaja dimiringkan tidak berubah.
/// Dulu sprite memakai rotasi awalnya ditambah selisih putaran kamera, jadi
/// sprite yang dipasang dengan arah lain (atau sprite rig persistent di scene
/// dengan sudut kamera berbeda) terlihat belok.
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
    private Rigidbody body;

    private void Awake()
    {
        /*
         * Cadangan bila kamera lapangan tidak aktif (mis. di Battle): rotasi
         * dasar sisi Front, putaran kamera saat ini dikurangkan dulu.
         */
        baseEuler = Canonical(transform.eulerAngles);
        baseEuler.y -= OctopathCamera.ViewYawOffset;
    }

    /// <summary>Rotasi sprite untuk yaw kamera tertentu; kemiringan dan roll dari rotasi yang dipasang.</summary>
    public static Quaternion Facing(Vector3 authoredEuler, bool yawOnly, float viewYaw)
    {
        Vector3 tilt = Canonical(authoredEuler);
        return Quaternion.Euler(yawOnly ? tilt.x : 0f, viewYaw, tilt.z);
    }

    /// <summary>
    /// eulerAngles bisa memberi bentuk setara seperti (180, 0, 180) untuk (0, 180, 0).
    /// Yaw diganti arah kamera, jadi kemiringan (x) dan roll (z) harus dalam bentuk
    /// pitch -90..90; kalau tidak sprite terbalik.
    /// </summary>
    private static Vector3 Canonical(Vector3 euler)
    {
        float x = Mathf.DeltaAngle(0f, euler.x);
        if (Mathf.Abs(x) > 90f)
        {
            return new Vector3(Mathf.DeltaAngle(0f, 180f - x), Mathf.Repeat(euler.y + 180f, 360f), Mathf.DeltaAngle(0f, euler.z + 180f));
        }

        return new Vector3(x, euler.y, Mathf.DeltaAngle(0f, euler.z));
    }

    private void OnEnable()
    {
        Apply();
    }

    private void LateUpdate()
    {
        Apply();
    }

    /// <summary>Arah putar (yaw) kamera lapangan yang sedang merender; false bila tidak ada.</summary>
    private static bool TryViewYaw(out float yaw)
    {
        OctopathCamera rig = OctopathCamera.Instance;
        Camera view = rig != null && rig.isActiveAndEnabled ? rig.ViewCamera : null;
        bool live = view != null && view.isActiveAndEnabled;
        yaw = live ? view.transform.eulerAngles.y : 0f;
        return live;
    }

    private void Apply()
    {
        float yaw = TryViewYaw(out float viewYaw)
            ? viewYaw
            : baseEuler.y + OctopathCamera.ViewYawOffset;
        Quaternion rotation = Facing(baseEuler, yawOnly, yaw);

        // Diterapkan ulang juga bila rotasinya diubah dari luar, mis. rig
        // pemain menyalin rotasi titik spawn saat pindah scene.
        if (Quaternion.Angle(transform.rotation, rotation) < 0.1f)
        {
            return;
        }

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

    /// <summary>
    /// Dipanggil bila kemiringan dasar sprite diubah saat permainan berjalan.
    /// </summary>
    public void RecacheBaseRotation()
    {
        baseEuler = Canonical(transform.eulerAngles);
        baseEuler.y -= OctopathCamera.ViewYawOffset;
    }
}

using System.Collections.Generic;
using UnityEngine;

[DisallowMultipleComponent]
public class CameraObstacleConeFade : MonoBehaviour
{
    [Header("Target")]
    public Transform target;
    public Vector3 targetOffset = new Vector3(0f, 1.2f, 0f);

    [Header("Layer Obstacle")]
    public LayerMask obstacleLayer;

    [Header("Cone Hole Settings")]
    public float coneStartRadius = 0.15f;
    public float coneEndRadius = 1.25f;
    public float coneSoftness = 0.35f;

    [Header("End Sphere Cap Settings")]
    public bool useEndSphere = true;
    public Vector3 endSphereOffset = Vector3.zero;
    public float endSphereRadius = 1.25f;
    public Vector3 endSphereScale = Vector3.one;
    public float endSphereSoftness = 0.35f;

    [Header("Ujung Cone")]
    [Tooltip(
        "ON: ujung lubang di karakter rata seperti piring. Objek yang " +
        "berada di belakang karakter tidak ikut hilang walaupun masuk " +
        "radius cone atau end sphere. OFF: ujung membulat seperti dulu."
    )]
    public bool flatEnd = true;

    [Tooltip(
        "Menggeser bidang ujung ke arah kamera, dalam meter. 0 berarti " +
        "bidang melewati titik target (target + Target Offset). Nilai " +
        "positif membuat objek yang menempel tepat di belakang karakter " +
        "tetap utuh. Nilai negatif mendorong bidang ke belakang karakter."
    )]
    public float endPlaneOffset = 0.1f;

    [Header("Detection Settings")]
    public float detectionExtraRadius = 0.5f;

    [Header("Shader Check")]
    public bool onlyAffectConeShader = true;

    [Header("Debug")]
    public bool drawDebug = true;

    private readonly HashSet<Renderer> activeRenderers = new HashSet<Renderer>();
    private readonly HashSet<Renderer> currentRenderers = new HashSet<Renderer>();
    private readonly HashSet<Collider> detectedColliders = new HashSet<Collider>();
    private readonly List<Renderer> cleanupList = new List<Renderer>();

    /*
     * Renderer PCShaders (aset Windhaven) tidak dilubangi lewat
     * MaterialPropertyBlock. Objek Windhaven di-static-batch dan memakai
     * lightmap, dan MaterialPropertyBlock pada renderer seperti itu membuat
     * lightmap terbaca salah sehingga objek tampak kena bayangan permanen.
     * Renderer tersebut cukup ditandai lewat SetShaderUserValue, sedangkan
     * bentuk lubangnya dikirim sebagai variabel global.
     */
    public const uint PCSLitHoleUserBit = 1u << 16;

    private readonly HashSet<Renderer> activePcsRenderers = new HashSet<Renderer>();
    private readonly HashSet<Renderer> currentPcsRenderers = new HashSet<Renderer>();
    private readonly List<Renderer> pcsCleanupList = new List<Renderer>();

    private static readonly int PcsMarkerID = Shader.PropertyToID("_PCSLitHole");

    private static readonly int GlobalConeStartID = Shader.PropertyToID("_LitHoleConeStart");
    private static readonly int GlobalConeEndID = Shader.PropertyToID("_LitHoleConeEnd");
    private static readonly int GlobalConeStartRadiusID = Shader.PropertyToID("_LitHoleConeStartRadius");
    private static readonly int GlobalConeEndRadiusID = Shader.PropertyToID("_LitHoleConeEndRadius");
    private static readonly int GlobalConeSoftnessID = Shader.PropertyToID("_LitHoleConeSoftness");
    private static readonly int GlobalSphereCenterID = Shader.PropertyToID("_LitHoleSphereCenter");
    private static readonly int GlobalSphereRadiusID = Shader.PropertyToID("_LitHoleSphereRadius");
    private static readonly int GlobalSphereScaleID = Shader.PropertyToID("_LitHoleSphereScale");
    private static readonly int GlobalSphereSoftnessID = Shader.PropertyToID("_LitHoleSphereSoftness");

    private MaterialPropertyBlock block;

    private static readonly int ConeStartID = Shader.PropertyToID("_ConeStart");
    private static readonly int ConeEndID = Shader.PropertyToID("_ConeEnd");
    private static readonly int ConeStartRadiusID = Shader.PropertyToID("_ConeStartRadius");
    private static readonly int ConeEndRadiusID = Shader.PropertyToID("_ConeEndRadius");
    private static readonly int ConeSoftnessID = Shader.PropertyToID("_ConeSoftness");

    private static readonly int EndSphereCenterID = Shader.PropertyToID("_EndSphereCenter");
    private static readonly int EndSphereRadiusID = Shader.PropertyToID("_EndSphereRadius");
    private static readonly int EndSphereScaleID = Shader.PropertyToID("_EndSphereScale");
    private static readonly int EndSphereSoftnessID = Shader.PropertyToID("_EndSphereSoftness");

    private void Reset()
    {
        obstacleLayer = LayerMask.GetMask("Obs");
    }

    private void Awake()
    {
        block = new MaterialPropertyBlock();

        if (obstacleLayer.value == 0)
        {
            obstacleLayer = LayerMask.GetMask("Obs");
        }
    }

    private void LateUpdate()
    {
        if (target == null || block == null) return;

        currentRenderers.Clear();
        currentPcsRenderers.Clear();
        detectedColliders.Clear();

        Vector3 coneStart = transform.position;
        Vector3 coneEnd = target.position + targetOffset;

        Vector3 sphereCenter = coneEnd + endSphereOffset;
        Vector3 safeSphereScale = GetSafeSphereScale();

        float safeSphereRadius = useEndSphere ? Mathf.Max(0f, endSphereRadius) : 0f;
        float safeSphereSoftness = Mathf.Max(0f, endSphereSoftness);

        SetGlobalHole(ShaderConeStart(coneStart), ShaderConeEnd(coneEnd), sphereCenter, safeSphereRadius, safeSphereScale, safeSphereSoftness);

        float coneDetectionRadius =
            Mathf.Max(coneStartRadius, coneEndRadius) +
            coneSoftness +
            detectionExtraRadius;

        Collider[] coneObstacles = Physics.OverlapCapsule(
            coneStart,
            coneEnd,
            coneDetectionRadius,
            obstacleLayer,
            QueryTriggerInteraction.Ignore
        );

        for (int i = 0; i < coneObstacles.Length; i++)
        {
            if (coneObstacles[i] != null)
            {
                detectedColliders.Add(coneObstacles[i]);
            }
        }

        if (useEndSphere && safeSphereRadius > 0f)
        {
            float maxScale = Mathf.Max(safeSphereScale.x, safeSphereScale.y, safeSphereScale.z);

            float sphereDetectionRadius =
                safeSphereRadius * maxScale +
                safeSphereSoftness +
                detectionExtraRadius;

            Collider[] sphereObstacles = Physics.OverlapSphere(
                sphereCenter,
                sphereDetectionRadius,
                obstacleLayer,
                QueryTriggerInteraction.Ignore
            );

            for (int i = 0; i < sphereObstacles.Length; i++)
            {
                if (sphereObstacles[i] != null)
                {
                    detectedColliders.Add(sphereObstacles[i]);
                }
            }
        }

        foreach (Collider obstacle in detectedColliders)
        {
            ApplyToObstacle(obstacle, ShaderConeStart(coneStart), ShaderConeEnd(coneEnd), sphereCenter, safeSphereRadius, safeSphereScale, safeSphereSoftness);
        }

        CleanupUnusedRenderers();
    }

    private void ApplyToObstacle(
        Collider obstacle,
        Vector4 coneStart,
        Vector4 coneEnd,
        Vector3 sphereCenter,
        float safeSphereRadius,
        Vector3 safeSphereScale,
        float safeSphereSoftness
    )
    {
        if (obstacle == null) return;

        Renderer[] childRenderers = obstacle.GetComponentsInChildren<Renderer>(true);

        if (childRenderers.Length > 0)
        {
            for (int i = 0; i < childRenderers.Length; i++)
            {
                ApplyConeHole(
                    childRenderers[i],
                    coneStart,
                    coneEnd,
                    sphereCenter,
                    safeSphereRadius,
                    safeSphereScale,
                    safeSphereSoftness
                );
            }
        }
        else
        {
            Renderer parentRenderer = obstacle.GetComponentInParent<Renderer>();

            if (parentRenderer != null)
            {
                ApplyConeHole(
                    parentRenderer,
                    coneStart,
                    coneEnd,
                    sphereCenter,
                    safeSphereRadius,
                    safeSphereScale,
                    safeSphereSoftness
                );
            }
        }
    }

    private void ApplyConeHole(
        Renderer renderer,
        Vector4 coneStart,
        Vector4 coneEnd,
        Vector3 sphereCenter,
        float safeSphereRadius,
        Vector3 safeSphereScale,
        float safeSphereSoftness
    )
    {
        if (renderer == null) return;

        if (RendererUsesPcsLitHole(renderer))
        {
            if (!SupportsUserValue(renderer)) return;

            currentPcsRenderers.Add(renderer);

            if (activePcsRenderers.Add(renderer))
            {
                SetUserValue(
                    renderer,
                    GetUserValue(renderer) | PCSLitHoleUserBit
                );
            }

            return;
        }

        if (onlyAffectConeShader && !RendererHasConeProperty(renderer))
        {
            return;
        }

        currentRenderers.Add(renderer);
        activeRenderers.Add(renderer);

        renderer.GetPropertyBlock(block);

        block.SetVector(ConeStartID, coneStart);
        block.SetVector(ConeEndID, coneEnd);
        block.SetFloat(ConeStartRadiusID, coneStartRadius);
        block.SetFloat(ConeEndRadiusID, coneEndRadius);
        block.SetFloat(ConeSoftnessID, coneSoftness);

        block.SetVector(EndSphereCenterID, sphereCenter);
        block.SetFloat(EndSphereRadiusID, safeSphereRadius);
        block.SetVector(EndSphereScaleID, safeSphereScale);
        block.SetFloat(EndSphereSoftnessID, safeSphereSoftness);

        renderer.SetPropertyBlock(block);
    }

    private void CleanupUnusedRenderers()
    {
        cleanupList.Clear();

        foreach (Renderer renderer in activeRenderers)
        {
            if (renderer == null)
            {
                cleanupList.Add(renderer);
                continue;
            }

            if (!currentRenderers.Contains(renderer))
            {
                ResetRenderer(renderer);
                cleanupList.Add(renderer);
            }
        }

        for (int i = 0; i < cleanupList.Count; i++)
        {
            activeRenderers.Remove(cleanupList[i]);
        }

        pcsCleanupList.Clear();

        foreach (Renderer renderer in activePcsRenderers)
        {
            if (renderer == null)
            {
                pcsCleanupList.Add(renderer);
                continue;
            }

            if (!currentPcsRenderers.Contains(renderer))
            {
                ClearPcsMark(renderer);
                pcsCleanupList.Add(renderer);
            }
        }

        for (int i = 0; i < pcsCleanupList.Count; i++)
        {
            activePcsRenderers.Remove(pcsCleanupList[i]);
        }
    }

    // Shader membaca w pada posisi awal cone sebagai tanda ujung rata,
    // dan w pada posisi ujung sebagai pergeseran bidang ujungnya.
    private Vector4 ShaderConeStart(Vector3 coneStart)
    {
        return new Vector4(coneStart.x, coneStart.y, coneStart.z, flatEnd ? 1f : 0f);
    }

    private Vector4 ShaderConeEnd(Vector3 coneEnd)
    {
        return new Vector4(coneEnd.x, coneEnd.y, coneEnd.z, flatEnd ? endPlaneOffset : 0f);
    }

    private static void ClearPcsMark(Renderer renderer)
    {
        if (renderer == null) return;

        SetUserValue(
            renderer,
            GetUserValue(renderer) & ~PCSLitHoleUserBit
        );
    }

    // Shader user value hanya tersedia di MeshRenderer dan SkinnedMeshRenderer.
    private static bool SupportsUserValue(Renderer renderer)
    {
        return renderer is MeshRenderer || renderer is SkinnedMeshRenderer;
    }

    private static uint GetUserValue(Renderer renderer)
    {
        if (renderer is MeshRenderer meshRenderer) return meshRenderer.GetShaderUserValue();
        if (renderer is SkinnedMeshRenderer skinnedRenderer) return skinnedRenderer.GetShaderUserValue();
        return 0u;
    }

    private static void SetUserValue(Renderer renderer, uint value)
    {
        if (renderer is MeshRenderer meshRenderer) meshRenderer.SetShaderUserValue(value);
        else if (renderer is SkinnedMeshRenderer skinnedRenderer) skinnedRenderer.SetShaderUserValue(value);
    }

    private static bool RendererUsesPcsLitHole(Renderer renderer)
    {
        Material[] materials = renderer.sharedMaterials;

        for (int i = 0; i < materials.Length; i++)
        {
            if (materials[i] != null && materials[i].HasProperty(PcsMarkerID))
            {
                return true;
            }
        }

        return false;
    }

    private void SetGlobalHole(
        Vector4 coneStart,
        Vector4 coneEnd,
        Vector3 sphereCenter,
        float sphereRadius,
        Vector3 sphereScale,
        float sphereSoftness
    )
    {
        Shader.SetGlobalVector(GlobalConeStartID, coneStart);
        Shader.SetGlobalVector(GlobalConeEndID, coneEnd);
        Shader.SetGlobalFloat(GlobalConeStartRadiusID, coneStartRadius);
        Shader.SetGlobalFloat(GlobalConeEndRadiusID, coneEndRadius);
        Shader.SetGlobalFloat(GlobalConeSoftnessID, coneSoftness);

        Shader.SetGlobalVector(GlobalSphereCenterID, sphereCenter);
        Shader.SetGlobalFloat(GlobalSphereRadiusID, sphereRadius);
        Shader.SetGlobalVector(GlobalSphereScaleID, sphereScale);
        Shader.SetGlobalFloat(GlobalSphereSoftnessID, sphereSoftness);
    }

    private static void ClearGlobalHole()
    {
        Shader.SetGlobalFloat(GlobalConeStartRadiusID, 0f);
        Shader.SetGlobalFloat(GlobalConeEndRadiusID, 0f);
        Shader.SetGlobalFloat(GlobalSphereRadiusID, 0f);
    }

    private void ResetRenderer(Renderer renderer)
    {
        if (renderer == null) return;

        /*
         * Blok properti dilepas sepenuhnya, bukan sekadar diisi 0. Renderer
         * yang masih menyimpan MaterialPropertyBlock tetap keluar dari jalur
         * render normalnya, dan pada objek static yang di-lightmap efeknya
         * terlihat seperti bayangan yang menempel permanen.
         */
        renderer.SetPropertyBlock(null);
    }

    private bool RendererHasConeProperty(Renderer renderer)
    {
        if (renderer == null) return false;

        Material[] materials = renderer.sharedMaterials;

        for (int i = 0; i < materials.Length; i++)
        {
            Material material = materials[i];

            if (material == null) continue;

            if (material.HasProperty(ConeStartID) &&
                material.HasProperty(ConeEndID) &&
                material.HasProperty(ConeStartRadiusID) &&
                material.HasProperty(ConeEndRadiusID) &&
                material.HasProperty(ConeSoftnessID) &&
                material.HasProperty(EndSphereCenterID) &&
                material.HasProperty(EndSphereRadiusID) &&
                material.HasProperty(EndSphereScaleID) &&
                material.HasProperty(EndSphereSoftnessID))
            {
                return true;
            }
        }

        return false;
    }

    private Vector3 GetSafeSphereScale()
    {
        return new Vector3(
            Mathf.Max(0.0001f, Mathf.Abs(endSphereScale.x)),
            Mathf.Max(0.0001f, Mathf.Abs(endSphereScale.y)),
            Mathf.Max(0.0001f, Mathf.Abs(endSphereScale.z))
        );
    }

    private void OnDisable()
    {
        foreach (Renderer renderer in activeRenderers)
        {
            if (renderer != null)
            {
                ResetRenderer(renderer);
            }
        }

        activeRenderers.Clear();
        currentRenderers.Clear();
        detectedColliders.Clear();
        cleanupList.Clear();

        foreach (Renderer renderer in activePcsRenderers)
        {
            ClearPcsMark(renderer);
        }

        activePcsRenderers.Clear();
        currentPcsRenderers.Clear();
        pcsCleanupList.Clear();

        ClearGlobalHole();
    }

    private void OnDrawGizmosSelected()
    {
        if (!drawDebug || target == null) return;

        Vector3 coneStart = transform.position;
        Vector3 coneEnd = target.position + targetOffset;

        Vector3 sphereCenter = coneEnd + endSphereOffset;
        Vector3 safeSphereScale = GetSafeSphereScale();

        Gizmos.color = Color.yellow;
        Gizmos.DrawLine(coneStart, coneEnd);

        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(coneStart, coneStartRadius);
        Gizmos.DrawWireSphere(coneEnd, coneEndRadius);

        DrawConeDebug(coneStart, coneEnd, coneStartRadius, coneEndRadius);

        if (useEndSphere && endSphereRadius > 0f)
        {
            Gizmos.color = Color.magenta;

            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(sphereCenter, Quaternion.identity, safeSphereScale);
            Gizmos.DrawWireSphere(Vector3.zero, endSphereRadius);
            Gizmos.matrix = oldMatrix;
        }

#if UNITY_EDITOR
        // Piring ujung: semua yang berada di belakang bidang ini tetap utuh.
        Vector3 axis = coneEnd - coneStart;

        if (flatEnd && axis.sqrMagnitude > 0.0001f)
        {
            Vector3 normal = axis.normalized;
            Vector3 plateCenter = coneEnd - normal * endPlaneOffset;
            float plateRadius = Mathf.Max(coneEndRadius, useEndSphere ? endSphereRadius : 0f);

            UnityEditor.Handles.color = new Color(0.3f, 1f, 0.6f, 0.9f);
            UnityEditor.Handles.DrawWireDisc(plateCenter, normal, plateRadius);
            UnityEditor.Handles.color = new Color(0.3f, 1f, 0.6f, 0.12f);
            UnityEditor.Handles.DrawSolidDisc(plateCenter, normal, plateRadius);
        }
#endif
    }

    private void DrawConeDebug(Vector3 start, Vector3 end, float startRadius, float endRadius)
    {
        Vector3 direction = end - start;

        if (direction.sqrMagnitude <= 0.0001f) return;

        Quaternion rotation = Quaternion.LookRotation(direction.normalized, Vector3.up);

        Vector3 startRight = rotation * Vector3.right * startRadius;
        Vector3 startUp = rotation * Vector3.up * startRadius;

        Vector3 endRight = rotation * Vector3.right * endRadius;
        Vector3 endUp = rotation * Vector3.up * endRadius;

        Gizmos.color = Color.cyan;

        Gizmos.DrawLine(start + startRight, end + endRight);
        Gizmos.DrawLine(start - startRight, end - endRight);
        Gizmos.DrawLine(start + startUp, end + endUp);
        Gizmos.DrawLine(start - startUp, end - endUp);
    }
}
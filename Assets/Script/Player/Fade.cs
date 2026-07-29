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
        detectedColliders.Clear();

        Vector3 coneStart = transform.position;
        Vector3 coneEnd = target.position + targetOffset;

        Vector3 sphereCenter = coneEnd + endSphereOffset;
        Vector3 safeSphereScale = GetSafeSphereScale();

        float safeSphereRadius = useEndSphere ? Mathf.Max(0f, endSphereRadius) : 0f;
        float safeSphereSoftness = Mathf.Max(0f, endSphereSoftness);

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
            ApplyToObstacle(obstacle, coneStart, coneEnd, sphereCenter, safeSphereRadius, safeSphereScale, safeSphereSoftness);
        }

        CleanupUnusedRenderers();
    }

    private void ApplyToObstacle(
        Collider obstacle,
        Vector3 coneStart,
        Vector3 coneEnd,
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
        Vector3 coneStart,
        Vector3 coneEnd,
        Vector3 sphereCenter,
        float safeSphereRadius,
        Vector3 safeSphereScale,
        float safeSphereSoftness
    )
    {
        if (renderer == null) return;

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
    }

    private void ResetRenderer(Renderer renderer)
    {
        if (renderer == null || block == null) return;

        renderer.GetPropertyBlock(block);

        block.SetVector(ConeStartID, Vector4.zero);
        block.SetVector(ConeEndID, Vector4.zero);
        block.SetFloat(ConeStartRadiusID, 0f);
        block.SetFloat(ConeEndRadiusID, 0f);
        block.SetFloat(ConeSoftnessID, 0f);

        block.SetVector(EndSphereCenterID, Vector4.zero);
        block.SetFloat(EndSphereRadiusID, 0f);
        block.SetVector(EndSphereScaleID, Vector4.one);
        block.SetFloat(EndSphereSoftnessID, 0f);

        renderer.SetPropertyBlock(block);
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
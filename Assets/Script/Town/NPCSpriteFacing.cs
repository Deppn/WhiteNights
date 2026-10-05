using UnityEngine;

/// <summary>NPC animation directions use the rendered camera, independently of movement input.</summary>
public static class NPCSpriteFacing
{
    private static Camera ViewCamera
    {
        get
        {
            var camera = Camera.main;
            if (camera == null && OctopathCamera.Instance != null)
                camera = OctopathCamera.Instance.GetComponentInChildren<Camera>();
            return camera;
        }
    }

    public static Vector3 WorldToView(Vector3 direction, bool cardinal = false)
    {
        direction.y = 0f;
        var camera = ViewCamera;
        Vector3 view;
        if (camera == null) view = OctopathCamera.WorldToView(direction);
        else
        {
            Vector3 right = camera.transform.right; right.y = 0f;
            if (right.sqrMagnitude < 0.0001f) return Vector3.zero;
            right.Normalize();
            Vector3 away = Vector3.Cross(right, Vector3.up);
            view = new Vector3(Vector3.Dot(direction, right), 0f, Vector3.Dot(direction, away));
        }
        if (!cardinal || view.sqrMagnitude < 0.0001f) return view;
        return Mathf.Abs(view.x) > Mathf.Abs(view.z)
            ? new Vector3(Mathf.Sign(view.x), 0f, 0f)
            : new Vector3(0f, 0f, Mathf.Sign(view.z));
    }

    public static void ApplyFlip(SpriteRenderer sprite, Vector3 view, bool sideFacesLeft)
    {
        if (sprite == null || view.sqrMagnitude < 0.0001f) return;
        if (Mathf.Abs(view.x) <= Mathf.Abs(view.z)) { sprite.flipX = false; return; }
        bool flip = sideFacesLeft ? view.x > 0f : view.x < 0f;
        var camera = ViewCamera;
        // A sprite seen from its back or mirrored by its parent reverses its X axis.
        if (camera != null && Vector3.Dot(sprite.transform.TransformVector(Vector3.right), camera.transform.right) < 0f)
            flip = !flip;
        sprite.flipX = flip;
    }

    public static void SetFloat(Animator animator, string name, float value)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        foreach (var parameter in animator.parameters)
            if (parameter.type == AnimatorControllerParameterType.Float && parameter.name == name)
            { animator.SetFloat(name, value); return; }
    }
}

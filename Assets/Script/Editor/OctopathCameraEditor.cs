using UnityEditor;
using UnityEngine;

/// <summary>
/// Inspector OctopathCamera dengan mode edit bola Wall Clipping di Scene
/// view, mirip tombol Edit Collider pada collider bawaan Unity.
/// </summary>
[CustomEditor(typeof(OctopathCamera))]
public sealed class OctopathCameraEditor : Editor
{
    private static readonly Color SphereColor = new Color(1f, 0.6f, 0.1f);
    private static readonly Color PivotColor = new Color(0.2f, 0.8f, 1f);

    private bool editClippingShape;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        EditorGUILayout.Space();

        bool next = GUILayout.Toggle(
            editClippingShape,
            "Edit Bola Wall Clipping di Scene",
            "Button"
        );

        if (next != editClippingShape)
        {
            editClippingShape = next;
            Tools.hidden = next;
            SceneView.RepaintAll();
        }

        if (editClippingShape)
        {
            EditorGUILayout.HelpBox(
                "Bola oranye = bola kamera. Tarik titik di tepinya untuk " +
                "mengubah Collision Radius, geser panahnya untuk mengubah " +
                "Collision Sphere Offset.\n" +
                "Titik biru = pivot di karakter (Collision Pivot Offset), " +
                "hanya muncul saat kamera sudah punya target.\n" +
                "Keduanya ikut berputar bersama kamera.",
                MessageType.Info
            );
        }
    }

    private void OnDisable()
    {
        if (editClippingShape)
        {
            Tools.hidden = false;
        }
    }

    private void OnSceneGUI()
    {
        if (!editClippingShape)
        {
            return;
        }

        OctopathCamera camera = (OctopathCamera)target;
        Transform cameraTransform = camera.transform;
        Vector3 center = camera.CollisionSphereCenter;

        Handles.color = SphereColor;

        EditorGUI.BeginChangeCheck();

        float radius = Handles.RadiusHandle(
            cameraTransform.rotation,
            center,
            camera.collisionRadius
        );

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(camera, "Ubah Radius Bola Kamera");
            camera.collisionRadius = Mathf.Max(0.01f, radius);
        }

        EditorGUI.BeginChangeCheck();

        Vector3 movedCenter = Handles.PositionHandle(
            center,
            cameraTransform.rotation
        );

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(camera, "Geser Bola Kamera");
            camera.collisionSphereOffset =
                Quaternion.Inverse(cameraTransform.rotation) *
                (movedCenter - cameraTransform.position);
        }

        Handles.Label(
            center + Vector3.up * (camera.collisionRadius + 0.1f),
            "Bola Kamera"
        );

        Transform active = camera.ActiveTarget;

        if (active == null)
        {
            return;
        }

        Quaternion pivotRotation = camera.CollisionPivotRotation;
        Vector3 pivot = camera.CollisionPivot(active);

        Handles.color = PivotColor;
        Handles.DrawDottedLine(pivot, center, 4f);
        Handles.SphereHandleCap(
            0,
            pivot,
            Quaternion.identity,
            HandleUtility.GetHandleSize(pivot) * 0.12f,
            EventType.Repaint
        );

        EditorGUI.BeginChangeCheck();

        Vector3 movedPivot = Handles.PositionHandle(pivot, pivotRotation);

        if (EditorGUI.EndChangeCheck())
        {
            Undo.RecordObject(camera, "Geser Pivot Wall Clipping");
            camera.collisionPivotOffset =
                Quaternion.Inverse(pivotRotation) *
                (movedPivot - active.position);
        }

        Handles.Label(pivot + Vector3.up * 0.25f, "Pivot Wall Clipping");
    }
}

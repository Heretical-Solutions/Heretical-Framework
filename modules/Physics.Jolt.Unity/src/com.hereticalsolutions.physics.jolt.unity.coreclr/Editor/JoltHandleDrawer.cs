#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity.Editor
{
    public static class JoltHandleDrawer
    {
        public static void DrawShape(Transform transform, IShapeData shapeData, JoltColliderShapeType shapeType)
        {
            switch (shapeType)
            {
                case JoltColliderShapeType.Box:
                    DrawBoxHandle(transform, (BoxShapeData)shapeData);
                    break;
                case JoltColliderShapeType.Sphere:
                    DrawSphereHandle(transform, (SphereShapeData)shapeData);
                    break;
                case JoltColliderShapeType.Capsule:
                    DrawCapsuleHandle(transform, (CapsuleShapeData)shapeData);
                    break;
                case JoltColliderShapeType.Cylinder:
                    DrawCylinderHandle(transform, (CylinderShapeData)shapeData);
                    break;
            }
        }

        private static void DrawBoxHandle(Transform transform, BoxShapeData data)
        {
            Handles.matrix = Matrix4x4.TRS(data.Center, data.Rotation, Vector3.one);

            EditorGUI.BeginChangeCheck();
            var bounds = new Bounds(Vector3.zero, data.HalfExtent * 2f);

            var newHalfExtent = Handles.DoScaleHandle(
                data.HalfExtent,
                Vector3.zero,
                UnityEngine.Quaternion.identity,
                HandleUtility.GetHandleSize(Vector3.zero));

            Handles.DrawWireCube(Vector3.zero, data.HalfExtent * 2f);
            Handles.matrix = Matrix4x4.identity;
        }

        private static void DrawSphereHandle(Transform transform, SphereShapeData data)
        {
            Handles.matrix = Matrix4x4.TRS(data.Center, UnityEngine.Quaternion.identity, Vector3.one);

            var newRadius = Handles.RadiusHandle(
                UnityEngine.Quaternion.identity,
                Vector3.zero,
                data.Radius);

            Handles.DrawWireDisc(Vector3.zero, Vector3.up, data.Radius);
            Handles.DrawWireDisc(Vector3.zero, Vector3.right, data.Radius);
            Handles.DrawWireDisc(Vector3.zero, Vector3.forward, data.Radius);
            Handles.matrix = Matrix4x4.identity;
        }

        private static void DrawCapsuleHandle(Transform transform, CapsuleShapeData data)
        {
            UnityEngine.Quaternion rotation = data.Rotation;
            switch (data.Axis)
            {
                case CapsuleAxis.X:
                    rotation *= UnityEngine.Quaternion.Euler(0, 0, 90);
                    break;
                case CapsuleAxis.Z:
                    rotation *= UnityEngine.Quaternion.Euler(90, 0, 0);
                    break;
            }

            Handles.matrix = Matrix4x4.TRS(data.Center, rotation, Vector3.one);

            float halfHeight = data.Height * 0.5f;

            var top = Vector3.up * halfHeight;
            var bottom = Vector3.down * halfHeight;

            var newTop = Handles.PositionHandle(top, UnityEngine.Quaternion.identity);
            var newBottom = Handles.PositionHandle(bottom, UnityEngine.Quaternion.identity);

            Handles.DrawWireArc(top, Vector3.up, Vector3.right, 360, data.Radius);
            Handles.DrawWireArc(bottom, Vector3.up, Vector3.right, 360, data.Radius);

            float angleStep = 360f / 16;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * data.Radius;
                Handles.DrawLine(bottom + offset, top + offset);
            }

            Handles.matrix = Matrix4x4.identity;
        }

        private static void DrawCylinderHandle(Transform transform, CylinderShapeData data)
        {
            Handles.matrix = Matrix4x4.TRS(data.Center, data.Rotation, Vector3.one);

            float halfHeight = data.Height * 0.5f;

            var top = Vector3.up * halfHeight;
            var bottom = Vector3.down * halfHeight;

            Handles.DrawWireArc(top, Vector3.up, Vector3.right, 360, data.Radius);
            Handles.DrawWireArc(bottom, Vector3.up, Vector3.right, 360, data.Radius);

            float angleStep = 360f / 16;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                Vector3 point = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * data.Radius;
                Handles.DrawLine(point + Vector3.up * halfHeight, point + Vector3.down * halfHeight);
            }

            Handles.matrix = Matrix4x4.identity;
        }

        public static void DrawShapeGizmo(IShapeData shapeData)
        {
            JoltGizmoDrawer.DrawShape(shapeData);
        }
    }
}
#endif

using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public static class JoltGizmoDrawer
    {
        public static void DrawShape(IShapeData shapeData)
        {
            if (shapeData is BoxShapeData box)
                DrawBox(box);
            else if (shapeData is SphereShapeData sphere)
                DrawSphere(sphere);
            else if (shapeData is CapsuleShapeData capsule)
                DrawCapsule(capsule);
            else if (shapeData is CylinderShapeData cylinder)
                DrawCylinder(cylinder);
        }

        public static void DrawBox(BoxShapeData data)
        {
            var previousMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(data.Center, data.Rotation, Vector3.one);

            Gizmos.color = Color.green;
            Gizmos.DrawWireCube(Vector3.zero, data.HalfExtent * 2f);

            Gizmos.matrix = previousMatrix;
        }

        public static void DrawSphere(SphereShapeData data)
        {
            var previousMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(data.Center, UnityEngine.Quaternion.identity, Vector3.one);

            Gizmos.color = Color.green;
            Gizmos.DrawWireSphere(Vector3.zero, data.Radius);

            Gizmos.matrix = previousMatrix;
        }

        public static void DrawCapsule(CapsuleShapeData data)
        {
            var previousMatrix = Gizmos.matrix;
            var previousColor = Gizmos.color;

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

            Gizmos.matrix = Matrix4x4.TRS(data.Center, rotation, Vector3.one);

            float halfHeight = data.Height * 0.5f;
            float radius = data.Radius;

            Vector3 topCenter = Vector3.up * halfHeight;
            Vector3 bottomCenter = Vector3.down * halfHeight;

            Gizmos.color = Color.green;

            Gizmos.DrawWireSphere(topCenter, radius);
            Gizmos.DrawWireSphere(bottomCenter, radius);

            DrawWireCapsuleBody(topCenter, bottomCenter, radius);

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;
        }

        private static void DrawWireCapsuleBody(Vector3 topCenter, Vector3 bottomCenter, float radius)
        {
            float angleStep = 360f / 16;

            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                Vector3 offset = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;

                Gizmos.DrawLine(bottomCenter + offset, topCenter + offset);
            }
        }

        public static void DrawCylinder(CylinderShapeData data)
        {
            var previousMatrix = Gizmos.matrix;
            var previousColor = Gizmos.color;

            Gizmos.matrix = Matrix4x4.TRS(data.Center, data.Rotation, Vector3.one);

            float halfHeight = data.Height * 0.5f;
            float radius = data.Radius;

            Gizmos.color = Color.green;

            DrawWireCircle(Vector3.up * halfHeight, radius);
            DrawWireCircle(Vector3.down * halfHeight, radius);

            float angleStep = 360f / 16;
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f * Mathf.Deg2Rad;
                Vector3 point = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)) * radius;
                Gizmos.DrawLine(point + Vector3.up * halfHeight, point + Vector3.down * halfHeight);
            }

            Gizmos.color = previousColor;
            Gizmos.matrix = previousMatrix;
        }

        private static void DrawWireCircle(Vector3 center, float radius, int segments = 32)
        {
            float angleStep = 360f / segments * Mathf.Deg2Rad;
            Vector3 prevPoint = center + new Vector3(radius, 0, 0);

            for (int i = 1; i <= segments; i++)
            {
                float angle = i * angleStep;
                Vector3 nextPoint = center + new Vector3(Mathf.Cos(angle) * radius, 0, Mathf.Sin(angle) * radius);
                Gizmos.DrawLine(prevPoint, nextPoint);
                prevPoint = nextPoint;
            }
        }
    }
}

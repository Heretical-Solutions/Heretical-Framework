using HereticalSolutions.Physics.Jolt;
using UnityEngine;

namespace HereticalSolutions.Physics.Jolt.Unity
{
    public enum JoltColliderShapeType
    {
        Box,
        Sphere,
        Capsule,
        Cylinder,
        Mesh,
        Compound
    }

    public class JoltColliderComponent : MonoBehaviour
    {
        [Header("Shape Settings")]
        [SerializeField] private JoltColliderShapeType shapeType = JoltColliderShapeType.Box;

        [Header("Box")]
        [SerializeField] private Vector3 boxHalfExtent = new Vector3(0.5f, 0.5f, 0.5f);

        [Header("Sphere")]
        [SerializeField] private float sphereRadius = 0.5f;

        [Header("Capsule")]
        [SerializeField] private float capsuleHalfHeight = 1.0f;
        [SerializeField] private float capsuleRadius = 0.5f;
        [SerializeField] private CapsuleAxis capsuleAxis = CapsuleAxis.Y;

        [Header("Cylinder")]
        [SerializeField] private float cylinderHalfHeight = 1.0f;
        [SerializeField] private float cylinderRadius = 0.5f;

        [Header("Mesh")]
        [SerializeField] private Mesh sourceMesh;

        private IJoltCollisionShape shape;
        private JoltColliderShapeType cachedShapeType;

        public IJoltCollisionShape Shape => shape;
        public IShapeData ShapeData => GetShapeData();
        public JoltColliderShapeType CurrentShapeType => shapeType;

        private void Awake()
        {
            CreateShape();
        }

        private void OnDestroy()
        {
            shape?.Dispose();
            shape = null;
        }

        public void CreateShape()
        {
            shape?.Dispose();
            shape = null;

            switch (shapeType)
            {
                case JoltColliderShapeType.Box:
                    shape = new JoltBoxShape(
                        JoltConversionHelpers.ToNumerics(boxHalfExtent));
                    break;

                case JoltColliderShapeType.Sphere:
                    shape = new JoltSphereShape(sphereRadius);
                    break;

                case JoltColliderShapeType.Capsule:
                    shape = CreateCapsuleShape();
                    break;

                case JoltColliderShapeType.Cylinder:
                    shape = new JoltCylinderShape(cylinderHalfHeight, cylinderRadius);
                    break;

                case JoltColliderShapeType.Mesh:
                    shape = CreateMeshShape();
                    break;

                case JoltColliderShapeType.Compound:
                    shape = new JoltCompoundShape();
                    break;
            }

            cachedShapeType = shapeType;
        }

        private IJoltCollisionShape CreateCapsuleShape()
        {
            float halfHeight, radius;
            GetCapsuleDimensionsFromAxis(out halfHeight, out radius);
            return new JoltCapsuleShape(halfHeight, radius);
        }

        private IJoltCollisionShape CreateMeshShape()
        {
            var mesh = sourceMesh;
            if (mesh == null)
            {
                var meshFilter = GetComponent<MeshFilter>();
                if (meshFilter != null)
                    mesh = meshFilter.sharedMesh;
            }

            if (mesh == null)
                return null;

            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var indexedTriangles = new JoltPhysicsSharp.IndexedTriangle[triangles.Length / 3];
            for (int i = 0; i < triangles.Length; i += 3)
            {
                indexedTriangles[i / 3] = new JoltPhysicsSharp.IndexedTriangle(
                    (uint)triangles[i],
                    (uint)triangles[i + 1],
                    (uint)triangles[i + 2]);
            }

            var joltVertices = new System.Numerics.Vector3[vertices.Length];
            for (int i = 0; i < vertices.Length; i++)
            {
                joltVertices[i] = new System.Numerics.Vector3(vertices[i].x, vertices[i].y, vertices[i].z);
            }

            return new JoltMeshShape(joltVertices, indexedTriangles);
        }

        public IShapeData GetShapeData()
        {
            switch (shapeType)
            {
                case JoltColliderShapeType.Box:
                    return new BoxShapeData
                    {
                        HalfExtent = boxHalfExtent,
                        Center = transform.position,
                        Rotation = transform.rotation
                    };

                case JoltColliderShapeType.Sphere:
                    return new SphereShapeData
                    {
                        Radius = sphereRadius,
                        Center = transform.position
                    };

                case JoltColliderShapeType.Capsule:
                    float halfHeight, radius;
                    GetCapsuleDimensionsFromAxis(out halfHeight, out radius);
                    var capsuleData = new CapsuleShapeData
                    {
                        Radius = radius,
                        Height = halfHeight * 2f,
                        Center = transform.position,
                        Rotation = transform.rotation,
                        Axis = capsuleAxis
                    };
                    return capsuleData;

                case JoltColliderShapeType.Cylinder:
                    return new CylinderShapeData
                    {
                        Radius = cylinderRadius,
                        Height = cylinderHalfHeight * 2f,
                        Center = transform.position,
                        Rotation = transform.rotation
                    };

                default:
                    return null;
            }
        }

        private void GetCapsuleDimensionsFromAxis(out float halfHeight, out float radius)
        {
            radius = capsuleRadius;
            switch (capsuleAxis)
            {
                case CapsuleAxis.X:
                    halfHeight = transform.localScale.x * capsuleHalfHeight;
                    radius *= Mathf.Max(transform.localScale.y, transform.localScale.z);
                    break;
                case CapsuleAxis.Y:
                    halfHeight = transform.localScale.y * capsuleHalfHeight;
                    radius *= Mathf.Max(transform.localScale.x, transform.localScale.z);
                    break;
                case CapsuleAxis.Z:
                default:
                    halfHeight = transform.localScale.z * capsuleHalfHeight;
                    radius *= Mathf.Max(transform.localScale.x, transform.localScale.y);
                    break;
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (!enabled)
                return;

            var shapeData = GetShapeData();
            if (shapeData == null)
                return;

            var previousColor = Gizmos.color;
            Gizmos.color = Color.green;

            JoltGizmoDrawer.DrawShape(shapeData);

            Gizmos.color = previousColor;
        }
    }

    public enum CapsuleAxis
    {
        X,
        Y,
        Z
    }

    public interface IShapeData { }

    public struct BoxShapeData : IShapeData
    {
        public Vector3 HalfExtent;
        public Vector3 Center;
        public UnityEngine.Quaternion Rotation;
    }

    public struct SphereShapeData : IShapeData
    {
        public float Radius;
        public Vector3 Center;
    }

    public struct CapsuleShapeData : IShapeData
    {
        public float Radius;
        public float Height;
        public Vector3 Center;
        public UnityEngine.Quaternion Rotation;
        public CapsuleAxis Axis;
    }

    public struct CylinderShapeData : IShapeData
    {
        public float Radius;
        public float Height;
        public Vector3 Center;
        public UnityEngine.Quaternion Rotation;
    }
}

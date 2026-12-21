using System;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltMeshShape : IJoltCollisionShape
    {
        private MeshShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Mesh;
        public MeshShape NativeShape => shape;

        public JoltMeshShape(Vector3[] vertices, IndexedTriangle[] triangles)
        {
            var settings = new MeshShapeSettings(vertices.AsSpan(), triangles.AsSpan());
            shape = new MeshShape(settings);
            settings.Dispose();
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();
    }
}

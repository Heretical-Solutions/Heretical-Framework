using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltBoxShape : IJoltCollisionShape
    {
        private BoxShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Box;
        public BoxShape NativeShape => shape;

        public JoltBoxShape(Vector3 halfExtent, float convexRadius = 0.05f)
        {
            shape = new BoxShape(halfExtent, convexRadius);
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();

        public Vector3 HalfExtent => shape?.HalfExtent ?? Vector3.Zero;
        public float ConvexRadius => shape?.ConvexRadius ?? 0f;
    }
}

using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltCylinderShape : IJoltCollisionShape
    {
        private CylinderShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Cylinder;
        public CylinderShape NativeShape => shape;

        public JoltCylinderShape(float halfHeight, float radius)
        {
            shape = new CylinderShape(halfHeight, radius);
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();

        public float Radius => shape?.Radius ?? 0f;
        public float HalfHeight => shape?.HalfHeight ?? 0f;
    }
}

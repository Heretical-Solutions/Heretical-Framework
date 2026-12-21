using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltCapsuleShape : IJoltCollisionShape
    {
        private CapsuleShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Capsule;
        public CapsuleShape NativeShape => shape;

        public JoltCapsuleShape(float halfHeightOfCylinder, float radius)
        {
            shape = new CapsuleShape(halfHeightOfCylinder, radius);
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();

        public float Radius => shape?.Radius ?? 0f;
        public float HalfHeightOfCylinder => shape?.HalfHeightOfCylinder ?? 0f;
    }
}

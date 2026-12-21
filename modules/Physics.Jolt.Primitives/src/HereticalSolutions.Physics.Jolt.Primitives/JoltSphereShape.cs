using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltSphereShape : IJoltCollisionShape
    {
        private SphereShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Sphere;
        public SphereShape NativeShape => shape;

        public JoltSphereShape(float radius)
        {
            shape = new SphereShape(radius);
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();

        public float Radius => shape?.Radius ?? 0f;
    }
}

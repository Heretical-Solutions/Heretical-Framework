using System.Numerics;

namespace HereticalSolutions.Physics.Jolt
{
    public interface IJoltCollisionShape
    {
        JoltShapeType ShapeType { get; }
        object GetUnderlyingShape();
        void Dispose();
    }
}

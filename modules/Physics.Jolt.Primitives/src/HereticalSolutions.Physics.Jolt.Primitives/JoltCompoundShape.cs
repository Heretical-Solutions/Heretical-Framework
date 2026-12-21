using System;
using System.Numerics;
using JoltPhysicsSharp;

namespace HereticalSolutions.Physics.Jolt
{
    public class JoltCompoundShape : IJoltCollisionShape
    {
        private MutableCompoundShape shape;

        public JoltShapeType ShapeType => JoltShapeType.Compound;
        public MutableCompoundShape NativeShape => shape;

        public JoltCompoundShape()
        {
            var settings = new MutableCompoundShapeSettings();
            shape = new MutableCompoundShape(settings);
            settings.Dispose();
        }

        public uint AddShape(Vector3 position, Quaternion rotation, Shape child, uint userData = 0)
        {
            return shape.AddShape(position, rotation, child, userData);
        }

        public void RemoveShape(uint index)
        {
            shape.RemoveShape(index);
        }

        public void ModifyShape(uint index, Vector3 position, Quaternion rotation, Shape newShape)
        {
            shape.ModifyShape(index, position, rotation, newShape);
        }

        public void AdjustCenterOfMass()
        {
            shape.AdjustCenterOfMass();
        }

        public object GetUnderlyingShape() => shape;
        public void Dispose() => shape?.Dispose();
    }
}

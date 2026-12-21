namespace HereticalSolutions.Physics.Jolt
{
    public enum JoltMotionType
    {
        Static = 0,
        Kinematic = 1,
        Dynamic = 2
    }

    public enum JoltActivationMode
    {
        Activate = 0,
        DontActivate = 1
    }

    public enum JoltMotionQuality
    {
        Discrete = 0,
        LinearCast = 1
    }

    public enum JoltShapeType
    {
        Box,
        Sphere,
        Capsule,
        Cylinder,
        Mesh,
        ConvexHull,
        Plane,
        Compound
    }
}

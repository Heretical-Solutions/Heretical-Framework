using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Per-face texture coordinate axes (Valve 220 model).
    /// UAxis/VAxis store the axis direction in xyz and the shift in w.
    /// </summary>
    public struct UvAxes
    {
        public Vector4 UAxis;
        public Vector4 VAxis;
        public float Rotation;   // degrees
        public Vector2 Scale;    // texels per world unit

        public static UvAxes Default => new UvAxes
        {
            UAxis = new Vector4(1, 0, 0, 0),
            VAxis = new Vector4(0, -1, 0, 0),
            Rotation = 0f,
            Scale = new Vector2(1f, 1f),
        };
    }
}

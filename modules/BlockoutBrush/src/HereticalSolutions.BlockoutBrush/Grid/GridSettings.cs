using System;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>Power-of-two grid with hotkey cycling.</summary>
    public sealed class GridSettings
    {
        public int Power = 4;                     // size = 2^Power
        public float Size => MathF.Pow(2, Power);
        public float AngleStepDegrees = 15f;
        public int MinPower = -4, MaxPower = 8;

        public void CycleUp() => Power = System.Math.Min(Power + 1, MaxPower);
        public void CycleDown() => Power = System.Math.Max(Power - 1, MinPower);

        // MidpointAwayFromZero: the default ToEven ("banker's") rounding makes
        // exact half-cell coordinates (e.g. a ±2 box at grid 4) snap to the
        // wrong side, which would flag legitimate on-grid geometry.
        public float Snap(float v)
            => MathF.Round(v / Size, MidpointRounding.AwayFromZero) * Size;
        public Vector3 Snap(Vector3 v) => new Vector3(Snap(v.X), Snap(v.Y), Snap(v.Z));
        public float SnapAngle(float deg)
            => MathF.Round(deg / AngleStepDegrees, MidpointRounding.AwayFromZero) * AngleStepDegrees;
    }
}

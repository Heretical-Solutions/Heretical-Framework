using System;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Valve 220 texture coordinate evaluation (engine-free, testable).
    ///
    /// uv = ( (dot(p, U.xyz) + U.w), (dot(p, V.xyz) + V.w) ) / textureSize
    ///
    /// with U/V pre-scaled by 1/Uv.Scale and the result rotated by
    /// Uv.Rotation degrees. Guards against zero scale / texture size.
    /// </summary>
    public static class FaceUvSolver
    {
        public static Vector2 Compute(Vector3 point, in UvAxes axes, float textureSize)
        {
            float texSize = textureSize > 0f ? textureSize : 1f;

            var uAxis = new Vector3(axes.UAxis.X, axes.UAxis.Y, axes.UAxis.Z);
            var vAxis = new Vector3(axes.VAxis.X, axes.VAxis.Y, axes.VAxis.Z);

            float su = axes.Scale.X != 0f ? axes.Scale.X : 1f;
            float sv = axes.Scale.Y != 0f ? axes.Scale.Y : 1f;

            float u = (Vector3.Dot(point, uAxis / su) + axes.UAxis.W) / texSize;
            float v = (Vector3.Dot(point, vAxis / sv) + axes.VAxis.W) / texSize;

            if (axes.Rotation != 0f)
            {
                float r = axes.Rotation * (MathF.PI / 180f);
                float c = MathF.Cos(r);
                float s = MathF.Sin(r);
                float ru = u * c - v * s;
                float rv = u * s + v * c;
                u = ru;
                v = rv;
            }

            return new Vector2(u, v);
        }
    }
}

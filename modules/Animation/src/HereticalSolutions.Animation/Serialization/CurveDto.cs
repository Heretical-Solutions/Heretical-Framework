using System;

namespace HereticalSolutions.Animation.Serialization
{
	/// <summary>
	/// Single flat DTO for every curve kind
	/// (<see cref="HereticalSolutions.Animation.Curves.FloatCurveT"/>,
	/// <c>Vec2Curve</c>, <c>Vec3Curve</c>, <c>Vec4Curve</c>,
	/// <see cref="HereticalSolutions.Animation.Curves.QuatCurve"/>).
	/// Primitive fields only (Splines <c>SplineDto</c> precedent); the
	/// kind tag and wrap mode are strings for wire readability and diff
	/// friendliness. Flat float packing is deliberate: one keyframe-free
	/// array keeps diffs minimal and round-trips through JSON/YAML
	/// serializers without custom surrogates.
	/// </summary>
	/// <remarks>
	/// <para>
	/// <see cref="Kind"/> is one of <c>"Float"</c>, <c>"Vec2"</c>,
	/// <c>"Vec3"</c>, <c>"Vec4"</c>, <c>"Quat"</c> (ordinal,
	/// case-sensitive). <see cref="Wrap"/> is one of <c>"Clamp"</c>,
	/// <c>"Loop"</c> (ordinal, case-sensitive).
	/// </para>
	/// <para>
	/// <see cref="Data"/> packs keys in ascending-time order with a fixed
	/// per-key stride that depends on <see cref="Kind"/>;
	/// <c>Data.Length</c> must be a multiple of that stride. Tangent
	/// components are slopes in value-units per second, matching the
	/// runtime keys. The trailing <c>mode</c> slot of every key is the
	/// integral value of
	/// <see cref="HereticalSolutions.Animation.Curves.ETangentMode"/>
	/// cast to float (0 = Free, 1 = Flat,
	/// 2 = Linear, 3 = Auto).
	/// </para>
	/// <para>
	/// Per-kind layouts (key <i>i</i> starts at
	/// <c>Data[i * stride]</c>):
	/// <list type="bullet">
	/// <item><b>Float</b> — stride 5:
	/// <c>[time, value, inTangent, outTangent, mode]</c></item>
	/// <item><b>Vec2</b> — stride 8:
	/// <c>[time, vX, vY, inX, inY, outX, outY, mode]</c></item>
	/// <item><b>Vec3</b> — stride 11:
	/// <c>[time, vX, vY, vZ, inX, inY, inZ, outX, outY, outZ, mode]</c></item>
	/// <item><b>Vec4</b> — stride 14:
	/// <c>[time, vX, vY, vZ, vW, inX, inY, inZ, inW, outX, outY, outZ, outW, mode]</c></item>
	/// <item><b>Quat</b> — stride 6:
	/// <c>[time, x, y, z, w, mode]</c> (quaternion keys carry no
	/// tangents; <c>x,y,z,w</c> are stored exactly as authored —
	/// sign/continuity enforcement is a runtime concern, not
	/// serialization's).</item>
	/// </list>
	/// </para>
	/// </remarks>
	[Serializable]
	public sealed class CurveDto
	{
		/// <summary>
		/// Curve kind tag: <c>"Float"</c>, <c>"Vec2"</c>, <c>"Vec3"</c>,
		/// <c>"Vec4"</c> or <c>"Quat"</c> (ordinal, case-sensitive).
		/// </summary>
		public string Kind;

		/// <summary>
		/// Wrap mode: <c>"Clamp"</c> or <c>"Loop"</c> (ordinal,
		/// case-sensitive).
		/// </summary>
		public string Wrap;

		/// <summary>
		/// Keys packed as a flat float array; layout per
		/// <see cref="Kind"/> (see the class remarks). Never <c>null</c>
		/// for a well-formed DTO; an empty array is an empty curve.
		/// </summary>
		public float[] Data;
	}
}

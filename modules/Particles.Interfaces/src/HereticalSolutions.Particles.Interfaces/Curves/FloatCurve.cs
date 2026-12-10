using System;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Engine-agnostic animation curve over normalized time [0..1].
	/// Keys are sorted by time; evaluation uses Hermite-smooth interpolation
	/// between adjacent keys. This is deliberately NOT UnityEngine.AnimationCurve
	/// so the core stays engine-free.
	/// </summary>
	[Serializable]
	public sealed class FloatCurve
	{
		public CurveKeyframe[] Keys = new CurveKeyframe[0];

		public CurveWrapMode WrapMode = CurveWrapMode.Clamp;

		/// <summary>A constant-value curve of a single key.</summary>
		public static FloatCurve Constant(float value)
		{
			return new FloatCurve
			{
				Keys = new[] { new CurveKeyframe(0f, value), new CurveKeyframe(1f, value) },
				WrapMode = CurveWrapMode.Clamp,
			};
		}

		/// <summary>Default linear ramp from 1 at t=0 down to 0 at t=1 (fade-out shape).</summary>
		public static FloatCurve LinearOneToZero()
		{
			return new FloatCurve
			{
				Keys = new[]
				{
					new CurveKeyframe(0f, 1f, 0f, -1f),
					new CurveKeyframe(1f, 0f, -1f, 0f),
				},
				WrapMode = CurveWrapMode.Clamp,
			};
		}

		/// <summary>Default linear ramp from 0 at t=0 up to 1 at t=1 (fade-in shape).</summary>
		public static FloatCurve LinearZeroToOne()
		{
			return new FloatCurve
			{
				Keys = new[]
				{
					new CurveKeyframe(0f, 0f, 0f, 1f),
					new CurveKeyframe(1f, 1f, 1f, 0f),
				},
				WrapMode = CurveWrapMode.Clamp,
			};
		}

		/// <summary>Constant value of one across the whole range.</summary>
		public static FloatCurve One()
		{
			return Constant(1f);
		}
	}
}

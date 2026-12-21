using System;
using UnityEngine;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Unity-serializable mirror of the engine-agnostic <see cref="MinMaxCurve"/>.
	/// Editable in the inspector as a mode dropdown + constant fields + AnimationCurve(s).
	/// Converted to the engine DTO at build/rebuild time. This is the Unity view layer;
	/// the core stays engine-free.
	/// </summary>
	[Serializable]
	public struct MinMaxCurveField
	{
		[Tooltip("How the value is produced: constant, random range, or curve over lifetime.")]
		public MinMaxCurveFieldMode Mode;

		[Tooltip("Constant value / lower bound.")]
		public float ConstantMin;

		[Tooltip("Upper bound (RandomBetweenConstants) / curve scale (Curve modes).")]
		public float ConstantMax;

		[Tooltip("Curve over normalized lifetime (Curve / RandomBetweenCurves min side).")]
		public AnimationCurve CurveMin;

		[Tooltip("Upper-bound curve (RandomBetweenCurves).")]
		public AnimationCurve CurveMax;

		/// <summary>A constant-value field.</summary>
		public static MinMaxCurveField Constant(float value)
		{
			return new MinMaxCurveField
			{
				Mode = MinMaxCurveFieldMode.Constant,
				ConstantMin = value,
				ConstantMax = value,
				CurveMin = null,
				CurveMax = null,
			};
		}

		/// <summary>A random-between-two-constants field.</summary>
		public static MinMaxCurveField RandomBetween(float min, float max)
		{
			return new MinMaxCurveField
			{
				Mode = MinMaxCurveFieldMode.RandomBetweenConstants,
				ConstantMin = min,
				ConstantMax = max,
				CurveMin = null,
				CurveMax = null,
			};
		}
	}
}

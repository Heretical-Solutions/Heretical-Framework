using System;
using UnityEngine;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Unity-serializable mirror of the engine-agnostic <see cref="MinMaxGradient"/>.
	/// Editable in the inspector as a mode dropdown + Color fields + Gradient(s).
	/// Converted to the engine DTO at build/rebuild time.
	/// </summary>
	[Serializable]
	public struct MinMaxGradientField
	{
		[Tooltip("How the color is produced.")]
		public MinMaxGradientFieldMode Mode;

		[Tooltip("Constant color / lower bound (RandomBetweenColors).")]
		public Color ColorMin;

		[Tooltip("Upper bound color (RandomBetweenColors).")]
		public Color ColorMax;

		[Tooltip("Gradient over normalized lifetime (Gradient / RandomBetweenGradients min / RandomColor).")]
		public UnityEngine.Gradient GradientMin;

		[Tooltip("Upper-bound gradient (RandomBetweenGradients).")]
		public UnityEngine.Gradient GradientMax;

		/// <summary>A constant-color field.</summary>
		public static MinMaxGradientField Constant(Color color)
		{
			return new MinMaxGradientField
			{
				Mode = MinMaxGradientFieldMode.Color,
				ColorMin = color,
				ColorMax = color,
				GradientMin = null,
				GradientMax = null,
			};
		}

		/// <summary>A gradient-over-lifetime field.</summary>
		public static MinMaxGradientField FromGradient(UnityEngine.Gradient gradient)
		{
			return new MinMaxGradientField
			{
				Mode = MinMaxGradientFieldMode.Gradient,
				ColorMin = Color.white,
				ColorMax = Color.white,
				GradientMin = gradient,
				GradientMax = null,
			};
		}
	}
}

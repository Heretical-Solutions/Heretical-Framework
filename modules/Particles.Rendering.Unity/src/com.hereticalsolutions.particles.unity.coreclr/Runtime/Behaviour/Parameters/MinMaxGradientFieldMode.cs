using System;
using UnityEngine;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Unity-serializable mirror of the engine-agnostic <see cref="MinMaxGradientMode"/>.
	/// Inspector-facing; converted to the engine enum on build.
	/// </summary>
	public enum MinMaxGradientFieldMode
	{
		Color,
		Gradient,
		RandomBetweenColors,
		RandomBetweenGradients,
		RandomColor,
	}
}

using System;
using UnityEngine;

namespace HereticalSolutions.Particles.Unity
{
	/// <summary>
	/// Unity-serializable mirror of the engine-agnostic <see cref="MinMaxCurveMode"/>.
	/// Inspector-facing; converted to the engine enum on build. Kept as a separate enum so
	/// the serialized layout never couples to the core (engine-free) assembly.
	/// </summary>
	public enum MinMaxCurveFieldMode
	{
		Constant,
		RandomBetweenConstants,
		Curve,
		RandomBetweenCurves,
	}
}

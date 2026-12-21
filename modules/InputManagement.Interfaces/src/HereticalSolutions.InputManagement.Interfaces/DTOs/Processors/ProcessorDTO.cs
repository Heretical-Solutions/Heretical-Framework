using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable processor step in a requirement's processing chain.
	/// The <see cref="Kind"/> string selects the processor type; the numeric
	/// fields are interpreted per kind:
	/// <list type="bullet">
	/// <item><c>"Deadzone"</c>: <see cref="X"/> = min magnitude (below → 0), <see cref="Y"/> = max (above → 1).</item>
	/// <item><c>"Sensitivity"</c>: <see cref="X"/>/<see cref="Y"/>/<see cref="Z"/> = per-component multiplier.</item>
	/// <item><c>"Invert"</c>: <see cref="InvertX"/>/<see cref="InvertY"/>/<see cref="InvertZ"/> flags.</item>
	/// <item><c>"Normalize"</c>: no parameters; clamps vector magnitude to 1.</item>
	/// </list>
	/// </summary>
	[Serializable]
	public sealed class ProcessorDTO
	{
		/// <summary>Processor kind: "Deadzone", "Sensitivity", "Invert", "Normalize".</summary>
		public string Kind;

		public float X;

		public float Y;

		public float Z;

		public bool InvertX;

		public bool InvertY;

		public bool InvertZ;

		/// <summary>Deadzone processor.</summary>
		public static ProcessorDTO Deadzone(float min, float max = 1f)
		{
			return new ProcessorDTO { Kind = "Deadzone", X = min, Y = max };
		}

		/// <summary>Uniform sensitivity processor.</summary>
		public static ProcessorDTO Sensitivity(float factor)
		{
			return new ProcessorDTO { Kind = "Sensitivity", X = factor, Y = factor, Z = factor };
		}

		/// <summary>Invert processor.</summary>
		public static ProcessorDTO Invert(bool x = true, bool y = true, bool z = true)
		{
			return new ProcessorDTO { Kind = "Invert", InvertX = x, InvertY = y, InvertZ = z };
		}

		/// <summary>Normalize processor.</summary>
		public static ProcessorDTO Normalize()
		{
			return new ProcessorDTO { Kind = "Normalize" };
		}
	}
}

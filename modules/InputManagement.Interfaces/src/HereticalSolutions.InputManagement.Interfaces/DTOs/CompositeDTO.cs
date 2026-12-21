using System;
using System.Collections.Generic;

namespace HereticalSolutions.InputManagement.DTOs
{
	/// <summary>
	/// Serializable composite definition: several physical sources combined
	/// into one logical value before interaction evaluation.
	/// Part names depend on <see cref="Kind"/> — see <see cref="ECompositeKind"/>
	/// (<c>Up/Down/Left/Right</c>, <c>Negative/Positive</c>, <c>X/Y</c>).
	/// </summary>
	[Serializable]
	public sealed class CompositeDTO
	{
		/// <summary>Composite shape.</summary>
		public ECompositeKind Kind;

		/// <summary>Part name → source path (same grammar as <see cref="RequirementDTO.SourcePath"/>).</summary>
		public Dictionary<string, string> Parts = new Dictionary<string, string>();

		/// <summary>WASD-style 2D axis factory.</summary>
		public static CompositeDTO Axis2D(
			string up,
			string down,
			string left,
			string right)
		{
			return new CompositeDTO
			{
				Kind = ECompositeKind.Axis2D,
				Parts = new Dictionary<string, string>
				{
					{ "Up", up },
					{ "Down", down },
					{ "Left", left },
					{ "Right", right },
				},
			};
		}

		/// <summary>Q/E-style button axis factory.</summary>
		public static CompositeDTO ButtonAxis(
			string negative,
			string positive)
		{
			return new CompositeDTO
			{
				Kind = ECompositeKind.ButtonAxis,
				Parts = new Dictionary<string, string>
				{
					{ "Negative", negative },
					{ "Positive", positive },
				},
			};
		}

		/// <summary>Two 1D axes as one 2D vector factory.</summary>
		public static CompositeDTO DualAxis(
			string x,
			string y)
		{
			return new CompositeDTO
			{
				Kind = ECompositeKind.DualAxis,
				Parts = new Dictionary<string, string>
				{
					{ "X", x },
					{ "Y", y },
				},
			};
		}
	}
}

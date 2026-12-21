using System.Numerics;

using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// Maps <see cref="EMappingConfidence"/> to display colors
	/// (architecture doc §9.2: confidence-colored mapping entries). Pure
	/// logic — no ImGui calls — so it is headless-testable; the returned
	/// vectors are consumed by both the ImGui table
	/// (<see cref="MappingTableDraw"/>) and, mirrored to Unity colors, the
	/// scene overlay's skeleton drawing.
	/// </summary>
	public static class ConfidenceColors
	{
		/// <summary>Cyan — hand-set/confirmed; never overridden.</summary>
		public static readonly Vector4 Manual =
			new Vector4(0.25f, 0.90f, 1.00f, 1f);

		/// <summary>Green — exact/normalized name match.</summary>
		public static readonly Vector4 High =
			new Vector4(0.25f, 0.90f, 0.25f, 1f);

		/// <summary>Amber — synonym table match.</summary>
		public static readonly Vector4 Medium =
			new Vector4(1.00f, 0.80f, 0.20f, 1f);

		/// <summary>Orange — structural match / ambiguous fallback.</summary>
		public static readonly Vector4 Low =
			new Vector4(1.00f, 0.50f, 0.10f, 1f);

		/// <summary>Gray — no mapping established.</summary>
		public static readonly Vector4 Unmapped =
			new Vector4(0.60f, 0.60f, 0.60f, 1f);

		/// <summary>
		/// The display color of a confidence value (unknown values fall
		/// back to <see cref="Unmapped"/>).
		/// </summary>
		public static Vector4 ToColor(EMappingConfidence confidence)
		{
			switch (confidence)
			{
				case EMappingConfidence.Manual:
					return Manual;

				case EMappingConfidence.High:
					return High;

				case EMappingConfidence.Medium:
					return Medium;

				case EMappingConfidence.Low:
					return Low;

				default:
					return Unmapped;
			}
		}

		/// <summary>
		/// The one-letter badge of a confidence value (dense table cells).
		/// </summary>
		public static string ToBadge(EMappingConfidence confidence)
		{
			switch (confidence)
			{
				case EMappingConfidence.Manual:
					return "M";

				case EMappingConfidence.High:
					return "H";

				case EMappingConfidence.Medium:
					return "m";

				case EMappingConfidence.Low:
					return "L";

				default:
					return "-";
			}
		}
	}
}

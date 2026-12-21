using System;
using UnityEngine;

namespace HereticalSolutions.MSDF.Unity
{
	/// <summary>
	/// Unity-serializable mirror of <see cref="GlyphEntry"/>. The core struct is
	/// deliberately readonly (immutable runtime data); Unity's serializer cannot persist
	/// readonly fields, so the asset stores these plain-field DTOs and converts at the
	/// boundary.
	/// </summary>
	[Serializable]
	public struct GlyphEntryDTO
	{
		public int Codepoint;
		public float Advance;
		public float PlaneLeft, PlaneBottom, PlaneRight, PlaneTop;
		public float UvLeft, UvBottom, UvRight, UvTop;
		public bool HasVisuals;

		public GlyphEntryDTO(GlyphEntry e)
		{
			Codepoint = e.Codepoint;
			Advance = e.Advance;
			PlaneLeft = e.PlaneBounds.Left;
			PlaneBottom = e.PlaneBounds.Bottom;
			PlaneRight = e.PlaneBounds.Right;
			PlaneTop = e.PlaneBounds.Top;
			UvLeft = e.AtlasUV.Left;
			UvBottom = e.AtlasUV.Bottom;
			UvRight = e.AtlasUV.Right;
			UvTop = e.AtlasUV.Top;
			HasVisuals = e.HasVisuals;
		}

		public GlyphEntry ToGlyphEntry()
		{
			return new GlyphEntry(
				Codepoint,
				Advance,
				new GlyphRect(PlaneLeft, PlaneBottom, PlaneRight, PlaneTop),
				new GlyphRect(UvLeft, UvBottom, UvRight, UvTop),
				HasVisuals);
		}
	}
}

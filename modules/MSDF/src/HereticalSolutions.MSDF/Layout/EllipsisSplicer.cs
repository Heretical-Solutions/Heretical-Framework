using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Replaces the tail of a line's measured run with an ellipsis so the line fits the
	/// wrap limit. Uses U+2026 when the font has it, three dots otherwise, plain
	/// truncation when the font has neither. Synthetic ellipsis glyphs carry
	/// <c>SourceIndex = -1</c>. Widths are in local units (as accumulated by the
	/// layouter); the ellipsis is emitted in the base font.
	/// </summary>
	internal static class EllipsisSplicer
	{
		private const int EllipsisCodepoint = 0x2026;

		private const int FallbackDotCodepoint = '.';

		public static void Splice(
			List<TextLayouter.MeasuredGlyph> measured,
			List<int> lineEnd,
			List<float> lineWidth,
			int lineIndex,
			IReadOnlyMSDFFont font,
			float fontSize,
			float maxWidth)
		{
			int start = lineIndex > 0 ? lineEnd[lineIndex - 1] : 0;
			int end = lineEnd[lineIndex];

			// Trim trailing whitespace before the ellipsis.
			while (end > start
				&& (measured[end - 1].Codepoint == ' ' || measured[end - 1].Codepoint == '\t'))
				end--;

			if (!font.Supports(EllipsisCodepoint) && !font.Supports(FallbackDotCodepoint))
			{
				TrimRun(measured, lineEnd, lineWidth, lineIndex, start, end);
				return;
			}

			float scale = fontSize / font.DesignSize;

			while (end > start)
			{
				float remainingWidth = SumWidth(measured, start, end);
				int prevCp = measured[end - 1].Codepoint;
				float ellipsisWidth = ComputeEllipsisWidth(font, scale, prevCp);

				if (remainingWidth + ellipsisWidth <= maxWidth)
					break;

				end--;
			}

			int originalEnd = lineEnd[lineIndex];
			if (originalEnd > end)
				measured.RemoveRange(end, originalEnd - end);

			AppendEllipsis(measured, end, font, scale, start == end ? 0 : measured[end - 1].Codepoint);

			int newEnd = lineEnd[lineIndex] = end + (font.Supports(EllipsisCodepoint) ? 1 : 3);
			lineWidth[lineIndex] = SumWidth(measured, start, newEnd);
		}

		private static void TrimRun(
			List<TextLayouter.MeasuredGlyph> measured,
			List<int> lineEnd,
			List<float> lineWidth,
			int lineIndex,
			int start,
			int end)
		{
			int originalEnd = lineEnd[lineIndex];
			if (originalEnd > end)
				measured.RemoveRange(end, originalEnd - end);

			lineEnd[lineIndex] = end;
			lineWidth[lineIndex] = SumWidth(measured, start, end);
		}

		private static float ComputeEllipsisWidth(IReadOnlyMSDFFont font, float scale, int prevCp)
		{
			if (font.TryGetGlyph(EllipsisCodepoint, out var ellipsis))
			{
				float kern = prevCp != 0 ? font.GetKerning(prevCp, EllipsisCodepoint) : 0f;
				return (kern + ellipsis.Advance) * scale;
			}

			if (font.TryGetGlyph(FallbackDotCodepoint, out var dot))
			{
				float dotKern = font.GetKerning(FallbackDotCodepoint, FallbackDotCodepoint);
				float firstKern = prevCp != 0 ? font.GetKerning(prevCp, FallbackDotCodepoint) : 0f;
				return (firstKern + dot.Advance + 2f * (dotKern + dot.Advance)) * scale;
			}

			return 0f;
		}

		private static void AppendEllipsis(
			List<TextLayouter.MeasuredGlyph> measured,
			int insertAt,
			IReadOnlyMSDFFont font,
			float scale,
			int prevCp)
		{
			if (font.TryGetGlyph(EllipsisCodepoint, out var ellipsis))
			{
				float kern = prevCp != 0 ? font.GetKerning(prevCp, EllipsisCodepoint) : 0f;
				measured.Insert(insertAt, new TextLayouter.MeasuredGlyph
				{
					SourceIndex = -1,
					Codepoint = EllipsisCodepoint,
					Entry = ellipsis,
					Font = font,
					Scale = scale,
					Color = GlyphColor.White,
					Styles = EFontStyle.None,
					VerticalOffset = 0f,
					SpriteName = null,
					KernLocal = kern * scale,
					AdvanceLocal = (kern + ellipsis.Advance) * scale
				});
				return;
			}

			font.TryGetGlyph(FallbackDotCodepoint, out var dot);
			for (int n = 0; n < 3; n++)
			{
				float kern = n == 0
					? (prevCp != 0 ? font.GetKerning(prevCp, FallbackDotCodepoint) : 0f)
					: font.GetKerning(FallbackDotCodepoint, FallbackDotCodepoint);
				measured.Insert(insertAt + n, new TextLayouter.MeasuredGlyph
				{
					SourceIndex = -1,
					Codepoint = FallbackDotCodepoint,
					Entry = dot,
					Font = font,
					Scale = scale,
					Color = GlyphColor.White,
					Styles = EFontStyle.None,
					VerticalOffset = 0f,
					SpriteName = null,
					KernLocal = kern * scale,
					AdvanceLocal = (kern + dot.Advance) * scale
				});
			}
		}

		private static float SumWidth(List<TextLayouter.MeasuredGlyph> measured, int start, int end)
		{
			float sum = 0f;
			for (int i = start; i < end; i++)
				sum += measured[i].AdvanceLocal;
			return sum;
		}
	}
}

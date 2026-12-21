using System;
using System.Collections.Generic;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Default <see cref="ITextLayouter"/>. Single measurement walk: glyph resolution,
	/// advance and kerning are computed once, in order, and the wrap pass consumes the
	/// same measured run that the emission pass renders — so line widths always match
	/// emitted geometry (unlike the legacy two-pass approach).
	/// </summary>
	/// <remarks>
	/// Internals are in <b>local units</b> (advance = em × per-span scale), which keeps
	/// mixed-size spans and span-level kerning consistent. A glyph at a line start never
	/// carries kerning against the previous line: the wrap pass zeroes it in the measured
	/// run itself. Kerning is only applied between adjacent glyphs from the same font.
	/// Break characters are collapsed at line starts. Sprites are emitted as
	/// baseline-aligned pseudo-glyphs.
	/// </remarks>
	public sealed class TextLayouter : ITextLayouter
	{
		internal struct MeasuredGlyph
		{
			public int SourceIndex;

			public int Codepoint;

			public GlyphEntry Entry;

			public IReadOnlyMSDFFont Font;   // null for sprites

			public float Scale;              // local units per em for this glyph

			public GlyphColor Color;

			public EFontStyle Styles;

			public float VerticalOffset;     // local units

			public string SpriteName;        // non-null for sprite pseudo-glyphs

			public float KernLocal;

			public float AdvanceLocal;       // kern + advance, local units
		}

		private readonly List<MeasuredGlyph> _measured = new List<MeasuredGlyph>(256);

		private readonly List<int> _lineStart = new List<int>(16);

		private readonly List<int> _lineEnd = new List<int>(16);

		private readonly List<float> _lineWidth = new List<float>(16);

		private readonly List<float> _lineAscender = new List<float>(16);

		private readonly List<float> _lineDescender = new List<float>(16);

		private readonly List<float> _lineStep = new List<float>(16);

		public event Action<int> OnMissingGlyph;

		public TextLayoutResult Layout(
			string text,
			IReadOnlyMSDFFont font,
			float fontSize,
			in TextLayoutSettings settings,
			ITextGlyphSink output)
		{
			if (string.IsNullOrEmpty(text))
			{
				if (output == null)
					throw new ArgumentNullException(nameof(output));
				output.Prepare(0);
				return new TextLayoutResult();
			}

			return Layout(new[] { new TextSpan(text) }, font, fontSize, in settings, output);
		}

		public TextLayoutResult Layout(
			IReadOnlyList<TextSpan> spans,
			IReadOnlyMSDFFont baseFont,
			float fontSize,
			in TextLayoutSettings settings,
			ITextGlyphSink output)
		{
			if (output == null)
				throw new ArgumentNullException(nameof(output));

			_measured.Clear();
			_lineStart.Clear();
			_lineEnd.Clear();
			_lineWidth.Clear();
			_lineAscender.Clear();
			_lineDescender.Clear();
			_lineStep.Clear();

			if (baseFont == null || baseFont.DesignSize <= 0f || spans == null || spans.Count == 0)
			{
				output.Prepare(0);
				return new TextLayoutResult();
			}

			foreach (var span in spans)
				MeasureSpan(span, baseFont, fontSize, in settings);

			WrapLines(in settings);

			bool truncated = ApplyOverflow(baseFont, fontSize, in settings);

			ComputeLineMetrics(in settings);

			int lineCount = _lineWidth.Count;

			float totalWidth = 0f;
			for (int i = 0; i < lineCount; i++)
				if (_lineWidth[i] > totalWidth)
					totalWidth = _lineWidth[i];

			float blockTop = lineCount > 0 ? _lineAscender[0] : 0f;
			float blockBottom = lineCount > 0
				? BaselineOf(lineCount - 1) + _lineDescender[lineCount - 1]
				: 0f;
			float totalHeight = blockTop - blockBottom;

			float verticalOffset = ComputeVerticalOffset(settings.Vertical, blockTop, blockBottom);

			output.Prepare(_measured.Count);

			int emitted = 0;
			for (int lineIndex = 0; lineIndex < lineCount; lineIndex++)
			{
				float penX = HorizontalOffset(settings.Horizontal, _lineWidth[lineIndex]);
				float baselineY = verticalOffset + BaselineOf(lineIndex);

				int start = _lineStart[lineIndex];
				int end = _lineEnd[lineIndex];

				for (int i = start; i < end; i++)
				{
					var item = _measured[i];

					if (item.SpriteName != null)
					{
						var quad = new GlyphQuad(
							penX, baselineY + item.VerticalOffset + item.Entry.PlaneBounds.Bottom,
							penX + item.Entry.PlaneBounds.Right, baselineY + item.VerticalOffset + item.Entry.PlaneBounds.Top,
							item.Entry.AtlasUV.Left, item.Entry.AtlasUV.Bottom,
							item.Entry.AtlasUV.Right, item.Entry.AtlasUV.Top);

						output.Write(new PositionedGlyph(
							item.SourceIndex, 0, quad, lineIndex,
							null, item.Color, item.Styles, item.SpriteName));
						emitted++;
					}
					else if (item.Entry.HasVisuals)
					{
						var plane = item.Entry.PlaneBounds;
						var uv = item.Entry.AtlasUV;

						float xMin = penX + plane.Left * item.Scale;
						float yMin = baselineY + item.VerticalOffset + plane.Bottom * item.Scale;
						float xMax = penX + plane.Right * item.Scale;
						float yMax = baselineY + item.VerticalOffset + plane.Top * item.Scale;

						output.Write(new PositionedGlyph(
							item.SourceIndex,
							item.Codepoint,
							new GlyphQuad(xMin, yMin, xMax, yMax, uv.Left, uv.Bottom, uv.Right, uv.Top),
							lineIndex,
							item.Font, item.Color, item.Styles, null));
						emitted++;
					}

					penX += item.AdvanceLocal;
				}
			}

			return new TextLayoutResult
			{
				GlyphCount = emitted,
				LineCount = lineCount,
				TotalWidth = totalWidth,
				TotalHeight = totalHeight,
				Truncated = truncated
			};
		}

		private void MeasureSpan(TextSpan span, IReadOnlyMSDFFont baseFont, float baseFontSize, in TextLayoutSettings settings)
		{
			// Inline sprite: single pseudo-glyph.
			if (span.IsSprite)
			{
				MeasureSprite(span, baseFont, baseFontSize, in settings);
				return;
			}

			var font = span.FontOverride ?? baseFont;
			float scale = baseFontSize * span.SizeScale / font.DesignSize;
			float vOffset = span.VerticalOffset * baseFontSize;

			string text = span.Text ?? "";
			float tabAdvanceLocal = ComputeTabAdvance(font, settings.TabWidth) * scale;

			int i = 0;
			while (i < text.Length)
			{
				char c = text[i];

				if (c == '\n' || c == '\r')
				{
					_measured.Add(new MeasuredGlyph
					{
						SourceIndex = i,
						Codepoint = c,
						Entry = default,
						Font = font,
						Scale = scale,
						Color = span.Color,
						Styles = span.Styles,
						VerticalOffset = vOffset,
						AdvanceLocal = 0f
					});
					i++;
					continue;
				}

				int sourceIndex = i;
				int cp = c;
				if (char.IsHighSurrogate(c) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
				{
					cp = char.ConvertToUtf32(c, text[i + 1]);
					i += 2;
				}
				else
				{
					if (char.IsSurrogate(c))
						cp = 0xFFFD; // unpaired surrogate
					i++;
				}

				if (cp == '\t')
				{
					_measured.Add(new MeasuredGlyph
					{
						SourceIndex = sourceIndex,
						Codepoint = cp,
						Entry = default,
						Font = font,
						Scale = scale,
						Color = span.Color,
						Styles = span.Styles,
						VerticalOffset = vOffset,
						AdvanceLocal = tabAdvanceLocal
					});
					continue;
				}

				GlyphEntry entry;
				if (!font.TryGetGlyph(cp, out entry))
				{
					// Custom emoji: a sprite bound to this (typically PUA) codepoint wins
					// over the replacement-char fallback.
					if (settings.SpriteAtlas != null
						&& settings.SpriteAtlas.TryGetSpriteByCodepoint(cp, out SpriteEntry sprite))
					{
						float w = sprite.AdvanceEm * baseFontSize;
						float h = sprite.HeightEm * baseFontSize;
						float yOff = sprite.BaselineOffsetEm * baseFontSize + span.VerticalOffset * baseFontSize;
						_measured.Add(new MeasuredGlyph
						{
							SourceIndex = sourceIndex,
							Codepoint = 0,
							Entry = new GlyphEntry(0, sprite.AdvanceEm, new GlyphRect(0f, 0f, w, h), sprite.AtlasUV, true),
							Font = null,
							Scale = 1f,
							Color = span.Color,
							Styles = span.Styles,
							VerticalOffset = yOff,
							SpriteName = sprite.Name,
							AdvanceLocal = w
						});
						continue;
					}

					OnMissingGlyph?.Invoke(cp);
					entry = ResolveMissing(font, in settings);
				}

				float kernLocal = 0f;
				if (entry.Codepoint != 0 && _measured.Count > 0)
				{
					var prev = _measured[_measured.Count - 1];
					// Kerning only within the same font; sprites and newline/tab
					// delimiters break the pair.
					if (prev.Codepoint != '\n' && prev.Codepoint != '\r' && prev.Codepoint != '\t'
						&& prev.SpriteName == null && ReferenceEquals(prev.Font, font))
					{
						kernLocal = font.GetKerning(prev.Codepoint, entry.Codepoint) * scale;
					}
				}

				_measured.Add(new MeasuredGlyph
				{
					SourceIndex = sourceIndex,
					Codepoint = cp,
					Entry = entry,
					Font = font,
					Scale = scale,
					Color = span.Color,
					Styles = span.Styles,
					VerticalOffset = vOffset,
					AdvanceLocal = kernLocal + entry.Advance * scale
				});
			}
		}

		private void MeasureSprite(TextSpan span, IReadOnlyMSDFFont baseFont, float baseFontSize, in TextLayoutSettings settings)
		{
			if (settings.SpriteAtlas != null
				&& settings.SpriteAtlas.TryGetSprite(span.SpriteName, out SpriteEntry sprite))
			{
				// Sprite geometry in local units; the sprite quad's plane bounds are
				// stored directly (em × baseFontSize) so emission can use them as-is.
				float width = sprite.AdvanceEm * baseFontSize;
				float height = sprite.HeightEm * baseFontSize;
				float yOffset = sprite.BaselineOffsetEm * baseFontSize + span.VerticalOffset * baseFontSize;

				_measured.Add(new MeasuredGlyph
				{
					SourceIndex = -1,
					Codepoint = 0,
					Entry = new GlyphEntry(
						0, sprite.AdvanceEm,
						new GlyphRect(0f, 0f, width, height),
						sprite.AtlasUV, true),
					Font = null,
					Scale = 1f,           // plane bounds already in local units
					Color = span.Color,
					Styles = span.Styles,
					VerticalOffset = yOffset,
					SpriteName = span.SpriteName,
					AdvanceLocal = width
				});
			}
			else
			{
				// Unknown sprite: treat as a missing glyph in the current font.
				OnMissingGlyph?.Invoke(0);
				var entry = ResolveMissing(span.FontOverride ?? baseFont, in settings);
				if (entry.Codepoint != 0)
				{
					var font = span.FontOverride ?? baseFont;
					float scale = baseFontSize * span.SizeScale / font.DesignSize;
					_measured.Add(new MeasuredGlyph
					{
						SourceIndex = -1,
						Codepoint = entry.Codepoint,
						Entry = entry,
						Font = font,
						Scale = scale,
						Color = span.Color,
						Styles = span.Styles,
						VerticalOffset = span.VerticalOffset * baseFontSize,
						AdvanceLocal = entry.Advance * scale
					});
				}
			}
		}

		private GlyphEntry ResolveMissing(IReadOnlyMSDFFont font, in TextLayoutSettings settings)
		{
			if (settings.MissingPolicy != MissingGlyphPolicy.ReplacementChar)
				return default;

			if (font.TryGetGlyph(settings.ReplacementCodepoint, out var replacement))
				return replacement;
			if (font.TryGetGlyph(0xFFFD, out replacement))
				return replacement;
			if (font.TryGetGlyph(' ', out replacement))
				return new GlyphEntry(' ', replacement.Advance, GlyphRect.Zero, GlyphRect.Zero, false);

			return default;
		}

		private void WrapLines(in TextLayoutSettings settings)
		{
			var breakChars = settings.BreakCharacters ?? " \t";
			float maxWidth = settings.MaxLineWidth < 0f ? float.MaxValue : settings.MaxLineWidth;

			_lineStart.Add(0);
			float currentWidth = 0f;
			int lastBreakIndex = -1;
			float widthBeforeLastBreak = 0f;

			int count = _measured.Count;
			for (int i = 0; i < count; i++)
			{
				var item = _measured[i];

				if (item.Codepoint == '\n')
				{
					CloseCurrentLine(i, currentWidth);
					OpenLineAt(i + 1, breakChars);
					currentWidth = 0f;
					lastBreakIndex = -1;
					continue;
				}

				int lineStart = _lineStart[_lineStart.Count - 1];

				if (i == lineStart && IsBreakChar(item.Codepoint, breakChars))
				{
					ZeroItem(i);
					continue;
				}

				bool exceeds = currentWidth + item.AdvanceLocal > maxWidth && i > lineStart;

				if (exceeds && settings.WordWrap && lastBreakIndex >= lineStart)
				{
					CloseCurrentLine(lastBreakIndex, widthBeforeLastBreak);
					OpenLineAt(lastBreakIndex + 1, breakChars);
					lineStart = _lineStart[_lineStart.Count - 1];

					currentWidth = 0f;
					for (int j = lineStart; j < i; j++)
						currentWidth += _measured[j].AdvanceLocal;
					lastBreakIndex = -1;

					exceeds = currentWidth + item.AdvanceLocal > maxWidth && i > lineStart;
				}

				if (exceeds)
				{
					CloseCurrentLine(i, currentWidth);
					OpenLineAt(i, breakChars);

					if (IsBreakChar(item.Codepoint, breakChars))
					{
						currentWidth = 0f;
						lastBreakIndex = -1;
						continue;
					}

					ZeroLineStartKerning(i);
					item = _measured[i];
					currentWidth = item.AdvanceLocal;
					lastBreakIndex = -1;
					continue;
				}

				if (IsBreakChar(item.Codepoint, breakChars))
				{
					lastBreakIndex = i;
					widthBeforeLastBreak = currentWidth;
				}
				currentWidth += item.AdvanceLocal;
			}

			CloseCurrentLine(count, currentWidth);
		}

		private bool ApplyOverflow(IReadOnlyMSDFFont baseFont, float baseFontSize, in TextLayoutSettings settings)
		{
			if (settings.MaxLines <= 0 || _lineWidth.Count <= settings.MaxLines)
				return false;

			int keep = settings.MaxLines;

			_lineStart.RemoveRange(keep, _lineStart.Count - keep);
			_lineEnd.RemoveRange(keep, _lineEnd.Count - keep);
			_lineWidth.RemoveRange(keep, _lineWidth.Count - keep);

			if (settings.Overflow == OverflowMode.Ellipsis)
			{
				EllipsisSplicer.Splice(
					_measured, _lineEnd, _lineWidth,
					keep - 1, baseFont, baseFontSize, settings.MaxLineWidth);
			}

			return true;
		}

		private void ComputeLineMetrics(in TextLayoutSettings settings)
		{
			for (int line = 0; line < _lineStart.Count; line++)
			{
				float asc = 0f, desc = 0f, step = 0f;
				bool any = false;

				for (int i = _lineStart[line]; i < _lineEnd[line]; i++)
				{
					var item = _measured[i];
					if (item.SpriteName != null)
					{
						// Sprites participate with their own bounds in base units.
						float top = item.Entry.PlaneBounds.Top * item.Scale + item.VerticalOffset;
						float bottom = item.Entry.PlaneBounds.Bottom * item.Scale + item.VerticalOffset;
						if (top > asc) asc = top;
						if (bottom < desc) desc = bottom;
						any = true;
						continue;
					}
					if (item.Font == null)
						continue;

					asc = Math.Max(asc, item.Font.Ascender * item.Scale + item.VerticalOffset);
					desc = Math.Min(desc, item.Font.Descender * item.Scale + item.VerticalOffset);
					step = Math.Max(step, item.Font.LineHeight * item.Scale * settings.LineSpacing);
					any = true;
				}

				if (!any)
				{
					// Empty line (e.g. trailing newline): base-line metrics from any font.
					var fallback = FirstFontInRun();
					if (fallback != null)
					{
						// Use the first span's scale — reconstruct from a zero-size measure.
						// For empty lines there are no items; use the last known metrics.
						asc = line > 0 ? _lineAscender[line - 1] : 0f;
						desc = line > 0 ? _lineDescender[line - 1] : 0f;
						step = line > 0 ? _lineStep[line - 1] : 0f;
					}
				}

				_lineAscender.Add(asc);
				_lineDescender.Add(desc);
				_lineStep.Add(step);
			}
		}

		private IReadOnlyMSDFFont FirstFontInRun()
		{
			foreach (var item in _measured)
				if (item.Font != null)
					return item.Font;
			return null;
		}

		private float BaselineOf(int lineIndex)
		{
			float y = 0f;
			for (int i = 0; i < lineIndex; i++)
				y -= _lineStep[i];
			return y;
		}

		private void CloseCurrentLine(int endExclusive, float width)
		{
			_lineEnd.Add(endExclusive);
			_lineWidth.Add(width);
		}

		private void OpenLineAt(int index, string breakChars)
		{
			if (index < _measured.Count && IsBreakChar(_measured[index].Codepoint, breakChars))
				ZeroItem(index);
			_lineStart.Add(index);
		}

		private void ZeroItem(int index)
		{
			var item = _measured[index];
			item.KernLocal = 0f;
			item.AdvanceLocal = 0f;
			_measured[index] = item;
		}

		private void ZeroLineStartKerning(int index)
		{
			if (index >= _measured.Count)
				return;

			var item = _measured[index];
			item.AdvanceLocal -= item.KernLocal;
			item.KernLocal = 0f;
			_measured[index] = item;
		}

		private static bool IsBreakChar(int codepoint, string breakCharacters)
		{
			if (codepoint > 0xFFFF)
				return false;
			return breakCharacters.IndexOf((char)codepoint) >= 0;
		}

		private static float ComputeTabAdvance(IReadOnlyMSDFFont font, int tabWidth)
		{
			if (tabWidth <= 0)
				tabWidth = 4;
			if (font.TryGetGlyph(' ', out var space))
				return space.Advance * tabWidth;
			return tabWidth * 0.25f;
		}

		private static float HorizontalOffset(HorizontalAlign align, float lineWidth)
		{
			switch (align)
			{
				case HorizontalAlign.Center:
					return -lineWidth * 0.5f;
				case HorizontalAlign.Right:
					return -lineWidth;
				default:
					return 0f;
			}
		}

		private static float ComputeVerticalOffset(VerticalAnchor anchor, float blockTop, float blockBottom)
		{
			float totalHeight = blockTop - blockBottom;
			switch (anchor)
			{
				case VerticalAnchor.Top:
					return -blockTop;
				case VerticalAnchor.Middle:
					return -blockTop + totalHeight * 0.5f;
				case VerticalAnchor.Bottom:
					return -blockTop + totalHeight;
				default: // Baseline
					return 0f;
			}
		}
	}
}

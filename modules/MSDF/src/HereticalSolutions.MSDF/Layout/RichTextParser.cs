using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HereticalSolutions.MSDF
{
	/// <summary>
	/// Default rich-text parser. Tag set (TMP-compatible subset):
	/// <c>&lt;color=#rrggbb|#rrggbbaa&gt;</c>, <c>&lt;size=+|%|absolute&gt;</c>,
	/// <c>&lt;font=name&gt;</c>, <c>&lt;b&gt;</c>, <c>&lt;i&gt;</c>,
	/// <c>&lt;voffset=em&gt;</c>, <c>&lt;sprite=name&gt;</c>.
	/// Closing tags pop the corresponding state (<c>&lt;/color&gt;</c> etc.).
	/// Escaping: <c>[[</c> renders a literal '&lt;'. Malformed/unknown tags are emitted
	/// as literal text and never throw.
	/// </summary>
	public sealed class RichTextParser : IRichTextParser
	{
		private struct State
		{
			public GlyphColor Color;
			public float SizeScale;
			public IReadOnlyMSDFFont Font;
			public EFontStyle Styles;
			public float VerticalOffset;
		}

		public bool TryParse(
			string text,
			IFontResolver fontResolver,
			out List<TextSpan> spans,
			out string error)
		{
			var result = new List<TextSpan>();
			spans = result;
			error = null;

			if (string.IsNullOrEmpty(text))
				return true;

			var state = new State
			{
				Color = GlyphColor.White,
				SizeScale = 1f,
				Font = null,
				Styles = EFontStyle.None,
				VerticalOffset = 0f
			};

			// State stacks for closing tags.
			var colorStack = new Stack<GlyphColor>();
			var sizeStack = new Stack<float>();
			var fontStack = new Stack<IReadOnlyMSDFFont>();
			var styleStack = new Stack<EFontStyle>();
			var vOffsetStack = new Stack<float>();

			var current = new StringBuilder();

			void Flush()
			{
				if (current.Length == 0)
					return;
				result.Add(new TextSpan(
					current.ToString(), state.Font, state.SizeScale, state.Color,
					state.Styles, state.VerticalOffset));
				current.Length = 0;
			}

			int i = 0;
			while (i < text.Length)
			{
				char c = text[i];

				if (c != '<')
				{
					if (c == '[' && i + 1 < text.Length && text[i + 1] == '[')
					{
						current.Append('[');
						i += 2;
						continue;
					}
					current.Append(c);
					i++;
					continue;
				}

				// Find the closing '>'.
				int close = text.IndexOf('>', i + 1);
				if (close < 0)
				{
					// Unterminated tag → literal.
					current.Append(text, i, text.Length - i);
					break;
				}

				string tag = text.Substring(i + 1, close - i - 1).Trim();
				if (tag.Length == 0)
				{
					current.Append('<').Append('>');
					i = close + 1;
					continue;
				}

				bool handled = true;
				bool isClosing = tag[0] == '/';
				string body = isClosing ? tag.Substring(1) : tag;

				// Split "name=value".
				string name = body;
				string value = null;
				int eq = body.IndexOf('=');
				if (eq >= 0)
				{
					name = body.Substring(0, eq).Trim();
					value = body.Substring(eq + 1).Trim().Trim('"', '\'');
				}

				switch (name.ToLowerInvariant())
				{
					case "color":
						if (isClosing)
						{
							if (colorStack.Count > 0) { Flush(); state.Color = colorStack.Pop(); }
						}
						else if (TryParseColor(value, out var col))
						{
							Flush();
							colorStack.Push(state.Color);
							state.Color = col;
						}
						else handled = false;
						break;

					case "size":
						if (isClosing)
						{
							if (sizeStack.Count > 0) { Flush(); state.SizeScale = sizeStack.Pop(); }
						}
						else if (TryParseSize(value, state.SizeScale, out float newScale))
						{
							Flush();
							sizeStack.Push(state.SizeScale);
							state.SizeScale = newScale;
						}
						else handled = false;
						break;

					case "font":
						if (isClosing)
						{
							if (fontStack.Count > 0) { Flush(); state.Font = fontStack.Pop(); }
						}
						else
						{
							var f = fontResolver?.GetFont(value);
							if (f != null)
							{
								Flush();
								fontStack.Push(state.Font);
								state.Font = f;
							}
							else handled = false;
						}
						break;

					case "b":
					case "bold":
						if (isClosing) { if (styleStack.Count > 0) { Flush(); state.Styles = styleStack.Pop(); } }
						else { Flush(); styleStack.Push(state.Styles); state.Styles |= EFontStyle.Bold; }
						break;

					case "i":
					case "italic":
						if (isClosing) { if (styleStack.Count > 0) { Flush(); state.Styles = styleStack.Pop(); } }
						else { Flush(); styleStack.Push(state.Styles); state.Styles |= EFontStyle.Italic; }
						break;

					case "voffset":
						if (isClosing)
						{
							if (vOffsetStack.Count > 0) { Flush(); state.VerticalOffset = vOffsetStack.Pop(); }
						}
						else if (TryParseFloat(value, out float off))
						{
							Flush();
							vOffsetStack.Push(state.VerticalOffset);
							state.VerticalOffset = off;
						}
						else handled = false;
						break;

					case "sprite":
						if (!isClosing && !string.IsNullOrEmpty(value))
						{
							Flush();
							result.Add(new TextSpan("", state.Font, state.SizeScale, state.Color,
								state.Styles, state.VerticalOffset, value));
						}
						else handled = isClosing ? false : handled;
						break;

					default:
						handled = false;
						break;
				}

				if (!handled)
				{
					// Unknown/malformed tag → literal text.
					current.Append(text, i, close - i + 1);
				}

				i = close + 1;
			}

			Flush();
			return true;
		}

		private static bool TryParseColor(string value, out GlyphColor color)
		{
			color = default;
			if (string.IsNullOrEmpty(value) || value[0] != '#')
				return false;

			string hex = value.Substring(1);
			if (hex.Length != 6 && hex.Length != 8)
				return false;

			if (!uint.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out uint packed))
				return false;

			float r, g, b, a;
			if (hex.Length == 8) // RRGGBBAA
			{
				r = ((packed >> 24) & 0xFF) / 255f;
				g = ((packed >> 16) & 0xFF) / 255f;
				b = ((packed >> 8) & 0xFF) / 255f;
				a = (packed & 0xFF) / 255f;
			}
			else // RRGGBB
			{
				r = ((packed >> 16) & 0xFF) / 255f;
				g = ((packed >> 8) & 0xFF) / 255f;
				b = (packed & 0xFF) / 255f;
				a = 1f;
			}
			color = new GlyphColor(r, g, b, a);
			return true;
		}

		private static bool TryParseSize(string value, float current, out float result)
		{
			result = current;
			if (string.IsNullOrEmpty(value))
				return false;

			bool isPercent = value.EndsWith("%", StringComparison.Ordinal);
			bool isRelative = value[0] == '+' || value[0] == '-';
			string num = isPercent ? value.Substring(0, value.Length - 1) : value;

			if (!float.TryParse(num, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
				return false;

			if (isPercent)
				result = current * (parsed / 100f);
			else if (isRelative)
				result = current + parsed;
			else
				result = parsed; // absolute multiplier

			if (result <= 0f)
			{
				result = current;
				return false;
			}
			return true;
		}

		private static bool TryParseFloat(string value, out float result)
		{
			return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out result);
		}
	}
}

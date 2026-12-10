using System;
using System.Collections.Generic;
using System.Text;

namespace HereticalSolutions.Logging.Enrichment
{
	/// <summary>
	/// Renders text inside a speech (or thought) bubble above an ASCII art
	/// image, in the style of cowsay.
	///
	/// The art is chosen with <see cref="SetImage"/>; the drawing happens in
	/// <see cref="Say"/>. Output can be fed back into <see cref="Say"/> to nest
	/// bubbles; every line of the text is copied verbatim, so a nested render
	/// keeps the spacing of the original art.
	///
	/// The built-in image contains "{eyes}" and "{tongue}" tokens which are
	/// substituted with <see cref="Eyes"/> and <see cref="Tongue"/> before
	/// drawing. Custom images may use the same tokens, plus any token added to
	/// <see cref="Substitutions"/>.
	///
	/// Instances are mutable configuration objects and are not thread safe.
	/// </summary>
	/// <example>
	/// <code>
	/// var cow = new Cowsay();
	/// Console.Write(cow.Say("Moo!"));
	/// </code>
	/// </example>
	public class Cowsay
		: ICowsay
	{
		/// <summary>
		/// Default number of text characters that fit on one line of the bubble.
		/// </summary>
		public const int DefaultBubbleWidth = 40;

		/// <summary>
		/// Pivot column of <see cref="DefaultImage"/>.
		/// </summary>
		public const int DefaultImagePivotX = 8;

		/// <summary>
		/// Pivot line of <see cref="DefaultImage"/>.
		/// </summary>
		public const int DefaultImagePivotY = 0;

		/// <summary>
		/// Token replaced with <see cref="Eyes"/> in the image before drawing.
		/// </summary>
		public const string EyesToken = "{eyes}";

		/// <summary>
		/// Token replaced with <see cref="Tongue"/> in the image before drawing.
		/// </summary>
		public const string TongueToken = "{tongue}";

		/// <summary>
		/// The built-in cow.
		/// </summary>
		public const string DefaultImage =
			"        \\   ^__^\n" +
			"         \\  ({eyes})\\_______\n" +
			"            (__)\\       )\\/\\\n" +
			"            {tongue}||----w |\n" +
			"                ||     ||";

		private const string DefaultSayTail = "\\___|";

		private const string DefaultThinkTail = "o";

		private static readonly char[] LineBreaks = { '\r', '\n' };

		private string[] image = new string[0];

		private int pivotX;

		private int pivotY;

		/// <summary>
		/// Creates an instance that draws the built-in cow.
		/// </summary>
		public Cowsay()
			: this(
				DefaultImage,
				DefaultImagePivotX,
				DefaultImagePivotY)
		{
		}

		/// <summary>
		/// Creates an instance that draws the given image.
		/// </summary>
		/// <param name="image">
		/// ASCII art, one or more lines separated by <c>\n</c>, <c>\r</c> or
		/// <c>\r\n</c>.
		/// </param>
		/// <param name="pivotX">
		/// Zero based column of the image aligned with the first text column of
		/// the bubble.
		/// </param>
		/// <param name="pivotY">
		/// Zero based line of the image placed directly under the bubble.
		/// </param>
		public Cowsay(
			string image,
			int pivotX,
			int pivotY)
		{
			BubbleStyle = EBubbleStyle.SAY;

			BubbleWidth = DefaultBubbleWidth;

			BubblePadding = " ";

			SpeechTail = null;

			Eyes = "oo";

			// Four blanks, matching the {tongue} position in DefaultImage,
			// so the default substitution preserves column alignment.
			Tongue = "    ";

			Substitutions = new Dictionary<string, string>();

			SetImage(
				image,
				pivotX,
				pivotY);
		}

		#region ICowsay

		#region Image

		/// <inheritdoc/>
		public string Image { get; private set; }

		/// <inheritdoc/>
		public int PivotX
		{
			get { return pivotX; }
		}

		/// <inheritdoc/>
		public int PivotY
		{
			get { return pivotY; }
		}

		/// <inheritdoc/>
		public void SetImage(
			string image,
			int pivotX,
			int pivotY)
		{
			if (image == null)
			{
				throw new ArgumentNullException(
					nameof(image));
			}

			var lines = NormalizeLineBreaks(image)
				.Split(
					LineBreaks,
					StringSplitOptions.None);

			var trimmed = new List<string>(lines.Length);

			for (int i = 0; i < lines.Length; i++)
			{
				trimmed.Add(lines[i].TrimEnd());
			}

			while (trimmed.Count > 0
				&& trimmed[trimmed.Count - 1].Length == 0)
			{
				trimmed.RemoveAt(trimmed.Count - 1);
			}

			this.image = trimmed.ToArray();

			this.pivotX = Math.Max(pivotX, 0);

			this.pivotY = Math.Min(
				Math.Max(pivotY, 0),
				Math.Max(this.image.Length - 1, 0));

			Image = image;
		}

		#endregion

		#region Bubble

		/// <inheritdoc/>
		public EBubbleStyle BubbleStyle { get; set; }

		/// <inheritdoc/>
		public int BubbleWidth { get; set; }

		/// <inheritdoc/>
		public string BubblePadding { get; set; }

		/// <summary>
		/// Tail drawn at the pivot position on the pivot line of the image,
		/// gluing it to the bubble. Only drawn when the pivot cell of the image
		/// (after substitutions) is blank; when the art already draws something
		/// at the pivot, the art is left untouched.
		/// <c>null</c> (default) uses the style-appropriate tail: "\___|" for
		/// speech, "o" for thought. An empty string disables the tail.
		/// </summary>
		public string SpeechTail { get; set; }

		#endregion

		#region Substitutions

		/// <inheritdoc/>
		public string Eyes { get; set; }

		/// <inheritdoc/>
		public string Tongue { get; set; }

		/// <inheritdoc/>
		public IDictionary<string, string> Substitutions { get; private set; }

		#endregion

		#region Render

		/// <inheritdoc/>
		public string Say(
			string text)
		{
			if (text == null)
			{
				throw new ArgumentNullException(
					nameof(text));
			}

			var contentWidth = Math.Max(BubbleWidth, 1);

			var padding = BubblePadding ?? string.Empty;

			var contentColumn = 1 + padding.Length;

			var bubble = BuildBubble(
				text.TrimEnd(LineBreaks),
				contentWidth,
				padding,
				BubbleStyle);

			var art = BuildImage(
				contentColumn,
				BubbleStyle);

			var result = new StringBuilder();

			for (int i = 0; i < bubble.Length; i++)
			{
				result
					.Append(bubble[i])
					.Append('\n');
			}

			for (int i = 0; i < art.Length; i++)
			{
				result
					.Append(art[i])
					.Append('\n');
			}

			return result.ToString();
		}

		/// <inheritdoc/>
		public ICowsay Clone()
		{
			var clone = new Cowsay(
				Image,
				pivotX,
				pivotY);

			clone.BubbleStyle = BubbleStyle;

			clone.BubbleWidth = BubbleWidth;

			clone.BubblePadding = BubblePadding;

			clone.SpeechTail = SpeechTail;

			clone.Eyes = Eyes;

			clone.Tongue = Tongue;

			foreach (var substitution in Substitutions)
			{
				clone.Substitutions.Add(
					substitution.Key,
					substitution.Value);
			}

			return clone;
		}

		#endregion

		#endregion

		#region Bubble

		private static string[] BuildBubble(
			string text,
			int contentWidth,
			string padding,
			EBubbleStyle style)
		{
			var lines = SplitAndWrap(
				text,
				contentWidth);

			bool single = lines.Count == 1;

			int content = 0;

			for (int i = 0; i < lines.Count; i++)
			{
				content = Math.Max(
					content,
					lines[i].Length);
			}

			int ruleWidth = content + (2 * padding.Length);

			string openBracket;
			string closeBracket;

			switch (style)
			{
				case EBubbleStyle.THINK:
					openBracket = "(";
					closeBracket = ")";
					break;

				default:
					openBracket = "<";
					closeBracket = ">";
					break;
			}

			var bubble = new List<string>(lines.Count + 2);

			bubble.Add(
				" " + new string('_', ruleWidth));

			for (int i = 0; i < lines.Count; i++)
			{
				var body = single
					? lines[i]
					: lines[i].PadRight(content);

				bubble.Add(
					openBracket
					+ padding
					+ body
					+ padding
					+ closeBracket);
			}

			if (single)
			{
				bubble.Add(
					" " + new string('-', ruleWidth));
			}
			else if (style == EBubbleStyle.THINK)
			{
				bubble.Add(
					" " + new string('_', ruleWidth));
			}
			else
			{
				bubble.Add(
					"\\" + new string('_', ruleWidth) + "/");
			}

			return bubble.ToArray();
		}

		private static List<string> SplitAndWrap(
			string text,
			int contentWidth)
		{
			var lines = new List<string>();

			var explicitLines = NormalizeLineBreaks(text)
				.Split(LineBreaks);

			for (int i = 0; i < explicitLines.Length; i++)
			{
				var line = explicitLines[i];

				if (line.Length <= contentWidth)
				{
					lines.Add(line);
				}
				else
				{
					WordWrap(
						line,
						contentWidth,
						lines);
				}
			}

			return lines;
		}

		private static void WordWrap(
			string text,
			int width,
			List<string> result)
		{
			var line = new StringBuilder();

			foreach (var word in SplitWords(text))
			{
				var current = word;

				while (current.Length > width)
				{
					if (line.Length > 0)
					{
						result.Add(line.ToString());

						line.Clear();
					}

					result.Add(
						current.Substring(0, width));

					current = current.Substring(width);
				}

				if (current.Length == 0)
				{
					continue;
				}

				if (line.Length == 0)
				{
					line.Append(current);
				}
				else if (line.Length + 1 + current.Length > width)
				{
					result.Add(line.ToString());

					line.Clear();

					line.Append(current);
				}
				else
				{
					line
						.Append(' ')
						.Append(current);
				}
			}

			result.Add(line.ToString());
		}

		private static IEnumerable<string> SplitWords(
			string segment)
		{
			var word = new StringBuilder();

			for (int i = 0; i < segment.Length; i++)
			{
				var character = segment[i];

				if (char.IsWhiteSpace(character))
				{
					if (word.Length > 0)
					{
						yield return word.ToString();

						word.Clear();
					}
				}
				else
				{
					word.Append(character);
				}
			}

			if (word.Length > 0)
			{
				yield return word.ToString();
			}
		}

		#endregion

		#region Image

		private string[] BuildImage(
			int contentColumn,
			EBubbleStyle style)
		{
			if (image.Length == 0)
			{
				return image;
			}

			var effectiveTail = GetEffectiveTail(style);

			var leftPadding = Math.Max(
				contentColumn - pivotX,
				0);

			var lines = new string[image.Length];

			for (int i = 0; i < image.Length; i++)
			{
				var line = ApplySubstitutions(image[i]);

				var pivot = Math.Min(
					pivotX,
					line.Length);

				var builder = new StringBuilder();

				if (leftPadding > 0)
				{
					builder.Append(' ', leftPadding);
				}

				if (pivotX > pivot)
				{
					builder.Append(' ', pivotX - pivot);
				}

				builder.Append(line, 0, pivot);

				if (i == pivotY
					&& IsTailNeeded(line, pivot, effectiveTail))
				{
					builder.Append(effectiveTail);
				}

				if (line.Length > pivot)
				{
					builder.Append(
						line,
						pivot,
						line.Length - pivot);
				}

				lines[i] = builder.ToString();
			}

			return lines;
		}

		private string ApplySubstitutions(
			string line)
		{
			var result = line;

			if (!string.IsNullOrEmpty(Eyes))
			{
				result = result.Replace(
					EyesToken,
					Eyes);
			}

			if (!string.IsNullOrEmpty(Tongue))
			{
				result = result.Replace(
					TongueToken,
					Tongue);
			}

			foreach (var substitution in Substitutions)
			{
				if (string.IsNullOrEmpty(substitution.Key)
					|| substitution.Value == null)
				{
					continue;
				}

				result = result.Replace(
					substitution.Key,
					substitution.Value);
			}

			return result;
		}

		private string GetEffectiveTail(
			EBubbleStyle style)
		{
			if (SpeechTail != null)
			{
				return SpeechTail;
			}

			return style == EBubbleStyle.THINK
				? DefaultThinkTail
				: DefaultSayTail;
		}

		private static bool IsTailNeeded(
			string line,
			int pivot,
			string effectiveTail)
		{
			return !string.IsNullOrEmpty(effectiveTail)
				&& (pivot >= line.Length
					|| char.IsWhiteSpace(line[pivot]));
		}

		#endregion

		private static string NormalizeLineBreaks(
			string value)
		{
			return value
				.Replace("\r\n", "\n")
				.Replace('\r', '\n');
		}
	}
}

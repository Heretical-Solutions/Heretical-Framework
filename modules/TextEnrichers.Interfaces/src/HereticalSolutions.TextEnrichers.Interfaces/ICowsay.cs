using System.Collections.Generic;

namespace HereticalSolutions.Logging.Enrichment
{
	/// <summary>
	/// Renders text inside a speech (or thought) bubble above an ASCII art image,
	/// in the style of cowsay.
	///
	/// Implementations are mutable configuration objects: set the image, pivot,
	/// bubble geometry and substitutions, then call <see cref="Say"/> as many
	/// times as needed. They are not guaranteed to be thread safe.
	///
	/// Rendering is verbatim with regard to explicit line breaks: the output of
	/// <see cref="Say"/> can be fed back into <see cref="Say"/> to nest bubbles,
	/// and the inner render survives the outer bubble unchanged apart from being
	/// shifted to the text column.
	///
	/// Line widths are counted in characters. Wide characters (CJK, emoji) occupy
	/// two console cells but are counted as one character, so bubbles containing
	/// them will look slightly ragged in a monospace output. This matches the
	/// behaviour of classic cowsay.
	/// </summary>
	public interface ICowsay
	{
		#region Image

		/// <summary>
		/// The image currently drawn under the bubble, as passed to
		/// <see cref="SetImage"/>.
		/// </summary>
		string Image { get; }

		/// <summary>
		/// Column of the image aligned with the first text column of the bubble.
		/// </summary>
		int PivotX { get; }

		/// <summary>
		/// Line of the image placed directly under the bubble.
		/// </summary>
		int PivotY { get; }

		/// <summary>
		/// Sets the image drawn under the bubble by <see cref="Say"/>.
		/// </summary>
		/// <param name="image">
		/// ASCII art, one or more lines separated by <c>\n</c>, <c>\r</c> or
		/// <c>\r\n</c>. Trailing whitespace and trailing empty lines are trimmed.
		/// </param>
		/// <param name="pivotX">
		/// Zero based column of the image aligned with the first text column of
		/// the bubble. The part of the image left of the pivot is shifted right
		/// so that the pivot lands on that column; a pivot that is already to the
		/// right of it leaves the image at column 0. Negative values are clamped
		/// to 0.
		/// </param>
		/// <param name="pivotY">
		/// Zero based line of the image placed directly under the bubble.
		/// Out of range values are clamped.
		/// </param>
		void SetImage(
			string image,
			int pivotX,
			int pivotY);

		#endregion

		#region Bubble

		/// <summary>
		/// Border and tail style of the bubble. Default is
		/// <see cref="EBubbleStyle.SAY"/>.
		/// </summary>
		EBubbleStyle BubbleStyle { get; set; }

		/// <summary>
		/// Maximum number of text characters per bubble line. Words are wrapped
		/// at this width; a word longer than the bubble is split.
		/// </summary>
		int BubbleWidth { get; set; }

		/// <summary>
		/// Text inserted between the bubble border and the text.
		/// Default is a single space. <c>null</c> is treated as empty.
		/// </summary>
		string BubblePadding { get; set; }

		/// <summary>
		/// Tail drawn at the pivot position on the pivot line of the image,
		/// gluing it to the bubble. Only drawn when the pivot cell of the image
		/// is blank; when the art already draws something at the pivot, the art
		/// is left untouched. Set to <c>null</c> or an empty string to never
		/// draw a tail. Default depends on <see cref="BubbleStyle"/>: "\___|"
		/// for speech, "o" for thought.
		/// </summary>
		string SpeechTail { get; set; }

		#endregion

		#region Substitutions

		/// <summary>
		/// Value substituted for every "{eyes}" token in the image before it is
		/// drawn. Default is "oo". Substitutions are not applied to tokens that
		/// were produced by earlier substitutions.
		/// </summary>
		string Eyes { get; set; }

		/// <summary>
		/// Value substituted for every "{tongue}" token in the image before it
		/// is drawn. Default is four blanks, preserving the column alignment of
		/// the built-in image. Substitutions are not applied to tokens that
		/// were produced by earlier substitutions.
		/// </summary>
		string Tongue { get; set; }

		/// <summary>
		/// Additional token substitutions applied to the image before it is
		/// drawn. Keys and values are substituted in the order of enumeration;
		/// values are never re-scanned for further tokens.
		/// </summary>
		IDictionary<string, string> Substitutions { get; }

		#endregion

		#region Render

		/// <summary>
		/// Returns <paramref name="text"/> in a bubble above the current image.
		/// </summary>
		/// <param name="text">
		/// Text to speak. Explicit line breaks are kept, trailing line breaks are
		/// ignored and every line is copied verbatim, so art keeps its spacing.
		/// A line longer than <see cref="BubbleWidth"/> is word wrapped, which
		/// collapses whitespace runs to one space, and a word longer than the
		/// bubble is split.
		/// </param>
		/// <returns>
		/// A multi line string terminated by a newline, ready to be written to a
		/// console or log sink.
		/// </returns>
		string Say(
			string text);

		/// <summary>
		/// Returns a copy of this cowsay with the same image, pivot, bubble
		/// geometry and substitutions. The copy is independent: configuring it
		/// does not affect the original.
		/// </summary>
		ICowsay Clone();

		#endregion
	}
}

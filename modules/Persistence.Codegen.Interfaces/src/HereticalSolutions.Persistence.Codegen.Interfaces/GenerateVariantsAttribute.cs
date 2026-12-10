using System;

namespace HereticalSolutions.Persistence.Codegen
{
	/// <summary>
	/// Marks a partial class for persistence-variant generation.
	/// The sync-whole implementation is handwritten; the generator emits the
	/// Async / Block / AsyncBlock partials (<c>*.Async.g.cs</c>,
	/// <c>*.Block.g.cs</c>, <c>*.AsyncBlock.g.cs</c>) from the per-family
	/// Scriban templates in <c>Persistence.Codegen/Templates</c>.
	/// </summary>
	/// <remarks>
	/// A handwritten variant partial beside the sync file suppresses generation
	/// of that variant for that class.
	/// </remarks>
	[AttributeUsage(AttributeTargets.Class, AllowMultiple = false)]
	public class GenerateVariantsAttribute
		: Attribute
	{
		/// <summary>
		/// The component family — selects the template set:
		/// "Visitor" | "FormatSerializer" | "DataConverter" | "Medium".
		/// </summary>
		public string Family { get; set; } = string.Empty;

		/// <summary>Generate the async variant (default true).</summary>
		public bool Async { get; set; } = true;

		/// <summary>Generate the block variant (default true).</summary>
		public bool Block { get; set; } = true;

		/// <summary>Generate the async-block variant (default true).</summary>
		public bool AsyncBlock { get; set; } = true;
	}
}

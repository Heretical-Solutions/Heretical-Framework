using System;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving
{
	/// <summary>
	/// An assembly image in memory: the PE bytes plus optional symbols.
	/// </summary>
	/// <remarks>
	/// Hosts hand the compiler's output in this form and receive the woven
	/// result in the same form, which keeps the engine agnostic about whether
	/// the bytes came from Unity's in-memory compilation or a file on disk.
	/// </remarks>
	public sealed class AssemblyImage
	{
		/// <summary>
		/// Creates an assembly image.
		/// </summary>
		public AssemblyImage(
			byte[] peData,
			byte[] pdbData = null)
		{
			PeData = peData ?? Array.Empty<byte>();
			PdbData = pdbData ?? Array.Empty<byte>();
		}

		/// <summary>
		/// The PE image bytes.
		/// </summary>
		public byte[] PeData { get; }

		/// <summary>
		/// The portable PDB bytes, or an empty array when symbols are absent.
		/// </summary>
		public byte[] PdbData { get; }

		/// <summary>
		/// Whether symbol data is present.
		/// </summary>
		public bool HasSymbols => PdbData != null && PdbData.Length > 0;
	}

	/// <summary>
	/// The outcome of a weave: the resulting image and the ranges applied.
	/// </summary>
	public sealed class WeaverResult
	{
		/// <summary>
		/// Creates a result.
		/// </summary>
		public WeaverResult(
			AssemblyImage image,
			int wovenRanges)
		{
			Image = image ?? throw new ArgumentNullException(nameof(image));
			WovenRanges = wovenRanges;
		}

		/// <summary>
		/// The woven image. When <see cref="WovenRanges"/> is zero this is the
		/// original image, unchanged.
		/// </summary>
		public AssemblyImage Image { get; }

		/// <summary>
		/// How many method bodies were rewritten.
		/// </summary>
		public int WovenRanges { get; }

		/// <summary>
		/// Whether the weave changed anything.
		/// </summary>
		public bool Changed => WovenRanges > 0;
	}
}

using System.IO;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// A medium backed by an open <see cref="Stream"/>. Sequential formats and
	/// block operations use the stream directly. The stream is opened/closed by
	/// the serializer's root operation (root-only lifecycle) — nested operations
	/// never touch it.
	/// </summary>
	public interface IMediumWithStream
	{
		/// <summary>The currently open stream, or null when closed.</summary>
		Stream Stream { get; }

		/// <summary>Whether the stream is currently open.</summary>
		bool StreamOpen { get; }

		/// <summary>The current stream mode (read/write/append/none).</summary>
		EStreamMode CurrentMode { get; }
	}
}

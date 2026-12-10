namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Explicit read/write/append lifecycle control over a medium's underlying
	/// resource (typically a stream). The serializer's root operation calls
	/// Initialize*/Finalize* pairs; nested operations never touch the medium.
	/// </summary>
	public interface IHasReadWriteControl
	{
		/// <summary>Whether the medium supports a simultaneously open read+write stream.</summary>
		bool SupportsSimultaneousReadAndWrite { get; }

		/// <summary>Opens the resource for reading.</summary>
		void InitializeRead();

		/// <summary>Closes the resource after reading.</summary>
		void FinalizeRead();

		/// <summary>Opens the resource for writing (fresh, truncating).</summary>
		void InitializeWrite();

		/// <summary>Closes the resource after writing.</summary>
		void FinalizeWrite();

		/// <summary>Opens the resource for appending.</summary>
		void InitializeAppend();

		/// <summary>Closes the resource after appending.</summary>
		void FinalizeAppend();

		/// <summary>Opens the resource for simultaneous read+write.</summary>
		void InitializeReadAndWrite();

		/// <summary>Closes the resource after simultaneous read+write.</summary>
		void FinalizeReadAndWrite();
	}
}

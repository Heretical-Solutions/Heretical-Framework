using System;
using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Positional file writer for one destination file (spec §4.4).
	/// Single async FileStream (FileShare.Read); positional writes are serialized
	/// through one SemaphoreSlim (single-stream disk writes are a documented,
	/// accepted caveat — network is the bottleneck).
	/// </summary>
	public interface ITransferStorage : IPositionalSink, IDisposable
	{
		/// <summary>True after <see cref="Open"/> succeeded.</summary>
		bool IsOpen { get; }

		/// <summary>Current file length in bytes.</summary>
		long Length { get; }

		/// <summary>
		/// Opens (creating if needed) the destination file.
		/// <paramref name="preallocateLength"/> ≥ 0 pre-allocates the file; a
		/// pre-allocation failure downgrades to grow-as-written and is never fatal (R6).
		/// </summary>
		void Open(string path, long preallocateLength = -1);

		/// <summary>Ensures the file is at least <paramref name="length"/> bytes (extends with zeros).</summary>
		void EnsureLength(long length);

		/// <summary>Truncates the file to exactly <paramref name="length"/> bytes.</summary>
		void TrimTo(long length);

		/// <summary>Flushes buffers and forces an OS-level flush-to-disk.</summary>
		void HardFlush();
	}
}

using System.Threading;
using System.Threading.Tasks;

namespace HereticalSolutions.Networking.FileTransfer
{
	/// <summary>
	/// Minimal positional-write target used by protocol handlers so network and disk
	/// overlap per pooled buffer instead of per chunk (spec §4.3).
	/// Implemented by the storage layer.
	/// </summary>
	public interface IPositionalSink
	{
		/// <summary>Writes <paramref name="count"/> bytes from <paramref name="buffer"/> at <paramref name="offset"/>.</summary>
		Task WriteAsync(long offset, byte[] buffer, int count, CancellationToken ct);
	}
}

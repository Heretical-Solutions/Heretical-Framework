using System;

namespace HereticalSolutions.AssetPipeline
{
	/// <summary>
	/// A refcount lease on a loaded asset payload. Releasing the last
	/// lease unloads the payload and decrements the refcounts of its dependencies.
	/// Disposing is idempotent; a disposed ref is invalid and its
	/// <see cref="Value"/> throws <see cref="ObjectDisposedException"/>.
	/// </summary>
	/// <typeparam name="T">The payload type this lease was acquired as.</typeparam>
	public interface IAssetRef<T> : IDisposable
	{
		/// <summary>Guid of the asset this lease holds.</summary>
		Guid Guid { get; }

		/// <summary>False after the ref has been disposed.</summary>
		bool IsValid { get; }

		/// <summary>The loaded payload. Throws when the ref is no longer valid.</summary>
		T Value { get; }
	}
}

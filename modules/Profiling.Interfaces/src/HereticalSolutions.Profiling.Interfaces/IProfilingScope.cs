using System;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// A lightweight, disposable timing scope returned by
	/// <see cref="IProfilingMarker.Begin"/>. Disposing ends the scope and
	/// records elapsed time on the parent marker. Implementations are
	/// typically structs to avoid heap allocation on the hot path.
	/// </summary>
	/// <remarks>
	/// <see cref="IDisposable.Dispose"/> is idempotent — disposing twice is
	/// safe and does not double-count time.
	/// </remarks>
	public interface IProfilingScope
		: IDisposable
	{
	}
}

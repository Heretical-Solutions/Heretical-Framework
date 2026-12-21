using System;
using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// The central hub of the profiling system. Owns the marker registry,
	/// frame history ring buffer, and backend chain.
	/// </summary>
	/// <remarks>
	/// Multiple sessions can coexist. A default session is created automatically.
	/// Sessions are disposable and independently testable.
	/// </remarks>
	public interface IProfilerSession
		: IDisposable
	{
		/// <summary>
		/// Whether profiling is currently enabled. When <c>false</c>,
		/// <see cref="IProfilingMarker.Begin"/> returns a no-op scope with
		/// zero overhead.
		/// </summary>
		bool IsEnabled { get; set; }

		/// <summary>
		/// Whether a frame is currently active (between <see cref="BeginFrame"/>
		/// and <see cref="EndFrame"/>).
		/// </summary>
		bool IsFrameActive { get; }

		/// <summary>
		/// All registered markers, keyed by name.
		/// </summary>
		IReadOnlyDictionary<string, IProfilingMarker> Markers { get; }

		/// <summary>
		/// The frame history ring buffer.
		/// </summary>
		IFrameHistory FrameHistory { get; }

		/// <summary>
		/// All currently registered backends.
		/// </summary>
		IReadOnlyList<IProfilerBackend> Backends { get; }

		/// <summary>
		/// Gets an existing marker by name, or creates a new one if none exists.
		/// </summary>
		/// <param name="name">Unique marker name (e.g. <c>"Physics.Simulate"</c>).</param>
		/// <param name="category">Optional category for filtering.</param>
		/// <returns>The existing or newly created marker.</returns>
		IProfilingMarker GetOrCreateMarker(
			string name,
			string category = "");

		/// <summary>
		/// Registers a backend. Events are forwarded to all available backends.
		/// </summary>
		/// <param name="backend">The backend to add.</param>
		void AddBackend(
			IProfilerBackend backend);

		/// <summary>
		/// Removes a backend.
		/// </summary>
		/// <param name="backend">The backend to remove.</param>
		/// <returns><c>true</c> if the backend was present and removed.</returns>
		bool RemoveBackend(
			IProfilerBackend backend);

		/// <summary>
		/// Marks the beginning of a new frame. Resets per-frame accumulators
		/// on all markers.
		/// </summary>
		void BeginFrame();

		/// <summary>
		/// Marks the end of the current frame. Snapshots per-frame data into
		/// the frame history and notifies all backends via
		/// <see cref="IProfilerBackend.OnFrameEnd"/>.
		/// </summary>
		void EndFrame();

		/// <summary>
		/// Returns an immutable snapshot of all current marker data.
		/// Does NOT clear any data — multiple callers can snapshot freely.
		/// </summary>
		/// <returns>A point-in-time snapshot of all markers.</returns>
		ProfilingSnapshot Snapshot();

		/// <summary>
		/// Clears all accumulated data on all markers and resets the frame
		/// history. Markers themselves remain registered.
		/// </summary>
		void Reset();
	}
}

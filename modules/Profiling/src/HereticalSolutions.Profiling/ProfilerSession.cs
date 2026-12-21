using System;
using System.Collections.Generic;

namespace HereticalSolutions.Profiling
{
	/// <summary>
	/// Default implementation of <see cref="IProfilerSession"/>. Owns the marker
	/// registry, frame history ring buffer, and backend chain.
	/// </summary>
	public sealed class ProfilerSession
		: IProfilerSession
	{
		private readonly Dictionary<string, IProfilingMarker> markers;
		private readonly List<IProfilerBackend> backends;
		private readonly FrameHistoryBuffer frameHistory;
		private readonly object lockObject = new object();

		/// <summary>
		/// Immutable snapshot of <see cref="backends"/>. Rebuilt only when the
		/// backend list changes, so marker begin/end forwarding never allocates
		/// and never holds the session lock while calling into a backend.
		/// </summary>
		private volatile IProfilerBackend[] backendsSnapshot = System.Array.Empty<IProfilerBackend>();

		private int frameNumber;
		private long frameStartTimestamp;
		private bool frameActive;
		private bool isEnabled;
		private int disposed;

		/// <summary>
		/// Initializes a new session with the given frame history capacity.
		/// </summary>
		/// <param name="frameHistoryCapacity">
		/// Maximum number of frames to retain in the ring buffer.
		/// </param>
		public ProfilerSession(
			int frameHistoryCapacity = 120)
		{
			markers = new Dictionary<string, IProfilingMarker>();
			backends = new List<IProfilerBackend>();
			frameHistory = new FrameHistoryBuffer(frameHistoryCapacity);
			isEnabled = true;
			frameNumber = 0;
			frameActive = false;
		}

		/// <inheritdoc/>
		public bool IsEnabled
		{
			get => isEnabled;
			set => isEnabled = value;
		}

		/// <inheritdoc/>
		public bool IsFrameActive => frameActive;

		/// <inheritdoc/>
		public IReadOnlyDictionary<string, IProfilingMarker> Markers => markers;

		/// <inheritdoc/>
		public IFrameHistory FrameHistory => frameHistory;

		/// <inheritdoc/>
		public IReadOnlyList<IProfilerBackend> Backends => backends;

		/// <inheritdoc/>
		public IProfilingMarker GetOrCreateMarker(
			string name,
			string category = "")
		{
			ThrowIfDisposed();

			lock (lockObject)
			{
				if (markers.TryGetValue(name, out var existing))
					return existing;

				var marker = new ProfilingMarker(name, category, this);
				markers[name] = marker;
				return marker;
			}
		}

		/// <inheritdoc/>
		public void AddBackend(
			IProfilerBackend backend)
		{
			ThrowIfDisposed();

			if (backend == null)
				throw new ArgumentNullException(nameof(backend));

			lock (lockObject)
			{
				if (!backends.Contains(backend))
				{
					backends.Add(backend);
					backendsSnapshot = backends.ToArray();
				}
			}
		}

		/// <inheritdoc/>
		public bool RemoveBackend(
			IProfilerBackend backend)
		{
			ThrowIfDisposed();

			if (backend == null)
				return false;

			lock (lockObject)
			{
				bool removed = backends.Remove(backend);

				if (removed)
					backendsSnapshot = backends.ToArray();

				return removed;
			}
		}

		/// <inheritdoc/>
		public void BeginFrame()
		{
			ThrowIfDisposed();

			frameNumber++;
			frameStartTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
			frameActive = true;
		}

		/// <inheritdoc/>
		public void EndFrame()
		{
			ThrowIfDisposed();

			if (!frameActive)
				throw new ProfilingSessionException(
					"EndFrame called without a matching BeginFrame.");

			long frameEndTimestamp = System.Diagnostics.Stopwatch.GetTimestamp();
			double frameTimeMs =
				(frameEndTimestamp - frameStartTimestamp)
				* (1000.0 / System.Diagnostics.Stopwatch.Frequency);

			// Rotate per-frame counters on all markers
			List<MarkerSnapshot> frameMarkers;
			lock (lockObject)
			{
				frameMarkers = new List<MarkerSnapshot>(markers.Count);

				foreach (var kvp in markers)
				{
					if (kvp.Value is ProfilingMarker marker)
					{
						marker.RotateFrame();
						frameMarkers.Add(marker.CaptureSnapshot());
					}
				}
			}

			// Record frame in history
			frameHistory.RecordFrame(new FrameSnapshot
			{
				FrameNumber = frameNumber,
				FrameTimeMs = frameTimeMs,
				Markers = frameMarkers,
			});

			frameActive = false;

			// Notify backends
			NotifyFrameEnd();
		}

		/// <inheritdoc/>
		public ProfilingSnapshot Snapshot()
		{
			ThrowIfDisposed();

			Dictionary<string, MarkerSnapshot> snapshotMarkers;

			lock (lockObject)
			{
				snapshotMarkers = new Dictionary<string, MarkerSnapshot>(markers.Count);

				foreach (var kvp in markers)
				{
					if (kvp.Value is ProfilingMarker marker)
					{
						snapshotMarkers[kvp.Key] = marker.CaptureSnapshot();
					}
				}
			}

			double currentFrameTimeMs = 0;
			if (frameActive)
			{
				currentFrameTimeMs =
					(System.Diagnostics.Stopwatch.GetTimestamp() - frameStartTimestamp)
					* (1000.0 / System.Diagnostics.Stopwatch.Frequency);
			}

			return new ProfilingSnapshot(
				snapshotMarkers,
				frameNumber,
				currentFrameTimeMs);
		}

		/// <inheritdoc/>
		public void Reset()
		{
			ThrowIfDisposed();

			lock (lockObject)
			{
				foreach (var kvp in markers)
				{
					if (kvp.Value is ProfilingMarker marker)
						marker.Reset();
				}
			}

			frameHistory.Clear();
			frameNumber = 0;
			frameActive = false;
		}

		/// <summary>
		/// Called by <see cref="ProfilingMarker"/> when a scope begins.
		/// Forwards the event to all available backends.
		/// </summary>
		/// <remarks>
		/// The backend list is snapshotted without allocating by iterating the
		/// live list under the lock. Marker begin/end fire on every profiled
		/// scope, so avoiding a per-call array allocation matters.
		/// </remarks>
		internal void NotifyMarkerBegin(
			IProfilingMarker marker)
		{
			var snapshot = backendsSnapshot;

			for (int i = 0; i < snapshot.Length; i++)
			{
				if (snapshot[i].IsAvailable)
				{
					snapshot[i].OnMarkerBegin(marker);
				}
			}
		}

		/// <summary>
		/// Called by <see cref="ProfilingMarker"/> when a scope ends.
		/// Forwards the event to all available backends.
		/// </summary>
		internal void NotifyMarkerEnd(
			IProfilingMarker marker,
			double elapsedMs,
			long allocatedBytes)
		{
			var snapshot = backendsSnapshot;

			for (int i = 0; i < snapshot.Length; i++)
			{
				if (snapshot[i].IsAvailable)
				{
					snapshot[i].OnMarkerEnd(marker, elapsedMs, allocatedBytes);
				}
			}
		}

		private void NotifyFrameEnd()
		{
			var snapshot = backendsSnapshot;

			for (int i = 0; i < snapshot.Length; i++)
			{
				if (snapshot[i].IsAvailable)
				{
					snapshot[i].OnFrameEnd(this);
				}
			}
		}

		private void ThrowIfDisposed()
		{
			if (disposed == 1)
				throw new ObjectDisposedException(nameof(ProfilerSession));
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			if (System.Threading.Interlocked.Exchange(ref disposed, 1) == 1)
				return;

			lock (lockObject)
			{
				foreach (var kvp in markers)
				{
					kvp.Value?.Dispose();
				}

				markers.Clear();
				backends.Clear();
			}

			frameHistory.Clear();
		}
	}
}

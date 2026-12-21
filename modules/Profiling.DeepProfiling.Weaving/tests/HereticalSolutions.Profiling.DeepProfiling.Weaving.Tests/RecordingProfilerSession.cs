using System;
using System.Collections.Generic;
using HereticalSolutions.Profiling;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// Records the scope calls the deep-profiling runtimes make, so tests can pin
	/// marker creation, lightweight-scope use, and dispose balance without a backend.
	/// </summary>
	public sealed class RecordingProfilerSession : IProfilerSession
	{
		/// <summary>
		/// Whether the session reports profiling enabled.
		/// </summary>
		public bool IsEnabled { get; set; } = true;

		/// <summary>
		/// Every marker this session created, keyed by name.
		/// </summary>
		public readonly Dictionary<string, RecordingMarker> CreatedMarkers = new Dictionary<string, RecordingMarker>();

		/// <inheritdoc/>
		public IReadOnlyDictionary<string, IProfilingMarker> Markers =>
			(IReadOnlyDictionary<string, IProfilingMarker>)CreatedMarkers;

		/// <summary>
		/// How many times <see cref="GetOrCreateMarker"/> was called.
		/// </summary>
		public int GetOrCreateMarkerCount;

		/// <summary>
		/// Whether a frame is active (never, for the fake).
		/// </summary>
		public bool IsFrameActive => false;

		/// <summary>
		/// Not used by the deep-profiling runtimes.
		/// </summary>
		public IFrameHistory FrameHistory => throw new NotSupportedException();

		/// <summary>
		/// Not used by the deep-profiling runtimes.
		/// </summary>
		public IReadOnlyList<IProfilerBackend> Backends => throw new NotSupportedException();

		/// <summary>
		/// Returns the existing marker or creates a recording one.
		/// </summary>
		public IProfilingMarker GetOrCreateMarker(string name, string category = "")
		{
			GetOrCreateMarkerCount++;
			if (!CreatedMarkers.TryGetValue(name, out var marker))
			{
				marker = new RecordingMarker(name, category);
				CreatedMarkers[name] = marker;
			}
			return marker;
		}

		/// <summary>
		/// Not used by the deep-profiling runtimes.
		/// </summary>
		public void AddBackend(IProfilerBackend backend) => throw new NotSupportedException();

		/// <summary>
		/// Not used by the deep-profiling runtimes.
		/// </summary>
		public bool RemoveBackend(IProfilerBackend backend) => throw new NotSupportedException();

		/// <summary>
		/// No-op frame boundary.
		/// </summary>
		public void BeginFrame()
		{
		}

		/// <summary>
		/// No-op frame boundary.
		/// </summary>
		public void EndFrame()
		{
		}

		/// <summary>
		/// Not used by the deep-profiling runtimes.
		/// </summary>
		public ProfilingSnapshot Snapshot() => throw new NotSupportedException();

		/// <summary>
		/// No-op reset.
		/// </summary>
		public void Reset()
		{
		}

		/// <summary>
		/// No-op dispose.
		/// </summary>
		public void Dispose()
		{
		}
	}

	/// <summary>
	/// A marker that records every scope it opens.
	/// </summary>
	public sealed class RecordingMarker : IProfilingMarker
	{
		/// <summary>
		/// Creates the recording marker.
		/// </summary>
		public RecordingMarker(string name, string category)
		{
			Name = name;
			Category = category;
		}

		/// <inheritdoc/>
		public string Name { get; }

		/// <inheritdoc/>
		public string Category { get; }

		/// <summary>
		/// How many <see cref="Begin"/> calls opened scopes.
		/// </summary>
		public int BeginCount;

		/// <summary>
		/// How many <see cref="BeginLightweight"/> calls opened scopes.
		/// </summary>
		public int BeginLightweightCount;

		/// <summary>
		/// Every scope this marker opened.
		/// </summary>
		public readonly List<RecordingScope> Scopes = new List<RecordingScope>();

		/// <inheritdoc/>
		public IProfilingScope Begin()
		{
			BeginCount++;
			var scope = new RecordingScope();
			Scopes.Add(scope);
			return scope;
		}

		/// <inheritdoc/>
		public IProfilingScope BeginLightweight()
		{
			BeginLightweightCount++;
			var scope = new RecordingScope();
			Scopes.Add(scope);
			return scope;
		}

		/// <inheritdoc/>
		public ProfilingScope BeginUnboxed() => throw new NotSupportedException();

		/// <inheritdoc/>
		public ProfilingScope BeginLightweightUnboxed() => throw new NotSupportedException();

		/// <inheritdoc/>
		public double TotalElapsedMs => 0d;

		/// <inheritdoc/>
		public long TotalCalls => Scopes.Count;

		/// <inheritdoc/>
		public double CurrentFrameElapsedMs => 0d;

		/// <inheritdoc/>
		public long CurrentFrameCalls => 0;

		/// <inheritdoc/>
		public double LastFrameElapsedMs => 0d;

		/// <inheritdoc/>
		public long LastFrameCalls => 0;

		/// <inheritdoc/>
		public long TotalAllocatedBytes => 0;

		/// <inheritdoc/>
		public long CurrentFrameAllocatedBytes => 0;

		/// <inheritdoc/>
		public long LastFrameAllocatedBytes => 0;

		/// <inheritdoc/>
		public void Dispose()
		{
		}
	}

	/// <summary>
	/// A scope that records how many times it was disposed.
	/// </summary>
	public sealed class RecordingScope : IProfilingScope
	{
		/// <summary>
		/// How many dispose calls reached this scope.
		/// </summary>
		public int DisposeCount { get; private set; }

		/// <inheritdoc/>
		public void Dispose()
		{
			DisposeCount++;
		}
	}
}
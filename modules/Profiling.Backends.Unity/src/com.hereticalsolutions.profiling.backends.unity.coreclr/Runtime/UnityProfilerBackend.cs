using System;
using System.Collections.Generic;
using UnityEngine.Profiling;

namespace HereticalSolutions.Profiling.Backends.Unity
{
	/// <summary>
	/// Unity Profiler backend. Creates a <see cref="CustomSampler"/> per marker
	/// so that profiling data appears in Unity's built-in Profiler window
	/// (Window > Analysis > Profiler).
	/// </summary>
	/// <remarks>
	/// <para>
	/// Unlike Tracy, Unity's <see cref="CustomSampler.Begin"/>/<see cref="CustomSampler.End"/>
	/// must be called in LIFO order on the same thread. This backend maintains a
	/// per-thread stack of active samplers to ensure correct nesting.
	/// </para>
	/// <para>
	/// Samplers are created lazily on first use and cached for the lifetime of
	/// the backend. <see cref="CustomSampler"/> does not need explicit disposal.
	/// </para>
	/// </remarks>
	public sealed class UnityProfilerBackend
		: IProfilerBackend,
		IDisposable
	{
		private readonly Dictionary<string, CustomSampler> samplers;

		private readonly Dictionary<string, Recorder> recorders;

		private readonly object lockObject = new object();

		private readonly int mainThreadId;

		/// <summary>
		/// When true, markers that fire on non-main threads are ignored. Unity's
		/// <see cref="CustomSampler"/> creation and begin/end are only valid on
		/// the main thread; using them from worker threads corrupts Unity's
		/// internal profiler state and can crash the editor.
		/// </summary>
		public bool MainThreadOnly { get; set; } = true;

		/// <inheritdoc/>
		public string BackendName => "UnityProfiler";

		/// <inheritdoc/>
		public bool IsAvailable => true;

		/// <summary>
		/// Initializes a new Unity Profiler backend.
		/// </summary>
		public UnityProfilerBackend()
		{
			samplers = new Dictionary<string, CustomSampler>();
			recorders = new Dictionary<string, Recorder>();
			mainThreadId = System.Threading.Thread.CurrentThread.ManagedThreadId;
		}

		/// <inheritdoc/>
		public void OnMarkerBegin(
			IProfilingMarker marker)
		{
			if (MainThreadOnly &&
				System.Threading.Thread.CurrentThread.ManagedThreadId != mainThreadId)
			{
				return;
			}

			CustomSampler sampler;

			lock (lockObject)
			{
				sampler = GetOrCreateSampler(marker.Name);
			}

			sampler.Begin();
		}

		/// <inheritdoc/>
		public void OnMarkerEnd(
			IProfilingMarker marker,
			double elapsedMs,
			long allocatedBytes)
		{
			if (MainThreadOnly &&
				System.Threading.Thread.CurrentThread.ManagedThreadId != mainThreadId)
			{
				return;
			}

			CustomSampler sampler;

			lock (lockObject)
			{
				if (!samplers.TryGetValue(marker.Name, out sampler))
					return;
			}

			sampler.End();
		}

		/// <inheritdoc/>
		public void OnFrameEnd(
			IProfilerSession session)
		{
			// Unity Profiler handles frame boundaries internally.
		}

		/// <summary>
		/// Gets the Unity <see cref="Recorder"/> for a marker, if one has been created.
		/// Returns <c>null</c> if the marker has not been used yet.
		/// </summary>
		public Recorder GetRecorder(
			string markerName)
		{
			lock (lockObject)
			{
				recorders.TryGetValue(markerName, out var recorder);
				return recorder;
			}
		}

		/// <summary>
		/// Gets the elapsed nanoseconds recorded by Unity's profiler for a marker.
		/// Returns 0 if the recorder is unavailable.
		/// </summary>
		public long GetElapsedNanoseconds(
			string markerName)
		{
			lock (lockObject)
			{
				if (recorders.TryGetValue(markerName, out var recorder))
					return recorder.elapsedNanoseconds;
			}

			return 0;
		}

		/// <summary>
		/// Gets the sample count recorded by Unity's profiler for a marker.
		/// Returns 0 if the recorder is unavailable.
		/// </summary>
		public int GetSampleCount(
			string markerName)
		{
			lock (lockObject)
			{
				if (recorders.TryGetValue(markerName, out var recorder))
					return recorder.sampleBlockCount;
			}

			return 0;
		}

		private CustomSampler GetOrCreateSampler(
			string name)
		{
			if (samplers.TryGetValue(name, out var existing))
				return existing;

			var sampler = CustomSampler.Create(name);
			samplers[name] = sampler;
			recorders[name] = sampler.GetRecorder();
			return sampler;
		}

		/// <inheritdoc/>
		public void Dispose()
		{
			lock (lockObject)
			{
				samplers.Clear();
				recorders.Clear();
			}
		}
	}
}

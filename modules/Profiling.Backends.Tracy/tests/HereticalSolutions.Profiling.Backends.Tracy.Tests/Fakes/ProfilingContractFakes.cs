using System;
using System.Collections.Generic;
using HereticalSolutions.Profiling;

namespace HereticalSolutions.Profiling.Backends.Tracy.Tests.Fakes
{
	/// <summary>
	/// Test-local fake of the merged <see cref="IProfilingMarker"/> contract.
	/// The Tracy backend reads only <see cref="Name"/> and <see cref="Category"/>;
	/// every other member is inert or throws so an accidental extra consumption
	/// fails loudly instead of passing silently.
	/// </summary>
	public sealed class FakeMarker
		: IProfilingMarker
	{
		public FakeMarker(
			string name,
			string category)
		{
			Name = name;
			Category = category;
		}

		public string Name { get; }

		public string Category { get; }

		public IProfilingScope Begin()
		{
			throw new NotSupportedException("The Tracy backend never begins scopes through the marker.");
		}

		public IProfilingScope BeginLightweight()
		{
			throw new NotSupportedException("The Tracy backend never begins scopes through the marker.");
		}

		public ProfilingScope BeginUnboxed()
		{
			throw new NotSupportedException("The Tracy backend never begins scopes through the marker.");
		}

		public ProfilingScope BeginLightweightUnboxed()
		{
			throw new NotSupportedException("The Tracy backend never begins scopes through the marker.");
		}

		public double TotalElapsedMs
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public long TotalCalls
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public double CurrentFrameElapsedMs
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public long CurrentFrameCalls
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public double LastFrameElapsedMs
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public long LastFrameCalls
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker timing."); }
		}

		public long TotalAllocatedBytes
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker allocations."); }
		}

		public long CurrentFrameAllocatedBytes
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker allocations."); }
		}

		public long LastFrameAllocatedBytes
		{
			get { throw new NotSupportedException("The Tracy backend never reads marker allocations."); }
		}

		public void Dispose()
		{
		}
	}

	/// <summary>
	/// Test-local fake of the merged <see cref="IFrameHistory"/> contract, backed
	/// by a fixed list of snapshots.
	/// </summary>
	public sealed class FakeFrameHistory
		: IFrameHistory
	{
		private readonly List<FrameSnapshot> frames;

		public FakeFrameHistory(
			params FrameSnapshot[] frames)
		{
			this.frames = new List<FrameSnapshot>(frames);
		}

		public int Capacity
		{
			get { return frames.Count; }
		}

		public int Count
		{
			get { return frames.Count; }
		}

		public FrameSnapshot GetFrame(
			int index)
		{
			return frames[index];
		}

		public IEnumerable<FrameSnapshot> Frames
		{
			get { return frames; }
		}

		public void Clear()
		{
			frames.Clear();
		}
	}

	/// <summary>
	/// Test-local fake of the merged <see cref="IProfilerSession"/> contract. The
	/// Tracy backend reads only <see cref="FrameHistory"/> (null-safe); every
	/// other member throws so an accidental extra consumption fails loudly.
	/// </summary>
	public sealed class FakeSession
		: IProfilerSession
	{
		public FakeSession(
			IFrameHistory frameHistory)
		{
			FrameHistory = frameHistory;
		}

		public bool IsEnabled
		{
			get { throw new NotSupportedException("The Tracy backend never reads session state."); }
			set { throw new NotSupportedException("The Tracy backend never reads session state."); }
		}

		public bool IsFrameActive
		{
			get { throw new NotSupportedException("The Tracy backend never reads session state."); }
		}

		public IReadOnlyDictionary<string, IProfilingMarker> Markers
		{
			get { throw new NotSupportedException("The Tracy backend never reads session markers."); }
		}

		public IFrameHistory FrameHistory { get; }

		public IReadOnlyList<IProfilerBackend> Backends
		{
			get { throw new NotSupportedException("The Tracy backend never reads session backends."); }
		}

		public IProfilingMarker GetOrCreateMarker(
			string name,
			string category = "")
		{
			throw new NotSupportedException("The Tracy backend never creates markers.");
		}

		public void AddBackend(
			IProfilerBackend backend)
		{
			throw new NotSupportedException("The Tracy backend never registers backends.");
		}

		public bool RemoveBackend(
			IProfilerBackend backend)
		{
			throw new NotSupportedException("The Tracy backend never removes backends.");
		}

		public void BeginFrame()
		{
			throw new NotSupportedException("The Tracy backend never drives frames.");
		}

		public void EndFrame()
		{
			throw new NotSupportedException("The Tracy backend never drives frames.");
		}

		public ProfilingSnapshot Snapshot()
		{
			throw new NotSupportedException("The Tracy backend never snapshots sessions.");
		}

		public void Reset()
		{
			throw new NotSupportedException("The Tracy backend never resets sessions.");
		}

		public void Dispose()
		{
		}
	}
}
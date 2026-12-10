using System.Collections.Generic;

namespace HereticalSolutions.Particles.Tests
{
	/// <summary>
	/// A render sink that records every command for assertion. Toggle
	/// <see cref="SupportsGpuExpansion"/> to exercise either output path.
	/// </summary>
	public sealed class RecordingParticleRenderSink : IParticleRenderCommandBuffer
	{
		public struct RecordedUpload
		{
			public int Slot;
			public int Count;          // particle count (GPU path) or vertex count (CPU path)
			public int IndexCount;     // CPU path only
			public bool IsGpuPath;
			public ParticleBufferSlice BufferSlice;
			public ParticleVertexSlice VertexSlice;
		}

		public bool SupportsGpuExpansion { get; set; }

		public readonly List<RecordedUpload> Uploads = new List<RecordedUpload>();
		public readonly List<ParticleDrawCommand> Draws = new List<ParticleDrawCommand>();

		public void SetParticleBuffer(int slot, in ParticleBufferSlice slice)
		{
			Uploads.Add(new RecordedUpload
			{
				Slot = slot,
				Count = slice.Count,
				IsGpuPath = true,
				BufferSlice = slice,
			});
		}

		public void SetVertexStream(int slot, in ParticleVertexSlice slice)
		{
			Uploads.Add(new RecordedUpload
			{
				Slot = slot,
				Count = slice.VertexCount,
				IndexCount = slice.IndexCount,
				IsGpuPath = false,
				VertexSlice = slice,
			});
		}

		public void Draw(in ParticleDrawCommand command)
		{
			Draws.Add(command);
		}

		public void Clear()
		{
			Uploads.Clear();
			Draws.Clear();
		}
	}
}

using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.ControlBoard.Tests.Fakes
{
	/// <summary>In-memory buffer that retains the PCM bytes handed to the driver.</summary>
	public class FakeBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; }

		public IAudioDriver Owner { get; }

		public BufferFormat Format { get; }

		public BufferState State => BufferState.Ready;

		public TimeSpan Duration { get; }

		public int DataSize { get; }

		public bool IsStreaming => false;

		public IReadOnlyList<float> Samples { get; }

		public byte[] RawData { get; }

		public FakeBuffer(string name, BufferFormat format, byte[] rawData, IAudioDriver owner)
		{
			Name = name;
			Format = format;
			RawData = rawData ?? Array.Empty<byte>();
			Owner = owner;
			DataSize = RawData.Length;
			Samples = Array.Empty<float>();
			int frames = Format.SampleRate > 0 ? DataSize / (Format.Channels * Format.BitDepth / 8) : 0;
			Duration = Format.SampleRate > 0 ? TimeSpan.FromSeconds(frames / (double)Format.SampleRate) : TimeSpan.Zero;
		}

		public void Dispose()
		{
		}
	}
}
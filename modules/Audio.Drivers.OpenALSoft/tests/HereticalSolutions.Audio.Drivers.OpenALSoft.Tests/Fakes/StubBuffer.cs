using System;
using System.Collections.Generic;
using HereticalSolutions.Audio;

namespace HereticalSolutions.Audio.Drivers.OpenALSoft.Tests.Fakes
{
	/// <summary>
	/// Minimal IBuffer stand-in for constructor-guard and foreign-buffer tests.
	/// Never touches an OpenAL device.
	/// </summary>
	public class StubBuffer : IBuffer
	{
		public Guid Id { get; } = Guid.NewGuid();

		public string Name { get; set; } = "StubBuffer";

		public IAudioDriver Owner => null;

		public BufferFormat Format { get; set; }

		public BufferState State => BufferState.Ready;

		public TimeSpan Duration => TimeSpan.Zero;

		public int DataSize => 0;

		public bool IsStreaming => false;

		public IReadOnlyList<float> Samples => Array.Empty<float>();

		public void Dispose() { }
	}
}
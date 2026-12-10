namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A no-op render sink: accepts all commands and discards them. Used as a safe
	/// default (headless hosts, tests, drivers not yet wired) so EmitRenderCommands
	/// can always run. Reports CPU-expand as the path (most conservative).
	/// </summary>
	public sealed class NullParticleRenderSink : IParticleRenderCommandBuffer
	{
		public static readonly NullParticleRenderSink Instance = new NullParticleRenderSink();

		public bool SupportsGpuExpansion
		{
			get { return false; }
		}

		public void SetParticleBuffer(int slot, in ParticleBufferSlice slice)
		{
		}

		public void SetVertexStream(int slot, in ParticleVertexSlice slice)
		{
		}

		public void Draw(in ParticleDrawCommand command)
		{
		}
	}
}

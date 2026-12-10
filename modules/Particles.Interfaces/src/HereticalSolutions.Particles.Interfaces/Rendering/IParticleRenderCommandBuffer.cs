namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The "commands out" sink. The core emits a buffer upload followed by draw
	/// commands each render; a driver implements this to translate into a real
	/// graphics API (Unity SRP CommandBuffer, Silk GL, Vulkan, …). A null/recording
	/// implementation is used in headless tests.
	/// </summary>
	public interface IParticleRenderCommandBuffer
	{
		/// <summary>
		/// Whether this driver can expand particles into geometry on the GPU (structured
		/// buffer + procedural instanced draw). When true, the core emits
		/// <see cref="SetParticleBuffer"/> (raw particle records). When false, the core
		/// CPU-expands quads and emits <see cref="SetVertexStream"/> instead.
		/// </summary>
		bool SupportsGpuExpansion { get; }

		/// <summary>
		/// Upload/refresh a particle buffer into a slot the driver can draw from.
		/// Called before any Draw that references the slot. GPU-expand path.
		/// </summary>
		/// <param name="slot">Driver-local buffer slot index.</param>
		/// <param name="slice">The live particle buffer slice to upload.</param>
		void SetParticleBuffer(int slot, in ParticleBufferSlice slice);

		/// <summary>
		/// Upload/refresh a CPU-expanded vertex/index stream into a slot.
		/// Called before any Draw that references the slot. CPU-expand path.
		/// </summary>
		/// <param name="slot">Driver-local buffer slot index.</param>
		/// <param name="slice">The expanded vertex/index stream.</param>
		void SetVertexStream(int slot, in ParticleVertexSlice slice);

		/// <summary>
		/// Issue a draw of previously-uploaded particle data (whichever path the slot
		/// was filled with).
		/// </summary>
		/// <param name="command">The draw instruction.</param>
		void Draw(in ParticleDrawCommand command);
	}
}

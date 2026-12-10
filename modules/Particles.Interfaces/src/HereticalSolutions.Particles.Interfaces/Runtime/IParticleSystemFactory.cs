namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Creates live particle system instances from a settings DTO.
	/// </summary>
	public interface IParticleSystemFactory
	{
		/// <summary>
		/// Build a new instance from settings. Validates the settings and throws
		/// <see cref="System.ArgumentException"/> with a reason when invalid.
		/// </summary>
		IParticleSystemInstance Create(ParticleSystemSettings settings);
	}
}

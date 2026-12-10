namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Creates <see cref="ParticleSystemInstance"/> instances from settings.
	/// </summary>
	public sealed class ParticleSystemFactory : IParticleSystemFactory
	{
		public IParticleSystemInstance Create(ParticleSystemSettings settings)
		{
			return new ParticleSystemInstance(settings);
		}
	}
}

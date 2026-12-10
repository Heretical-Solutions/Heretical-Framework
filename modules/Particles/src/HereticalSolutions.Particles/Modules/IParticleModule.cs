namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Base for a runtime particle module (updater / initializer). Each module declares
	/// the fields it reads/writes via <see cref="GetRequiredFields"/>; the emitter computes
	/// the union to lay out the pool. Disabled modules contribute no fields and are
	/// never instantiated.
	/// </summary>
	public interface IParticleModule
	{
		/// <summary>Fields this module requires to be active in the pool layout.</summary>
		ParticleField[] GetRequiredFields();
	}
}

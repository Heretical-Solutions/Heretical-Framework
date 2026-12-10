namespace HereticalSolutions.DI
{
	/// <summary>
	/// A container that spans both registration and resolution phases.
	/// </summary>
	public interface IIoCContainer : IRegistrationContainer, IResolvableContainer
	{
		/// <summary>True once <see cref="IRegistrationContainer.Build"/> has been called.</summary>
		bool IsBuilt { get; }
	}
}

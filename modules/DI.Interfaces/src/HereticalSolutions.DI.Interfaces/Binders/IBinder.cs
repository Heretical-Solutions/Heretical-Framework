namespace HereticalSolutions.DI
{
	/// <summary>
	/// A unit of registration. Called exactly once per bootstrap, in dependency order.
	/// </summary>
	public interface IBinder
	{
		void Bind(IRegistrationContainer container);
	}
}

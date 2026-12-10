namespace HereticalSolutions.DI
{
	/// <summary>
	/// Member injection into existing objects (ObjectInjection capability).
	/// </summary>
	public interface IObjectInjector
	{
		/// <summary>Inject members into an existing instance.</summary>
		void Inject(object instance);
	}
}

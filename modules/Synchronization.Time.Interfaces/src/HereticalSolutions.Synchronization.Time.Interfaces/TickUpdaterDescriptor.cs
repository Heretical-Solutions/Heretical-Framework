namespace HereticalSolutions.Synchronization.Time
{
	/// <summary>
	/// Configuration of an <see cref="ITickUpdater"/>. Immutable policy flags;
	/// <see cref="Active"/> is mutable at runtime.
	/// </summary>
	public class TickUpdaterDescriptor
	{
		public string ID { get; private set; }

		public bool Togglable { get; private set; }

		public bool Active { get; set; }

		public TickUpdaterDescriptor(
			string id,
			bool togglable = true,
			bool active = true)
		{
			ID = id;

			Togglable = togglable;

			Active = active;
		}
	}
}

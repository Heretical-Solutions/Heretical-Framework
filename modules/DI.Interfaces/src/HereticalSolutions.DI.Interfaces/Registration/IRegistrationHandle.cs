namespace HereticalSolutions.DI
{
	/// <summary>
	/// A handle to a single registration, allowing metadata and ordering tweaks.
	/// </summary>
	public interface IRegistrationHandle
	{
		/// <summary>Attach metadata to the registration (Metadata feature).</summary>
		IRegistrationHandle WithMetadata(string key, object value);

		/// <summary>Order hint for <c>ResolveAll</c> (higher later/earlier per adapter docs).</summary>
		IRegistrationHandle WithPriority(int priority);
	}
}

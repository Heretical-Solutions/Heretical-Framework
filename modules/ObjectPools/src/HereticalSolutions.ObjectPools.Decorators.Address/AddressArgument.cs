namespace HereticalSolutions.ObjectPools.Decorators.Address
{
	/// <summary>
	/// A pop argument routing the pop to a child pool by address (string) or UUID.
	/// </summary>
	/// <typeparam name="TUUID">The UUID type.</typeparam>
	public sealed class AddressArgument<TUUID>
		: IPoolPopArgument
		where TUUID : struct
	{
		/// <summary>The full address string (resolved to a UUID if <see cref="UUID"/> is default).</summary>
		public string FullAddress;

		/// <summary>The UUID, or default to resolve from <see cref="FullAddress"/>.</summary>
		public TUUID UUID;
	}
}

namespace HereticalSolutions.ObjectPools.Decorators.Address
{
	/// <summary>
	/// <see cref="IContainsAddress{TUUID}"/> implementation.
	/// </summary>
	/// <typeparam name="TUUID">The UUID type.</typeparam>
	public sealed class AddressMetadata<TUUID>
		: IContainsAddress<TUUID>
		where TUUID : struct
	{
		/// <inheritdoc/>
		public string FullAddress { get; set; }

		/// <inheritdoc/>
		public TUUID UUID { get; set; }
	}
}

namespace HereticalSolutions.Volumes
{
	/// <summary>
	/// A volume carrying arbitrary typed data. The volume does not interpret its payload;
	/// consumers do (post-process profile, audio zone params, gameplay zone tags, ...).
	/// </summary>
	/// <typeparam name="TPayload">Arbitrary payload type.</typeparam>
	public interface IVolume<TPayload> : IVolume
	{
		/// <summary>
		/// Arbitrary typed data carried by the volume.
		/// </summary>
		TPayload Payload { get; set; }
	}
}

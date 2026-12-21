namespace HereticalSolutions.Animation.Channels
{
	/// <summary>
	/// A predicate over <see cref="ChannelBinding"/>s deciding which
	/// channels a sampler/blender pass is allowed to touch.
	/// </summary>
	public interface IChannelMask
	{
		/// <summary>
		/// Returns <c>true</c> when the channel addressed by
		/// <paramref name="binding"/> passes the mask.
		/// </summary>
		bool Matches(in ChannelBinding binding);
	}
}

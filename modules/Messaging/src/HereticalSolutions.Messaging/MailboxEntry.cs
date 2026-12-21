using HereticalSolutions.ObjectPools;

namespace HereticalSolutions.Messaging
{
	/// <summary>
	/// A queued mailbox item: the channel (typed publish + recycle path)
	/// and the checked-out facade (payload + pool ticket). Struct — mailbox
	/// entries do not allocate per post.
	/// Internal plumbing — not part of the public surface.
	/// </summary>
	internal readonly struct MailboxEntry
	{
		public readonly IMessageChannel Channel;

		public readonly IPoolLease<object> Facade;

		public MailboxEntry(
			IMessageChannel channel,
			IPoolLease<object> facade)
		{
			Channel = channel;

			Facade = facade;
		}
	}
}

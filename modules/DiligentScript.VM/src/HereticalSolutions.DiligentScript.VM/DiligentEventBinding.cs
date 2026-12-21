using System;
using System.Collections.Generic;

namespace HereticalSolutions.DiligentScript.VM
{
	/// <summary>
	/// A host event exposed to scripts. Raising is thread-safe: the signal is
	/// enqueued into every ATTACHED process mailbox (fan-out); script code
	/// never executes on the raising thread.
	/// </summary>
	public sealed class DiligentEventBinding
	{
		private readonly List<DiligentMailbox> attachedMailboxes =
			new List<DiligentMailbox>(1);

		private readonly object syncRoot = new object();

		public DiligentEventBinding(
			int id,
			string name,
			int payloadArity,
			Type[] payloadTypes)
		{
			Id = id;

			Name = name;

			PayloadArity = payloadArity;

			PayloadTypes = payloadTypes ?? Type.EmptyTypes;
		}

		public int Id { get; }

		public string Name { get; }

		public int PayloadArity { get; }

		public Type[] PayloadTypes { get; }

		/// <summary>Raise from ANY thread. Enqueues to attached process
		/// mailboxes; delivery happens at the next safe point.</summary>
		public void Raise(in DiligentEventPayload payload)
		{
			lock (syncRoot)
			{
				var signal = new DiligentEventSignal(Id, payload);

				for (int i = 0; i < attachedMailboxes.Count; i++)
					attachedMailboxes[i].Enqueue(signal);
			}
		}

		public void AttachMailbox(DiligentMailbox mailbox)
		{
			lock (syncRoot)
			{
				if (!attachedMailboxes.Contains(mailbox))
					attachedMailboxes.Add(mailbox);
			}
		}

		public void DetachMailbox(DiligentMailbox mailbox)
		{
			lock (syncRoot)
			{
				attachedMailboxes.Remove(mailbox);
			}
		}

		public int AttachedCount
		{
			get { lock (syncRoot) return attachedMailboxes.Count; }
		}
	}
}

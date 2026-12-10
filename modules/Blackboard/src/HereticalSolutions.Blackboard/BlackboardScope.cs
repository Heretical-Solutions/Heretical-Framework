using System;
using System.Collections.Generic;

namespace HereticalSolutions.Blackboard
{
	/// <summary>
	/// Hierarchical blackboard. Reads fall through to the parent on a local
	/// miss; writes always stay local. Removing a local key re-exposes the
	/// parent's value for that key. Local changes fire on this scope only;
	/// parent changes do not bubble down (subscribe to the parent directly
	/// if you need them).
	/// </summary>
	public class BlackboardScope
		: Blackboard
	{
		private readonly Blackboard parent;

		public BlackboardScope(Blackboard parent)
		{
			if (parent == null)
				throw new ArgumentNullException(nameof(parent));

			this.parent = parent;
		}

		public override IBlackboard Parent => parent;

		public override IBlackboardScope CreateChild()
		{
			return new BlackboardScope(this);
		}

		internal override bool Resolve(int id, out Entry entry)
		{
			if (byId.TryGetValue(id, out entry))
				return true;

			if (parent.Resolve(id, out entry))
				return true;

			entry = null;

			return false;
		}

		internal override bool ResolveByName(string keyName, out Entry entry)
		{
			if (byName.TryGetValue(keyName, out entry))
				return true;

			if (parent.ResolveByName(keyName, out entry))
				return true;

			entry = null;

			return false;
		}

		/// <summary>
		/// Keys visible in this scope: local keys shadow parent keys with
		/// the same id; parent-only keys are included.
		/// </summary>
		public override IEnumerable<IBlackboardKey> Keys
		{
			get
			{
				var localIds = new HashSet<int>();

				foreach (var pair in byId)
				{
					localIds.Add(pair.Key);

					yield return pair.Value.Key;
				}

				foreach (var key in parent.Keys)
				{
					if (!localIds.Contains(key.Id))
						yield return key;
				}
			}
		}
	}
}

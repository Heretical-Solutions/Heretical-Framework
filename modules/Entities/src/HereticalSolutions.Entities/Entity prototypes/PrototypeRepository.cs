using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Prototype storage keyed by PrototypeRef. String-id and hash indices are
	/// kept in sync so lookups work by either face of the identity.
	/// </summary>
	public class PrototypeRepository : IPrototypeRepository
	{
		private readonly Dictionary<string, object> byId =
			new Dictionary<string, object>();

		private readonly Dictionary<int, string> hashToId =
			new Dictionary<int, string>();

		public bool HasPrototype(PrototypeRef prototype)
		{
			return TryGetPrototype(prototype, out _);
		}

		public bool TryGetPrototype(PrototypeRef prototype, out object prototypeValue)
		{
			prototypeValue = null;

			if (!prototype.IsValid)
				return false;

			// Id lookup first; hash-only refs (FromHash) go straight to the index.
			if (prototype.Id != null)
			{
				if (byId.TryGetValue(prototype.Id, out prototypeValue))
					return true;
			}

			if (hashToId.TryGetValue(prototype.Hash, out var id))
				return byId.TryGetValue(id, out prototypeValue);

			return false;
		}

		public bool TryAddPrototype(PrototypeRef prototype, object prototypeValue)
		{
			if (!prototype.IsValid || prototypeValue == null || byId.ContainsKey(prototype.Id))
				return false;

			byId[prototype.Id] = prototypeValue;
			hashToId[prototype.Hash] = prototype.Id;

			return true;
		}

		public bool TryRemovePrototype(PrototypeRef prototype)
		{
			if (!prototype.IsValid || !byId.Remove(prototype.Id))
				return false;

			hashToId.Remove(prototype.Hash);

			return true;
		}

		public IEnumerable<PrototypeRef> AllPrototypes
		{
			get
			{
				foreach (var id in byId.Keys)
					yield return new PrototypeRef(id);
			}
		}
	}

	/// <summary>Strongly-typed prototype repository wrapper.</summary>
	public class PrototypeRepository<TPrototype> : PrototypeRepository, IPrototypeRepository<TPrototype>
	{
		public bool TryGetPrototype(PrototypeRef prototype, out TPrototype prototypeValue)
		{
			if (TryGetPrototype(prototype, out object boxed)
				&& boxed is TPrototype typed)
			{
				prototypeValue = typed;
				return true;
			}

			prototypeValue = default;
			return false;
		}

		public bool TryAddPrototype(PrototypeRef prototype, TPrototype prototypeValue)
		{
			return TryAddPrototype(prototype, (object)prototypeValue);
		}

		public new IEnumerable<PrototypeRef> AllPrototypes => base.AllPrototypes;
	}
}

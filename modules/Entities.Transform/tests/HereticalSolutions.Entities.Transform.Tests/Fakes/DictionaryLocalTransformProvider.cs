using System;

using System.Collections.Generic;

using HereticalSolutions.Entities;

namespace HereticalSolutions.Entities.Transform.Tests.Fakes
{
	/// <summary>
	/// In-memory local-transform provider for resolver tests: a reference to
	/// transform table plus the enumerated entity set.
	/// </summary>
	public sealed class DictionaryLocalTransformProvider : ILocalTransformProvider
	{
		private readonly Dictionary<EntityRef, LocalTransform> transforms =
			new Dictionary<EntityRef, LocalTransform>();

		private readonly List<EntityRef> order = new List<EntityRef>();

		public void SetTransform(EntityRef entity, LocalTransform transform)
		{
			if (!transforms.ContainsKey(entity))
				order.Add(entity);

			transforms[entity] = transform;
		}

		public void RemoveTransform(EntityRef entity)
		{
			transforms.Remove(entity);
			order.Remove(entity);
		}

		public bool TryGetLocalTransform(EntityRef entity, out LocalTransform transform)
		{
			return transforms.TryGetValue(entity, out transform);
		}

		public IEnumerable<EntityRef> GetTransformEntities()
		{
			return order.ToArray();
		}
	}
}
using System.Collections.Generic;

using Newtonsoft.Json.Linq;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Builds a component's default value from a merged JSON field bag.
	/// The produced object is what the entity backend adds to the entity when
	/// applying a prototype. Runs at load time only (reflection allowed).
	/// </summary>
	public interface IComponentFactory
	{
		/// <summary>The "type" string this factory is registered under.</summary>
		string TypeId { get; }

		bool TryBuild(JObject fields, out object component);
	}

	/// <summary>
	/// String-keyed factory registry. Unknown type ids are a loud load-time
	/// error; they are never silently skipped.
	/// </summary>
	public sealed class ComponentFactoryRegistry
	{
		private readonly Dictionary<string, IComponentFactory> factories =
			new Dictionary<string, IComponentFactory>();

		public void Register(IComponentFactory factory)
		{
			factories[factory.TypeId] = factory;
		}

		public bool TryGet(string typeId, out IComponentFactory factory)
		{
			return factories.TryGetValue(typeId, out factory);
		}

		/// <summary>
		/// Validate that every plan's type id has a registered factory.
		/// Returns all offending type ids (empty = valid).
		/// </summary>
		public List<string> Validate(IEnumerable<CompiledPrototype> prototypes)
		{
			var missing = new List<string>();

			foreach (var prototype in prototypes)
			{
				foreach (var plan in prototype.Plans)
				{
					if (!factories.ContainsKey(plan.Type)
						&& !missing.Contains(plan.Type))
						missing.Add(plan.Type);
				}
			}

			return missing;
		}
	}
}

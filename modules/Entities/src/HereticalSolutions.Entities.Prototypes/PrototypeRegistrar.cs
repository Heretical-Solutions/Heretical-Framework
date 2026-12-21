using System.Collections.Generic;

namespace HereticalSolutions.Entities.Prototypes
{
	/// <summary>
	/// Bridge between compiled prototypes and the spawn pipeline: builds
	/// default component values through the factory registry and registers
	/// them into a manager's IPrototypeRepository as IReadOnlyList&lt;object&gt;.
	/// </summary>
	public static class PrototypeRegistrar
	{
		/// <summary>
		/// Build default component values for every compiled prototype and
		/// register them. Loud failure: any factory rejection aborts with a
		/// PrototypeCompilationException naming prototype and component type.
		/// </summary>
		public static void RegisterAll(
			IEnumerable<CompiledPrototype> prototypes,
			ComponentFactoryRegistry factories,
			IPrototypeRepository repository)
		{
			foreach (var prototype in prototypes)
			{
				var defaults = new List<object>(prototype.Plans.Count);

				foreach (var plan in prototype.Plans)
				{
					if (!factories.TryGet(plan.Type, out var factory))
					{
						throw new PrototypeCompilationException(
							$"Prototype '{prototype.Ref.Id}': no factory for component type '{plan.Type}'");
					}

					if (!factory.TryBuild(plan.Fields, out object component))
					{
						throw new PrototypeCompilationException(
							$"Prototype '{prototype.Ref.Id}': factory '{plan.Type}' rejected the field bag");
					}

					defaults.Add(component);
				}

				repository.TryAddPrototype(prototype.Ref, defaults);
			}
		}
	}
}

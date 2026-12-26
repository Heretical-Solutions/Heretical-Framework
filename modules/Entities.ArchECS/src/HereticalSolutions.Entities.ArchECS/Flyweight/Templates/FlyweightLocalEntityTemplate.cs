using System;

using System.Collections.Generic;

using Arch.Core;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.ArchECS
{
	/// <summary>
	/// A local entity system template: the template for systems over an
	/// entity's actual local components — position, velocity, health,
	/// cooldowns — composed over the existing typed-stream path. It performs
	/// no intrinsic-registry lookup and adds no flyweight semantics: its
	/// queries and streams behave exactly as the underlying backend query and
	/// typed stream behave, whether or not the entities carry bindings,
	/// deviations, or suppressions. The flyweight surface never fabricates,
	/// removes, or reinterprets local components for these queries.
	/// <para>
	/// Use it for the local-only requirements of a system; use the
	/// effective-entity template when the requirements name intrinsic records,
	/// effective values, or entities whose intrinsics qualify. Template
	/// execution is a structural-stable operation: run it while the world's
	/// storage is stable, and declare its access through
	/// <see cref="BuildAccessDeclaration"/> when scheduling it through the
	/// universe's scheduled tick operations.
	/// </para>
	/// </summary>
	public sealed class FlyweightLocalEntityTemplate
	{
		private readonly ArchECSEntityManager manager;

		private readonly World world;

		private readonly QueryDescription description;

		/// <summary>
		/// Creates a local entity template over one entity manager and one
		/// query description. The description is copied and compiled here; the
		/// caller's description is not modified. Null arguments are programmer
		/// errors and throw.
		/// </summary>
		public FlyweightLocalEntityTemplate(
			ArchECSEntityManager manager,
			QueryDescription queryDescription)
		{
			if (manager == null)
				throw new ArgumentNullException(nameof(manager));

			this.manager = manager;
			this.world = manager.World;
			this.description = queryDescription;
			this.description.Build();
		}

		/// <summary>
		/// Creates a typed chunk-at-a-time stream over the template's query.
		/// The stream's declared type must appear in the query's all-of
		/// signature; the stream is the existing typed-stream surface, with
		/// the existing validity contract (structural mutation during an
		/// enumeration invalidates the view).
		/// </summary>
		/// <typeparamref name="T">The component type every iterated entity carries.</typeparamref>
		/// <exception cref="ArgumentException">
		/// The query's all-of signature does not contain the declared type.
		/// </exception>
		public ArchEntityStream<T> CreateStream<T>()
		{
			return new ArchEntityStream<T>(world, description);
		}

		/// <summary>
		/// Builds the universe scheduling declaration for this template: the
		/// declared domain reads every component type the query's clauses name
		/// (all-of, any-of, and none-of — a presence test reads the type's
		/// state). The template writes nothing, claims no structural state,
		/// and declares no flyweight access: it never reads the intrinsic
		/// registry or the binding component.
		/// </summary>
		public UniverseAccessDeclaration BuildAccessDeclaration(int domainId)
		{
			var readTypes = new List<Type>();

			AddClauseTypes(description.All.Components, readTypes);
			AddClauseTypes(description.Any.Components, readTypes);
			AddClauseTypes(description.None.Components, readTypes);

			return new UniverseAccessDeclaration(
				new[] { new UniverseDomainAccess(domainId, readTypes.ToArray(), null) },
				touchesStructural: false);
		}

		private static void AddClauseTypes(
			Span<ComponentType> clauseTypes,
			List<Type> readTypes)
		{
			foreach (var componentType in clauseTypes)
			{
				if (!readTypes.Contains(componentType.Type))
					readTypes.Add(componentType.Type);
			}
		}
	}
}
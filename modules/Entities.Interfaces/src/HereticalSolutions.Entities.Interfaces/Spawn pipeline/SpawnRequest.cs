using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Spawn descriptor for the staged spawn pipeline, interpreted by one ordered
	/// pipeline: Validate → AllocateRef → CreateNative → ApplyPrototype →
	/// ApplyOverrides → SeedTransform → BindView → PostSpawn → Register.
	/// Fluent WithXxx() builders; Reset() for pooling.
	/// </summary>
	public class SpawnRequest
	{
		public PrototypeRef? Prototype { get; private set; }

		public EntityRef? PreAllocatedRef { get; private set; }

		public EntityRef? CloneSource { get; private set; }

		public IReadOnlyList<ComponentOverride> Overrides { get; private set; }

		public EEntityOwnership Ownership { get; private set; }

		public object DataSource { get; private set; }

		public TransformSeed? Transform { get; private set; }

		public ViewBindingRequest? ViewBinding { get; private set; }

		public EEntityScope Scope { get; private set; }

		public int WorldId { get; private set; }

		public SpawnRequest()
		{
			Reset();
		}

		public SpawnRequest WithPrototype(PrototypeRef prototype)
		{
			Prototype = prototype;
			return this;
		}

		public SpawnRequest WithPrototype(string prototypeId)
		{
			Prototype = new PrototypeRef(prototypeId);
			return this;
		}

		public SpawnRequest WithPreAllocatedRef(EntityRef entityRef)
		{
			PreAllocatedRef = entityRef;
			return this;
		}

		public SpawnRequest WithCloneSource(EntityRef cloneSource)
		{
			CloneSource = cloneSource;
			return this;
		}

		public SpawnRequest WithOverrides(IReadOnlyList<ComponentOverride> overrides)
		{
			Overrides = overrides;
			return this;
		}

		public SpawnRequest WithOverride(ComponentOverride componentOverride)
		{
			Overrides = new[] { componentOverride };
			return this;
		}

		public SpawnRequest WithOwnership(EEntityOwnership ownership)
		{
			Ownership = ownership;
			return this;
		}

		public SpawnRequest WithDataSource(object dataSource)
		{
			DataSource = dataSource;
			return this;
		}

		public SpawnRequest WithTransform(TransformSeed transform)
		{
			Transform = transform;
			return this;
		}

		public SpawnRequest WithViewBinding(ViewBindingRequest viewBinding)
		{
			ViewBinding = viewBinding;
			return this;
		}

		public SpawnRequest WithScope(EEntityScope scope)
		{
			Scope = scope;
			return this;
		}

		public SpawnRequest WithWorldId(int worldId)
		{
			WorldId = worldId;
			return this;
		}

		/// <summary>
		/// Restore defaults so the request can return to a pool.
		/// Default scope is REPLICATED (matches the most restrictive networking
		/// treatment); default world is -1 (manager's own world).
		/// </summary>
		public void Reset()
		{
			Prototype = null;
			PreAllocatedRef = null;
			CloneSource = null;
			Overrides = null;
			Ownership = EEntityOwnership.NONE;
			DataSource = null;
			Transform = null;
			ViewBinding = null;
			Scope = EEntityScope.REPLICATED;
			WorldId = -1;
		}
	}
}

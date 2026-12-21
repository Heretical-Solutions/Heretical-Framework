using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// In-memory fake backend for pipeline/manager tests: native entities are
	/// component dictionaries; hooks are configurable to force failures.
	/// </summary>
	public class FakeNativeEntity
	{
		public readonly Dictionary<Type, object> Components = new Dictionary<Type, object>();

		public bool Alive = true;
	}

	public class FakeEntityDescriptor
		: AEntityDescriptor,
		  IEntityWithComponents,
		  IDebuggableEntityDescriptor
	{
		private FakeNativeEntity native;

		public void Bind(FakeNativeEntity native) => this.native = native;

		public override bool IsAlive => native != null && native.Alive;

		public override object EntityObject => native;

		public bool HasComponents => native != null && native.Components.Count > 0;

		public bool HasComponent<TComponent>() => HasComponent(typeof(TComponent));

		public bool HasComponent(Type type) => native != null && native.Components.ContainsKey(type);

		public bool TryGetComponent<TComponent>(out TComponent component)
		{
			if (HasComponent(typeof(TComponent)))
			{
				component = (TComponent)native.Components[typeof(TComponent)];
				return true;
			}

			component = default;
			return false;
		}

		public bool TryGetComponent(Type type, out object component)
		{
			component = null;

			if (!HasComponent(type))
				return false;

			component = native.Components[type];
			return true;
		}

		public bool TryAddComponent<TComponent>(TComponent component) =>
			TryAddComponent(typeof(TComponent), component);

		public bool TryAddComponent(Type type, object component)
		{
			if (native == null || native.Components.ContainsKey(type))
				return false;

			native.Components[type] = component;
			return true;
		}

		public bool TryRemoveComponent<TComponent>() => TryRemoveComponent(typeof(TComponent));

		public bool TryRemoveComponent(Type type) =>
			native != null && native.Components.Remove(type);

		public bool TryReplaceComponent<TComponent>(TComponent component) =>
			TryReplaceComponent(typeof(TComponent), component);

		public bool TryReplaceComponent(Type type, object component)
		{
			if (native == null || !native.Components.ContainsKey(type))
				return false;

			native.Components[type] = component;
			return true;
		}

		public IEnumerable<Type> AllComponentTypes => native.Components.Keys;

		public IEnumerable<object> AllComponents => native.Components.Values;
	}

	public class FakeEntityManager : AEntityManager
	{
		public bool FailNextCreation;

		public bool PrototypeSupport;

		public int DestroyedCount;

		public readonly List<string> RollbackLog = new List<string>();

		public FakeEntityManager(int worldId = 0) : base(worldId) { }

		protected override bool TryCreateNativeEntity(
			SpawnContext context,
			out object nativeEntity,
			out string reason)
		{
			if (FailNextCreation)
			{
				FailNextCreation = false;
				nativeEntity = null;
				reason = "Forced creation failure";
				return false;
			}

			nativeEntity = new FakeNativeEntity();
			reason = null;
			return true;
		}

		protected override void DestroyNativeEntity(object nativeEntity)
		{
			((FakeNativeEntity)nativeEntity).Alive = false;
			DestroyedCount++;
			RollbackLog.Add("destroy");
		}

		protected override bool QueryIsAlive(object nativeEntity) =>
			((FakeNativeEntity)nativeEntity).Alive;

		protected override AEntityDescriptor CreateDescriptor(SpawnContext context)
		{
			var descriptor = new FakeEntityDescriptor();
			descriptor.Bind((FakeNativeEntity)context.NativeEntity);
			return descriptor;
		}

		protected override bool TryApplyPrototype(SpawnContext context, out string reason)
		{
			if (context.Request.Prototype == null)
			{
				reason = null;
				return true;
			}

			if (!PrototypeSupport)
				return base.TryApplyPrototype(context, out reason);

			// Fake support: tag the native entity.
			((FakeNativeEntity)context.NativeEntity).Components[typeof(string)] =
				context.Request.Prototype.Value.Id;

			reason = null;
			return true;
		}
	}

	public class FailingStage : ISpawnStage
	{
		public bool Invoked;

		public ESpawnStage StageId => ESpawnStage.POST_SPAWN;

		public bool TryExecute(SpawnContext context, out string reason)
		{
			Invoked = true;
			reason = "Forced stage failure";
			return false;
		}
	}
}

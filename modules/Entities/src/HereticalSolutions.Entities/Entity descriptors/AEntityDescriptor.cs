using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Base descriptor: identity, prototype link (+ applied-override deviation set),
	/// ownership, stasis. Component storage and backend liveness are left to
	/// backend descriptors. Supports pooling via Initialize/Reset.
	/// </summary>
	public abstract class AEntityDescriptor
		: IEntityDescriptor,
		  IEntityWithPrototype,
		  IEntityWithOwnership,
		  IReusableEntity
	{
		private EntityRef entityRef;

		private bool hasPrototype;

		private PrototypeRef prototype;

		private EEntityOwnership ownership;

		private bool isInStasis;

		private List<ComponentOverride> appliedOverrides;

		#region IEntityDescriptor

		public EntityRef Ref => entityRef;

		/// <summary>
		/// Backend-queried liveness (never a cached flag — no ghost descriptors).
		/// </summary>
		public abstract bool IsAlive { get; }

		public abstract object EntityObject { get; }

		#endregion

		#region IEntityWithPrototype

		public bool HasPrototype => hasPrototype;

		public PrototypeRef Prototype => prototype;

		/// <summary>
		/// Deviation set: overrides applied on top of the prototype plan,
		/// for diff/reset/persist workflows. Null when not prototyped.
		/// </summary>
		public IReadOnlyList<ComponentOverride> AppliedOverrides => appliedOverrides;

		#endregion

		#region IEntityWithOwnership

		public EEntityOwnership Ownership
		{
			get => ownership;
			set => ownership = value;
		}

		#endregion

		#region IReusableEntity

		public bool IsInStasis
		{
			get => isInStasis;
			set => isInStasis = value;
		}

		#endregion

		/// <summary>
		/// (Re)initialize for a spawn. Called by the manager pipeline.
		/// </summary>
		public void Initialize(
			EntityRef entityRef,
			bool hasPrototype,
			PrototypeRef prototype,
			EEntityOwnership ownership)
		{
			this.entityRef = entityRef;
			this.hasPrototype = hasPrototype;
			this.prototype = prototype;
			this.ownership = ownership;
			this.isInStasis = false;

			appliedOverrides?.Clear();
		}

		public void RecordAppliedOverrides(IReadOnlyList<ComponentOverride> overrides)
		{
			if (overrides == null || overrides.Count == 0)
				return;

			appliedOverrides ??= new List<ComponentOverride>(overrides.Count);
			appliedOverrides.Clear();
			appliedOverrides.AddRange(overrides);
		}

		/// <summary>Return to a reusable state (pool contract).</summary>
		public virtual void Reset()
		{
			entityRef = EntityRef.None;
			hasPrototype = false;
			prototype = PrototypeRef.None;
			ownership = EEntityOwnership.NONE;
			isInStasis = false;

			appliedOverrides?.Clear();
		}
	}
}

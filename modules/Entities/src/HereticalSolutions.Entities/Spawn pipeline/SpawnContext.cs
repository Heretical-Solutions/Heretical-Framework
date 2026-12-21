using System;
using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// Mutable context carried through the spawn pipeline stages.
	/// Stages record their results here and push undo actions onto
	/// <see cref="Cleanup"/> for transactional rollback.
	/// </summary>
	public sealed class SpawnContext
	{
		public AEntityManager Manager { get; internal set; }

		public SpawnRequest Request { get; internal set; }

		/// <summary>Ref allocated at the REF_ALLOCATION stage.</summary>
		public EntityRef AllocatedRef { get; internal set; }

		/// <summary>Native backend entity created at the NATIVE_CREATION stage.</summary>
		public object NativeEntity { get; internal set; }

		/// <summary>Descriptor produced for registration.</summary>
		public AEntityDescriptor Descriptor { get; internal set; }

		/// <summary>
		/// Undo actions of completed stages, executed in reverse on rollback.
		/// </summary>
		public Stack<Action> Cleanup { get; } = new Stack<Action>();

		public void Reset()
		{
			Manager = null;
			Request = null;
			AllocatedRef = EntityRef.None;
			NativeEntity = null;
			Descriptor = null;
			Cleanup.Clear();
		}
	}
}

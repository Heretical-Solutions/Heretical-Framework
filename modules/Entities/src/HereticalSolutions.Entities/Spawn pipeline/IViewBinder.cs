using System.Collections.Generic;

namespace HereticalSolutions.Entities
{
	/// <summary>
	/// View binding hook. The spawn pipeline no-ops view stages when no binder
	/// is set or the request carries no ViewBinding.
	/// </summary>
	public interface IViewBinder
	{
		/// <summary>
		/// Bind a view per the request (pop pooled prefab or adopt existing).
		/// Must push its own undo action onto context.Cleanup on success.
		/// </summary>
		bool TryBindView(SpawnContext context, out string reason);

		/// <summary>
		/// Release/quiesce the view of a despawning entity (pool push).
		/// Must tolerate partially constructed views and be idempotent.
		/// </summary>
		void ReleaseView(IEntityDescriptor descriptor);
	}
}

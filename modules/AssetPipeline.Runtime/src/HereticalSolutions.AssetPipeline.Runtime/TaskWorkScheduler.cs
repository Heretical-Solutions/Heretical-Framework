using System;
using System.Threading.Tasks;

namespace HereticalSolutions.AssetPipeline.Runtime
{
	/// <summary>
	/// Default <see cref="IWorkScheduler"/>: runs work items on the thread pool
	/// via <see cref="Task.Run(Action)"/>. Minimal by design — a ticket-backed
	/// or otherwise managed scheduler can be injected through
	/// <see cref="AssetRuntimeSettings.WorkScheduler"/> instead.
	/// </summary>
	public sealed class TaskWorkScheduler : IWorkScheduler
	{
		/// <summary>Shared instance (stateless).</summary>
		public static readonly TaskWorkScheduler Instance = new TaskWorkScheduler();

		private TaskWorkScheduler()
		{
		}

		/// <inheritdoc/>
		public void Enqueue(Action work)
		{
			Task.Run(work);
		}
	}
}

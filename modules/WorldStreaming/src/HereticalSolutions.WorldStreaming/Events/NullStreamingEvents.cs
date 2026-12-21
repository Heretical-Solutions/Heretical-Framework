namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Null-object streaming events for hosts that consume no events.
	/// </summary>
	public sealed class NullStreamingEvents : IStreamingEvents
	{
		/// <summary>Shared instance.</summary>
		public static readonly NullStreamingEvents Instance = new NullStreamingEvents();

		private NullStreamingEvents()
		{
		}

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellQueued { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellLoading { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellResident { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellUnloaded { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellPromoted { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId> CellDemoted { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<long> EvictionStarted { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<int> EvictionCompleted { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<string> BudgetTripped { add { } remove { } }

		/// <inheritdoc/>
		public event System.Action<StreamingCellId, string> LoadFailed { add { } remove { } }
	}
}

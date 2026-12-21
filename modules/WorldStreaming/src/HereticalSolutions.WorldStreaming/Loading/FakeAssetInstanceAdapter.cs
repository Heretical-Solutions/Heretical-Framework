using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Counting fake <see cref="IAssetInstanceAdapter"/>: instances "present"
	/// is bookkeeping only — POCO stages have no engine objects.
	/// </summary>
	public sealed class FakeAssetInstanceAdapter : IAssetInstanceAdapter
	{
		private readonly HashSet<int> presentedOrdinals = new HashSet<int>();

		/// <summary>Total Present calls.</summary>
		public int PresentCalls { get; private set; }

		/// <summary>Total Hide calls.</summary>
		public int HideCalls { get; private set; }

		/// <summary>Number of cells currently presented.</summary>
		public int PresentedCount => presentedOrdinals.Count;

		/// <summary>True when the cell is currently presented.</summary>
		public bool IsPresented(StreamingCellId cell)
		{
			return presentedOrdinals.Contains(cell.Ordinal);
		}

		/// <inheritdoc/>
		public void Present(IStreamingCell cell, ILoadedContent content)
		{
			PresentCalls++;

			presentedOrdinals.Add(cell.Id.Ordinal);
		}

		/// <inheritdoc/>
		public void Hide(IStreamingCell cell)
		{
			HideCalls++;

			presentedOrdinals.Remove(cell.Id.Ordinal);
		}
	}
}

using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Tests
{
	/// <summary>
	/// Cell state machine legality tests.
	/// </summary>
	[TestFixture]
	public class StreamingCellStateMachineTests
	{
		private static StreamingCell NewCell()
		{
			return new StreamingCell(
				StreamingTestHelpers.Cell(1, Vector3.Zero, 5f));
		}

		[Test]
		public void Cell_LegalPath_QueuedLoadingLoadedActivatingResident()
		{
			StreamingCell cell = NewCell();

			cell.TransitionTo(CellState.Queued);
			cell.TransitionTo(CellState.Loading);
			cell.TransitionTo(CellState.Loaded);
			cell.TransitionTo(CellState.Activating);
			cell.TransitionTo(CellState.Resident);

			Assert.AreEqual(CellState.Resident, cell.State);
			Assert.IsTrue(cell.IsPresented);
		}

		[Test]
		public void Cell_UnloadedToResident_Throws()
		{
			StreamingCell cell = NewCell();

			Assert.Throws<System.InvalidOperationException>(
				() => cell.TransitionTo(CellState.Resident));
		}

		[Test]
		public void Cell_LoadingCancellation_ReturnsToUnloaded()
		{
			StreamingCell cell = NewCell();

			cell.TransitionTo(CellState.Queued);
			cell.TransitionTo(CellState.Loading);
			cell.TransitionTo(CellState.Unloaded);

			Assert.AreEqual(CellState.Unloaded, cell.State);
			Assert.IsNull(cell.Handle);
		}

		[Test]
		public void Cell_ResidentToLoading_Throws()
		{
			StreamingCell cell = NewCell();

			cell.TransitionTo(CellState.Queued);
			cell.TransitionTo(CellState.Loading);
			cell.TransitionTo(CellState.Loaded);
			cell.TransitionTo(CellState.Activating);
			cell.TransitionTo(CellState.Resident);

			Assert.Throws<System.InvalidOperationException>(
				() => cell.TransitionTo(CellState.Loading));
		}

		[Test]
		public void Cell_EvictingPath_Unloads()
		{
			StreamingCell cell = NewCell();

			cell.TransitionTo(CellState.Queued);
			cell.TransitionTo(CellState.Loading);
			cell.TransitionTo(CellState.Loaded);
			cell.TransitionTo(CellState.Activating);
			cell.TransitionTo(CellState.Resident);
			cell.TransitionTo(CellState.Evicting);
			cell.TransitionTo(CellState.Unloaded);

			Assert.AreEqual(CellState.Unloaded, cell.State);
		}
	}
}

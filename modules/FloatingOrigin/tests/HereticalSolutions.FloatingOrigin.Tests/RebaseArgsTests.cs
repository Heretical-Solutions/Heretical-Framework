using System.Numerics;

using NUnit.Framework;

namespace HereticalSolutions.FloatingOrigin.Tests
{
	/// <summary>
	/// <see cref="RebaseArgs"/> payload consistency.
	/// </summary>
	[TestFixture]
	public class RebaseArgsTests
	{
		[Test]
		public void Delta_IsNewMinusPrevious()
		{
			var args = new RebaseArgs(
				new Vector3(10f, 0f, 0f),
				new Vector3(40f, 5f, -10f),
				7,
				ERebasePhase.Prepare);

			Assert.AreEqual(new Vector3(30f, 5f, -10f), args.Delta);
			Assert.AreEqual(7, args.Sequence);
			Assert.AreEqual(ERebasePhase.Prepare, args.Phase);
		}

		[Test]
		public void ForPhase_KeepsOffsetsAndSequence()
		{
			var prepare = new RebaseArgs(
				new Vector3(1f, 2f, 3f),
				new Vector3(4f, 5f, 6f),
				3,
				ERebasePhase.Prepare);

			RebaseArgs apply = prepare.ForPhase(ERebasePhase.Apply);

			Assert.AreEqual(ERebasePhase.Apply, apply.Phase);
			Assert.AreEqual(prepare.PreviousOffset, apply.PreviousOffset);
			Assert.AreEqual(prepare.NewOffset, apply.NewOffset);
			Assert.AreEqual(prepare.Delta, apply.Delta);
			Assert.AreEqual(prepare.Sequence, apply.Sequence);
		}
	}
}

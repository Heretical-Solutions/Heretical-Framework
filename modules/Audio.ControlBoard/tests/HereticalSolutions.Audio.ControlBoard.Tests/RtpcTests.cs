using System;
using HereticalSolutions.Audio.ControlBoard.Tests.Fakes;
using NUnit.Framework;

namespace HereticalSolutions.Audio.ControlBoard.Tests
{
	[TestFixture]
	public class RtpcTests
	{
		private TestBoard harness;
		private ControlBoard board;

		[SetUp]
		public void SetUp()
		{
			harness = TestBoard.Create();
			board = harness.Board;
		}

		[TearDown]
		public void TearDown()
		{
			harness.Dispose();
		}

		[Test]
		public void Constructor_MaxNotGreaterThanMin_Throws()
		{
			Assert.Throws<ArgumentException>(() => new Rtpc("X", 1f, 1f));
			Assert.Throws<ArgumentException>(() => new Rtpc("X", 2f, 1f));
		}

		[Test]
		public void InitialValue_IsDomainMinimum()
		{
			var rtpc = new Rtpc("Intensity", 0f, 10f);
			Assert.AreEqual(0f, rtpc.Value, 1e-6f);
			Assert.AreEqual(0f, rtpc.Min, 1e-6f);
			Assert.AreEqual(10f, rtpc.Max, 1e-6f);
			Assert.AreEqual("Intensity", rtpc.Name);
		}

		[Test]
		public void Value_ClampsToDomain()
		{
			var rtpc = new Rtpc("Intensity", 0f, 10f);
			rtpc.Value = 50f;
			Assert.AreEqual(10f, rtpc.Value, 1e-6f);
			rtpc.Value = -5f;
			Assert.AreEqual(0f, rtpc.Value, 1e-6f);
		}

		[Test]
		public void ValueChanged_FiresOnlyOnRealChange()
		{
			var rtpc = new Rtpc("Intensity", 0f, 1f);
			int fired = 0;
			float last = 0f;
			rtpc.ValueChanged += (sender, value) =>
			{
				fired++;
				last = value;
			};

			rtpc.Value = 0.5f;
			Assert.AreEqual(1, fired);
			Assert.AreEqual(0.5f, last, 1e-6f);
			rtpc.Value = 0.5f;
			Assert.AreEqual(1, fired);
		}

		[Test]
		public void Evaluate_NormalizesAndClampsRawInput()
		{
			var rtpc = new Rtpc("Intensity", 0f, 10f);
			Assert.AreEqual(5f, rtpc.Evaluate(5f), 1e-4f);
			Assert.AreEqual(0f, rtpc.Evaluate(-100f), 1e-4f);
			Assert.AreEqual(10f, rtpc.Evaluate(100f), 1e-4f);
		}

		[Test]
		public void Evaluate_AppliesCurveToNormalizedInput()
		{
			var rtpc = new Rtpc("Intensity", 0f, 1f);
			rtpc.Curve = normalized => normalized * normalized;
			Assert.AreEqual(0.25f, rtpc.Evaluate(0.5f), 1e-4f);
			rtpc.Value = 0.5f;
			Assert.AreEqual(0.25f, rtpc.EvaluatedValue, 1e-4f);
		}

		[Test]
		public void Evaluate_NullCurve_IsIdentity()
		{
			var rtpc = new Rtpc("Intensity", -5f, 5f);
			rtpc.Curve = null;
			Assert.AreEqual(0f, rtpc.Evaluate(0f), 1e-4f);
			Assert.AreEqual(2.5f, rtpc.Evaluate(2.5f), 1e-4f);
		}

		[Test]
		public void Board_CreateRtpc_DuplicateName_Throws()
		{
			board.CreateRtpc("Intensity", 0f, 1f);
			Assert.Throws<ArgumentException>(() => board.CreateRtpc("Intensity", 0f, 1f));
			Assert.AreNotSame(board.GetRtpc("Intensity"), board.GetRtpc("Missing"));
			Assert.IsNull(board.GetRtpc("Missing"));
			CollectionAssert.Contains(board.Rtpcs, board.GetRtpc("Intensity"));
		}
	}
}
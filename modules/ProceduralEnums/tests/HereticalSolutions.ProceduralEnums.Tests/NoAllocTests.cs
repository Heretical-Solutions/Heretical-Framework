using System;

using NUnit.Framework;

using HereticalSolutions.ProceduralEnums;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Tests
{
	[TestFixture]
	public class NoAllocTests
	{
		private const int WarmupIterations = 100;

		private const int MeasuredIterations = 1000;

		private IProcEnumRegistry<string, ETestString> registry;

		private ETestString a;
		private ETestString b;
		private ETestString c;

		private ProcEnumFlags<string, ETestString> baseSet;

		[SetUp]
		public void SetUp()
		{
			registry = new ProcEnumFactory()
				.Build<string, ETestString>(
					new[]
					{
						("A", 0),
						("B", 0),
						("C", 0),
					});

			a = registry["A"];
			b = registry["B"];
			c = registry["C"];

			baseSet = registry.None.With(a);
		}

		[Test]
		public void N1_Operators_AllocateNothing()
		{
			var accumulator = registry.None;

			// Warm-up.
			for (int i = 0; i < WarmupIterations; i++)
			{
				accumulator =
					(baseSet | registry.None.With(b))
					& registry.All
					^ baseSet;

				var complement = ~accumulator;

				accumulator = accumulator.With(c).Without(c);
			}

			long before =
				System.GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MeasuredIterations; i++)
			{
				accumulator =
					(baseSet | registry.None.With(b))
					& registry.All
					^ baseSet;

				var complement = ~accumulator;

				accumulator = accumulator.With(c).Without(c);
			}

			long after =
				System.GC.GetAllocatedBytesForCurrentThread();

			// Keep results observable so the loop is not optimized away.
			GC.KeepAlive(accumulator);

			Assert.AreEqual(
				0,
				after - before,
				"Operator composition allocated memory.");
		}

		[Test]
		public void N2_Has_With_Without_AllocateNothing()
		{
			bool sink = false;

			// Warm-up.
			for (int i = 0; i < WarmupIterations; i++)
			{
				var set = baseSet.With(b).Without(b);

				sink |= set.Has(a);
			}

			long before =
				System.GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MeasuredIterations; i++)
			{
				var set = baseSet.With(b).Without(b);

				sink |= set.Has(a);
			}

			long after =
				System.GC.GetAllocatedBytesForCurrentThread();

			GC.KeepAlive(sink);

			Assert.AreEqual(
				0,
				after - before,
				"Has/With/Without allocated memory.");
		}

		[Test]
		public void N3_Lookups_AllocateNothing()
		{
			ETestString sink = null;

			// Warm-up.
			for (int i = 0; i < WarmupIterations; i++)
			{
				sink = registry[0];
				sink = registry["A"];
				registry.TryGetByIndex(1, out sink);
				registry.TryGetByValue("B", out sink);
			}

			long before =
				System.GC.GetAllocatedBytesForCurrentThread();

			for (int i = 0; i < MeasuredIterations; i++)
			{
				sink = registry[0];
				sink = registry["A"];
				registry.TryGetByIndex(1, out sink);
				registry.TryGetByValue("B", out sink);
			}

			long after =
				System.GC.GetAllocatedBytesForCurrentThread();

			GC.KeepAlive(sink);

			Assert.AreEqual(
				0,
				after - before,
				"Lookups allocated memory.");
		}
	}
}

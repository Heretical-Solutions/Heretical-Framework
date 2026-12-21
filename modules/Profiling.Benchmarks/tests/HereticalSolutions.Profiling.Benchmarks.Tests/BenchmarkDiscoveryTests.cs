using System.Collections.Generic;
using HereticalSolutions.Profiling.Benchmarks.Tests.Plain;
using NUnit.Framework;

namespace HereticalSolutions.Profiling.Benchmarks.Tests
{
	/// <summary>
	/// A test-local attribute whose type name matches the discovery convention,
	/// carrying the Baseline property the scanner extracts when present.
	/// </summary>
	[System.AttributeUsage(System.AttributeTargets.Method, AllowMultiple = true)]
	public sealed class BenchmarkAttribute : System.Attribute
	{
		public bool Baseline { get; set; }
	}

	/// <summary>
	/// Attribute-name discovery semantics. Matching is by attribute type
	/// name only (the BenchmarkDotNet [Benchmark] convention), so these tests
	/// pin the deterministic discovery surface over test-local attributes:
	/// which methods are found, how the Baseline property is extracted, and
	/// which shapes are skipped. The system-assembly skip prefixes are
	/// exercised implicitly by the full AppDomain scan (no skipped-prefix
	/// assembly can carry a BenchmarkAttribute-named attribute, so a
	/// negative assertion there would be vacuous).
	/// </summary>
	[TestFixture]
	public class BenchmarkDiscoveryTests
	{
		[Benchmark(Baseline = true)]
		public void BaselineBenchmark()
		{
		}

		[Benchmark]
		public void PlainBenchmark()
		{
		}

		[Benchmark(Baseline = true)]
		[Benchmark]
		public void DoublyAttributedBenchmark()
		{
		}

		[Benchmark]
		public static void StaticBenchmark()
		{
		}

		public abstract class AbstractBenchmarks
		{
			[Benchmark]
			public void AbstractBenchmark()
			{
			}
		}

		public struct StructBenchmarks
		{
			[Benchmark]
			public void StructBenchmark()
			{
			}
		}

		[Test]
		public void DiscoverBenchmarks_FindsAttributedPublicInstanceMethods()
		{
			List<BenchmarkDiscovery.BenchmarkInfo> results = BenchmarkDiscovery.DiscoverBenchmarks();

			BenchmarkDiscovery.BenchmarkInfo baseline = Find(
				results, typeof(BenchmarkDiscoveryTests).FullName, nameof(BaselineBenchmark));
			Assert.IsNotNull(baseline.TypeName);
			Assert.AreEqual(nameof(BaselineBenchmark), baseline.MethodName);
			Assert.AreEqual("BenchmarkDiscoveryTests.BaselineBenchmark", baseline.DisplayName);

			BenchmarkDiscovery.BenchmarkInfo plain = Find(
				results, typeof(BenchmarkDiscoveryTests).FullName, nameof(PlainBenchmark));
			Assert.IsNotNull(plain.TypeName);
			Assert.AreEqual(nameof(PlainBenchmark), plain.MethodName);
			Assert.AreEqual("BenchmarkDiscoveryTests.PlainBenchmark", plain.DisplayName);
		}

		[Test]
		public void DiscoverBenchmarks_ExtractsBaselineProperty()
		{
			List<BenchmarkDiscovery.BenchmarkInfo> results = BenchmarkDiscovery.DiscoverBenchmarks();

			Assert.IsTrue(Find(
				results, typeof(BenchmarkDiscoveryTests).FullName, nameof(BaselineBenchmark)).IsBaseline);
			Assert.IsFalse(Find(
				results, typeof(BenchmarkDiscoveryTests).FullName, nameof(PlainBenchmark)).IsBaseline);
		}

		[Test]
		public void DiscoverBenchmarks_AttributeWithoutBaselineProperty_DefaultsFalse()
		{
			BenchmarkDiscovery.BenchmarkInfo info = Find(
				BenchmarkDiscovery.DiscoverBenchmarks(),
				typeof(PlainBenchmarks).FullName,
				nameof(PlainBenchmarks.PlainMethod));

			Assert.IsNotNull(info.TypeName);
			Assert.IsFalse(info.IsBaseline);
		}

		[Test]
		public void DiscoverBenchmarks_SkipsAbstractClassesAndStructs()
		{
			List<BenchmarkDiscovery.BenchmarkInfo> results = BenchmarkDiscovery.DiscoverBenchmarks();

			Assert.IsNull(Find(
				results, typeof(AbstractBenchmarks).FullName, nameof(AbstractBenchmarks.AbstractBenchmark)).TypeName);
			Assert.IsNull(Find(
				results, typeof(StructBenchmarks).FullName, nameof(StructBenchmarks.StructBenchmark)).TypeName);
		}

		[Test]
		public void DiscoverBenchmarks_SkipsStaticMethods()
		{
			Assert.IsNull(Find(
				BenchmarkDiscovery.DiscoverBenchmarks(),
				typeof(BenchmarkDiscoveryTests).FullName,
				nameof(StaticBenchmark)).TypeName);
		}

		[Test]
		public void DiscoverBenchmarks_ReportsOneEntryPerMethod()
		{
			int count = 0;
			foreach (BenchmarkDiscovery.BenchmarkInfo info in BenchmarkDiscovery.DiscoverBenchmarks())
			{
				if (info.TypeName == typeof(BenchmarkDiscoveryTests).FullName &&
					info.MethodName == nameof(DoublyAttributedBenchmark))
				{
					count++;
				}
			}

			Assert.AreEqual(1, count);
		}

		private static BenchmarkDiscovery.BenchmarkInfo Find(
			List<BenchmarkDiscovery.BenchmarkInfo> results,
			string typeName,
			string methodName)
		{
			foreach (BenchmarkDiscovery.BenchmarkInfo info in results)
			{
				if (info.TypeName == typeName && info.MethodName == methodName)
				{
					return info;
				}
			}

			return default;
		}
	}
}

namespace HereticalSolutions.Profiling.Benchmarks.Tests.Plain
{
	/// <summary>
	/// A second attribute type whose name matches the discovery convention but
	/// which declares no Baseline property, pinning the missing-property path.
	/// </summary>
	[System.AttributeUsage(System.AttributeTargets.Method)]
	public sealed class BenchmarkAttribute : System.Attribute
	{
	}

	public class PlainBenchmarks
	{
		[Benchmark]
		public void PlainMethod()
		{
		}
	}
}
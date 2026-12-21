using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Baking;
using HereticalSolutions.AssetPipeline.Processing.DTOs;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Baking.Tests
{
	/// <summary>
	/// Archive-builder validation tests: duplicate paths, duplicate guids,
	/// duplicate chainlink priorities, missing chainlink targets, dangling
	/// dependency edges — all rejected with the full error list before any
	/// archive byte is written.
	/// </summary>
	[TestFixture]
	public class ArchiveBuilderValidationTests
	{
		private static ManifestFragmentDto Fragment(
			string name,
			ManifestFragmentEntryDto[] entries,
			ManifestFragmentDependencyDto[] dependencies,
			ManifestFragmentChainlinkDto[] chainlinks)
		{
			return new ManifestFragmentDto(name, entries, dependencies, chainlinks);
		}

		private static ManifestFragmentEntryDto Entry(Guid guid, string name, string path)
		{
			return new ManifestFragmentEntryDto(guid, name, "Raw", path, 16);
		}

		[Test]
		public void DuplicatePaths_Rejected()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid b = BakeTestHelpers.DeterministicGuid(2);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment("f1", new[] { Entry(a, "a", "/x/asset") }, new ManifestFragmentDependencyDto[0], new ManifestFragmentChainlinkDto[0]),
				Fragment("f2", new[] { Entry(b, "b", "/x/asset") }, new ManifestFragmentDependencyDto[0], new ManifestFragmentChainlinkDto[0]),
			};

			var exception = Assert.Throws<BakeValidationException>(() => ArchiveManifestBuilder.Build(fragments));

			StringAssert.Contains("Duplicate archive path", exception.Message);
		}

		[Test]
		public void DuplicateGuids_Rejected()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment("f1", new[] { Entry(a, "a", "/x/one") }, new ManifestFragmentDependencyDto[0], new ManifestFragmentChainlinkDto[0]),
				Fragment("f2", new[] { Entry(a, "b", "/x/two") }, new ManifestFragmentDependencyDto[0], new ManifestFragmentChainlinkDto[0]),
			};

			var exception = Assert.Throws<BakeValidationException>(() => ArchiveManifestBuilder.Build(fragments));

			StringAssert.Contains("Duplicate entry guid", exception.Message);
		}

		[Test]
		public void MissingChainlinkTarget_Rejected()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid ghost = BakeTestHelpers.DeterministicGuid(99);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment("f1", new[] { Entry(a, "a", "/x/one") }, new ManifestFragmentDependencyDto[0], new ManifestFragmentChainlinkDto[0]),
				Fragment(
					"f2",
					new ManifestFragmentEntryDto[0],
					new ManifestFragmentDependencyDto[0],
					new[] { new ManifestFragmentChainlinkDto("hero", 0, ghost) }),
			};

			var exception = Assert.Throws<BakeValidationException>(() => ArchiveManifestBuilder.Build(fragments));

			StringAssert.Contains("targets missing guid", exception.Message);
		}

		[Test]
		public void DuplicateChainlinkPriority_Rejected()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid b = BakeTestHelpers.DeterministicGuid(2);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment(
					"f1",
					new[] { Entry(a, "a", "/x/one"), Entry(b, "b", "/x/two") },
					new ManifestFragmentDependencyDto[0],
					new[]
					{
						new ManifestFragmentChainlinkDto("hero", 0, a),
						new ManifestFragmentChainlinkDto("hero", 0, b),
					}),
			};

			var exception = Assert.Throws<BakeValidationException>(() => ArchiveManifestBuilder.Build(fragments));

			StringAssert.Contains("duplicate priority", exception.Message);
		}

		[Test]
		public void DanglingDependencyEdge_Rejected()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid ghost = BakeTestHelpers.DeterministicGuid(99);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment(
					"f1",
					new[] { Entry(a, "a", "/x/one") },
					new[] { new ManifestFragmentDependencyDto(a, ghost) },
					new ManifestFragmentChainlinkDto[0]),
			};

			var exception = Assert.Throws<BakeValidationException>(() => ArchiveManifestBuilder.Build(fragments));

			StringAssert.Contains("targets missing guid", exception.Message);
		}

		[Test]
		public void CrossFragmentChainlinks_Merge_AndSort()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid b = BakeTestHelpers.DeterministicGuid(2);

			var fragments = new IManifestFragmentDto[]
			{
				Fragment("f1", new[] { Entry(a, "a", "/x/one") }, new ManifestFragmentDependencyDto[0],
					new[] { new ManifestFragmentChainlinkDto("hero", 10, a) }),
				Fragment("f2", new[] { Entry(b, "b", "/x/two") }, new ManifestFragmentDependencyDto[0],
					new[] { new ManifestFragmentChainlinkDto("hero", 0, b) }),
			};

			ArchiveManifestPlan plan = ArchiveManifestBuilder.Build(fragments);

			Assert.AreEqual(1, plan.Chainlinks.Length);
			Assert.AreEqual("hero", plan.Chainlinks[0].Name);

			// Priority-sorted: b (0) before a (10).
			Assert.AreEqual(b, plan.Chainlinks[0].Variants[0].Guid);
			Assert.AreEqual(a, plan.Chainlinks[0].Variants[1].Guid);

			// Entries path-sorted (ordinal).
			Assert.AreEqual("/x/one", plan.Entries[0].Path);
			Assert.AreEqual("/x/two", plan.Entries[1].Path);
		}

		[Test]
		public void Build_IsDeterministic_RegardlessOfFragmentOrder()
		{
			Guid a = BakeTestHelpers.DeterministicGuid(1);
			Guid b = BakeTestHelpers.DeterministicGuid(2);

			ManifestFragmentDto Make1()
			{
				return Fragment("f1", new[] { Entry(a, "a", "/x/one") },
					new[] { new ManifestFragmentDependencyDto(a, b) },
					new[] { new ManifestFragmentChainlinkDto("hero", 0, a) });
			}

			ManifestFragmentDto Make2()
			{
				return Fragment("f2", new[] { Entry(b, "b", "/x/two") },
					new ManifestFragmentDependencyDto[0],
					new ManifestFragmentChainlinkDto[0]);
			}

			ArchiveManifestPlan forward = ArchiveManifestBuilder.Build(new IManifestFragmentDto[] { Make1(), Make2() });

			ArchiveManifestPlan reverse = ArchiveManifestBuilder.Build(new IManifestFragmentDto[] { Make2(), Make1() });

			Assert.AreEqual(forward.Entries.Length, reverse.Entries.Length);
			Assert.AreEqual(forward.Dependencies.Length, reverse.Dependencies.Length);
			Assert.AreEqual(forward.Chainlinks.Length, reverse.Chainlinks.Length);

			for (int i = 0; i < forward.Entries.Length; i++)
			{
				Assert.AreEqual(forward.Entries[i].Path, reverse.Entries[i].Path);
				Assert.AreEqual(forward.Entries[i].Guid, reverse.Entries[i].Guid);
			}
		}
	}
}

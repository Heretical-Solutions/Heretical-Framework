using System;
using System.Collections.Generic;

using HereticalSolutions.AssetPipeline.Archives;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Archives.Tests
{
	/// <summary>
	/// Bake-time manifest validator tests: duplicate identity, chainlink rules,
	/// dangling dependency edges, negative lengths, empty paths, and the
	/// orphan-is-informational rule of ValidateAndThrow. These exercise the
	/// archive module's own <see cref="ArchiveManifestValidator"/> surface; the
	/// source builder-fragment validation tests stay with the future Baking module.
	/// </summary>
	[TestFixture]
	public class ArchiveManifestValidatorTests
	{
		private static ArchiveEntry Entry(Guid guid, string path, long rawLength = 1, long storedLength = 1)
		{
			return new ArchiveEntry(
				guid,
				"asset",
				"Raw",
				"VFSLink",
				path,
				0,
				rawLength,
				storedLength,
				0UL,
				ArchiveCodecId.None);
		}

		private static bool HasError(List<string> errors, string substring)
		{
			for (int i = 0; i < errors.Count; i++)
			{
				if (errors[i].Contains(substring, StringComparison.Ordinal))
					return true;
			}

			return false;
		}

		[Test]
		public void Validate_DuplicateGuid_ReportsError()
		{
			Guid guid = ArchiveTestHelpers.DeterministicGuid(1);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(guid, "/a"), Entry(guid, "/b") },
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "Duplicate guid"), "Duplicate guid was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_DuplicateChainlinkPriority_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(2);
			Guid b = ArchiveTestHelpers.DeterministicGuid(3);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a"), Entry(b, "/b") },
				new[] { new ChainlinkRecord("link", new[] { new ChainlinkVariant(0, a), new ChainlinkVariant(0, b) }) },
				new[] { new DependencyEdge(a, new[] { b }) });

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "duplicate priority"), "Duplicate chainlink priority was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_DuplicateChainlinkName_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(4);
			Guid b = ArchiveTestHelpers.DeterministicGuid(5);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a"), Entry(b, "/b") },
				new[]
				{
					new ChainlinkRecord("link", new[] { new ChainlinkVariant(0, a) }),
					new ChainlinkRecord("link", new[] { new ChainlinkVariant(1, b) }),
				},
				new[] { new DependencyEdge(a, new[] { b }) });

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "Duplicate chainlink name"), "Duplicate chainlink name was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_DanglingDependencyEdge_Target_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(6);
			Guid ghost = ArchiveTestHelpers.DeterministicGuid(7);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a") },
				new ChainlinkRecord[0],
				new[] { new DependencyEdge(a, new[] { ghost }) });

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "targets missing guid"), "Dangling dependency edge target was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_DanglingChainlinkTarget_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(8);
			Guid ghost = ArchiveTestHelpers.DeterministicGuid(9);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a") },
				new[] { new ChainlinkRecord("link", new[] { new ChainlinkVariant(0, ghost) }) },
				new DependencyEdge[0]);

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "targets missing guid"), "Dangling chainlink target was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_NegativeLengths_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(10);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a", -1, -1) },
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "negative raw length"), "Negative raw length was not reported: " + string.Join(" | ", errors));
			Assert.IsTrue(HasError(errors, "negative stored length"), "Negative stored length was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void Validate_EmptyPath_ReportsError()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(11);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "") },
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "empty path"), "Empty path was not reported: " + string.Join(" | ", errors));
		}

		[Test]
		public void ValidateAndThrow_ValidManifest_DoesNotThrow()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(12);
			Guid b = ArchiveTestHelpers.DeterministicGuid(13);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a"), Entry(b, "/b") },
				new ChainlinkRecord[0],
				new[] { new DependencyEdge(a, new[] { b }) });

			Assert.AreEqual(0, ArchiveManifestValidator.Validate(manifest).Count);

			ArchiveManifestValidator.ValidateAndThrow(manifest);
		}

		[Test]
		public void ValidateAndThrow_OrphanOnlyManifest_DoesNotThrow()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(14);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/a") },
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			List<string> errors = ArchiveManifestValidator.Validate(manifest);

			Assert.IsTrue(HasError(errors, "Orphan:"), "Orphan entry was not reported: " + string.Join(" | ", errors));

			// Orphans are informational: ValidateAndThrow must not fail on them.
			ArchiveManifestValidator.ValidateAndThrow(manifest);
		}

		[Test]
		public void ValidateAndThrow_FatalError_Throws()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(15);
			Guid b = ArchiveTestHelpers.DeterministicGuid(16);

			ArchiveManifest manifest = new ArchiveManifest(
				new[] { Entry(a, "/same"), Entry(b, "/same") },
				new ChainlinkRecord[0],
				new DependencyEdge[0]);

			Assert.Throws<ArchiveManifestValidationException>(() => ArchiveManifestValidator.ValidateAndThrow(manifest));
		}
	}
}
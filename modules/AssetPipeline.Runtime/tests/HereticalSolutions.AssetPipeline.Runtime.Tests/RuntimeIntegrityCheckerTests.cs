using System;
using System.Collections.Generic;
using System.Reflection;

using HereticalSolutions.AssetPipeline.Runtime;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Runtime.Tests
{
	/// <summary>
	/// Integrity checker (Stage 4, spec §4.5): silent on a healthy runtime across
	/// mount/acquire/release/unmount cycles, and detects deliberately injected
	/// bookkeeping violations (held refs without payload, payload without
	/// references, negative refcounts, dependency imbalance, dangling edges,
	/// stale name-index entries).
	/// </summary>
	[TestFixture]
	public class RuntimeIntegrityCheckerTests
	{
		private AssetRuntime _runtime;
		private RuntimeIntegrityChecker _checker;

		[SetUp]
		public void SetUp()
		{
			_runtime = new AssetRuntime();
			_checker = new RuntimeIntegrityChecker(_runtime);
		}

		private static TestArchive MountPair(
			AssetRuntime runtime,
			string archiveName,
			Guid aGuid, byte[] aPayload,
			Guid bGuid, byte[] bPayload,
			bool bDependsOnA)
		{
			TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				archiveName,
				new[]
				{
					RuntimeTestHelpers.MakeEntry(aGuid, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", aPayload),
					RuntimeTestHelpers.MakeEntry(bGuid, "b", "Raw", AssetLinkTags.VFSLink, "b.bin", bPayload),
				},
				new Dictionary<Guid, byte[]> { { aGuid, aPayload }, { bGuid, bPayload } },
				null,
				bDependsOnA
					? new[] { new DependencyEdge(bGuid, new[] { aGuid }) }
					: null);

			runtime.Mount(archive);

			return archive;
		}

		private static string[] Verify(AssetRuntime runtime)
		{
			string[] violations;

			new RuntimeIntegrityChecker(runtime).Verify(out violations);

			return violations;
		}

		private static bool AnyViolationContains(string[] violations, string fragment)
		{
			for (int i = 0; i < violations.Length; i++)
			{
				if (violations[i].IndexOf(fragment, StringComparison.OrdinalIgnoreCase) >= 0)
					return true;
			}

			return false;
		}

		/// <summary>Reflective access to the runtime's private bookkeeping for injection.</summary>
		private static object GetState(AssetRuntime runtime, Guid guid)
		{
			FieldInfo byGuid = typeof(AssetRuntime).GetField("_byGuid", BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(byGuid, "Reflection seam: _byGuid must exist.");

			object state = ((System.Collections.IDictionary)byGuid.GetValue(runtime))[guid];

			Assert.IsNotNull(state, "Reflection seam: state for " + guid.ToString("N") + " must exist.");

			return state;
		}

		private static void SetStateField(object state, string field, object value)
		{
			FieldInfo info = state.GetType().GetField(field, BindingFlags.Public | BindingFlags.Instance);

			Assert.IsNotNull(info, "Reflection seam: field '" + field + "' must exist.");

			info.SetValue(state, value);
		}

		private static Dictionary<Guid, Guid[]> GetEdges(AssetRuntime runtime)
		{
			FieldInfo edges = typeof(AssetRuntime).GetField("_dependencyEdges", BindingFlags.NonPublic | BindingFlags.Instance);

			Assert.IsNotNull(edges, "Reflection seam: _dependencyEdges must exist.");

			return (Dictionary<Guid, Guid[]>)edges.GetValue(runtime);
		}

		// ------------------------------------------------------------
		// Healthy runtime
		// ------------------------------------------------------------

		[Test]
		public void Verify_EmptyRuntime_IsSilent()
		{
			string[] violations;

			Assert.IsTrue(_checker.Verify(out violations));
			Assert.IsNotNull(violations);
			Assert.AreEqual(0, violations.Length);
		}

		[Test]
		public void Verify_AfterMountAcquireReleaseUnmount_IsSilent()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(720);
			Guid b = ArchiveTestHelpers.DeterministicGuid(721);

			using (TestArchive archive = MountPair(
				_runtime,
				"integ-a",
				a, ArchiveTestHelpers.DeterministicBytes(64, 51),
				b, ArchiveTestHelpers.DeterministicBytes(64, 52),
				bDependsOnA: true))
			{
				Assert.AreEqual(0, Verify(_runtime).Length, "Mounted, nothing loaded.");

				IAssetRef<byte[]> refB = _runtime.Acquire<byte[]>(b);

				Assert.AreEqual(0, Verify(_runtime).Length, "Dependency chain loaded.");

				refB.Dispose();

				Assert.AreEqual(0, Verify(_runtime).Length, "Released back to zero.");

				Assert.IsTrue(_runtime.Unmount(archive).Success);

				Assert.AreEqual(0, Verify(_runtime).Length, "After unmount.");
			}
		}

		[Test]
		public void Verify_WhileUnmountIsRefused_IsSilent()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(722);
			Guid b = ArchiveTestHelpers.DeterministicGuid(723);

			using (TestArchive archive = MountPair(
				_runtime,
				"integ-b",
				a, ArchiveTestHelpers.DeterministicBytes(64, 53),
				b, ArchiveTestHelpers.DeterministicBytes(64, 54),
				bDependsOnA: true))
			{
				IAssetRef<byte[]> refB = _runtime.Acquire<byte[]>(b);

				UnmountResult refused = _runtime.Unmount(archive);

				Assert.IsFalse(refused.Success);
				Assert.GreaterOrEqual(refused.Offenders.Length, 2, "Both the held asset and its dependency must be named.");

				Assert.AreEqual(0, Verify(_runtime).Length, "A refused unmount must leave the runtime consistent.");

				refB.Dispose();

				Assert.IsTrue(_runtime.Unmount(archive).Success);
			}
		}

		// ------------------------------------------------------------
		// Injected violations
		// ------------------------------------------------------------

		[Test]
		public void Verify_DetectsHeldRefWithoutPayload()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(724);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"integ-c",
				new[] { RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 }) },
				new Dictionary<Guid, byte[]> { { a, new byte[] { 1 } } }))
			{
				_runtime.Mount(archive);

				// Inject: referenced but no payload (bypasses the loading path).
				object state = GetState(_runtime, a);
				SetStateField(state, "RefCount", 1);

				string[] violations = Verify(_runtime);

				Assert.Greater(violations.Length, 0, "The checker must report the injected violation.");
				Assert.IsTrue(AnyViolationContains(violations, "no loaded payload"),
					"Expected a 'no loaded payload' violation; got: " + string.Join(" | ", violations));

				// Restore so teardown behaviour stays clean.
				SetStateField(state, "RefCount", 0);
			}
		}

		[Test]
		public void Verify_DetectsPayloadWithoutReferences()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(725);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"integ-d",
				new[] { RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 }) },
				new Dictionary<Guid, byte[]> { { a, new byte[] { 1 } } }))
			{
				_runtime.Mount(archive);

				IAssetRef<byte[]> reference = _runtime.Acquire<byte[]>(a);
				reference.Dispose();

				// Inject: payload still cached after release-to-zero.
				object state = GetState(_runtime, a);
				SetStateField(state, "Payload", new byte[] { 9 });

				string[] violations = Verify(_runtime);

				Assert.IsTrue(AnyViolationContains(violations, "no active references"),
					"Expected a 'no active references' violation; got: " + string.Join(" | ", violations));

				// Restore.
				SetStateField(state, "Payload", null);
			}
		}

		[Test]
		public void Verify_DetectsNegativeRefcount()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(726);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"integ-e",
				new[] { RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 }) },
				new Dictionary<Guid, byte[]> { { a, new byte[] { 1 } } }))
			{
				_runtime.Mount(archive);

				object state = GetState(_runtime, a);
				SetStateField(state, "RefCount", -1);

				string[] violations = Verify(_runtime);

				Assert.IsTrue(AnyViolationContains(violations, "negative refcount"),
					"Expected a 'negative refcount' violation; got: " + string.Join(" | ", violations));

				SetStateField(state, "RefCount", 0);
			}
		}

		[Test]
		public void Verify_DetectsDependencyRefcountImbalance()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(727);
			Guid b = ArchiveTestHelpers.DeterministicGuid(728);

			using (TestArchive archive = MountPair(
				_runtime,
				"integ-f",
				a, ArchiveTestHelpers.DeterministicBytes(64, 55),
				b, ArchiveTestHelpers.DeterministicBytes(64, 56),
				bDependsOnA: true))
			{
				IAssetRef<byte[]> refB = _runtime.Acquire<byte[]>(b);

				// Inject: the dependency loses its refcount while the dependent
				// stays active (corrupted bookkeeping).
				object stateA = GetState(_runtime, a);
				SetStateField(stateA, "RefCount", 0);
				SetStateField(stateA, "Payload", null);

				string[] violations = Verify(_runtime);

				Assert.IsTrue(AnyViolationContains(violations, "imbalance"),
					"Expected a dependency 'imbalance' violation; got: " + string.Join(" | ", violations));

				// Restore so disposing refB leaves a clean runtime.
				IAssetRef<byte[]> topUp = _runtime.Acquire<byte[]>(a);
				topUp.Dispose();

				refB.Dispose();
			}
		}

		[Test]
		public void Verify_DetectsDanglingDependencyEdge()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(729);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"integ-g",
				new[] { RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 }) },
				new Dictionary<Guid, byte[]> { { a, new byte[] { 1 } } }))
			{
				_runtime.Mount(archive);

				// Inject: an edge targeting a guid that is not registered.
				GetEdges(_runtime)[a] = new[] { ArchiveTestHelpers.DeterministicGuid(9999) };

				string[] violations = Verify(_runtime);

				Assert.IsTrue(AnyViolationContains(violations, "unregistered"),
					"Expected a dangling-edge violation; got: " + string.Join(" | ", violations));

				GetEdges(_runtime).Remove(a);
			}
		}

		[Test]
		public void Verify_ReportsInsteadOfThrowing()
		{
			Guid a = ArchiveTestHelpers.DeterministicGuid(730);

			using (TestArchive archive = RuntimeTestHelpers.MemoryArchive(
				"integ-h",
				new[] { RuntimeTestHelpers.MakeEntry(a, "a", "Raw", AssetLinkTags.VFSLink, "a.bin", new byte[] { 1 }) },
				new Dictionary<Guid, byte[]> { { a, new byte[] { 1 } } }))
			{
				_runtime.Mount(archive);

				object state = GetState(_runtime, a);
				SetStateField(state, "RefCount", -5);

				string[] violations;

				bool healthy = _checker.Verify(out violations); // must not throw

				Assert.IsFalse(healthy);
				Assert.IsNotNull(violations);
				Assert.Greater(violations.Length, 0);

				SetStateField(state, "RefCount", 0);
			}
		}
	}
}

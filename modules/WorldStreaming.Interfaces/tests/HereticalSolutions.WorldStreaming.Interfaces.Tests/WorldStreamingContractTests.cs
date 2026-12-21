using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Reflection;

using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.WorldStreaming;

using NUnit.Framework;

namespace HereticalSolutions.WorldStreaming.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the world streaming contracts package. The package
	/// carries no orchestration implementation, so the surface is pinned by
	/// reflection and by the behavior of the value types (enums, readonly
	/// structs) and the shipped identity world-offset provider.
	/// </summary>
	[TestFixture]
	public class WorldStreamingContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IAssetInstanceAdapter),
			typeof(ICellContentLoader),
			typeof(IEvictionPolicy),
			typeof(IHlodController),
			typeof(ILoadedContent),
			typeof(ILodMetric),
			typeof(IMemoryBudget),
			typeof(IMemoryEstimator),
			typeof(IStreamingAnchor),
			typeof(IStreamingCell),
			typeof(IStreamingEvents),
			typeof(IStreamingHandle),
			typeof(IStreamingIntegrityChecker),
			typeof(IStreamingManifest),
			typeof(IStreamingStats),
			typeof(IStreamingVolume),
			typeof(ISchedulingPolicy),
			typeof(IWorldOffsetProvider),
		};

		private static readonly Type[] ExpectedEnums =
		{
			typeof(CellState),
			typeof(LoadPriority),
			typeof(LoadState),
			typeof(StreamingAssetRole),
			typeof(StreamingCellFlags),
			typeof(StreamingOpKind),
		};

		private static readonly Type[] ExpectedValueTypes =
		{
			typeof(EvictionCandidate),
			typeof(IntegrityReport),
			typeof(StreamingAssetEntry),
			typeof(StreamingCellDescriptor),
			typeof(StreamingCellId),
			typeof(StreamingCounters),
			typeof(StreamingGauges),
			typeof(StreamingOpInfo),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheThirtyThreePublicTypesInOneNamespace()
		{
			Type[] exported = typeof(IStreamingManifest).Assembly.GetExportedTypes();

			Assert.AreEqual(33, exported.Length, "The contracts package must expose exactly thirty-three public types.");
			Assert.IsTrue(
				exported.All(type => type.Namespace == "HereticalSolutions.WorldStreaming"),
				"Every public type must live in the namespace HereticalSolutions.WorldStreaming.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.IsFalse(actual.IsGenericTypeDefinition, $"{expected.Name} must not be generic.");
			}

			foreach (Type expected in ExpectedEnums)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsEnum, $"{expected.Name} must be an enum.");
			}

			foreach (Type expected in ExpectedValueTypes)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsValueType, $"{expected.Name} must be a value type.");
			}

			Type provider = exported.Single(type => type == typeof(ZeroWorldOffsetProvider));
			Assert.IsTrue(provider.IsSealed, "ZeroWorldOffsetProvider must be sealed.");
			Assert.IsTrue(typeof(IWorldOffsetProvider).IsAssignableFrom(provider), "ZeroWorldOffsetProvider must implement IWorldOffsetProvider.");
			Assert.AreEqual(1, exported.Count(type => !type.IsInterface && !type.IsEnum && !type.IsValueType), "Exactly one non-contract-data class (the identity provider) may ship.");
		}

		[Test]
		public void Enums_PreserveSourceNumericValuesAndDeclarationOrder()
		{
			CollectionAssert.AreEqual(
				new[] { "Unloaded", "Queued", "Loading", "Loaded", "Activating", "Resident", "Evicting" },
				Enum.GetNames(typeof(CellState)));
			Assert.AreEqual(5, (int)CellState.Resident);
			Assert.AreEqual(6, (int)CellState.Evicting);

			CollectionAssert.AreEqual(new[] { "Low", "Normal", "High", "Critical" }, Enum.GetNames(typeof(LoadPriority)));
			Assert.AreEqual(3, (int)LoadPriority.Critical);

			CollectionAssert.AreEqual(new[] { "Queued", "Loading", "Ready", "Failed", "Cancelled" }, Enum.GetNames(typeof(LoadState)));
			Assert.AreEqual(4, (int)LoadState.Cancelled);

			CollectionAssert.AreEqual(new[] { "Geometry", "Proxy", "Audio", "Scene", "Data" }, Enum.GetNames(typeof(StreamingAssetRole)));
			Assert.AreEqual(4, (int)StreamingAssetRole.Data);

			CollectionAssert.AreEqual(new[] { "Load", "Unload", "Promote", "Demote" }, Enum.GetNames(typeof(StreamingOpKind)));
			Assert.AreEqual(3, (int)StreamingOpKind.Demote);

			Assert.IsTrue(typeof(StreamingCellFlags).GetCustomAttribute<FlagsAttribute>() != null, "StreamingCellFlags must carry [Flags].");
			Assert.AreEqual(0, (int)StreamingCellFlags.None);
			Assert.AreEqual(1, (int)StreamingCellFlags.Pinned);
			Assert.AreEqual(2, (int)StreamingCellFlags.Interior);
			Assert.AreEqual(4, (int)StreamingCellFlags.NoEvict);
		}

		[Test]
		public void StreamingCellId_PreservesIdentitySemantics()
		{
			StreamingCellId first = new StreamingCellId(7, "spawn-island");
			StreamingCellId renamed = new StreamingCellId(7, "renamed");
			StreamingCellId other = new StreamingCellId(8, "spawn-island");

			Assert.IsTrue(first.Equals(renamed), "Identity is the ordinal; the name is decoration.");
			Assert.IsTrue(first == renamed);
			Assert.IsFalse(first != renamed);
			Assert.AreEqual(first.GetHashCode(), renamed.GetHashCode());
			Assert.AreEqual(first.Ordinal, renamed.Ordinal);
			Assert.AreEqual("spawn-island", first.Name);

			Assert.IsFalse(first.Equals(other));
			Assert.IsTrue(first != other);
			Assert.IsTrue(first.CompareTo(other) < 0);
			Assert.IsTrue(other.CompareTo(first) > 0);

			Assert.IsFalse(first.Equals("not-a-cell-id"));
			Assert.IsTrue(first.Equals((object)renamed));

			Assert.IsTrue(StreamingCellId.Null.IsNull);
			Assert.AreEqual(0, StreamingCellId.Null.Ordinal);
			Assert.IsNull(StreamingCellId.Null.Name);
			Assert.IsFalse(new StreamingCellId(0, "named-zero").IsNull, "Only the zero ordinal with no name is null.");

			Assert.AreEqual("Cell(7:spawn-island)", first.ToString());
			Assert.AreEqual("Cell(0)", StreamingCellId.Null.ToString());
		}

		[Test]
		public void ManifestValueTypes_PreserveShapes()
		{
			Type descriptorType = typeof(StreamingCellDescriptor);
			string[] descriptorFields = descriptorType.GetFields().Select(field => field.Name).OrderBy(name => name).ToArray();
			CollectionAssert.AreEqual(
				new[] { "Assets", "Bounds", "EstimatedBytes", "Flags", "Id", "LodLevel", "ParentId", "ScreenErrorMetric" },
				descriptorFields);
			Assert.AreSame(typeof(StreamingCellId), descriptorType.GetField("Id").FieldType);
			Assert.AreSame(typeof(AABB3), descriptorType.GetField("Bounds").FieldType);
			Assert.AreSame(typeof(StreamingAssetEntry[]), descriptorType.GetField("Assets").FieldType);
			Assert.AreSame(typeof(StreamingCellFlags), descriptorType.GetField("Flags").FieldType);

			StreamingCellDescriptor descriptor = new StreamingCellDescriptor
			{
				Id = new StreamingCellId(3, "cell-3"),
				ParentId = StreamingCellId.Null,
				LodLevel = 2,
				Bounds = new AABB3(Vector3.Zero, Vector3.One),
				ScreenErrorMetric = 1.5f,
				EstimatedBytes = 4096,
				Assets = Array.Empty<StreamingAssetEntry>(),
				Flags = StreamingCellFlags.Pinned | StreamingCellFlags.NoEvict,
			};
			Assert.AreEqual(2, descriptor.LodLevel);
			Assert.AreEqual(4096, descriptor.EstimatedBytes);
			Assert.IsTrue(descriptor.Flags.HasFlag(StreamingCellFlags.Pinned));
			Assert.IsTrue(descriptor.Flags.HasFlag(StreamingCellFlags.NoEvict));
			StringAssert.Contains("CellDescriptor(", descriptor.ToString());
			StringAssert.Contains("lod:2", descriptor.ToString());

			Assert.AreEqual(0, default(StreamingCellDescriptor).LodLevel);
			Assert.AreEqual(StreamingCellFlags.None, default(StreamingCellDescriptor).Flags);
			Assert.IsNull(default(StreamingCellDescriptor).Assets);

			Type entryType = typeof(StreamingAssetEntry);
			Assert.AreEqual(5, entryType.GetFields().Length);
			Assert.IsTrue(entryType.GetFields().All(field => field.IsInitOnly), "StreamingAssetEntry fields must be readonly.");

			AABB3 worldBounds = new AABB3(Vector3.Zero, Vector3.One);
			StreamingAssetEntry entry = new StreamingAssetEntry("asset-key", "mesh", StreamingAssetRole.Geometry, 1024, worldBounds);
			Assert.AreEqual("asset-key", entry.Key);
			Assert.AreEqual("mesh", entry.TypeTag);
			Assert.AreEqual(StreamingAssetRole.Geometry, entry.Role);
			Assert.AreEqual(1024, entry.EstimatedBytes);
			Assert.AreEqual(worldBounds, entry.WorldBounds);
			Assert.AreEqual("Asset(asset-key, Geometry, 1024B)", entry.ToString());
			Assert.IsNull(default(StreamingAssetEntry).Key);

			Type reportType = typeof(IntegrityReport);
			Assert.AreEqual(6, reportType.GetFields().Length);
			IntegrityReport report = new IntegrityReport(2, 3, 3, 8192, 8192, true);
			Assert.AreEqual(2, report.HeldHandles);
			Assert.AreEqual(3, report.ResidentCells);
			Assert.AreEqual(3, report.PresentedInstances);
			Assert.AreEqual(8192, report.TotalReservedBytes);
			Assert.AreEqual(8192, report.SumOfResidentEstimates);
			Assert.IsTrue(report.IsBalanced);
			Assert.IsFalse(default(IntegrityReport).IsBalanced);

			Type countersType = typeof(StreamingCounters);
			Assert.AreEqual(11, countersType.GetFields().Length);
			StreamingCounters counters = new StreamingCounters(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11);
			CollectionAssert.AreEqual(
				new long[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 },
				countersType.GetFields().Select(field => (long)field.GetValue(counters)).OrderBy(value => value).ToArray());

			Type gaugesType = typeof(StreamingGauges);
			Assert.AreEqual(5, gaugesType.GetFields().Length);
			IReadOnlyList<int> perLevel = new List<int> { 4, 2 };
			StreamingGauges gauges = new StreamingGauges(perLevel, 5, 2, 2048, -128);
			CollectionAssert.AreEqual(perLevel, gauges.ResidentCellsPerLevel);
			Assert.AreEqual(5, gauges.InFlightOps);
			Assert.AreEqual(2, gauges.QueueDepth);
			Assert.AreEqual(2048, gauges.CurrentBytes);
			Assert.AreEqual(-128, gauges.EstimateDriftBytes);
		}

		[Test]
		public void PolicyValueTypes_PreserveShapes()
		{
			Type candidateType = typeof(EvictionCandidate);
			Assert.AreEqual(7, candidateType.GetFields().Length);
			Assert.IsTrue(candidateType.GetFields().All(field => field.IsInitOnly), "EvictionCandidate fields must be readonly.");

			EvictionCandidate staged = new EvictionCandidate(new StreamingCellId(1), 10, LoadPriority.High, 512);
			Assert.AreEqual(new StreamingCellId(1), staged.Cell);
			Assert.AreEqual(10, staged.LastNeededPass);
			Assert.AreEqual(LoadPriority.High, staged.Priority);
			Assert.AreEqual(512, staged.EstimatedBytes);
			Assert.AreEqual(float.MaxValue, staged.DistanceToNearestAnchor, "The staged constructor treats distance as unknown (maximal).");
			Assert.IsFalse(staged.Visible);
			Assert.IsFalse(staged.WithinUnloadRadius);

			EvictionCandidate full = new EvictionCandidate(new StreamingCellId(2), 20, LoadPriority.Low, 256, 3.5f, true, true);
			Assert.AreEqual(3.5f, full.DistanceToNearestAnchor);
			Assert.IsTrue(full.Visible);
			Assert.IsTrue(full.WithinUnloadRadius);

			Type opType = typeof(StreamingOpInfo);
			Assert.AreEqual(6, opType.GetFields().Length);
			Assert.IsTrue(opType.GetFields().All(field => field.IsInitOnly), "StreamingOpInfo fields must be readonly.");

			StreamingOpInfo op = new StreamingOpInfo(StreamingOpKind.Promote, new StreamingCellId(5), 1.25f, true, 2048, 3);
			Assert.AreEqual(StreamingOpKind.Promote, op.Kind);
			Assert.AreEqual(new StreamingCellId(5), op.Cell);
			Assert.AreEqual(1.25f, op.DistanceToNearestAnchor);
			Assert.IsTrue(op.Visible);
			Assert.AreEqual(2048, op.EstimatedBytes);
			Assert.AreEqual(3, op.ConsecutiveDesiredPasses);
			Assert.AreEqual(StreamingOpKind.Load, default(StreamingOpInfo).Kind);
		}

		[Test]
		public void AnchorAndOffsetContracts_PreserveMemberSignatures()
		{
			Type anchor = typeof(IStreamingAnchor);
			Assert.AreEqual(5, anchor.GetProperties().Length);
			Assert.AreSame(typeof(int), anchor.GetProperty("Id").PropertyType);
			Assert.AreSame(typeof(Vector3), anchor.GetProperty("Position").PropertyType);
			Assert.AreSame(typeof(IStreamingVolume), anchor.GetProperty("Volume").PropertyType);
			Assert.AreSame(typeof(float), anchor.GetProperty("LoadRadius").PropertyType);
			Assert.AreSame(typeof(float), anchor.GetProperty("UnloadRadius").PropertyType);

			Type offsetProvider = typeof(IWorldOffsetProvider);
			Assert.AreEqual(1, offsetProvider.GetProperties().Length);
			Assert.AreSame(typeof(Vector3), offsetProvider.GetProperty("CurrentOffset").PropertyType);
			Assert.AreEqual(1, offsetProvider.GetEvents().Length);
			Assert.AreSame(typeof(Action<Vector3>), offsetProvider.GetEvent("OffsetChanged").EventHandlerType);

			Type volume = typeof(IStreamingVolume);
			Assert.AreEqual(4, DeclaredMembers(volume), "IStreamingVolume declares exactly Bounds plus three queries.");
			Assert.AreSame(typeof(AABB3), volume.GetProperty("Bounds").PropertyType);
			AssertInSignature(volume.GetMethod("Intersects"), typeof(bool), typeof(AABB3));
			AssertInSignature(volume.GetMethod("FullyContains"), typeof(bool), typeof(AABB3));
			AssertInSignature(volume.GetMethod("DistanceTo"), typeof(float), typeof(AABB3));

			ZeroWorldOffsetProvider identity = new ZeroWorldOffsetProvider();
			Assert.AreEqual(Vector3.Zero, identity.CurrentOffset);
			bool raised = false;
			Action<Vector3> handler = offset => raised = true;
			identity.OffsetChanged += handler;
			identity.OffsetChanged -= handler;
			Assert.IsFalse(raised, "The identity provider never raises OffsetChanged.");
		}

		[Test]
		public void CellAndLoadingContracts_PreserveMemberSignatures()
		{
			Type cell = typeof(IStreamingCell);
			Assert.AreEqual(5, cell.GetProperties().Length);
			Assert.AreSame(typeof(StreamingCellId), cell.GetProperty("Id").PropertyType);
			Assert.AreSame(typeof(StreamingCellDescriptor), cell.GetProperty("Descriptor").PropertyType);
			Assert.AreSame(typeof(CellState), cell.GetProperty("State").PropertyType);
			Assert.AreSame(typeof(IStreamingHandle), cell.GetProperty("Handle").PropertyType);
			Assert.AreSame(typeof(bool), cell.GetProperty("IsPresented").PropertyType);

			Type handle = typeof(IStreamingHandle);
			Assert.AreEqual(4, DeclaredMembers(handle));
			Assert.AreSame(typeof(StreamingCellId), handle.GetProperty("Cell").PropertyType);
			Assert.AreSame(typeof(LoadState), handle.GetProperty("State").PropertyType);
			Assert.AreSame(typeof(float), handle.GetProperty("Progress").PropertyType);
			MethodInfo tryGetResult = handle.GetMethod("TryGetResult");
			AssertSignature(tryGetResult, typeof(bool), typeof(ILoadedContent).MakeByRefType());
			Assert.IsTrue(tryGetResult.GetParameters()[0].IsOut);

			Type loader = typeof(ICellContentLoader);
			Assert.AreEqual(3, loader.GetMethods().Length);
			MethodInfo beginLoad = loader.GetMethod("BeginLoad");
			AssertSignature(
				beginLoad,
				typeof(IStreamingHandle),
				typeof(StreamingCellDescriptor).MakeByRefType(),
				typeof(LoadPriority));
			Assert.IsTrue(beginLoad.GetParameters()[0].IsIn);
			AssertSignature(loader.GetMethod("Cancel"), typeof(void), typeof(IStreamingHandle));
			AssertSignature(loader.GetMethod("Release"), typeof(void), typeof(IStreamingHandle));

			Type adapter = typeof(IAssetInstanceAdapter);
			Assert.AreEqual(2, adapter.GetMethods().Length);
			AssertSignature(adapter.GetMethod("Present"), typeof(void), typeof(IStreamingCell), typeof(ILoadedContent));
			AssertSignature(adapter.GetMethod("Hide"), typeof(void), typeof(IStreamingCell));

			Type content = typeof(ILoadedContent);
			Assert.AreEqual(2, content.GetProperties().Length);
			Assert.AreSame(typeof(StreamingCellId), content.GetProperty("Cell").PropertyType);
			Assert.AreSame(typeof(long), content.GetProperty("MeasuredBytes").PropertyType);
		}

		[Test]
		public void ManifestContract_PreservesSpatialSurface()
		{
			Type manifest = typeof(IStreamingManifest);
			Assert.AreEqual(5, DeclaredMembers(manifest), "IStreamingManifest declares exactly five members.");
			Assert.AreSame(typeof(int), manifest.GetProperty("CellCount").PropertyType);

			MethodInfo tryGet = manifest.GetMethod("TryGet");
			AssertSignature(tryGet, typeof(bool), typeof(StreamingCellId), typeof(StreamingCellDescriptor).MakeByRefType());
			Assert.IsTrue(tryGet.GetParameters()[1].IsOut);

			MethodInfo buildRegionIndex = manifest.GetMethod("BuildRegionIndex");
			AssertSignature(buildRegionIndex, typeof(ISpatialIndex<StreamingCellId, AABB3, Vector3>));

			MethodInfo level = manifest.GetMethod("Level");
			AssertSignature(level, typeof(IEnumerable<StreamingCellDescriptor>), typeof(int));
			Assert.AreSame(typeof(IEnumerable<StreamingCellDescriptor>), manifest.GetProperty("All").PropertyType);
		}

		[Test]
		public void MemoryHlodPolicyAndDiagnosticsContracts_PreserveMemberSignatures()
		{
			Type budget = typeof(IMemoryBudget);
			Assert.AreEqual(5, DeclaredMembers(budget));
			Assert.AreSame(typeof(long), budget.GetProperty("CeilingBytes").PropertyType);
			Assert.AreSame(typeof(long), budget.GetProperty("CurrentBytes").PropertyType);
			AssertSignature(budget.GetMethod("TryReserve"), typeof(bool), typeof(long), typeof(StreamingCellId));
			AssertSignature(budget.GetMethod("Release"), typeof(void), typeof(long), typeof(StreamingCellId));
			Assert.AreSame(typeof(Action<StreamingCellId>), budget.GetEvent("CeilingTripped").EventHandlerType);

			Type estimator = typeof(IMemoryEstimator);
			Assert.AreEqual(2, estimator.GetMethods().Length);
			MethodInfo estimate = estimator.GetMethod("Estimate");
			AssertSignature(estimate, typeof(long), typeof(StreamingCellDescriptor).MakeByRefType());
			Assert.IsTrue(estimate.GetParameters()[0].IsIn);
			MethodInfo measure = estimator.GetMethod("Measure");
			AssertSignature(
				measure,
				typeof(long),
				typeof(StreamingCellDescriptor).MakeByRefType(),
				typeof(ILoadedContent));
			Assert.IsTrue(measure.GetParameters()[0].IsIn);

			Type hlod = typeof(IHlodController);
			Assert.AreEqual(1, hlod.GetMethods().Length);
			AssertSignature(
				hlod.GetMethod("ComputeTargetLevels"),
				typeof(void),
				typeof(IReadOnlyList<StreamingCellId>),
				typeof(Vector3),
				typeof(List<KeyValuePair<StreamingCellId, int>>));

			Type lodMetric = typeof(ILodMetric);
			Assert.AreEqual(1, lodMetric.GetMethods().Length);
			MethodInfo computeTargetLevel = lodMetric.GetMethod("ComputeTargetLevel");
			AssertSignature(
				computeTargetLevel,
				typeof(int),
				typeof(StreamingCellDescriptor).MakeByRefType(),
				typeof(Vector3),
				typeof(float),
				typeof(float),
				typeof(float));
			Assert.IsTrue(computeTargetLevel.GetParameters()[0].IsIn);

			Type eviction = typeof(IEvictionPolicy);
			Assert.AreEqual(2, eviction.GetMethods().Length);
			MethodInfo canEvict = eviction.GetMethod("CanEvict");
			AssertSignature(canEvict, typeof(bool), typeof(EvictionCandidate).MakeByRefType(), typeof(long));
			Assert.IsTrue(canEvict.GetParameters()[0].IsIn);
			AssertSignature(eviction.GetMethod("OrderCandidates"), typeof(void), typeof(List<EvictionCandidate>));

			Type scheduling = typeof(ISchedulingPolicy);
			Assert.AreEqual(1, scheduling.GetMethods().Length);
			MethodInfo score = scheduling.GetMethod("Score");
			AssertSignature(score, typeof(float), typeof(StreamingOpInfo).MakeByRefType());
			Assert.IsTrue(score.GetParameters()[0].IsIn);

			Type stats = typeof(IStreamingStats);
			Assert.AreEqual(2, stats.GetProperties().Length);
			Assert.AreSame(typeof(StreamingCounters), stats.GetProperty("Counters").PropertyType);
			Assert.AreSame(typeof(StreamingGauges), stats.GetProperty("Gauges").PropertyType);

			Type integrity = typeof(IStreamingIntegrityChecker);
			Assert.AreEqual(2, integrity.GetMethods().Length);
			AssertSignature(integrity.GetMethod("Check"), typeof(IntegrityReport));
			AssertSignature(integrity.GetMethod("AssertBalanced"), typeof(void));

			Type events = typeof(IStreamingEvents);
			Assert.AreEqual(10, events.GetEvents().Length, "IStreamingEvents declares exactly ten events.");
			foreach (string cellEvent in new[] { "CellQueued", "CellLoading", "CellResident", "CellUnloaded", "CellPromoted", "CellDemoted" })
			{
				Assert.AreSame(typeof(Action<StreamingCellId>), events.GetEvent(cellEvent).EventHandlerType, $"{cellEvent} payload mismatch.");
			}

			Assert.AreSame(typeof(Action<long>), events.GetEvent("EvictionStarted").EventHandlerType);
			Assert.AreSame(typeof(Action<int>), events.GetEvent("EvictionCompleted").EventHandlerType);
			Assert.AreSame(typeof(Action<string>), events.GetEvent("BudgetTripped").EventHandlerType);
			Assert.AreSame(typeof(Action<StreamingCellId, string>), events.GetEvent("LoadFailed").EventHandlerType);
		}

		// Interface reflection folds property/event accessors (get_/add_/remove_)
		// into GetMethods()/GetMembers(); declared surface counts exclude them.
		private static int DeclaredMembers(Type contract)
		{
			return contract.GetMethods().Count(method => !method.IsSpecialName)
				+ contract.GetProperties().Length
				+ contract.GetEvents().Length;
		}

		private static void AssertInSignature(MethodInfo method, Type returnType, Type parameterType)
		{
			AssertSignature(method, returnType, parameterType.MakeByRefType());
			Assert.IsTrue(method.GetParameters()[0].IsIn, $"{method.Name} must take an 'in' parameter.");
			Assert.IsFalse(method.GetParameters()[0].IsOut);
		}

		private static void AssertSignature(MethodInfo method, Type returnType, params Type[] parameterTypes)
		{
			Assert.IsNotNull(method, "Method must exist.");
			Assert.AreSame(returnType, method.ReturnType, $"{method.Name} return type mismatch.");
			Type[] actual = method.GetParameters().Select(parameter => parameter.ParameterType).ToArray();
			CollectionAssert.AreEqual(parameterTypes, actual, $"{method.Name} parameter mismatch.");
		}
	}
}
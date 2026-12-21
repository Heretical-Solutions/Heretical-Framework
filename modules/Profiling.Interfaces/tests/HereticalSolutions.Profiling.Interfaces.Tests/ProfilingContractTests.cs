using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;
using HereticalSolutions.Profiling.Memory;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.Interfaces.Tests
{
	/// <summary>
	/// Pure-contract tests for the profiling contracts package. The package
	/// carries no implementation, so the surface is pinned by reflection and by
	/// the behavior of the derived value-type statistics.
	/// </summary>
	[TestFixture]
	public class ProfilingContractTests
	{
		private static readonly Type[] ExpectedInterfaces =
		{
			typeof(IFrameHistory),
			typeof(IMemoryProfiler),
			typeof(IProfilerBackend),
			typeof(IProfilerSession),
			typeof(IProfilingMarker),
			typeof(IProfilingScope),
		};

		private static readonly Type[] ExpectedStructs =
		{
			typeof(FrameSnapshot),
			typeof(MarkerSnapshot),
			typeof(MemorySnapshot),
			typeof(MemorySnapshotDiff),
			typeof(MemoryStats),
			typeof(ProfilingScope),
			typeof(TypeStatistic),
		};

		private static readonly Type[] ExpectedClasses =
		{
			typeof(ProfilingSnapshot),
			typeof(ProfilingException),
			typeof(ProfilingBackendException),
			typeof(ProfilingSessionException),
			typeof(DeepProfileAttribute),
			typeof(DeepProfileExcludeAttribute),
		};

		[Test]
		public void ContractSurface_ExposesExactlyTheNineteenPublicTypesInNormalizedNamespaces()
		{
			Type[] exported = typeof(IProfilerSession).Assembly.GetExportedTypes();

			Assert.AreEqual(19, exported.Length, "The contracts package must expose exactly nineteen public types.");

			Type[] root = exported.Where(type => type.Namespace == "HereticalSolutions.Profiling").ToArray();
			Type[] deepProfiling = exported.Where(type => type.Namespace == "HereticalSolutions.Profiling.DeepProfiling").ToArray();
			Type[] memory = exported.Where(type => type.Namespace == "HereticalSolutions.Profiling.Memory").ToArray();

			Assert.AreEqual(12, root.Length, "The root namespace must hold exactly twelve public types.");
			Assert.AreEqual(2, deepProfiling.Length, "The deep-profiling namespace must hold exactly two public types.");
			Assert.AreEqual(5, memory.Length, "The memory namespace must hold exactly five public types.");
			Assert.AreEqual(
				19,
				root.Length + deepProfiling.Length + memory.Length,
				"Every public type must live in one of the three normalized namespaces.");

			foreach (Type expected in ExpectedInterfaces)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsInterface, $"{expected.Name} must be an interface.");
				Assert.IsFalse(actual.IsGenericType, $"{expected.Name} must not be generic.");
			}

			foreach (Type expected in ExpectedStructs)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsTrue(actual.IsValueType, $"{expected.Name} must be a value type.");
			}

			foreach (Type expected in ExpectedClasses)
			{
				Type actual = exported.Single(type => type.FullName == expected.FullName);
				Assert.IsFalse(actual.IsValueType, $"{expected.Name} must be a reference type.");
				Assert.IsFalse(actual.IsInterface, $"{expected.Name} must not be an interface.");
			}

			Assert.IsTrue(typeof(ProfilingSnapshot).IsSealed, "ProfilingSnapshot must be sealed.");
			Assert.IsTrue(typeof(DeepProfileAttribute).IsSealed, "DeepProfileAttribute must be sealed.");
			Assert.IsTrue(typeof(DeepProfileExcludeAttribute).IsSealed, "DeepProfileExcludeAttribute must be sealed.");
			Assert.IsFalse(typeof(ProfilingException).IsSealed, "ProfilingException must remain extendable.");
		}

		[Test]
		public void SessionContract_PreservesSurfaceAndInheritance()
		{
			Type session = typeof(IProfilerSession);

			Assert.IsTrue(
				typeof(IDisposable).IsAssignableFrom(session),
				"IProfilerSession must derive from IDisposable.");

			Assert.AreEqual(5, session.GetProperties().Length, "IProfilerSession must declare exactly five properties.");
			Assert.AreEqual(7, DeclaredMethods(session).Length, "IProfilerSession must declare exactly seven methods.");

			Assert.AreSame(typeof(bool), session.GetProperty("IsEnabled").PropertyType);
			Assert.IsNotNull(session.GetProperty("IsEnabled").GetSetMethod(), "IsEnabled must be settable.");
			Assert.AreSame(typeof(bool), session.GetProperty("IsFrameActive").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyDictionary<string, IProfilingMarker>),
				session.GetProperty("Markers").PropertyType);
			Assert.AreSame(typeof(IFrameHistory), session.GetProperty("FrameHistory").PropertyType);
			Assert.AreSame(typeof(IReadOnlyList<IProfilerBackend>), session.GetProperty("Backends").PropertyType);
			AssertReadOnly(session.GetProperty("IsFrameActive"));
			AssertReadOnly(session.GetProperty("Markers"));
			AssertReadOnly(session.GetProperty("FrameHistory"));
			AssertReadOnly(session.GetProperty("Backends"));

			AssertSignature(
				session.GetMethod("GetOrCreateMarker"),
				typeof(IProfilingMarker),
				typeof(string),
				typeof(string));
			ParameterInfo category = session.GetMethod("GetOrCreateMarker").GetParameters()[1];
			Assert.IsTrue(category.IsOptional, "The marker category parameter must be optional.");
			Assert.AreEqual("", category.RawDefaultValue, "The marker category default must be the empty string.");

			AssertSignature(session.GetMethod("AddBackend"), typeof(void), typeof(IProfilerBackend));
			AssertSignature(session.GetMethod("RemoveBackend"), typeof(bool), typeof(IProfilerBackend));
			AssertSignature(session.GetMethod("BeginFrame"), typeof(void));
			AssertSignature(session.GetMethod("EndFrame"), typeof(void));
			AssertSignature(session.GetMethod("Snapshot"), typeof(ProfilingSnapshot));
			AssertSignature(session.GetMethod("Reset"), typeof(void));
		}

		[Test]
		public void MarkerContract_PreservesSurfaceAndInheritance()
		{
			Type marker = typeof(IProfilingMarker);

			Assert.IsTrue(
				typeof(IDisposable).IsAssignableFrom(marker),
				"IProfilingMarker must derive from IDisposable.");

			Assert.AreEqual(11, marker.GetProperties().Length, "IProfilingMarker must declare exactly eleven properties.");
			Assert.AreEqual(4, DeclaredMethods(marker).Length, "IProfilingMarker must declare exactly four methods (Begin, BeginLightweight, BeginUnboxed, BeginLightweightUnboxed).");

			Assert.AreSame(typeof(string), marker.GetProperty("Name").PropertyType);
			Assert.AreSame(typeof(string), marker.GetProperty("Category").PropertyType);
			Assert.AreSame(typeof(double), marker.GetProperty("TotalElapsedMs").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("TotalCalls").PropertyType);
			Assert.AreSame(typeof(double), marker.GetProperty("CurrentFrameElapsedMs").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("CurrentFrameCalls").PropertyType);
			Assert.AreSame(typeof(double), marker.GetProperty("LastFrameElapsedMs").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("LastFrameCalls").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("TotalAllocatedBytes").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("CurrentFrameAllocatedBytes").PropertyType);
			Assert.AreSame(typeof(long), marker.GetProperty("LastFrameAllocatedBytes").PropertyType);

			foreach (PropertyInfo property in marker.GetProperties())
			{
				AssertReadOnly(property);
			}

			AssertSignature(marker.GetMethod("Begin"), typeof(IProfilingScope));
			AssertSignature(marker.GetMethod("BeginLightweight"), typeof(IProfilingScope));

			// Owner-approved batch-6 remediation (2026-12-17): the concrete
			// unboxed overloads that defeat the interface-return boxing. They
			// return the ProfilingScope struct by value (not IProfilingScope).
			AssertSignature(marker.GetMethod("BeginUnboxed"), typeof(ProfilingScope));
			AssertSignature(marker.GetMethod("BeginLightweightUnboxed"), typeof(ProfilingScope));
		}

		[Test]
		public void ProfilingScopeContract_IsPublicUnboxedStruct()
		{
			// The scope struct moved to the contract assembly so the unboxed
			// overloads can return it by value without boxing.
			Type scope = typeof(ProfilingScope);
			Assert.IsTrue(scope.IsValueType, "ProfilingScope must be a struct (value type).");
			Assert.IsTrue(scope.IsPublic, "ProfilingScope must be public so consumers can hold it unboxed.");
			Assert.IsTrue(
				typeof(IProfilingScope).IsAssignableFrom(scope),
				"ProfilingScope must implement IProfilingScope.");
			Assert.IsTrue(
				typeof(IDisposable).IsAssignableFrom(scope),
				"ProfilingScope must be disposable (the using pattern ends the scope).");

			// Dispose is the only public instance method; construction is internal
			// (consumers obtain scopes from the marker's unboxed overloads).
			MethodInfo[] publicInstanceMethods = scope
				.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
				.Where(method => !method.IsSpecialName)
				.ToArray();
			Assert.AreEqual(1, publicInstanceMethods.Length, "ProfilingScope must declare exactly one public instance method (Dispose).");
			Assert.IsNotNull(scope.GetMethod("Dispose"), "ProfilingScope must declare Dispose.");
		}

		[Test]
		public void ScopeAndHistoryContracts_PreserveShapes()
		{
			Type scope = typeof(IProfilingScope);
			Assert.IsTrue(
				typeof(IDisposable).IsAssignableFrom(scope),
				"IProfilingScope must derive from IDisposable.");
			Assert.AreEqual(0, DeclaredMethods(scope).Length, "IProfilingScope must declare no methods of its own.");
			Assert.AreEqual(0, scope.GetProperties().Length, "IProfilingScope must declare no properties of its own.");

			Type history = typeof(IFrameHistory);
			Assert.AreEqual(3, history.GetProperties().Length, "IFrameHistory must declare exactly three properties.");
			Assert.AreEqual(2, DeclaredMethods(history).Length, "IFrameHistory must declare exactly two methods.");

			Assert.AreSame(typeof(int), history.GetProperty("Capacity").PropertyType);
			Assert.AreSame(typeof(int), history.GetProperty("Count").PropertyType);
			Assert.AreSame(typeof(IEnumerable<FrameSnapshot>), history.GetProperty("Frames").PropertyType);
			AssertSignature(history.GetMethod("GetFrame"), typeof(FrameSnapshot), typeof(int));
			AssertSignature(history.GetMethod("Clear"), typeof(void));

			foreach (PropertyInfo property in history.GetProperties())
			{
				AssertReadOnly(property);
			}
		}

		[Test]
		public void BackendContract_PreservesEventSurface()
		{
			Type backend = typeof(IProfilerBackend);
			Assert.AreEqual(2, backend.GetProperties().Length, "IProfilerBackend must declare exactly two properties.");
			Assert.AreEqual(3, DeclaredMethods(backend).Length, "IProfilerBackend must declare exactly three methods.");

			Assert.AreSame(typeof(string), backend.GetProperty("BackendName").PropertyType);
			Assert.AreSame(typeof(bool), backend.GetProperty("IsAvailable").PropertyType);
			AssertReadOnly(backend.GetProperty("BackendName"));
			AssertReadOnly(backend.GetProperty("IsAvailable"));

			AssertSignature(backend.GetMethod("OnMarkerBegin"), typeof(void), typeof(IProfilingMarker));
			AssertSignature(
				backend.GetMethod("OnMarkerEnd"),
				typeof(void),
				typeof(IProfilingMarker),
				typeof(double),
				typeof(long));
			AssertSignature(backend.GetMethod("OnFrameEnd"), typeof(void), typeof(IProfilerSession));
		}

		[Test]
		public void MemoryProfilerContract_PreservesSurface()
		{
			Type profiler = typeof(IMemoryProfiler);
			Assert.AreEqual(2, profiler.GetProperties().Length, "IMemoryProfiler must declare exactly two properties.");
			Assert.AreEqual(3, DeclaredMethods(profiler).Length, "IMemoryProfiler must declare exactly three methods.");

			Assert.AreSame(typeof(MemoryStats), profiler.GetProperty("CurrentStats").PropertyType);
			Assert.AreSame(
				typeof(IReadOnlyList<MemorySnapshot>),
				profiler.GetProperty("Snapshots").PropertyType);
			AssertReadOnly(profiler.GetProperty("CurrentStats"));
			AssertReadOnly(profiler.GetProperty("Snapshots"));

			AssertSignature(profiler.GetMethod("CaptureSnapshot"), typeof(MemorySnapshot), typeof(string));
			ParameterInfo name = profiler.GetMethod("CaptureSnapshot").GetParameters()[0];
			Assert.IsTrue(name.IsOptional, "The snapshot name parameter must be optional.");
			Assert.IsNull(name.RawDefaultValue, "The snapshot name default must be null.");

			AssertSignature(
				profiler.GetMethod("CompareSnapshots"),
				typeof(MemorySnapshotDiff),
				typeof(MemorySnapshot),
				typeof(MemorySnapshot));
			AssertSignature(profiler.GetMethod("GetTypeStatistics"), typeof(IReadOnlyList<TypeStatistic>));
		}

		[Test]
		public void SnapshotAndStatsTypes_PreserveShapeAndDerivedValues()
		{
			AssertField(typeof(FrameSnapshot), "FrameNumber", typeof(int));
			AssertField(typeof(FrameSnapshot), "FrameTimeMs", typeof(double));
			AssertField(typeof(FrameSnapshot), "Markers", typeof(IReadOnlyList<MarkerSnapshot>));
			Assert.AreEqual(3, typeof(FrameSnapshot).GetFields().Length);

			Assert.AreEqual(11, typeof(MarkerSnapshot).GetFields().Length);
			AssertField(typeof(MarkerSnapshot), "Name", typeof(string));
			AssertField(typeof(MarkerSnapshot), "Category", typeof(string));
			AssertField(typeof(MarkerSnapshot), "TotalElapsedMs", typeof(double));
			AssertField(typeof(MarkerSnapshot), "TotalCalls", typeof(long));
			AssertField(typeof(MarkerSnapshot), "CurrentFrameElapsedMs", typeof(double));
			AssertField(typeof(MarkerSnapshot), "CurrentFrameCalls", typeof(long));
			AssertField(typeof(MarkerSnapshot), "LastFrameElapsedMs", typeof(double));
			AssertField(typeof(MarkerSnapshot), "LastFrameCalls", typeof(long));
			AssertField(typeof(MarkerSnapshot), "TotalAllocatedBytes", typeof(long));
			AssertField(typeof(MarkerSnapshot), "CurrentFrameAllocatedBytes", typeof(long));
			AssertField(typeof(MarkerSnapshot), "LastFrameAllocatedBytes", typeof(long));

			Assert.AreEqual(0.0, default(MarkerSnapshot).AverageMs);
			MarkerSnapshot marker = new MarkerSnapshot
			{
				TotalCalls = 4,
				TotalElapsedMs = 50.0,
			};
			Assert.AreEqual(12.5, marker.AverageMs);

			Assert.AreEqual(
				3,
				typeof(ProfilingSnapshot).GetProperties().Length,
				"ProfilingSnapshot must expose exactly three properties.");
			Assert.AreSame(
				typeof(IReadOnlyDictionary<string, MarkerSnapshot>),
				typeof(ProfilingSnapshot).GetProperty("Markers").PropertyType);
			Assert.AreSame(typeof(int), typeof(ProfilingSnapshot).GetProperty("FrameNumber").PropertyType);
			Assert.AreSame(
				typeof(double),
				typeof(ProfilingSnapshot).GetProperty("CurrentFrameTimeMs").PropertyType);

			Dictionary<string, MarkerSnapshot> markers = new Dictionary<string, MarkerSnapshot>();
			ProfilingSnapshot snapshot = new ProfilingSnapshot(markers, 7, 12.5);
			Assert.AreSame(markers, snapshot.Markers);
			Assert.AreEqual(7, snapshot.FrameNumber);
			Assert.AreEqual(12.5, snapshot.CurrentFrameTimeMs);

			Assert.AreEqual(5, typeof(MemorySnapshot).GetFields().Length);
			AssertField(typeof(MemorySnapshot), "Name", typeof(string));
			AssertField(typeof(MemorySnapshot), "Timestamp", typeof(DateTime));
			AssertField(typeof(MemorySnapshot), "TotalHeapBytes", typeof(long));
			AssertField(typeof(MemorySnapshot), "ObjectCount", typeof(int));
			AssertField(typeof(MemorySnapshot), "Stats", typeof(MemoryStats));

			Assert.AreEqual(4, typeof(MemorySnapshotDiff).GetFields().Length);
			AssertField(typeof(MemorySnapshotDiff), "HeapBytesDelta", typeof(long));
			AssertField(typeof(MemorySnapshotDiff), "ObjectCountDelta", typeof(int));
			AssertField(typeof(MemorySnapshotDiff), "MonoHeapBytesDelta", typeof(long));
			AssertField(typeof(MemorySnapshotDiff), "Elapsed", typeof(TimeSpan));

			Assert.AreEqual(6, typeof(MemoryStats).GetFields().Length);
			AssertField(typeof(MemoryStats), "TotalAllocatedBytes", typeof(long));
			AssertField(typeof(MemoryStats), "TotalReservedBytes", typeof(long));
			AssertField(typeof(MemoryStats), "MonoHeapBytes", typeof(long));
			AssertField(typeof(MemoryStats), "Gen0Collections", typeof(int));
			AssertField(typeof(MemoryStats), "Gen1Collections", typeof(int));
			AssertField(typeof(MemoryStats), "Gen2Collections", typeof(int));

			Assert.AreEqual(3, typeof(TypeStatistic).GetFields().Length);
			AssertField(typeof(TypeStatistic), "TypeName", typeof(string));
			AssertField(typeof(TypeStatistic), "Count", typeof(int));
			AssertField(typeof(TypeStatistic), "TotalSizeBytes", typeof(long));
			Assert.AreEqual(0L, default(TypeStatistic).AverageSizeBytes);
			TypeStatistic statistic = new TypeStatistic
			{
				Count = 3,
				TotalSizeBytes = 300,
			};
			Assert.AreEqual(100L, statistic.AverageSizeBytes);
		}

		[Test]
		public void Exceptions_PreserveHierarchyAndConstructors()
		{
			Assert.AreSame(typeof(Exception), typeof(ProfilingException).BaseType);
			Assert.AreSame(typeof(ProfilingException), typeof(ProfilingBackendException).BaseType);
			Assert.AreSame(typeof(ProfilingException), typeof(ProfilingSessionException).BaseType);

			ProfilingException baseException = new ProfilingException("message");
			Assert.AreEqual("message", baseException.Message);
			Assert.IsNull(baseException.InnerException);

			Exception inner = new InvalidOperationException("inner");
			ProfilingException wrapped = new ProfilingException("message", inner);
			Assert.AreEqual("message", wrapped.Message);
			Assert.AreSame(inner, wrapped.InnerException);

			ProfilingBackendException backendException = new ProfilingBackendException("backend failed");
			Assert.AreEqual("backend failed", backendException.Message);

			ProfilingBackendException wrappedBackend = new ProfilingBackendException("backend failed", inner);
			Assert.AreSame(inner, wrappedBackend.InnerException);

			ProfilingSessionException sessionException = new ProfilingSessionException("session ended");
			Assert.AreEqual("session ended", sessionException.Message);
			Assert.AreEqual(
				1,
				typeof(ProfilingSessionException).GetConstructors().Length,
				"ProfilingSessionException must declare exactly one constructor.");
		}

		[Test]
		public void DeepProfilingAttributes_PreserveUsageShapeAndDefaults()
		{
			Assert.AreSame(typeof(Attribute), typeof(DeepProfileAttribute).BaseType);
			Assert.AreSame(typeof(Attribute), typeof(DeepProfileExcludeAttribute).BaseType);

			AttributeUsageAttribute includeUsage =
				typeof(DeepProfileAttribute).GetCustomAttribute<AttributeUsageAttribute>();
			Assert.IsNotNull(includeUsage, "DeepProfileAttribute must declare an AttributeUsage.");
			Assert.AreEqual(
				AttributeTargets.Class | AttributeTargets.Method,
				includeUsage.ValidOn);
			Assert.IsFalse(includeUsage.AllowMultiple);
			Assert.IsFalse(includeUsage.Inherited);

			DeepProfileAttribute attribute = new DeepProfileAttribute();
			Assert.AreEqual("", attribute.Category, "The deep-profile category must default to the empty string.");
			attribute.Category = "Physics";
			Assert.AreEqual("Physics", attribute.Category);

			AttributeUsageAttribute excludeUsage =
				typeof(DeepProfileExcludeAttribute).GetCustomAttribute<AttributeUsageAttribute>();
			Assert.IsNotNull(excludeUsage, "DeepProfileExcludeAttribute must declare an AttributeUsage.");
			Assert.AreEqual(AttributeTargets.Method, excludeUsage.ValidOn);
			Assert.IsFalse(excludeUsage.AllowMultiple);
			Assert.IsFalse(excludeUsage.Inherited);
			Assert.AreEqual(
				0,
				typeof(DeepProfileExcludeAttribute)
					.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length,
				"DeepProfileExcludeAttribute must declare no properties of its own.");
		}

		private static MethodInfo[] DeclaredMethods(Type contract)
		{
			return contract
				.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
				.Where(method => !method.IsSpecialName)
				.ToArray();
		}

		private static void AssertField(Type type, string name, Type fieldType)
		{
			FieldInfo field = type.GetField(name);
			Assert.IsNotNull(field, $"{type.Name}.{name} must exist.");
			Assert.AreSame(fieldType, field.FieldType, $"{type.Name}.{name} type mismatch.");
		}

		private static void AssertReadOnly(PropertyInfo property)
		{
			Assert.IsNull(property.GetSetMethod(), $"{property.Name} must be read-only.");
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
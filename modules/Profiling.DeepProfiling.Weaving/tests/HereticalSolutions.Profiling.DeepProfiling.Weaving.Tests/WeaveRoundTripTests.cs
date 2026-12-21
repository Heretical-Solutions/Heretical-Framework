using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Profiling;
using HereticalSolutions.Profiling.DeepProfiling;

using NUnit.Framework;

namespace HereticalSolutions.Profiling.DeepProfiling.Weaving.Tests
{
	/// <summary>
	/// The real round-trip harness: weaves a synthetic Cecil-built fixture image
	/// and executes the woven assembly, unwrapping-verify the Begin/Dispose
	/// balance per method across void/return/ref-return/multi-return/loop/
	/// nested-try-finally/exception/generic/wide/narrow shapes — the .NET 10
	/// counterpart of the source IL-weave harness (13/13 balanced ranges across
	/// normal and exception paths).
	/// </summary>
	[TestFixture]
	public class WeaveRoundTripTests
	{
		private const string MarkerPrefix = "WeaveFixture.Targets.";

		private static Type wovenType;
		private RecordingProfilerSession session;

		[OneTimeSetUp]
		public void OneTimeSetUp()
		{
			var (pe, _) = FixtureBuilder.BuildRoundTrip(
				FixtureBuilder.RoundTripAssemblyName, referenceRuntime: true);
			var diagnostics = new List<WeaverDiagnostic>();

			var result = new WeaverEngine(WeaveTestSupport.RoundTripConfig()).Weave(
				FixtureBuilder.RoundTripAssemblyName,
				new AssemblyImage(pe),
				WeaveTestSupport.ReferencePaths(),
				diagnostics);

			Assert.That(result.Changed, Is.True);
			Assert.That(result.WovenRanges, Is.EqualTo(14));
			Assert.That(
				diagnostics.Count(d => d.Severity != WeaverDiagnosticSeverity.Info),
				Is.EqualTo(0),
				"no skip diagnostics beyond verbose info: " + string.Join("; ", diagnostics.Select(d => d.Message)));
			wovenType = Assembly.Load(result.Image.PeData)
				.GetType(FixtureBuilder.RoundTripAssemblyName + "." + FixtureBuilder.TargetTypeName);
			Assert.That(wovenType, Is.Not.Null);
		}

		[SetUp]
		public void SetUp()
		{
			session = new RecordingProfilerSession { IsEnabled = true };
			DeepProfileWeaverRuntime.Initialize(session);
		}

		[TearDown]
		public void TearDown()
		{
			DeepProfileWeaverRuntime.Shutdown();
		}

		private RecordingMarker Marker(string method)
		{
			Assert.That(session.CreatedMarkers.ContainsKey(MarkerPrefix + method), Is.True);
			return session.CreatedMarkers[MarkerPrefix + method];
		}

		private void AssertBalanced(string method, int expectedScopes)
		{
			var marker = Marker(method);
			Assert.That(marker.BeginLightweightCount, Is.EqualTo(expectedScopes));
			Assert.That(marker.BeginCount, Is.EqualTo(0));
			Assert.That(marker.Scopes.Count, Is.EqualTo(expectedScopes));
			foreach (var scope in marker.Scopes)
				Assert.That(scope.DisposeCount, Is.EqualTo(1));
		}

		[Test]
		public void VoidSimple_WrapsWithABalancedScope()
		{
			wovenType.GetMethod("VoidSimple").Invoke(null, new object[] { 5 });
			AssertBalanced("VoidSimple", 1);
		}

		[Test]
		public void ReturnInt_PreservesTheValue()
		{
			var result = wovenType.GetMethod("ReturnInt").Invoke(null, new object[] { 5 });
			Assert.That(result, Is.EqualTo(11));
			AssertBalanced("ReturnInt", 1);
		}

		[Test]
		public void ReturnString_PreservesTheValue()
		{
			var result = wovenType.GetMethod("ReturnString").Invoke(null, null);
			Assert.That(result, Is.EqualTo("woven"));
			AssertBalanced("ReturnString", 1);
		}

		[Test]
		public void ReturnRef_WovenShapePreservesTheManagedPointer()
		{
			wovenType.GetField("RefField").SetValue(null, 7);
			var result = wovenType.GetMethod("ReturnRef").Invoke(null, null);
			Assert.That(result, Is.EqualTo(7));
			AssertBalanced("ReturnRef", 1);
		}

		[Test]
		public void MultiOut_PreservesTheOutParametersAndTheReturn()
		{
			var args = new object[2];
			var result = wovenType.GetMethod("MultiOut").Invoke(null, args);
			Assert.That(result, Is.EqualTo(true));
			Assert.That(args[0], Is.EqualTo(5));
			Assert.That(args[1], Is.EqualTo(6));
			AssertBalanced("MultiOut", 1);
		}

		[Test]
		public void LoopSum_PreservesTheLoopResult()
		{
			var result = wovenType.GetMethod("LoopSum").Invoke(null, new object[] { 10 });
			Assert.That(result, Is.EqualTo(45));
			AssertBalanced("LoopSum", 1);
		}

		[Test]
		public void NestedTryFinally_PreservesNestedHandlerSemantics()
		{
			var result = wovenType.GetMethod("NestedTryFinally").Invoke(null, null);
			Assert.That(result, Is.EqualTo(1111));
			AssertBalanced("NestedTryFinally", 1);
		}

		[Test]
		public void NestedTryFinallyThrow_RunsBothFinallyBlocksAndPropagates()
		{
			var exception = Assert.Catch<TargetInvocationException>(
				() => wovenType.GetMethod("NestedTryFinallyThrow").Invoke(null, null));
			Assert.That(exception.InnerException, Is.InstanceOf<DivideByZeroException>());
			Assert.That(wovenType.GetField("ThrowCounter").GetValue(null), Is.EqualTo(1011));
			AssertBalanced("NestedTryFinallyThrow", 1);
		}

		[Test]
		public void Throws_PropagatesWithABalancedScope()
		{
			var exception = Assert.Catch<TargetInvocationException>(
				() => wovenType.GetMethod("Throws").Invoke(null, null));
			Assert.That(exception.InnerException, Is.InstanceOf<DivideByZeroException>());
			AssertBalanced("Throws", 1);
		}

		[Test]
		public void Generic_IsWovenOnceAndExecutesForEveryInstantiation()
		{
			var generic = wovenType.GetMethod("Generic");
			Assert.That(generic.MakeGenericMethod(typeof(int)).Invoke(null, new object[] { 42 }), Is.EqualTo(42));
			Assert.That(generic.MakeGenericMethod(typeof(double)).Invoke(null, new object[] { 1.5 }), Is.EqualTo(1.5));
			AssertBalanced("Generic", 2);
		}

		[Test]
		public void WideSignature_PreservesTheComputation()
		{
			var result = wovenType.GetMethod("WideSignature").Invoke(
				null, new object[] { 10L, 20, 1.0, true });
			Assert.That(result, Is.EqualTo(32L));
			AssertBalanced("WideSignature", 1);
		}

		[Test]
		public void NarrowSignature_PreservesTheComputation()
		{
			var result = wovenType.GetMethod("NarrowSignature").Invoke(null, new object[] { (sbyte)40 });
			Assert.That(result, Is.EqualTo((sbyte)41));
			AssertBalanced("NarrowSignature", 1);
		}

		[Test]
		public void DeepProfileAttributed_WeavesLikeAnyEligibleMethod()
		{
			var result = wovenType.GetMethod("DeepProfileAttributed").Invoke(null, null);
			Assert.That(result, Is.EqualTo(7));
			AssertBalanced("DeepProfileAttributed", 1);
		}

		[Test]
		public void TouchRuntime_IsWovenForTheTypeReferenceButNeverInvoked()
		{
			// Woven (counted in WovenRanges) but the harness never calls it, so
			// its marker stays untouched.
			Assert.That(session.CreatedMarkers.ContainsKey(MarkerPrefix + "TouchRuntime"), Is.False);
		}

		[Test]
		public void HarnessCoversEveryShapeWithBalancedScopes()
		{
			// One fresh session, every harness invocation: 13 methods, 14 calls
			// (the generic method runs twice), every scope opened and disposed
			// exactly once — including the two exception paths.
			wovenType.GetMethod("VoidSimple").Invoke(null, new object[] { 5 });
			wovenType.GetMethod("ReturnInt").Invoke(null, new object[] { 5 });
			wovenType.GetMethod("ReturnString").Invoke(null, null);
			wovenType.GetField("RefField").SetValue(null, 7);
			wovenType.GetMethod("ReturnRef").Invoke(null, null);
			wovenType.GetMethod("MultiOut").Invoke(null, new object[2]);
			wovenType.GetMethod("LoopSum").Invoke(null, new object[] { 10 });
			wovenType.GetMethod("NestedTryFinally").Invoke(null, null);
			try { wovenType.GetMethod("NestedTryFinallyThrow").Invoke(null, null); }
			catch (TargetInvocationException) { }
			try { wovenType.GetMethod("Throws").Invoke(null, null); }
			catch (TargetInvocationException) { }
			var generic = wovenType.GetMethod("Generic");
			generic.MakeGenericMethod(typeof(int)).Invoke(null, new object[] { 42 });
			generic.MakeGenericMethod(typeof(double)).Invoke(null, new object[] { 1.5 });
			wovenType.GetMethod("WideSignature").Invoke(null, new object[] { 10L, 20, 1.0, true });
			wovenType.GetMethod("NarrowSignature").Invoke(null, new object[] { (sbyte)40 });
			wovenType.GetMethod("DeepProfileAttributed").Invoke(null, null);

			Assert.That(session.CreatedMarkers.Count, Is.EqualTo(13));
			Assert.That(
				session.CreatedMarkers.Values.Sum(m => m.BeginLightweightCount),
				Is.EqualTo(14));
			Assert.That(
				session.CreatedMarkers.Values.SelectMany(m => m.Scopes).Sum(s => s.DisposeCount),
				Is.EqualTo(14));
			Assert.That(session.CreatedMarkers.ContainsKey(MarkerPrefix + "TouchRuntime"), Is.False);
		}
	}
}
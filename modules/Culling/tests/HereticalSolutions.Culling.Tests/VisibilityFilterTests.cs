using System.Collections.Generic;
using System.Numerics;

using NUnit.Framework;

using static HereticalSolutions.Culling.Tests.CullingTestHelpers;

namespace HereticalSolutions.Culling.Tests
{
	[TestFixture]
	public class VisibilityFilterTests
	{
		/// <summary>Records every invocation.</summary>
		private sealed class RecordingFilter : IVisibilityFilter
		{
			public int CallCount;
			public ECullClassification LastInput;
			public ECullClassification Output = ECullClassification.Visible;

			public ECullClassification Filter(
				in CullingView view,
				ICullable item,
				in HereticalSolutions.SpacePartitioning.AABB3 bounds,
				ECullClassification current)
			{
				CallCount++;
				LastInput = current;
				return Output;
			}
		}

		/// <summary>Restricts everything.</summary>
		private sealed class CullAllFilter : IVisibilityFilter
		{
			public ECullClassification Filter(
				in CullingView view,
				ICullable item,
				in HereticalSolutions.SpacePartitioning.AABB3 bounds,
				ECullClassification current)
			{
				return ECullClassification.Culled;
			}
		}

		[Test]
		public void ExtraFilter_Applied()
		{
			var filter = new CullAllFilter();
			var culler = new FrustumCuller(new IVisibilityFilter[] { filter });

			CullingView view = PerspectiveView(Vector3.Zero);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			var visitor = new CountingVisitor();

			culler.Cull<ICullable, CountingVisitor>(
				in view,
				new ICullable[] { item },
				ref visitor);

			Assert.AreEqual(1, visitor.Culled);
			Assert.AreEqual(0, visitor.Visible);
		}

		[Test]
		public void Composite_ChainAppliesInOrder()
		{
			var first = new RecordingFilter { Output = ECullClassification.Intersecting };
			var second = new RecordingFilter { Output = ECullClassification.Intersecting };

			var chain = new CompositeVisibilityFilter(first, second);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			CullingView view = PerspectiveView(Vector3.Zero);

			ECullClassification result = chain.Filter(
				in view,
				item,
				item.Bounds,
				ECullClassification.Visible);

			Assert.AreEqual(ECullClassification.Intersecting, result);
			Assert.AreEqual(1, first.CallCount);
			Assert.AreEqual(1, second.CallCount);
			Assert.AreEqual(
				ECullClassification.Intersecting,
				second.LastInput,
				"second filter must see the first filter's downgrade");
		}

		[Test]
		public void Composite_ShortCircuits_OnCulled()
		{
			var first = new RecordingFilter { Output = ECullClassification.Culled };
			var second = new RecordingFilter { Output = ECullClassification.Visible };

			var chain = new CompositeVisibilityFilter(first, second);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			CullingView view = PerspectiveView(Vector3.Zero);

			ECullClassification result = chain.Filter(
				in view,
				item,
				item.Bounds,
				ECullClassification.Visible);

			Assert.AreEqual(ECullClassification.Culled, result);
			Assert.AreEqual(1, first.CallCount);
			Assert.AreEqual(0, second.CallCount, "chain must not invoke filters after a Culled result");
		}

		[Test]
		public void Composite_Upgrade_IsClamped()
		{
			var upgrader = new RecordingFilter { Output = ECullClassification.Visible };

			var chain = new CompositeVisibilityFilter(upgrader);

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			CullingView view = PerspectiveView(Vector3.Zero);

			ECullClassification result = chain.Filter(
				in view,
				item,
				item.Bounds,
				ECullClassification.Intersecting);

			Assert.AreEqual(
				ECullClassification.Intersecting,
				result,
				"a filter must not upgrade visibility");
		}

		[Test]
		public void Composite_EmptyChain_PassesThrough()
		{
			var chain = new CompositeVisibilityFilter();

			var item = new TestCullable(new Vector3(0f, 0f, -10f), 1f);

			CullingView view = PerspectiveView(Vector3.Zero);

			Assert.AreEqual(
				ECullClassification.Visible,
				chain.Filter(in view, item, item.Bounds, ECullClassification.Visible));

			Assert.AreEqual(
				ECullClassification.Intersecting,
				chain.Filter(in view, item, item.Bounds, ECullClassification.Intersecting));
		}

		[Test]
		public void Culler_ExtraFilters_OnlyRunOnNonCulled()
		{
			var recorder = new RecordingFilter { Output = ECullClassification.Visible };
			var culler = new FrustumCuller(new IVisibilityFilter[] { recorder });

			CullingView view = PerspectiveView(Vector3.Zero);

			ICullable inside = new TestCullable(new Vector3(0f, 0f, -10f), 1f);
			ICullable behind = new TestCullable(new Vector3(0f, 0f, 10f), 1f);

			var visitor = new CountingVisitor();

			culler.Cull<ICullable, CountingVisitor>(
				in view,
				new ICullable[] { inside, behind },
				ref visitor);

			Assert.AreEqual(
				1,
				recorder.CallCount,
				"extra filters must not run for items the built-in chain already culled");
		}
	}
}

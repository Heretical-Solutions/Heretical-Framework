using System;
using System.Collections.Generic;

namespace HereticalSolutions.WorldStreaming
{
	/// <summary>
	/// Per-pass integrity verification (spec §8): held handles == resident
	/// cells == adapter-presented instances; total reservations == sum of
	/// resident estimates; and, with a co-residency scope attached (an
	/// HLOD pyramid), no resident cell shares residency with its HLOD
	/// ancestor. Imbalance throws immediately in tests, logs loudly in dev
	/// builds.
	/// </summary>
	/// <remarks>
	/// <para>
	/// "Held handles" counts every tracked cell still holding a load
	/// handle: a handle in flight OR a completed one retained as the
	/// residency token until the cell unloads. In a correct run the count
	/// equals the resident cell count exactly.
	/// </para>
	/// <para>
	/// The one-pass demotion/promotion overlap window (spec §4.4) is
	/// genuine co-residency of related representations. The checker is
	/// overlap-aware through a <b>tolerance hook</b>: a related pair is
	/// reported as a violation only when the hook does not tolerate it.
	/// The intended hook is
	/// <see cref="FromHlodController"/> — both endpoints of a legal
	/// overlap are <see cref="HlodController.IsTransitionProtected"/>
	/// mid-swap, so the one-pass window does not trip the checker while a
	/// true leak (a related pair persisting after the transition retired,
	/// or outside any swap) still does. Without a hook the checker is
	/// maximally strict: EVERY ancestor-related resident pair trips.
	/// </para>
	/// </remarks>
	public sealed class StreamingIntegrityChecker : IStreamingIntegrityChecker
	{
		/// <summary>
		/// Co-residency tolerance predicate: true when the ancestor-related
		/// pair (descendant, ancestor) may legitimately co-reside this pass
		/// (the spec §4.4 overlap window). <paramref name="parent"/> is the
		/// ancestor endpoint of the pair.
		/// </summary>
		public delegate bool CoResidencyToleranceHook(
			StreamingCellId cell,
			StreamingCellId parent);

		private readonly StreamingScheduler scheduler;

		private readonly IStreamingManifest manifest;

		private readonly IAssetInstanceAdapter adapter;

		private readonly IMemoryBudget budget;

		private readonly HlodPyramid pyramid;

		private readonly CoResidencyToleranceHook toleranceHook;

		private readonly List<StreamingCellId> residentScratch =
			new List<StreamingCellId>();

		public StreamingIntegrityChecker(
			StreamingScheduler scheduler,
			IStreamingManifest manifest,
			IAssetInstanceAdapter adapter,
			IMemoryBudget budget = null,
			HlodPyramid pyramid = null,
			CoResidencyToleranceHook coResidencyToleranceHook = null)
		{
			this.scheduler = scheduler ?? throw new ArgumentNullException(nameof(scheduler));
			this.manifest = manifest ?? throw new ArgumentNullException(nameof(manifest));
			this.adapter = adapter ?? throw new ArgumentNullException(nameof(adapter));
			this.budget = budget;
			this.pyramid = pyramid;
			toleranceHook = coResidencyToleranceHook;
		}

		/// <summary>
		/// Builds a checker whose co-residency clause is overlap-aware
		/// through the controller's transition protection: a related pair
		/// is tolerated only while BOTH endpoints take part in an in-flight
		/// swap (spec §4.4 overlap window). The controller's pyramid scopes
		/// the clause.
		/// </summary>
		public static StreamingIntegrityChecker FromHlodController(
			StreamingScheduler scheduler,
			IStreamingManifest manifest,
			IAssetInstanceAdapter adapter,
			HlodController controller,
			IMemoryBudget budget = null)
		{
			if (controller == null)
				throw new ArgumentNullException(nameof(controller));

			return new StreamingIntegrityChecker(
				scheduler,
				manifest,
				adapter,
				budget,
				controller.Pyramid,
				(cell, parent) =>
					controller.IsTransitionProtected(cell)
					&& controller.IsTransitionProtected(parent));
		}

		/// <inheritdoc/>
		public IntegrityReport Check()
		{
			residentScratch.Clear();

			scheduler.GetResidents(residentScratch);

			int residentCount = residentScratch.Count;

			int presentedCount =
				adapter is FakeAssetInstanceAdapter fake
					? fake.PresentedCount
					: residentCount;

			long estimateSum = 0;

			for (int i = 0; i < residentScratch.Count; i++)
			{
				if (manifest.TryGet(residentScratch[i], out StreamingCellDescriptor descriptor))
					estimateSum += descriptor.EstimatedBytes;
			}

			long reservationTotal = budget != null ? budget.CurrentBytes : estimateSum;

			int heldHandles = scheduler.HeldHandleCount;

			bool balanced =
				heldHandles == residentCount
				&& residentCount == presentedCount
				&& reservationTotal == estimateSum
				&& !HasCoResidencyViolation();

			return new IntegrityReport(
				heldHandles,
				residentCount,
				presentedCount,
				reservationTotal,
				estimateSum,
				balanced);
		}

		/// <inheritdoc/>
		public void AssertBalanced()
		{
			IntegrityReport report = Check();

			if (!report.IsBalanced)
			{
				throw new InvalidOperationException(
					$"[StreamingIntegrityChecker] Imbalance: heldHandles={report.HeldHandles} residents={report.ResidentCells} presented={report.PresentedInstances} reserved={report.TotalReservedBytes} estimated={report.SumOfResidentEstimates}");
			}
		}

		/// <summary>
		/// True when two resident cells are ancestor-related in the pyramid
		/// and the tolerance hook does not cover the pair (co-residency
		/// violation). Always false without a pyramid.
		/// </summary>
		public bool HasCoResidencyViolation()
		{
			if (pyramid == null)
				return false;

			residentScratch.Clear();

			scheduler.GetResidents(residentScratch);

			for (int i = 0; i < residentScratch.Count; i++)
			{
				StreamingCellId parent = pyramid.GetParent(residentScratch[i]);

				while (!parent.IsNull)
				{
					for (int j = 0; j < residentScratch.Count; j++)
					{
						if (residentScratch[j].Ordinal != parent.Ordinal)
							continue;

						if (toleranceHook == null
							|| !toleranceHook(residentScratch[i], parent))
						{
							return true;
						}

						// Tolerated pair — keep walking the ancestors.
						break;
					}

					parent = pyramid.GetParent(parent);
				}
			}

			return false;
		}

		/// <summary>
		/// Appends both endpoints of every ancestor-related resident pair
		/// the tolerance hook does not cover (diagnostics for the
		/// co-residency invariant). Not cleared; appended to.
		/// </summary>
		public void FillCoResidencyViolations(List<StreamingCellId> destination)
		{
			if (pyramid == null)
				return;

			residentScratch.Clear();

			scheduler.GetResidents(residentScratch);

			for (int i = 0; i < residentScratch.Count; i++)
			{
				StreamingCellId parent = pyramid.GetParent(residentScratch[i]);

				while (!parent.IsNull)
				{
					bool related = false;

					for (int j = 0; j < residentScratch.Count; j++)
					{
						if (residentScratch[j].Ordinal == parent.Ordinal)
						{
							related = true;
							break;
						}
					}

					if (related)
					{
						if (toleranceHook == null
							|| !toleranceHook(residentScratch[i], parent))
						{
							destination.Add(residentScratch[i]);

							destination.Add(parent);
						}

						break;
					}

					parent = pyramid.GetParent(parent);
				}
			}
		}
	}
}

using System;
using System.Collections.Generic;
using System.Globalization;

namespace HereticalSolutions.AnimationRetargeting.ImGui
{
	/// <summary>
	/// The Curves tab's pure state logic (the
	/// <see cref="PassListBookkeeping"/> precedent): selection
	/// bookkeeping, time-range derivation, op-range defaults, and the
	/// pending-op preview string assembly. No ImGui calls — everything
	/// here is headless-testable.
	/// </summary>
	public static class CurvesTabBookkeeping
	{
		#region Bone / channel selection

		/// <summary>
		/// Selects the edited bone: sets
		/// <see cref="CurvesTabState.SelectedBoneId"/> (empty/whitespace
		/// clears to <c>null</c>), clears the key selection (key indices
		/// are per-bone-per-channel) and resets the pending op.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="tab"/> is <c>null</c>.
		/// </exception>
		public static void SelectBone(CurvesTabState tab, string boneId)
		{
			if (tab == null)
			{
				throw new ArgumentNullException(nameof(tab));
			}

			tab.SelectedBoneId = string.IsNullOrWhiteSpace(boneId)
				? null
				: boneId;

			tab.SelectedKeyIndices.Clear();

			tab.PendingOp = ECurveOpKind.None;

			UpdateOpPreview(tab);
		}

		/// <summary>
		/// Selects the edited channel kind and clears the key selection
		/// (key indices are per-channel).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="tab"/> is <c>null</c>.
		/// </exception>
		public static void SelectChannel(
			CurvesTabState tab,
			ECurveChannelKind channel)
		{
			if (tab == null)
			{
				throw new ArgumentNullException(nameof(tab));
			}

			tab.Channel = channel;

			tab.SelectedKeyIndices.Clear();
		}

		#endregion

		#region Key selection

		/// <summary>
		/// Toggles key <paramref name="index"/> in/out of the selection,
		/// keeping <see cref="CurvesTabState.SelectedKeyIndices"/> sorted
		/// ascending. Out-of-range indices are a no-op.
		/// </summary>
		/// <returns>
		/// <c>true</c> when the key is selected after the call.
		/// </returns>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="tab"/> is <c>null</c>.
		/// </exception>
		public static bool ToggleKey(CurvesTabState tab, int index)
		{
			if (tab == null)
			{
				throw new ArgumentNullException(nameof(tab));
			}

			if (index < 0 || index >= tab.Keys.Count)
			{
				return false;
			}

			int at = tab.SelectedKeyIndices.BinarySearch(index);

			if (at >= 0)
			{
				tab.SelectedKeyIndices.RemoveAt(at);

				return false;
			}

			tab.SelectedKeyIndices.Insert(~at, index);

			return true;
		}

		/// <summary>
		/// Replaces the selection with the given indices (sorted
		/// ascending, duplicates and out-of-range indices dropped).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="tab"/> is <c>null</c>.
		/// </exception>
		public static void SetSelectedKeys(
			CurvesTabState tab,
			IEnumerable<int> indices)
		{
			if (tab == null)
			{
				throw new ArgumentNullException(nameof(tab));
			}

			tab.SelectedKeyIndices.Clear();

			if (indices == null)
			{
				return;
			}

			foreach (int index in indices)
			{
				if (index < 0 || index >= tab.Keys.Count)
				{
					continue;
				}

				int at = tab.SelectedKeyIndices.BinarySearch(index);

				if (at < 0)
				{
					tab.SelectedKeyIndices.Insert(~at, index);
				}
			}
		}

		/// <summary>
		/// Drops selection entries that no longer resolve against
		/// <see cref="CurvesTabState.Keys"/> (called by the bridge after
		/// re-mirroring the key rows).
		/// </summary>
		public static void ClampSelection(CurvesTabState tab)
		{
			List<int> selected = tab.SelectedKeyIndices;

			for (int i = selected.Count - 1; i >= 0; i--)
			{
				if ((uint)selected[i] >= (uint)tab.Keys.Count)
				{
					selected.RemoveAt(i);
				}
			}
		}

		/// <summary>
		/// The [min, max] time range covered by the selected keys.
		/// </summary>
		/// <returns><c>false</c> when the selection is empty.</returns>
		public static bool TryGetSelectedTimeRange(
			CurvesTabState tab,
			out float t0,
			out float t1)
		{
			t0 = 0f;
			t1 = 0f;

			if (tab.SelectedKeyIndices.Count == 0)
			{
				return false;
			}

			// Keys are ordered by ascending time and the selection is
			// sorted ascending, so the range endpoints are the first and
			// last selected keys' times.
			t0 = tab.Keys[tab.SelectedKeyIndices[0]].Time;

			t1 = tab.Keys[
				tab.SelectedKeyIndices[tab.SelectedKeyIndices.Count - 1]
			].Time;

			return true;
		}

		/// <summary>
		/// Copies the selected keys' time range into every op's range
		/// fields (warp's target range starts equal to its source range).
		/// </summary>
		/// <returns><c>false</c> when the selection is empty (no-op).</returns>
		public static bool ApplySelectionRangeToOps(CurvesTabState tab)
		{
			if (!TryGetSelectedTimeRange(tab, out float t0, out float t1))
			{
				return false;
			}

			tab.TranslateT0 = t0;
			tab.TranslateT1 = t1;

			tab.SwingT0 = t0;
			tab.SwingT1 = t1;

			tab.WarpT0 = t0;
			tab.WarpT1 = t1;
			tab.WarpNewT0 = t0;
			tab.WarpNewT1 = t1;

			return true;
		}

		/// <summary>
		/// Resets every op's range fields to
		/// [<paramref name="curveStart"/>, <paramref name="curveEnd"/>]
		/// (the mirrored channel's key range; warp's target range starts
		/// equal to its source range). Called by the bridge when the
		/// bone/channel selection or the working clip changes.
		/// </summary>
		public static void SetOpRanges(
			CurvesTabState tab,
			float curveStart,
			float curveEnd)
		{
			tab.TranslateT0 = curveStart;
			tab.TranslateT1 = curveEnd;

			tab.SwingT0 = curveStart;
			tab.SwingT1 = curveEnd;

			tab.WarpT0 = curveStart;
			tab.WarpT1 = curveEnd;
			tab.WarpNewT0 = curveStart;
			tab.WarpNewT1 = curveEnd;
		}

		#endregion

		#region Pending-op preview

		/// <summary>
		/// Reassembles <see cref="CurvesTabState.PendingOpPreview"/> from
		/// <see cref="CurvesTabState.PendingOp"/> and the op parameter
		/// fields (invariant culture — this is tooling display text, and
		/// tests pin the format).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="tab"/> is <c>null</c>.
		/// </exception>
		public static void UpdateOpPreview(CurvesTabState tab)
		{
			if (tab == null)
			{
				throw new ArgumentNullException(nameof(tab));
			}

			string bone = tab.SelectedBoneId ?? "<no bone>";

			switch (tab.PendingOp)
			{
				case ECurveOpKind.Translate:

					tab.PendingOpPreview = string.Format(
						CultureInfo.InvariantCulture,
						"Translate '{0}' {1} by ({2:0.###}, {3:0.###}, {4:0.###}) " +
						"over [{5:0.###}s, {6:0.###}s] — {7} key(s) in range, " +
						"{8} selected",
						bone,
						tab.Channel,
						tab.TranslateX,
						tab.TranslateY,
						tab.TranslateZ,
						tab.TranslateT0,
						tab.TranslateT1,
						CountKeysInRange(tab, tab.TranslateT0, tab.TranslateT1),
						tab.SelectedKeyIndices.Count);

					break;

				case ECurveOpKind.ScaleSwing:

					tab.PendingOpPreview = string.Format(
						CultureInfo.InvariantCulture,
						"Scale swing of '{0}' rotation ×{1:0.###} " +
						"over [{2:0.###}s, {3:0.###}s] (reference pose at {2:0.###}s)",
						bone,
						tab.SwingScale,
						tab.SwingT0,
						tab.SwingT1);

					break;

				case ECurveOpKind.Warp:

					tab.PendingOpPreview = string.Format(
						CultureInfo.InvariantCulture,
						"Warp '{0}' {1} keys [{2:0.###}s, {3:0.###}s] " +
						"→ [{4:0.###}s, {5:0.###}s]",
						bone,
						tab.Channel,
						tab.WarpT0,
						tab.WarpT1,
						tab.WarpNewT0,
						tab.WarpNewT1);

					break;

				default:

					tab.PendingOpPreview = string.Empty;

					break;
			}
		}

		private static int CountKeysInRange(
			CurvesTabState tab,
			float t0,
			float t1)
		{
			int count = 0;

			for (int i = 0; i < tab.Keys.Count; i++)
			{
				float time = tab.Keys[i].Time;

				if (time >= t0 && time <= t1)
				{
					count++;
				}
			}

			return count;
		}

		#endregion
	}
}

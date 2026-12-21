// Headless tests for the engine-free workbench content layer
// (HereticalSolutions.AnimationRetargeting.ImGui), re-hosted from the
// source's UNITY_EDITOR-guarded fixture into the product's net10.0 NUnit
// test project.
//
// Scope note (the VideoPlayer.ImGui precedent): ImGui.NET's entry
// points dereference the native current context and CANNOT be called
// without a live ImGui frame (a headless call is a native crash, not a
// catchable exception). Every piece of logic therefore lives in plain
// classes asserted here (tab state machine, state mutation helpers,
// pass-list bookkeeping, confidence colors, validation summary); the
// draw entry points are covered only up to their argument guards, and
// the button→intent wiring is exercised in-editor (GUI smoke).

using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Mapping;

namespace HereticalSolutions.AnimationRetargeting.Tests.ImGui
{
	[TestFixture]
	public class AnimationRetargetingImGuiTests
	{
		#region Mock

		/// <summary>
		/// Records every intent call as "Name(args)" lines; the seam-level
		/// counterpart of the real bridge exercised by the UnityLayer
		/// tests.
		/// </summary>
		private sealed class RecordingCommands : IWorkbenchCommands
		{
			public readonly List<string> Intents = new List<string>();

			public void AddSkeleton() => Intents.Add("AddSkeleton");

			public void RemoveSkeleton(int skeletonIndex) =>
				Intents.Add($"RemoveSkeleton({skeletonIndex})");

			public void SetSkeletonEnabled(int skeletonIndex, bool enabled) =>
				Intents.Add($"SetSkeletonEnabled({skeletonIndex},{enabled})");

			public void SetSourceSkeleton(int skeletonIndex) =>
				Intents.Add($"SetSourceSkeleton({skeletonIndex})");

			public void SetTargetSkeleton(int skeletonIndex) =>
				Intents.Add($"SetTargetSkeleton({skeletonIndex})");

			public void RebuildSkeletonModel(int skeletonIndex) =>
				Intents.Add($"RebuildSkeletonModel({skeletonIndex})");

			public void SelectBone(
				int skeletonInstanceId,
				string boneId,
				EBonePickMode mode) =>
				Intents.Add(
					$"SelectBone({skeletonInstanceId},{boneId},{mode})");

			public void AddTrack() => Intents.Add("AddTrack");

			public void RemoveTrack(int trackIndex) =>
				Intents.Add($"RemoveTrack({trackIndex})");

			public void SetActiveTrack(int trackIndex) =>
				Intents.Add($"SetActiveTrack({trackIndex})");

			public void PickTrackClip(int trackIndex) =>
				Intents.Add($"PickTrackClip({trackIndex})");

			public void SetTrackTime(int trackIndex, float time) =>
				Intents.Add($"SetTrackTime({trackIndex},{time})");

			public void PlayPause(int trackIndex) =>
				Intents.Add($"PlayPause({trackIndex})");

			public void AutoMap() => Intents.Add("AutoMap");

			public void SetMappingTarget(int rowIndex, string targetBoneId) =>
				Intents.Add($"SetMappingTarget({rowIndex},{targetBoneId ?? "<null>"})");

			public void SetMappingWeight(int rowIndex, float weight) =>
				Intents.Add($"SetMappingWeight({rowIndex},{weight})");

			public IReadOnlyList<string> GetTargetBoneIds() =>
				new[] { "Root", "Root/Hips" };

			public void TogglePass(int passIndex, bool enabled) =>
				Intents.Add($"TogglePass({passIndex},{enabled})");

			public void MovePass(int passIndex, int delta) =>
				Intents.Add($"MovePass({passIndex},{delta})");

			public void BeginPreview() => Intents.Add("BeginPreview");

			public void EndPreview() => Intents.Add("EndPreview");

			public string Bake(string outputFolder)
			{
				Intents.Add($"Bake({outputFolder})");

				return "Assets/Generated/Retargeted/Mock.anim";
			}

			public void RunValidation() => Intents.Add("RunValidation");

			public void CurveSelectBone(string boneId) =>
				Intents.Add($"CurveSelectBone({boneId ?? "<null>"})");

			public void CurveSelectChannel(ECurveChannelKind channel) =>
				Intents.Add($"CurveSelectChannel({channel})");

			public void CurveToggleKey(int keyIndex) =>
				Intents.Add($"CurveToggleKey({keyIndex})");

			public void CurveTranslate(
				System.Numerics.Vector3 delta,
				float t0,
				float t1) =>
				Intents.Add(
					$"CurveTranslate({delta.X},{delta.Y},{delta.Z},{t0},{t1})");

			public void CurveScaleSwing(float angleScale, float t0, float t1) =>
				Intents.Add($"CurveScaleSwing({angleScale},{t0},{t1})");

			public void CurveWarp(
				float t0,
				float t1,
				float newT0,
				float newT1) =>
				Intents.Add($"CurveWarp({t0},{t1},{newT0},{newT1})");

			public void CurveDeleteSelectedKeys() =>
				Intents.Add("CurveDeleteSelectedKeys");

			public void CurveEditLastBake() =>
				Intents.Add("CurveEditLastBake");

			public void CurveUndoEdit() =>
				Intents.Add("CurveUndoEdit");

			public void CurveRedoEdit() =>
				Intents.Add("CurveRedoEdit");
		}

		#endregion

		#region Tab state machine

		[Test]
		public void TabNames_MatchEnumOrder()
		{
			// The draw loop indexes TabNames by the enum value — the two
			// must stay in lockstep.
			Assert.AreEqual(
				Enum.GetValues(typeof(EWorkbenchTab)).Length,
				WorkbenchTabState.TabNames.Length,
				"Tab name count must match the enum value count.");

			Assert.AreEqual(
				"Skeletons",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Skeletons]);
			Assert.AreEqual(
				"Tracks",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Tracks]);
			Assert.AreEqual(
				"Mapping",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Mapping]);
			Assert.AreEqual(
				"Passes",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Passes]);
			Assert.AreEqual(
				"Curves",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Curves]);
			Assert.AreEqual(
				"Bake",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Bake]);
			Assert.AreEqual(
				"Validation",
				WorkbenchTabState.TabNames[(int)EWorkbenchTab.Validation]);
		}

		[Test]
		public void DefaultTab_IsSkeletons()
		{
			var tabs = new WorkbenchTabState();

			Assert.AreEqual(EWorkbenchTab.Skeletons, tabs.ActiveTab);
		}

		[Test]
		public void Select_SwitchesTabs()
		{
			var tabs = new WorkbenchTabState();

			tabs.Select(EWorkbenchTab.Mapping);

			Assert.AreEqual(EWorkbenchTab.Mapping, tabs.ActiveTab);
			Assert.AreEqual((int)EWorkbenchTab.Mapping, tabs.ActiveIndex);

			tabs.Select((int)EWorkbenchTab.Validation);

			Assert.AreEqual(EWorkbenchTab.Validation, tabs.ActiveTab);
		}

		[Test]
		public void Select_InvalidValueThrows()
		{
			var tabs = new WorkbenchTabState();

			Assert.Throws<ArgumentOutOfRangeException>(
				() => tabs.Select((EWorkbenchTab)999));

			Assert.Throws<ArgumentOutOfRangeException>(
				() => tabs.Select(-1));

			Assert.Throws<ArgumentOutOfRangeException>(
				() => tabs.Select(tabs.TabCount));
		}

		[Test]
		public void SelectNext_WrapsFromLastToFirst()
		{
			var tabs = new WorkbenchTabState();

			tabs.Select(tabs.TabCount - 1);

			tabs.SelectNext();

			Assert.AreEqual(0, tabs.ActiveIndex);
		}

		[Test]
		public void SelectPrevious_WrapsFromFirstToLast()
		{
			var tabs = new WorkbenchTabState();

			tabs.SelectPrevious();

			Assert.AreEqual(tabs.TabCount - 1, tabs.ActiveIndex);
		}

		[Test]
		public void SelectNext_WalksEveryTabInOrder()
		{
			var tabs = new WorkbenchTabState();

			for (int i = 1; i < tabs.TabCount; i++)
			{
				tabs.SelectNext();

				Assert.AreEqual(i, tabs.ActiveIndex);
			}
		}

		#endregion

		#region Confidence colors

		[Test]
		public void ConfidenceColors_AllValuesHaveDistinctColors()
		{
			var seen = new HashSet<System.Numerics.Vector4>();

			foreach (EMappingConfidence confidence in
				Enum.GetValues(typeof(EMappingConfidence)))
			{
				System.Numerics.Vector4 color =
					ConfidenceColors.ToColor(confidence);

				Assert.AreEqual(1f, color.W, $"{confidence}: alpha must be 1.");

				Assert.IsTrue(
					seen.Add(color),
					$"{confidence}: color must be distinct.");
			}
		}

		[Test]
		public void ConfidenceColors_UnknownValueFallsBackToUnmapped()
		{
			Assert.AreEqual(
				ConfidenceColors.Unmapped,
				ConfidenceColors.ToColor((EMappingConfidence)999));
		}

		[Test]
		public void ConfidenceColors_BadgesAreDistinctSingleChars()
		{
			var seen = new HashSet<string>();

			foreach (EMappingConfidence confidence in
				Enum.GetValues(typeof(EMappingConfidence)))
			{
				string badge = ConfidenceColors.ToBadge(confidence);

				Assert.AreEqual(1, badge.Length, $"{confidence}: badge length.");

				Assert.IsTrue(
					seen.Add(badge),
					$"{confidence}: badge must be distinct.");
			}
		}

		#endregion

		#region Pass list bookkeeping

		private static List<PassEntryState> BuildPassList()
		{
			return new List<PassEntryState>
			{
				new PassEntryState { Name = "A", Order = 10, Enabled = true },
				new PassEntryState { Name = "B", Order = 20, Enabled = false },
				new PassEntryState { Name = "C", Order = 30, Enabled = true }
			};
		}

		[Test]
		public void PassList_Move_SwapsEntriesAndOrderValues()
		{
			var passes = BuildPassList();

			int newIndex = PassListBookkeeping.Move(passes, 1, -1);

			Assert.AreEqual(0, newIndex, "B moved above A.");

			// Entries swapped AND order values exchanged, so the list stays
			// the sorted projection.
			Assert.AreEqual("B", passes[0].Name);
			Assert.AreEqual(10, passes[0].Order);
			Assert.AreEqual("A", passes[1].Name);
			Assert.AreEqual(20, passes[1].Order);
			Assert.AreEqual("C", passes[2].Name);
			Assert.AreEqual(30, passes[2].Order);

			// Enabled flags travel with the entries, not the slots.
			Assert.IsFalse(passes[0].Enabled, "B keeps its disabled flag.");
			Assert.IsTrue(passes[1].Enabled, "A keeps its enabled flag.");
		}

		[Test]
		public void PassList_Move_Down_Swaps()
		{
			var passes = BuildPassList();

			int newIndex = PassListBookkeeping.Move(passes, 0, +1);

			Assert.AreEqual(1, newIndex);
			Assert.AreEqual("B", passes[0].Name);
			Assert.AreEqual("A", passes[1].Name);
		}

		[Test]
		public void PassList_Move_ClampsAtBounds()
		{
			var passes = BuildPassList();

			int atFirst = PassListBookkeeping.Move(passes, 0, -1);

			Assert.AreEqual(0, atFirst, "First entry cannot move up.");
			Assert.AreEqual("A", passes[0].Name, "No-op move leaves the list.");
			Assert.AreEqual(10, passes[0].Order);

			int atLast = PassListBookkeeping.Move(passes, 2, +1);

			Assert.AreEqual(2, atLast, "Last entry cannot move down.");
			Assert.AreEqual("C", passes[2].Name);
		}

		[Test]
		public void PassList_Move_LargerDeltaWalksStepwise()
		{
			var passes = BuildPassList();

			int newIndex = PassListBookkeeping.Move(passes, 2, -2);

			Assert.AreEqual(0, newIndex, "C walked to the front.");
			Assert.AreEqual("C", passes[0].Name);
			Assert.AreEqual(10, passes[0].Order);
			Assert.AreEqual("A", passes[1].Name);
			Assert.AreEqual(20, passes[1].Order);
			Assert.AreEqual("B", passes[2].Name);
			Assert.AreEqual(30, passes[2].Order);
		}

		[Test]
		public void PassList_Move_OutOfRangeReturnsMinusOne()
		{
			var passes = BuildPassList();

			Assert.AreEqual(-1, PassListBookkeeping.Move(passes, -1, 1));
			Assert.AreEqual(-1, PassListBookkeeping.Move(passes, 3, 1));
		}

		[Test]
		public void PassList_Toggle_SetsFlag()
		{
			var passes = BuildPassList();

			Assert.IsTrue(PassListBookkeeping.Toggle(passes, 0, false));
			Assert.IsFalse(passes[0].Enabled);

			Assert.IsFalse(
				PassListBookkeeping.Toggle(passes, 5, true),
				"Out-of-range toggle is a no-op.");
		}

		#endregion

		#region WorkbenchState mutation helpers

		private static WorkbenchState BuildStateWithSkeletons()
		{
			var state = new WorkbenchState();

			state.AddSkeletonEntry(
				new SkeletonEntryState { InstanceId = 11, DisplayName = "RigA" });

			state.AddSkeletonEntry(
				new SkeletonEntryState { InstanceId = 22, DisplayName = "RigB" });

			state.AddSkeletonEntry(
				new SkeletonEntryState { InstanceId = 33, DisplayName = "RigC" });

			return state;
		}

		[Test]
		public void RemoveSkeletonEntry_RemovingSourceClearsDesignation()
		{
			WorkbenchState state = BuildStateWithSkeletons();

			state.SourceSkeletonIndex = 1;
			state.TargetSkeletonIndex = 2;

			Assert.IsTrue(state.RemoveSkeletonEntryAt(1));

			Assert.AreEqual(-1, state.SourceSkeletonIndex);
			Assert.AreEqual(1, state.TargetSkeletonIndex,
				"The target designation follows its entry.");
			Assert.AreEqual(2, state.Skeletons.Count);
		}

		[Test]
		public void RemoveSkeletonEntry_BeforeDesignatedShiftsIndices()
		{
			WorkbenchState state = BuildStateWithSkeletons();

			state.SourceSkeletonIndex = 2;

			state.RemoveSkeletonEntryAt(0);

			Assert.AreEqual(1, state.SourceSkeletonIndex);
		}

		[Test]
		public void RemoveSkeletonEntry_OutOfRangeIsNoOp()
		{
			WorkbenchState state = BuildStateWithSkeletons();

			state.SourceSkeletonIndex = 1;

			Assert.IsFalse(state.RemoveSkeletonEntryAt(7));

			Assert.AreEqual(3, state.Skeletons.Count);
			Assert.AreEqual(1, state.SourceSkeletonIndex);
		}

		[Test]
		public void AddTrackEntry_ActivatesTheFirst()
		{
			var state = new WorkbenchState();

			Assert.AreEqual(-1, state.ActiveTrackIndex);

			state.AddTrackEntry(
				new TrackEntryState { InstanceId = 1, Duration = 2f });

			Assert.AreEqual(0, state.ActiveTrackIndex);

			state.AddTrackEntry(
				new TrackEntryState { InstanceId = 2, Duration = 1f });

			Assert.AreEqual(0, state.ActiveTrackIndex,
				"Later additions keep the existing active track.");
		}

		[Test]
		public void RemoveTrackEntry_FixesActiveTrack()
		{
			var state = new WorkbenchState();

			state.AddTrackEntry(new TrackEntryState { InstanceId = 1 });
			state.AddTrackEntry(new TrackEntryState { InstanceId = 2 });
			state.AddTrackEntry(new TrackEntryState { InstanceId = 3 });

			state.ActiveTrackIndex = 2;

			state.RemoveTrackEntryAt(0);

			Assert.AreEqual(1, state.ActiveTrackIndex,
				"Removing before the active track shifts its index.");

			state.RemoveTrackEntryAt(1);

			Assert.AreEqual(0, state.ActiveTrackIndex,
				"Removing the active track activates the previous one.");

			state.RemoveTrackEntryAt(0);

			Assert.AreEqual(-1, state.ActiveTrackIndex,
				"An empty list has no active track.");
		}

		[Test]
		public void SetTrackTime_ClampsToDurationAndMirrorsCurrentTime()
		{
			var state = new WorkbenchState();

			state.AddTrackEntry(
				new TrackEntryState { InstanceId = 1, Duration = 2f });

			state.AddTrackEntry(
				new TrackEntryState { InstanceId = 2, Duration = 1f });

			Assert.IsTrue(state.SetTrackTimeClamped(0, 5f));

			Assert.AreEqual(2f, state.Tracks[0].Time, "Clamped to duration.");
			Assert.AreEqual(2f, state.CurrentTime,
				"The active track mirrors onto CurrentTime.");

			Assert.IsTrue(state.SetTrackTimeClamped(1, 0.5f));

			Assert.AreEqual(0.5f, state.Tracks[1].Time);
			Assert.AreEqual(2f, state.CurrentTime,
				"A non-active track does not touch CurrentTime.");

			Assert.IsTrue(state.SetTrackTimeClamped(0, -3f));

			Assert.AreEqual(0f, state.Tracks[0].Time, "Clamped to zero.");

			Assert.IsFalse(state.SetTrackTimeClamped(9, 1f),
				"Out-of-range is a no-op.");
		}

		#endregion

		#region Curves tab state

		private static CurvesTabState BuildCurvesTabWithKeys()
		{
			var tab = new CurvesTabState
			{
				HasWorkingClip = true,
				WorkingClipName = "Mock",
				SelectedBoneId = "Pelvis",
				Channel = ECurveChannelKind.Position,
				ClipDuration = 1f
			};

			tab.Keys.Add(new CurveKeyRow { Time = 0f, X = 0f, Y = 1f, Z = 0f });
			tab.Keys.Add(new CurveKeyRow { Time = 0.5f, X = 0.1f, Y = 1f, Z = 0f });
			tab.Keys.Add(new CurveKeyRow { Time = 1f, X = 0.2f, Y = 1f, Z = 0f });

			CurvesTabBookkeeping.SetOpRanges(tab, 0f, 1f);

			return tab;
		}

		[Test]
		public void Curves_SelectBone_ClearsKeySelectionAndPendingOp()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.ToggleKey(tab, 1);

			tab.PendingOp = ECurveOpKind.Translate;

			CurvesTabBookkeeping.UpdateOpPreview(tab);

			CurvesTabBookkeeping.SelectBone(tab, "Pelvis/Spine0");

			Assert.AreEqual("Pelvis/Spine0", tab.SelectedBoneId);

			Assert.IsEmpty(tab.SelectedKeyIndices,
				"Key selection is per-bone — a bone switch clears it.");

			Assert.AreEqual(ECurveOpKind.None, tab.PendingOp);

			Assert.IsEmpty(tab.PendingOpPreview);

			CurvesTabBookkeeping.SelectBone(tab, "  ");

			Assert.IsNull(tab.SelectedBoneId,
				"Whitespace clears the bone selection.");
		}

		[Test]
		public void Curves_SelectChannel_ClearsKeySelection()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.ToggleKey(tab, 0);

			CurvesTabBookkeeping.SelectChannel(
				tab,
				ECurveChannelKind.Rotation);

			Assert.AreEqual(ECurveChannelKind.Rotation, tab.Channel);

			Assert.IsEmpty(tab.SelectedKeyIndices,
				"Key indices are per-channel — a channel switch clears them.");
		}

		[Test]
		public void Curves_ToggleKey_KeepsSortedMembership()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			Assert.IsTrue(CurvesTabBookkeeping.ToggleKey(tab, 2));
			Assert.IsTrue(CurvesTabBookkeeping.ToggleKey(tab, 0));
			Assert.IsTrue(CurvesTabBookkeeping.ToggleKey(tab, 1));

			Assert.AreEqual(
				new[] { 0, 1, 2 },
				tab.SelectedKeyIndices.ToArray(),
				"The selection stays sorted ascending.");

			Assert.IsFalse(CurvesTabBookkeeping.ToggleKey(tab, 1),
				"Toggling a selected key deselects it.");

			Assert.AreEqual(new[] { 0, 2 }, tab.SelectedKeyIndices.ToArray());

			Assert.IsFalse(CurvesTabBookkeeping.ToggleKey(tab, 9),
				"Out-of-range indices are a no-op.");

			Assert.IsFalse(CurvesTabBookkeeping.ToggleKey(tab, -1));
		}

		[Test]
		public void Curves_SetSelectedKeys_SortsUniquesAndDropsOutOfRange()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 2, 0, 2, 7, -1, 1 });

			Assert.AreEqual(
				new[] { 0, 1, 2 },
				tab.SelectedKeyIndices.ToArray());

			CurvesTabBookkeeping.SetSelectedKeys(tab, null);

			Assert.IsEmpty(tab.SelectedKeyIndices);
		}

		[Test]
		public void Curves_ClampSelection_DropsStaleIndices()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 0, 1, 2 });

			// The bridge re-mirrored a shorter curve (e.g. after a delete).
			tab.Keys.RemoveAt(2);

			CurvesTabBookkeeping.ClampSelection(tab);

			Assert.AreEqual(
				new[] { 0, 1 },
				tab.SelectedKeyIndices.ToArray());
		}

		[Test]
		public void Curves_SelectedTimeRange_SpansSelectedKeys()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			Assert.IsFalse(
				CurvesTabBookkeeping.TryGetSelectedTimeRange(
					tab, out _, out _),
				"An empty selection has no range.");

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 2, 0 });

			Assert.IsTrue(
				CurvesTabBookkeeping.TryGetSelectedTimeRange(
					tab,
					out float t0,
					out float t1));

			Assert.AreEqual(0f, t0, 1e-6f);
			Assert.AreEqual(1f, t1, 1e-6f);

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 1 });

			Assert.IsTrue(
				CurvesTabBookkeeping.TryGetSelectedTimeRange(
					tab,
					out t0,
					out t1));

			Assert.AreEqual(0.5f, t0, 1e-6f);
			Assert.AreEqual(0.5f, t1, 1e-6f,
				"A single selected key yields a zero-length range.");
		}

		[Test]
		public void Curves_ApplySelectionRangeToOps_CopiesIntoEveryOp()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 1, 2 });

			Assert.IsTrue(CurvesTabBookkeeping.ApplySelectionRangeToOps(tab));

			Assert.AreEqual(0.5f, tab.TranslateT0, 1e-6f);
			Assert.AreEqual(1f, tab.TranslateT1, 1e-6f);

			Assert.AreEqual(0.5f, tab.SwingT0, 1e-6f);
			Assert.AreEqual(1f, tab.SwingT1, 1e-6f);

			Assert.AreEqual(0.5f, tab.WarpT0, 1e-6f);
			Assert.AreEqual(1f, tab.WarpT1, 1e-6f);
			Assert.AreEqual(0.5f, tab.WarpNewT0, 1e-6f);
			Assert.AreEqual(1f, tab.WarpNewT1, 1e-6f,
				"The warp target range starts equal to its source range.");

			CurvesTabBookkeeping.SetSelectedKeys(tab, System.Array.Empty<int>());

			Assert.IsFalse(CurvesTabBookkeeping.ApplySelectionRangeToOps(tab),
				"Empty selection: no-op.");
		}

		[Test]
		public void Curves_SetOpRanges_DefaultsAllOps()
		{
			var tab = new CurvesTabState();

			CurvesTabBookkeeping.SetOpRanges(tab, 0.25f, 0.75f);

			Assert.AreEqual(0.25f, tab.TranslateT0, 1e-6f);
			Assert.AreEqual(0.75f, tab.TranslateT1, 1e-6f);
			Assert.AreEqual(0.25f, tab.SwingT0, 1e-6f);
			Assert.AreEqual(0.75f, tab.SwingT1, 1e-6f);
			Assert.AreEqual(0.25f, tab.WarpT0, 1e-6f);
			Assert.AreEqual(0.75f, tab.WarpT1, 1e-6f);
			Assert.AreEqual(0.25f, tab.WarpNewT0, 1e-6f);
			Assert.AreEqual(0.75f, tab.WarpNewT1, 1e-6f);
		}

		[Test]
		public void Curves_UpdateOpPreview_AssemblesPerOpStrings()
		{
			CurvesTabState tab = BuildCurvesTabWithKeys();

			CurvesTabBookkeeping.SetSelectedKeys(tab, new[] { 0, 1 });

			// No pending op → empty preview.
			CurvesTabBookkeeping.UpdateOpPreview(tab);

			Assert.IsEmpty(tab.PendingOpPreview);

			// Translate.
			tab.PendingOp = ECurveOpKind.Translate;
			tab.TranslateX = 0.5f;
			tab.TranslateY = -0.25f;
			tab.TranslateZ = 0f;
			tab.TranslateT0 = 0f;
			tab.TranslateT1 = 0.5f;

			CurvesTabBookkeeping.UpdateOpPreview(tab);

			StringAssert.Contains("Translate 'Pelvis' Position", tab.PendingOpPreview);
			StringAssert.Contains("(0.5, -0.25, 0)", tab.PendingOpPreview);
			StringAssert.Contains("[0s, 0.5s]", tab.PendingOpPreview);
			StringAssert.Contains("2 key(s) in range", tab.PendingOpPreview,
				"The range [0, 0.5] covers the first two keys.");
			StringAssert.Contains("2 selected", tab.PendingOpPreview);

			// Swing.
			tab.PendingOp = ECurveOpKind.ScaleSwing;
			tab.SwingScale = 2f;
			tab.SwingT0 = 0.25f;
			tab.SwingT1 = 0.75f;

			CurvesTabBookkeeping.UpdateOpPreview(tab);

			StringAssert.Contains("Scale swing of 'Pelvis' rotation ×2",
				tab.PendingOpPreview);
			StringAssert.Contains("[0.25s, 0.75s]", tab.PendingOpPreview);
			StringAssert.Contains("reference pose at 0.25s",
				tab.PendingOpPreview);

			// Warp.
			tab.PendingOp = ECurveOpKind.Warp;
			tab.WarpT0 = 0f;
			tab.WarpT1 = 0.5f;
			tab.WarpNewT0 = 0f;
			tab.WarpNewT1 = 1f;

			CurvesTabBookkeeping.UpdateOpPreview(tab);

			StringAssert.Contains("Warp 'Pelvis' Position keys [0s, 0.5s] → [0s, 1s]",
				tab.PendingOpPreview);
		}

		[Test]
		public void Curves_NullStateGuards()
		{
			Assert.Throws<ArgumentNullException>(
				() => CurvesTabBookkeeping.SelectBone(null, "x"));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabBookkeeping.SelectChannel(
					null, ECurveChannelKind.Position));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabBookkeeping.ToggleKey(null, 0));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabBookkeeping.SetSelectedKeys(null, null));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabBookkeeping.UpdateOpPreview(null));
		}

		#endregion

		#region Validation summary

		[Test]
		public void ValidationSummary_NullReportResetsToNone()
		{
			var summary = new ValidationSummaryState
			{
				Coverage = 50f,
				Status = EValidationStatus.Ok
			};

			ValidationSummary.Build(null, summary);

			Assert.AreEqual(-1f, summary.Coverage);
			Assert.AreEqual(EValidationStatus.None, summary.Status);
			Assert.IsEmpty(summary.Warnings);
			Assert.IsEmpty(summary.Errors);
		}

		[Test]
		public void ValidationSummary_ErrorsTakePrecedenceOverWarnings()
		{
			var report = new MappingValidationReport
			{
				Coverage = 42f,
				UnmappedDeformingBones = new[] { "Hips" },
				CyclesOrHierarchyConflicts = new[] { "Hierarchy conflict!" }
			};

			var summary = new ValidationSummaryState();

			ValidationSummary.Build(report, summary);

			Assert.AreEqual(EValidationStatus.Errors, summary.Status);
			Assert.AreEqual(42f, summary.Coverage, 1e-4f);
			Assert.AreEqual(1, summary.Errors.Length);
			Assert.AreEqual(1, summary.Warnings.Length,
				"Unmapped deforming bones surface as warnings.");
			StringAssert.Contains("Hips", summary.Warnings[0]);
		}

		[Test]
		public void ValidationSummary_WarningsOnly()
		{
			var report = new MappingValidationReport
			{
				Coverage = 100f,
				AmbiguousMatches = new[] { "ambiguity note" }
			};

			var summary = new ValidationSummaryState();

			ValidationSummary.Build(report, summary);

			Assert.AreEqual(EValidationStatus.Warnings, summary.Status);
			Assert.AreEqual("ambiguity note", summary.Warnings[0]);
			Assert.IsEmpty(summary.Errors);
		}

		[Test]
		public void ValidationSummary_CleanReportIsOk()
		{
			var report = new MappingValidationReport { Coverage = 100f };

			var summary = new ValidationSummaryState();

			ValidationSummary.Build(report, summary);

			Assert.AreEqual(EValidationStatus.Ok, summary.Status);
		}

		#endregion

		#region Draw entry points (guard-level) + command seam

		[Test]
		public void Draw_NullArgumentsThrowBeforeAnyImGuiCall()
		{
			// The draw methods validate arguments before touching ImGui —
			// this is as far as headless coverage can reach (ImGui's native
			// entry points need a live frame; see the file header).
			var draw = new WorkbenchDraw();

			var state = new WorkbenchState();

			var commands = new RecordingCommands();

			Assert.Throws<ArgumentNullException>(
				() => draw.Draw(null, commands));

			Assert.Throws<ArgumentNullException>(
				() => draw.Draw(state, null));

			Assert.Throws<ArgumentNullException>(
				() => draw.Draw(null, commands, true));

			Assert.Throws<ArgumentNullException>(
				() => MappingTableDraw.Draw(null, commands));

			Assert.Throws<ArgumentNullException>(
				() => MappingTableDraw.Draw(state, null));

			Assert.Throws<ArgumentNullException>(
				() => MappingTableDraw.DrawValidationSummary(null));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabDraw.Draw(null, commands));

			Assert.Throws<ArgumentNullException>(
				() => CurvesTabDraw.Draw(state, null));
		}

		[Test]
		public void CommandSeam_MockRecordsIntents()
		{
			// Seam-level check: the intent interface the draw layer issues
			// is recordable in full; the UnityLayer tests exercise the real
			// bridge against a live scene.
			var commands = new RecordingCommands();

			commands.AutoMap();
			commands.TogglePass(2, false);
			commands.MovePass(1, -1);
			commands.SelectBone(11, "Hips/Spine", EBonePickMode.Subtree);
			commands.SetTrackTime(0, 0.5f);
			commands.PlayPause(0);

			string assetPath = commands.Bake("Assets/Generated/Retargeted");

			commands.BeginPreview();
			commands.EndPreview();
			commands.RunValidation();

			Assert.AreEqual(
				new[]
				{
					"AutoMap",
					"TogglePass(2,False)",
					"MovePass(1,-1)",
					"SelectBone(11,Hips/Spine,Subtree)",
					"SetTrackTime(0,0.5)",
					"PlayPause(0)",
					"Bake(Assets/Generated/Retargeted)",
					"BeginPreview",
					"EndPreview",
					"RunValidation"
				},
				commands.Intents.ToArray());

			Assert.AreEqual(
				"Assets/Generated/Retargeted/Mock.anim",
				assetPath,
				"Bake returns the created clip's path for the tabs.");

			Assert.AreEqual(
				2,
				commands.GetTargetBoneIds().Count,
				"The mapping table's dropdown candidates come from the seam.");
		}

		[Test]
		public void CommandSeam_CurveIntentsRecorded()
		{
			// The Curves tab's op buttons and selectors issue these
			// intents (the draw layer itself needs a live ImGui frame).
			var commands = new RecordingCommands();

			commands.CurveSelectBone("Pelvis");
			commands.CurveSelectChannel(ECurveChannelKind.Rotation);
			commands.CurveToggleKey(3);
			commands.CurveTranslate(new System.Numerics.Vector3(1f, 2f, 3f), 0f, 1f);
			commands.CurveScaleSwing(2f, 0.25f, 0.75f);
			commands.CurveWarp(0f, 1f, 0f, 2f);
			commands.CurveDeleteSelectedKeys();
			commands.CurveEditLastBake();
			commands.CurveUndoEdit();
			commands.CurveRedoEdit();

			Assert.AreEqual(
				new[]
				{
					"CurveSelectBone(Pelvis)",
					"CurveSelectChannel(Rotation)",
					"CurveToggleKey(3)",
					"CurveTranslate(1,2,3,0,1)",
					"CurveScaleSwing(2,0.25,0.75)",
					"CurveWarp(0,1,0,2)",
					"CurveDeleteSelectedKeys",
					"CurveEditLastBake",
					"CurveUndoEdit",
					"CurveRedoEdit"
				},
				commands.Intents.ToArray());
		}

		#endregion
	}
}


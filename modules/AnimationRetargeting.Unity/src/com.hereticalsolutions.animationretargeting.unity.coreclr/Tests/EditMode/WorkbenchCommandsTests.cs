// EditMode tests for the workbench command bridge (WorkbenchCommands) —
// hosted in the AnimationRetargeting.Unity UPM adapter's EditMode test
// assembly.

using HereticalSolutions.AnimationRetargeting.ImGui;
using HereticalSolutions.AnimationRetargeting.Mapping;
using HereticalSolutions.AnimationRetargeting.Passes;
using HereticalSolutions.AnimationRetargeting.Unity;
using HereticalSolutions.AnimationRetargeting.Unity.EditorTools;

using NUnit.Framework;

using UnityEditor;

using UnityEngine;

using UObject = UnityEngine.Object;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	/// <summary>
	/// Scene-fixture tests for <see cref="WorkbenchCommands"/>: two rigs of
	/// different proportions and names (the
	/// <see cref="RetargetBakerTests"/> fixture), a synthetic source clip,
	/// and the real command bridge over a plain
	/// <see cref="WorkbenchState"/>/<see cref="WorkbenchSession"/> — no
	/// window needed.
	/// </summary>
	[TestFixture]
	public class WorkbenchCommandsTests
	{
		private const float FRAME_RATE = 30f;

		private static readonly string[] _sourceBones =
		{
			"Hips", "Spine", "Neck", "Head",
			"LeftArm", "LeftForeArm", "LeftHand"
		};

		private static readonly string[] _sourceParents =
		{
			null, "Hips", "Spine", "Neck",
			"Spine", "LeftArm", "LeftForeArm"
		};

		private static readonly Vector3[] _sourceOffsets =
		{
			new Vector3(0f, 1f, 0f),      // Hips
			new Vector3(0f, 0.3f, 0f),    // Spine
			new Vector3(0f, 0.2f, 0f),    // Neck
			new Vector3(0f, 0.15f, 0f),   // Head
			new Vector3(0.15f, 0.25f, 0f),// LeftArm
			new Vector3(0.25f, 0f, 0f),   // LeftForeArm
			new Vector3(0.25f, 0f, 0f)    // LeftHand
		};

		private static readonly string[] _targetBones =
		{
			"Pelvis", "Spine0", "Neck0", "Head",
			"L_UpperArm", "L_LowerArm", "L_Wrist"
		};

		private static readonly string[] _targetParents =
		{
			null, "Pelvis", "Spine0", "Neck0",
			"Spine0", "L_UpperArm", "L_LowerArm"
		};

		private GameObject _sourceRig;

		private GameObject _targetRig;

		private RetargetTrackComponent _sourceTrack;

		private RetargetSkeletonComponent _sourceSkeleton;

		private RetargetSkeletonComponent _targetSkeleton;

		private WorkbenchState _state;

		private WorkbenchSession _session;

		private WorkbenchCommands _commands;

		[SetUp]
		public void SetUp()
		{
			_sourceRig = BuildRig(
				"WbSourceRig",
				_sourceBones,
				_sourceParents,
				_sourceOffsets);

			_targetRig = BuildRig(
				"WbTargetRig",
				_targetBones,
				_targetParents,
				ScaledOffsets(2f));

			_sourceRig.AddComponent<Animator>();

			_sourceTrack = _sourceRig.AddComponent<RetargetTrackComponent>();
			_sourceTrack.Clip = BuildSourceClip();

			_sourceSkeleton = _sourceRig.AddComponent<RetargetSkeletonComponent>();
			_sourceSkeleton.HipsBoneId = "Hips";

			_targetSkeleton = _targetRig.AddComponent<RetargetSkeletonComponent>();
			_targetSkeleton.HipsBoneId = "Pelvis";

			_state = new WorkbenchState();

			_session = new WorkbenchSession();

			_commands = new WorkbenchCommands(_state, _session);

			_commands.SyncFromScene();

			// Designate source/target via the bridge (indices resolved from
			// the mirrored entries by instance id).
			_commands.SetSourceSkeleton(
				IndexOfSkeleton(_sourceSkeleton));

			_commands.SetTargetSkeleton(
				IndexOfSkeleton(_targetSkeleton));
		}

		[TearDown]
		public void TearDown()
		{
			_commands?.Shutdown();

			if (_sourceRig != null)
			{
				UObject.DestroyImmediate(_sourceRig);
			}

			if (_targetRig != null)
			{
				UObject.DestroyImmediate(_targetRig);
			}

			// Isolate the undo stack between tests (the bridge's intents
			// record steps on it).
			Undo.ClearAll();
		}

		private int IndexOfSkeleton(RetargetSkeletonComponent component)
		{
			for (int i = 0; i < _state.Skeletons.Count; i++)
			{
				if (_state.Skeletons[i].InstanceId
					== component.GetInstanceID())
				{
					return i;
				}
			}

			Assert.Fail("Skeleton component not mirrored in the state.");

			return -1;
		}

		private static GameObject BuildRig(
			string rootName,
			string[] boneNames,
			string[] parentNames,
			Vector3[] localOffsets)
		{
			var root = new GameObject(rootName);

			var transforms =
				new System.Collections.Generic.Dictionary<string, Transform>();

			for (int i = 0; i < boneNames.Length; i++)
			{
				var bone = new GameObject(boneNames[i]);

				Transform parent = parentNames[i] != null
					? transforms[parentNames[i]]
					: root.transform;

				bone.transform.SetParent(parent, false);

				bone.transform.localPosition = localOffsets[i];

				transforms.Add(boneNames[i], bone.transform);
			}

			return root;
		}

		private static Vector3[] ScaledOffsets(float scale)
		{
			var result = new Vector3[_sourceOffsets.Length];

			for (int i = 0; i < _sourceOffsets.Length; i++)
			{
				result[i] = _sourceOffsets[i] * scale;
			}

			return result;
		}

		/// <summary>
		/// Synthetic source clip (1 s @ 30 fps): hips bob + spine swing —
		/// the <see cref="RetargetBakerTests"/> fixture.
		/// </summary>
		private static AnimationClip BuildSourceClip()
		{
			var clip = new AnimationClip
			{
				name = "WbSwing",
				frameRate = FRAME_RATE
			};

			clip.SetCurve(
				"Hips",
				typeof(Transform),
				"m_LocalPosition.y",
				new AnimationCurve(
					new Keyframe(0f, 1f, 0.1f, 0.1f),
					new Keyframe(1f, 1.1f, 0.1f, 0.1f)));

			clip.SetCurve(
				"Hips/Spine",
				typeof(Transform),
				"localEulerAnglesRaw.z",
				new AnimationCurve(
					new Keyframe(0f, 0f, 30f, 30f),
					new Keyframe(1f, 30f, 30f, 30f)));

			return clip;
		}

		[Test]
		public void SyncFromScene_MirrorsRigsTracksAndDesignations()
		{
			Assert.AreEqual(2, _state.Skeletons.Count);

			Assert.AreEqual(1, _state.Tracks.Count,
				"The track component on the source rig is mirrored.");

			Assert.AreEqual("WbSwing", _state.Tracks[0].ClipName);

			Assert.AreEqual(1f, _state.Tracks[0].Duration, 1e-4f);

			Assert.AreEqual(
				_sourceSkeleton.GetInstanceID(),
				_state.Tracks[0].SkeletonInstanceId,
				"The track references the skeleton on its GameObject.");

			Assert.AreEqual(0, _state.ActiveTrackIndex,
				"The first mirrored track becomes active.");

			Assert.GreaterOrEqual(_state.SourceSkeletonIndex, 0);
			Assert.GreaterOrEqual(_state.TargetSkeletonIndex, 0);
			Assert.AreNotEqual(
				_state.SourceSkeletonIndex,
				_state.TargetSkeletonIndex);

			Assert.IsTrue(_state.Passes.Count > 0,
				"The session's default pass set is mirrored.");
		}

		[Test]
		public void AutoMap_ProducesProfileWithCoverageAboveThreshold()
		{
			_commands.AutoMap();

			Assert.IsTrue(_state.HasActiveProfile);

			Assert.AreSame(
				_session.ActiveProfile,
				_state.ActiveProfile,
				"The state carries the session's profile as an opaque ref.");

			Assert.GreaterOrEqual(
				_state.Validation.Coverage,
				80f,
				"Coverage above threshold.");

			Assert.AreEqual(
				8,
				_state.MappingRows.Count,
				"One mirrored row per source bone (the rig root is a bone).");

			Assert.AreEqual(
				EValidationStatus.Ok,
				_state.Validation.Status,
				"The fixture pair maps without warnings or errors.");
		}

		[Test]
		public void SetMappingTarget_OverrideIsManual_AndClearUnmaps()
		{
			_commands.AutoMap();

			int row = -1;

			for (int i = 0; i < _state.MappingRows.Count; i++)
			{
				if (_state.MappingRows[i].SourceBoneId == "Hips/Spine/Neck/Head")
				{
					row = i;

					break;
				}
			}

			Assert.GreaterOrEqual(row, 0, "Head row exists.");

			_commands.SetMappingTarget(row, "Pelvis/Spine0/Neck0/Head");

			Assert.AreEqual(
				EMappingConfidence.Manual,
				_state.MappingRows[row].Confidence);

			Assert.AreEqual(
				"Pelvis/Spine0/Neck0/Head",
				_state.MappingRows[row].TargetBoneId);

			_commands.SetMappingTarget(row, null);

			Assert.IsNull(_state.MappingRows[row].TargetBoneId);

			Assert.AreEqual(
				EMappingConfidence.Unmapped,
				_state.MappingRows[row].Confidence);
		}

		[Test]
		public void GetTargetBoneIds_ListsTheTargetSkeleton()
		{
			var ids = _commands.GetTargetBoneIds();

			Assert.AreEqual(8, ids.Count,
				"The target model includes the rig root transform.");

			CollectionAssert.Contains(ids, "Pelvis");
			CollectionAssert.Contains(ids, "Pelvis/Spine0/Neck0/Head");
		}

		[Test]
		public void TogglePass_FlipsSessionAndState()
		{
			int fkIndex = -1;

			for (int i = 0; i < _state.Passes.Count; i++)
			{
				if (_state.Passes[i].Name == "FK Transfer")
				{
					fkIndex = i;

					break;
				}
			}

			Assert.GreaterOrEqual(fkIndex, 0, "The FK pass is configured.");

			Assert.IsTrue(_session.Passes[fkIndex].Enabled);

			_commands.TogglePass(fkIndex, false);

			Assert.IsFalse(_state.Passes[fkIndex].Enabled);
			Assert.IsFalse(_session.Passes[fkIndex].Enabled);

			_commands.TogglePass(fkIndex, true);

			Assert.IsTrue(_session.Passes[fkIndex].Enabled);
		}

		[Test]
		public void MovePass_SwapsSessionAndState()
		{
			_commands.MovePass(1, -1);

			Assert.AreEqual(
				_state.Passes[0].Name,
				_session.Passes[0].Name,
				"State and session stay in the same order.");

			Assert.Less(
				_state.Passes[0].Order,
				_state.Passes[1].Order,
				"The swapped order values keep the sorted projection.");
		}

		[Test]
		public void SetTrackTime_ClampsAndPlayPauseToggles()
		{
			_commands.SetTrackTime(0, 99f);

			Assert.AreEqual(1f, _state.Tracks[0].Time, 1e-4f);
			Assert.AreEqual(1f, _state.CurrentTime, 1e-4f);

			_commands.PlayPause(0);

			Assert.IsTrue(_state.Tracks[0].Playing);

			_commands.PlayPause(0);

			Assert.IsFalse(_state.Tracks[0].Playing);
		}

		[Test]
		public void PlayPause_MakesTrackActive_AndWarnsWithoutProfile()
		{
			// Regression: pressing Play on a track that isn't the active
			// one used to advance time invisibly (CurrentTime keys off
			// ActiveTrackIndex) — the user saw nothing happen.
			_commands.PlayPause(0);

			Assert.AreEqual(
				0,
				_state.ActiveTrackIndex,
				"Playing a track must make it the active track.");

			Assert.IsTrue(_state.Tracks[0].Playing);

			// No mapping profile in this fixture: no auto-preview, but an
			// explicit status message instead of silence.
			Assert.IsFalse(_state.PreviewActive);

			StringAssert.Contains(
				"Auto-map",
				_state.StatusMessage ?? string.Empty);
		}

		[Test]
		public void PlayPause_WithProfile_AutoBeginsPreview()
		{
			// Regression: Play never began the preview, so nothing posed
			// even when everything else was set up.
			_commands.AutoMap();

			try
			{
				_commands.PlayPause(0);

				Assert.IsTrue(
					_state.PreviewActive,
					"Play with a mapping profile must auto-begin preview.");
			}
			finally
			{
				if (_state.PreviewActive)
				{
					_commands.EndPreview();
				}
			}
		}

		[Test]
		public void SelectBone_AppliesPickSemantics()
		{
			_commands.AutoMap();

			_commands.SelectBone(
				_targetSkeleton.GetInstanceID(),
				"Pelvis/Spine0",
				EBonePickMode.Single);

			Assert.AreEqual("Pelvis/Spine0", _state.SelectedBoneId);
			Assert.AreEqual(1, _state.SelectedBoneIds.Count);

			// Subtree (ctrl): the whole branch below the bone joins.
			_commands.SelectBone(
				_targetSkeleton.GetInstanceID(),
				"Pelvis/Spine0/Neck0",
				EBonePickMode.Subtree);

			CollectionAssert.Contains(
				_state.SelectedBoneIds,
				"Pelvis/Spine0/Neck0/Head");

			// Toggle (shift): removes a member.
			_commands.SelectBone(
				_targetSkeleton.GetInstanceID(),
				"Pelvis/Spine0/Neck0/Head",
				EBonePickMode.Toggle);

			CollectionAssert.DoesNotContain(
				_state.SelectedBoneIds,
				"Pelvis/Spine0/Neck0/Head");

			// Select all (ctrl+shift).
			_commands.SelectBone(
				_targetSkeleton.GetInstanceID(),
				"Pelvis",
				EBonePickMode.SelectAll);

			Assert.AreEqual(8, _state.SelectedBoneIds.Count,
				"All bones incl. the rig root.");
		}

		[Test]
		public void Undo_RemoveSkeleton_RestoresComponent()
		{
			int targetIndex = IndexOfSkeleton(_targetSkeleton);

			int before =
				UObject.FindObjectsByType<RetargetSkeletonComponent>(
					FindObjectsSortMode.None).Length;

			_commands.RemoveSkeleton(targetIndex);

			Assert.AreEqual(
				before - 1,
				UObject.FindObjectsByType<RetargetSkeletonComponent>(
					FindObjectsSortMode.None).Length,
				"The component is destroyed.");

			Undo.PerformUndo();

			_commands.SyncFromScene();

			Assert.AreEqual(
				before,
				UObject.FindObjectsByType<RetargetSkeletonComponent>(
					FindObjectsSortMode.None).Length,
				"Undo restores the component.");

			Assert.AreEqual(2, _state.Skeletons.Count);
		}

		[Test]
		public void Undo_SetSkeletonEnabled_Reverts()
		{
			int sourceIndex = IndexOfSkeleton(_sourceSkeleton);

			_commands.SetSkeletonEnabled(sourceIndex, false);

			Assert.IsFalse(_sourceSkeleton.enabled);
			Assert.IsFalse(_state.Skeletons[sourceIndex].Enabled);

			Undo.PerformUndo();

			Assert.IsTrue(_sourceSkeleton.enabled,
				"Undo reverts the component's enabled flag.");
		}

		[Test]
		public void Bake_ProducesAssetFile_AndStateRecordsPath()
		{
			_commands.AutoMap();

			const string folder = "Assets/Generated/Retargeted";

			// Cleanup ownership: the test may only delete "Assets/Generated"
			// if it did not exist before this test ran (the folder hosts
			// unrelated generated content — e.g. MSDF atlases — that a
			// previous version of this test destroyed by deleting the parent
			// unconditionally).
			bool preExistingGeneratedFolder =
				AssetDatabase.IsValidFolder("Assets/Generated");

			string path = null;

			try
			{
				path = _commands.Bake(folder);

				Assert.IsNotNull(path, "Bake returns the created clip path.");

				StringAssert.EndsWith(".anim", path);

				Assert.IsNotNull(
					AssetDatabase.LoadAssetAtPath<AnimationClip>(path),
					"The clip asset exists.");

				Assert.AreEqual(
					path,
					_state.LastBakeAssetPath,
					"The state records the path for the tabs.");
			}
			finally
			{
				if (path != null)
				{
					AssetDatabase.DeleteAsset(path);
				}

				if (AssetDatabase.IsValidFolder(folder))
				{
					AssetDatabase.DeleteAsset(folder);
				}

				if (!preExistingGeneratedFolder
					&& AssetDatabase.IsValidFolder("Assets/Generated"))
				{
					AssetDatabase.DeleteAsset("Assets/Generated");
				}
			}
		}
	}
}

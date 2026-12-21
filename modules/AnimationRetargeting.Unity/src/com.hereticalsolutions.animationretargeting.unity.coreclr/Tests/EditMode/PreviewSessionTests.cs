// EditMode tests for the preview session's non-destructive guarantee
// (K7) — hosted in the AnimationRetargeting.Unity UPM adapter's EditMode
// test assembly.

using NUnit.Framework;

using UnityEngine;

using HereticalSolutions.AnimationRetargeting.Unity;
using HereticalSolutions.AnimationRetargeting.Unity.EditorTools;

using UObject = UnityEngine.Object;

namespace HereticalSolutions.AnimationRetargeting.Tests.UnityLayer
{
	/// <summary>
	/// Tests for <see cref="PreviewSession"/>: begin → mutate → end
	/// restores the hierarchy bit-exactly; destroyed transforms are
	/// skipped; the domain-shutdown restore path (assembly reload /
	/// play-mode entry) restores and clears; End is idempotent.
	/// </summary>
	[TestFixture]
	public class PreviewSessionTests
	{
		private GameObject _rig;

		private RetargetSkeletonComponent _skeleton;

		private Transform[] _hierarchy;

		private Vector3[] _originalPositions;

		private Quaternion[] _originalRotations;

		private Vector3[] _originalScales;

		[SetUp]
		public void SetUp()
		{
			_rig = new GameObject("PreviewRig");

			var hips = new GameObject("Hips");

			hips.transform.SetParent(_rig.transform, false);

			hips.transform.localPosition = new Vector3(0f, 1f, 0f);

			var spine = new GameObject("Spine");

			spine.transform.SetParent(hips.transform, false);

			spine.transform.localPosition = new Vector3(0f, 0.3f, 0f);

			_skeleton = _rig.AddComponent<RetargetSkeletonComponent>();

			_hierarchy =
				_rig.GetComponentsInChildren<Transform>(true);

			_originalPositions = new Vector3[_hierarchy.Length];
			_originalRotations = new Quaternion[_hierarchy.Length];
			_originalScales = new Vector3[_hierarchy.Length];

			for (int i = 0; i < _hierarchy.Length; i++)
			{
				_originalPositions[i] = _hierarchy[i].localPosition;
				_originalRotations[i] = _hierarchy[i].localRotation;
				_originalScales[i] = _hierarchy[i].localScale;
			}
		}

		[TearDown]
		public void TearDown()
		{
			// Safety net: a failing test must not leave a session active.
			PreviewSession.RestoreActiveForDomainShutdown();

			if (_rig != null)
			{
				UObject.DestroyImmediate(_rig);
			}
		}

		private void MutateHierarchy()
		{
			foreach (Transform bone in _hierarchy)
			{
				bone.localPosition += new Vector3(0.5f, -0.25f, 1f);
				bone.localRotation =
					bone.localRotation * Quaternion.Euler(10f, 20f, 30f);
				bone.localScale = bone.localScale * 1.5f;
			}
		}

		private void AssertRestored()
		{
			for (int i = 0; i < _hierarchy.Length; i++)
			{
				Transform bone = _hierarchy[i];

				if (bone == null)
				{
					continue;
				}

				Assert.AreEqual(
					_originalPositions[i],
					bone.localPosition,
					$"{bone.name} localPosition restored bit-exactly.");

				Assert.AreEqual(
					_originalRotations[i],
					bone.localRotation,
					$"{bone.name} localRotation restored bit-exactly.");

				Assert.AreEqual(
					_originalScales[i],
					bone.localScale,
					$"{bone.name} localScale restored bit-exactly.");
			}
		}

		[Test]
		public void End_RestoresTransformsBitExact()
		{
			var session = new PreviewSession();

			session.Begin(_skeleton);

			Assert.IsTrue(session.IsActive);
			Assert.AreSame(session, PreviewSession.Active);

			MutateHierarchy();

			session.End();

			Assert.IsFalse(session.IsActive);
			Assert.IsNull(PreviewSession.Active);

			AssertRestored();
		}

		[Test]
		public void End_SkipsDestroyedTransforms()
		{
			var session = new PreviewSession();

			session.Begin(_skeleton);

			MutateHierarchy();

			// Destroy a child mid-preview: the restore must skip it, not
			// throw, and still restore the survivors.
			UObject.DestroyImmediate(
				_rig.transform.Find("Hips/Spine").gameObject);

			Assert.DoesNotThrow(() => session.End());

			AssertRestored();
		}

		[Test]
		public void DomainShutdown_RestoresAndClears()
		{
			var session = new PreviewSession();

			session.Begin(_skeleton);

			MutateHierarchy();

			// Simulate the assembly-reload / play-mode-exit safety path
			// (registered on beforeAssemblyReload + ExitingEditMode) by
			// calling it directly.
			PreviewSession.RestoreActiveForDomainShutdown();

			Assert.IsFalse(session.IsActive);
			Assert.IsNull(PreviewSession.Active);

			AssertRestored();
		}

		[Test]
		public void End_IsIdempotent()
		{
			var session = new PreviewSession();

			session.Begin(_skeleton);

			MutateHierarchy();

			session.End();

			Assert.DoesNotThrow(() => session.End());

			AssertRestored();
		}

		[Test]
		public void Begin_OnActiveSession_RestoresBeforeReSnapshot()
		{
			var session = new PreviewSession();

			session.Begin(_skeleton);

			MutateHierarchy();

			// Begin on an active session restores first, then re-snapshots
			// — so the second snapshot holds the ORIGINAL pose, and the
			// final End restores it.
			session.Begin(_skeleton);

			Assert.IsTrue(session.IsActive);

			session.End();

			AssertRestored();
		}

		[Test]
		public void Begin_WithNullComponents_SkipsThem()
		{
			var session = new PreviewSession();

			Assert.DoesNotThrow(
				() => session.Begin(null, _skeleton));

			session.End();

			AssertRestored();
		}
	}
}

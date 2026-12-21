using System;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;

using HereticalSolutions.Animation.Unity;

using HereticalSolutions.AnimationRetargeting.Skeleton;

using UnityEngine;

using NQuaternion = System.Numerics.Quaternion;
using NVector3 = System.Numerics.Vector3;

namespace HereticalSolutions.AnimationRetargeting.Unity
{
	/// <summary>
	/// Applies retargeted poses onto a <see cref="RetargetSkeletonComponent"/>'s
	/// hierarchy — either a solved <see cref="PoseState"/> directly, or an
	/// <see cref="AnimationClipData"/> at a time <c>t</c> (sampled through
	/// the Animation family's <see cref="ClipSampler"/> into a
	/// <see cref="UnityClipSink"/> over the hierarchy).
	/// </summary>
	/// <remarks>
	/// <para>
	/// <b>Root channel remap:</b> bone ids follow the
	/// <see cref="RetargetSkeletonComponent"/> convention (the root bone's
	/// id is the root transform's <em>name</em>), while Unity clip paths
	/// address the animated root with the empty path. The clip-apply path
	/// therefore rewrites the root bone's target id to <c>""</c> before
	/// hitting the sink — without the remap the root's channels (which
	/// carry the ground motion under
	/// <c>ERootMotionMode.ExtractToRoot</c>) would silently not bind.
	/// </para>
	/// <para>
	/// <b>Preview hygiene:</b> <see cref="BeginPreview"/> captures the whole
	/// hierarchy's local TRS and restores it on dispose — the
	/// capture-before/restore-after pattern for scrub previews, so a
	/// preview never leaves residual state on the user's scene.
	/// </para>
	/// </remarks>
	public static class PoseApplier
	{
		private static readonly ClipSampler _clipSampler = new ClipSampler();

		/// <summary>
		/// Writes <paramref name="pose"/>'s local TRS onto the component's
		/// hierarchy (every bone of the pose's skeleton, root included).
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="component"/> or <paramref name="pose"/> is
		/// <c>null</c>.
		/// </exception>
		public static void Apply(
			RetargetSkeletonComponent component,
			PoseState pose)
		{
			if (component == null)
			{
				throw new ArgumentNullException(nameof(component));
			}

			component.ApplyPose(pose);
		}

		/// <summary>
		/// Samples <paramref name="clip"/> at <paramref name="time"/>
		/// (clip-local seconds) and writes the evaluated local TRS onto the
		/// component's hierarchy. Channel target ids are bone ids of the
		/// skeleton the clip was baked against; the root bone's id is
		/// remapped to the empty Unity path (see the class remarks).
		/// </summary>
		/// <param name="mask">Optional channel mask (see
		/// <see cref="ClipSampler.Sample"/>).</param>
		/// <param name="weight">Blend weight; below 1 the written values
		/// lerp/slerp from the hierarchy's current values.</param>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="component"/> or <paramref name="clip"/> is
		/// <c>null</c>.
		/// </exception>
		public static void Apply(
			RetargetSkeletonComponent component,
			AnimationClipData clip,
			float time,
			IChannelMask mask = null,
			float weight = 1f)
		{
			if (component == null)
			{
				throw new ArgumentNullException(nameof(component));
			}

			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			Transform root = component.RootTransform;

			var sink = new RootBoneIdRemapSink(
				new UnityClipSink(root),
				root.name);

			_clipSampler.Sample(clip, time, sink, mask, weight);
		}

		/// <summary>
		/// Captures the local TRS of the component's root and every
		/// transform below it (including inactive children) — the
		/// "before" picture of the capture-before/restore-after preview
		/// pattern.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="component"/> is <c>null</c>.
		/// </exception>
		public static PoseSnapshot CaptureSnapshot(
			RetargetSkeletonComponent component)
		{
			if (component == null)
			{
				throw new ArgumentNullException(nameof(component));
			}

			Transform[] hierarchy =
				component.RootTransform.GetComponentsInChildren<Transform>(true);

			var snapshot = new PoseSnapshot
			{
				Transforms = hierarchy,
				Positions = new Vector3[hierarchy.Length],
				Rotations = new Quaternion[hierarchy.Length],
				Scales = new Vector3[hierarchy.Length]
			};

			for (int i = 0; i < hierarchy.Length; i++)
			{
				snapshot.Positions[i] = hierarchy[i].localPosition;
				snapshot.Rotations[i] = hierarchy[i].localRotation;
				snapshot.Scales[i] = hierarchy[i].localScale;
			}

			return snapshot;
		}

		/// <summary>
		/// Restores a snapshot taken by <see cref="CaptureSnapshot"/>.
		/// Transforms destroyed since the capture are skipped.
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="component"/> is <c>null</c>.
		/// </exception>
		public static void RestoreSnapshot(
			RetargetSkeletonComponent component,
			in PoseSnapshot snapshot)
		{
			if (component == null)
			{
				throw new ArgumentNullException(nameof(component));
			}

			Transform[] transforms = snapshot.Transforms;

			if (transforms == null)
			{
				return;
			}

			for (int i = 0; i < transforms.Length; i++)
			{
				Transform bone = transforms[i];

				if (bone == null)
				{
					continue; // Destroyed since the capture (fake-null).
				}

				bone.localPosition = snapshot.Positions[i];
				bone.localRotation = snapshot.Rotations[i];
				bone.localScale = snapshot.Scales[i];
			}
		}

		/// <summary>
		/// Captures the component's hierarchy and returns a scope that
		/// restores it on <see cref="IDisposable.Dispose"/> — the preview
		/// pattern:
		/// <code>
		/// using (PoseApplier.BeginPreview(component))
		/// {
		///     PoseApplier.Apply(component, pose); // scrub writes
		/// } // original hierarchy state restored here
		/// </code>
		/// </summary>
		/// <exception cref="ArgumentNullException">
		/// <paramref name="component"/> is <c>null</c>.
		/// </exception>
		public static PreviewScope BeginPreview(
			RetargetSkeletonComponent component)
		{
			if (component == null)
			{
				throw new ArgumentNullException(nameof(component));
			}

			return new PreviewScope(component, CaptureSnapshot(component));
		}

		/// <summary>
		/// A captured whole-hierarchy local-TRS snapshot (plain data; see
		/// <see cref="CaptureSnapshot"/> / <see cref="RestoreSnapshot"/>).
		/// </summary>
		public struct PoseSnapshot
		{
			/// <summary>The captured transforms (root included).</summary>
			public Transform[] Transforms;

			/// <summary>Local positions, parallel to <see cref="Transforms"/>.</summary>
			public Vector3[] Positions;

			/// <summary>Local rotations, parallel to <see cref="Transforms"/>.</summary>
			public Quaternion[] Rotations;

			/// <summary>Local scales, parallel to <see cref="Transforms"/>.</summary>
			public Vector3[] Scales;
		}

		/// <summary>
		/// Restore-on-dispose scope produced by <see cref="BeginPreview"/>.
		/// </summary>
		public sealed class PreviewScope : IDisposable
		{
			private RetargetSkeletonComponent _component;

			private PoseSnapshot _snapshot;

			private bool _disposed;

			internal PreviewScope(
				RetargetSkeletonComponent component,
				PoseSnapshot snapshot)
			{
				_component = component;
				_snapshot = snapshot;
			}

			/// <summary>
			/// Restores the captured hierarchy state. Idempotent.
			/// </summary>
			public void Dispose()
			{
				if (_disposed)
				{
					return;
				}

				_disposed = true;

				if (_component != null)
				{
					RestoreSnapshot(_component, _snapshot);
				}
			}
		}

		/// <summary>
		/// <see cref="IClipOutputSink"/> decorator that rewrites the root
		/// bone's id to the empty Unity path before delegating (see the
		/// class remarks on the root channel remap).
		/// </summary>
		private sealed class RootBoneIdRemapSink : IClipOutputSink
		{
			private readonly IClipOutputSink _inner;

			private readonly string _rootBoneId;

			internal RootBoneIdRemapSink(IClipOutputSink inner, string rootBoneId)
			{
				_inner = inner;
				_rootBoneId = rootBoneId;
			}

			private string Remap(string targetId)
			{
				return targetId == _rootBoneId ? string.Empty : targetId;
			}

			public void SetLocalPosition(string targetId, in NVector3 value)
			{
				_inner.SetLocalPosition(Remap(targetId), value);
			}

			public void SetLocalRotation(string targetId, in NQuaternion value)
			{
				_inner.SetLocalRotation(Remap(targetId), value);
			}

			public void SetLocalScale(string targetId, in NVector3 value)
			{
				_inner.SetLocalScale(Remap(targetId), value);
			}

			public void SetCustomFloat(string targetId, string property, float value)
			{
				_inner.SetCustomFloat(Remap(targetId), property, value);
			}

			public void SetCustomVec3(string targetId, string property, in NVector3 value)
			{
				_inner.SetCustomVec3(Remap(targetId), property, value);
			}

			public bool TryGetLocalPosition(string targetId, out NVector3 value)
			{
				return _inner.TryGetLocalPosition(Remap(targetId), out value);
			}

			public bool TryGetLocalRotation(string targetId, out NQuaternion value)
			{
				return _inner.TryGetLocalRotation(Remap(targetId), out value);
			}

			public bool TryGetLocalScale(string targetId, out NVector3 value)
			{
				return _inner.TryGetLocalScale(Remap(targetId), out value);
			}

			public bool TryGetCustomFloat(string targetId, string property, out float value)
			{
				return _inner.TryGetCustomFloat(Remap(targetId), property, out value);
			}

			public bool TryGetCustomVec3(string targetId, string property, out NVector3 value)
			{
				return _inner.TryGetCustomVec3(Remap(targetId), property, out value);
			}
		}
	}
}

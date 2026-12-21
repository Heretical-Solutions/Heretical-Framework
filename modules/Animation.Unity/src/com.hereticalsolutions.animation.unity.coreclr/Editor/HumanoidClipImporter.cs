using System;
using System.Collections.Generic;


using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math.Unity;

using UnityEditor;

using UnityEngine;

using NVector3 = System.Numerics.Vector3;
using NQuaternion = System.Numerics.Quaternion;

namespace HereticalSolutions.Animation.Unity.EditorTools
{
	/// <summary>
	/// Best-effort importer of a Unity humanoid <see cref="AnimationClip"/>
	/// into <see cref="AnimationClipData"/>. The clip is sampled
	/// at its frame rate onto a provided reference skeleton hierarchy via
	/// <see cref="AnimationModeSampler"/>; the per-frame local TRS of
	/// every transform is recorded into channels.
	/// </summary>
	/// <remarks>
	/// <b>Approximation:</b> humanoid muscle-space internals are
	/// not public — the import samples the <i>result pose</i> on the
	/// reference skeleton, which depends on that skeleton's avatar
	/// definition. Position channels are additionally affected by muscle
	/// space (scaled translations), so the result is not a faithful
	/// muscle-curve reconstruction; treat the output as re-authored
	/// generic-space animation.
	///
	/// The hierarchy is sampled whole: position/rotation/scale channels
	/// are emitted for the root and every child (including the root at
	/// the "" path), even when a channel is constant — a downstream
	/// <see cref="CurveOps.Reduce"/> pass can strip constant channels if
	/// desired.
	/// </remarks>
	public static class HumanoidClipImporter
	{
		/// <summary>
		/// Imports <paramref name="clip"/> by sampling it onto
		/// <paramref name="referenceSkeleton"/> (a hierarchy with a
		/// humanoid avatar, per <see cref="AnimationModeSampler"/>'s
		/// validation) and recording per-frame local TRS.
		/// </summary>
		/// <param name="clip">The (typically humanoid) clip to import.</param>
		/// <param name="referenceSkeleton">
		/// The hierarchy root the clip is sampled onto.
		/// </param>
		/// <param name="clipName">
		/// Name of the resulting clip data; defaults to the clip's name.
		/// </param>
		/// <exception cref="InvalidOperationException">
		/// The clip is humanoid but the skeleton does not provide a
		/// humanoid avatar (validated before any sampling starts).
		/// </exception>
		public static AnimationClipData Import(
			AnimationClip clip,
			GameObject referenceSkeleton,
			string clipName = null)
		{
			if (clip == null)
			{
				throw new ArgumentNullException(nameof(clip));
			}

			if (referenceSkeleton == null)
			{
				throw new ArgumentNullException(nameof(referenceSkeleton));
			}

			float frameRate = clip.frameRate > 0f
				? clip.frameRate
				: 30f;

			int frameCount = Mathf.Max(
				Mathf.CeilToInt(clip.length * frameRate) + 1,
				1);

			Transform root = referenceSkeleton.transform;

			// Stable, breadth-stable transform list (root included).
			Transform[] transforms =
				referenceSkeleton.GetComponentsInChildren<Transform>(true);

			var positions = new List<NVector3>[transforms.Length];
			var rotations = new List<System.Numerics.Vector4>[transforms.Length];
			var scales = new List<NVector3>[transforms.Length];

			for (int i = 0; i < transforms.Length; i++)
			{
				positions[i] = new List<NVector3>(frameCount);
				rotations[i] = new List<System.Numerics.Vector4>(frameCount);
				scales[i] = new List<NVector3>(frameCount);
			}

			using (var sampler = new AnimationModeSampler(referenceSkeleton, clip))
			{
				for (int frame = 0; frame < frameCount; frame++)
				{
					float time = Mathf.Min(frame / frameRate, clip.length);

					sampler.Sample(time);

					for (int i = 0; i < transforms.Length; i++)
					{
						Transform current = transforms[i];

						positions[i].Add(current.localPosition.ToNumerics());

						NQuaternion rotation = current.localRotation.ToNumerics();

						rotations[i].Add(
							new System.Numerics.Vector4(rotation.X, rotation.Y, rotation.Z, rotation.W));

						scales[i].Add(current.localScale.ToNumerics());
					}
				}
			}

			var channels = new List<AnimationChannel>(transforms.Length * 3);

			for (int i = 0; i < transforms.Length; i++)
			{
				string path = transforms[i] == root
					? string.Empty
					: AnimationUtility.CalculateTransformPath(transforms[i], root);

				channels.Add(
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							path,
							EChannelProperty.LocalPosition),
						Vec3 = BuildVec3Curve(positions[i], frameRate)
					});

				channels.Add(
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							path,
							EChannelProperty.LocalRotation),
						Quat = BuildQuatCurve(rotations[i], frameRate)
					});

				channels.Add(
					new AnimationChannel
					{
						Binding = new ChannelBinding(
							path,
							EChannelProperty.LocalScale),
						Vec3 = BuildVec3Curve(scales[i], frameRate)
					});
			}

			return new AnimationClipData
			{
				Name = clipName ?? clip.name,
				FrameRate = frameRate,
				Duration = clip.length,
				Wrap = clip.isLooping
					? ECurveWrap.Loop
					: ECurveWrap.Clamp,
				Channels = channels.ToArray()
			};
		}

		private static Vec3Curve BuildVec3Curve(
			List<NVector3> values,
			float frameRate)
		{
			var curve = new Vec3Curve();

			for (int i = 0; i < values.Count; i++)
			{
				curve.AddKey(Vec3Key.Auto(i / frameRate, values[i]));
			}

			return curve;
		}

		private static QuatCurve BuildQuatCurve(
			List<System.Numerics.Vector4> values,
			float frameRate)
		{
			var curve = new QuatCurve();

			for (int i = 0; i < values.Count; i++)
			{
				System.Numerics.Vector4 value = values[i];

				NQuaternion quaternion = new NQuaternion(
					value.X, value.Y, value.Z, value.W);

				float lengthSq = quaternion.LengthSquared();

				quaternion = lengthSq > 1e-12f
					? NQuaternion.Normalize(quaternion)
					: System.Numerics.Quaternion.Identity;

				curve.AddKey(QuatKey.Auto(i / frameRate, quaternion));
			}

			CurveContinuity.EnforceQuaternionNeighborhood(curve);

			return curve;
		}
	}
}

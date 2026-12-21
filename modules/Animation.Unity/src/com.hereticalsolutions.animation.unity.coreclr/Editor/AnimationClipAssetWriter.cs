using System;
using System.Collections.Generic;

using HereticalSolutions.Animation.Channels;
using HereticalSolutions.Animation.Clips;
using HereticalSolutions.Animation.Curves;

using HereticalSolutions.Math.Unity;

using UnityEditor;

using UnityEngine;

namespace HereticalSolutions.Animation.Unity.EditorTools
{
	/// <summary>
	/// Writes an <see cref="AnimationClipData"/> to an
	/// <see cref="AnimationClip"/> (optionally persisted via
	/// <see cref="AssetDatabase"/>) using
	/// <see cref="AnimationUtility.SetEditorCurve"/> with explicit
	/// <see cref="EditorCurveBinding"/>s.
	/// </summary>
	/// <remarks>
	/// <b>Rotation export</b> (<see cref="RotationExportMode"/>): the
	/// default is <b>Euler-unrolled</b> — rotations are converted to
	/// Unity euler angles, unwrapped across ±360° jumps via
	/// <see cref="CurveContinuity.EnforceEulerUnroll"/>, and written to
	/// the <c>localEulerAnglesRaw.x/y/z</c> bindings (the curve binding
	/// name Unity's own editor tooling emits for euler-rotation curves;
	/// it maps onto the serialized <c>m_LocalEulerAnglesHint</c>
	/// property). The quaternion alternative writes
	/// <c>m_LocalRotation.x/y/z/w</c> bindings.
	///
	/// <b>Constants pruning:</b> component curves whose values are all
	/// equal (within <see cref="CONSTANT_EPSILON"/>) collapse to a single
	/// key at their first key time (a single-key curve is Unity's
	/// canonical constant representation).
	///
	/// <b>Loop propagation:</b> <see cref="AnimationClipData.Wrap"/> maps
	/// to <see cref="AnimationClipSettings.loopTime"/> via
	/// <see cref="AnimationUtility.GetAnimationClipSettings"/> /
	/// <see cref="AnimationUtility.SetAnimationClipSettings"/>, plus
	/// start/stop times [0, <see cref="AnimationClipData.Duration"/>].
	///
	/// <b>Events:</b> <see cref="ClipEvent"/>s are written via
	/// <see cref="AnimationUtility.SetAnimationEvents"/> with the event id
	/// as the function name.
	///
	/// <b>Custom channels</b> are skipped; use <see cref="TryWrite"/> when
	/// the skipped bindings must be reported.
	/// </remarks>
	public static class AnimationClipAssetWriter
	{
		/// <summary>Serialized binding root for euler rotation curves.</summary>
		public const string LOCAL_EULER_PROPERTY = "localEulerAnglesRaw.";

		/// <summary>Value tolerance for constant-curve detection.</summary>
		private const float CONSTANT_EPSILON = 1e-6f;

		/// <summary>
		/// Builds an in-memory <see cref="AnimationClip"/> from
		/// <paramref name="data"/> without persisting it. Custom channels
		/// are skipped silently.
		/// </summary>
		public static AnimationClip BuildClip(
			AnimationClipData data,
			RotationExportMode rotationMode = RotationExportMode.EulerUnrolled)
		{
			return TryWrite(data, rotationMode, null, out _);
		}

		/// <summary>
		/// Builds an <see cref="AnimationClip"/> from
		/// <paramref name="data"/> and persists it as an asset at
		/// <paramref name="assetPath"/> (an existing file is replaced; a
		/// collision with an unrelated asset at the final path appends
		/// <c>_2</c>, <c>_3</c>, …). Custom channels are skipped silently.
		/// </summary>
		/// <returns>The persisted clip.</returns>
		public static AnimationClip Write(
			AnimationClipData data,
			string assetPath,
			RotationExportMode rotationMode = RotationExportMode.EulerUnrolled)
		{
			return TryWrite(data, rotationMode, assetPath, out _);
		}

		/// <summary>
		/// Builds an <see cref="AnimationClip"/> from
		/// <paramref name="data"/>, optionally persisting it, reporting
		/// the bindings of the skipped channels (custom or malformed).
		/// </summary>
		/// <param name="data">The clip data to convert.</param>
		/// <param name="rotationMode">Rotation export mode.</param>
		/// <param name="assetPath">
		/// Asset path ("Assets/...") to persist at, or <c>null</c> for an
		/// in-memory clip.
		/// </param>
		/// <param name="skippedChannels">
		/// Receives the bindings of the channels that were not written.
		/// </param>
		public static AnimationClip TryWrite(
			AnimationClipData data,
			RotationExportMode rotationMode,
			string assetPath,
			out List<ChannelBinding> skippedChannels)
		{
			if (data == null)
			{
				throw new ArgumentNullException(nameof(data));
			}

			skippedChannels = new List<ChannelBinding>();

			var clip = new AnimationClip
			{
				name = data.Name,
				frameRate = data.FrameRate
			};

			foreach (AnimationChannel channel in data.Channels)
			{
				if (channel == null
					|| !channel.Enabled)
				{
					continue;
				}

				string path = channel.Binding.TargetId ?? string.Empty;

				switch (channel.Binding.Property)
				{
					case EChannelProperty.LocalPosition:

						if (!WriteVec3Channel(
							clip,
							path,
							AnimationClipConverter.LOCAL_POSITION_PROPERTY,
							channel.Vec3))
						{
							skippedChannels.Add(channel.Binding);
						}

						break;

					case EChannelProperty.LocalScale:

						if (!WriteVec3Channel(
							clip,
							path,
							AnimationClipConverter.LOCAL_SCALE_PROPERTY,
							channel.Vec3))
						{
							skippedChannels.Add(channel.Binding);
						}

						break;

					case EChannelProperty.LocalRotation:

						if (!WriteRotationChannel(
							clip,
							path,
							channel.Quat,
							rotationMode))
						{
							skippedChannels.Add(channel.Binding);
						}

						break;

					default: // Custom — host-specific, not convertible here.

						skippedChannels.Add(channel.Binding);

						break;
				}
			}

			WriteSettings(clip, data);

			WriteEvents(clip, data);

			if (assetPath != null)
			{
				Persist(clip, assetPath);
			}

			return clip;
		}

		private static bool WriteVec3Channel(
			AnimationClip clip,
			string path,
			string propertyRoot,
			Vec3Curve curve)
		{
			if (curve == null)
			{
				return false;
			}

			AnimationCurve[] components = AnimationCurveInterop.ToUnity(curve);

			WriteComponentCurve(clip, path, propertyRoot + "x", components[0]);
			WriteComponentCurve(clip, path, propertyRoot + "y", components[1]);
			WriteComponentCurve(clip, path, propertyRoot + "z", components[2]);

			return true;
		}

		private static bool WriteRotationChannel(
			AnimationClip clip,
			string path,
			QuatCurve curve,
			RotationExportMode rotationMode)
		{
			if (curve == null)
			{
				return false;
			}

			if (rotationMode == RotationExportMode.Quaternion)
			{
				AnimationCurve[] components = AnimationCurveInterop.ToUnity(curve);

				WriteComponentCurve(
					clip, path,
					AnimationClipConverter.LOCAL_ROTATION_PROPERTY + "x",
					components[0]);

				WriteComponentCurve(
					clip, path,
					AnimationClipConverter.LOCAL_ROTATION_PROPERTY + "y",
					components[1]);

				WriteComponentCurve(
					clip, path,
					AnimationClipConverter.LOCAL_ROTATION_PROPERTY + "z",
					components[2]);

				WriteComponentCurve(
					clip, path,
					AnimationClipConverter.LOCAL_ROTATION_PROPERTY + "w",
					components[3]);
			}
			else
			{
				AnimationCurve[] components =
					AnimationCurveInterop.ToUnityEuler(curve);

				WriteComponentCurve(
					clip, path, LOCAL_EULER_PROPERTY + "x", components[0]);

				WriteComponentCurve(
					clip, path, LOCAL_EULER_PROPERTY + "y", components[1]);

				WriteComponentCurve(
					clip, path, LOCAL_EULER_PROPERTY + "z", components[2]);
			}

			return true;
		}

		private static void WriteComponentCurve(
			AnimationClip clip,
			string path,
			string propertyName,
			AnimationCurve curve)
		{
			curve = PruneConstants(curve);

			AnimationUtility.SetEditorCurve(
				clip,
				EditorCurveBinding.FloatCurve(path, typeof(Transform), propertyName),
				curve);
		}

		/// <summary>
		/// Collapses a curve whose values are all equal (within
		/// <see cref="CONSTANT_EPSILON"/>) to a single key at its first
		/// key time. Multi-value and empty curves are returned unchanged.
		/// </summary>
		private static AnimationCurve PruneConstants(AnimationCurve curve)
		{
			Keyframe[] keys = curve.keys;

			if (keys.Length <= 1)
			{
				return curve;
			}

			float value = keys[0].value;

			for (int i = 1; i < keys.Length; i++)
			{
				if (Mathf.Abs(keys[i].value - value) > CONSTANT_EPSILON)
				{
					return curve;
				}
			}

			var pruned = new AnimationCurve(
				new Keyframe(keys[0].time, value, 0f, 0f)
				{
					weightedMode = WeightedMode.None
				});

			pruned.preWrapMode = curve.preWrapMode;
			pruned.postWrapMode = curve.postWrapMode;

			return pruned;
		}

		private static void WriteSettings(
			AnimationClip clip,
			AnimationClipData data)
		{
			AnimationClipSettings settings =
				AnimationUtility.GetAnimationClipSettings(clip);

			settings.loopTime = data.Wrap == ECurveWrap.Loop;

			settings.startTime = 0f;
			settings.stopTime = data.Duration;

			AnimationUtility.SetAnimationClipSettings(clip, settings);
		}

		private static void WriteEvents(
			AnimationClip clip,
			AnimationClipData data)
		{
			if (data.Events == null)
			{
				return;
			}

			var events = new AnimationEvent[data.Events.Length];

			for (int i = 0; i < events.Length; i++)
			{
				ClipEvent source = data.Events[i];

				events[i] = new AnimationEvent
				{
					time = source.Time,
					functionName = source.Id,
					floatParameter = source.FloatParam,
					stringParameter = source.StringParam ?? string.Empty
				};
			}

			AnimationUtility.SetAnimationEvents(clip, events);
		}

		private static void Persist(AnimationClip clip, string assetPath)
		{
			EnsureAssetFolder(assetPath);

			string finalPath = assetPath;

			if (AssetDatabase.LoadAssetAtPath<AnimationClip>(finalPath) != null)
			{
				// Same-type asset: replaced in place (no suffix needed).
			}
			else
			{
				int suffix = 2;

				while (AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(finalPath) != null)
				{
					finalPath = InsertSuffix(assetPath, suffix);

					suffix++;
				}
			}

			if (finalPath != assetPath)
			{
				clip.name = System.IO.Path.GetFileNameWithoutExtension(finalPath);
			}

			AssetDatabase.CreateAsset(clip, finalPath);

			AssetDatabase.SaveAssets();
		}

		private static string InsertSuffix(string assetPath, int suffix)
		{
			string directory = System.IO.Path
				.GetDirectoryName(assetPath)
				.Replace('\\', '/');

			string fileName = System.IO.Path.GetFileNameWithoutExtension(assetPath);

			string extension = System.IO.Path.GetExtension(assetPath);

			return $"{directory}/{fileName}_{suffix}{extension}";
		}

		private static void EnsureAssetFolder(string assetPath)
		{
			string directory = System.IO.Path
				.GetDirectoryName(assetPath)
				.Replace('\\', '/');

			if (!string.IsNullOrEmpty(directory))
			{
				EnsureFolder(directory);
			}
		}

		private static void EnsureFolder(string folder)
		{
			if (AssetDatabase.IsValidFolder(folder))
			{
				return;
			}

			int lastSlash = folder.LastIndexOf('/');

			string parent = lastSlash > 0
				? folder.Substring(0, lastSlash)
				: "Assets";

			string leaf = lastSlash > 0
				? folder.Substring(lastSlash + 1)
				: folder;

			EnsureFolder(parent);

			if (!AssetDatabase.IsValidFolder(folder))
			{
				AssetDatabase.CreateFolder(parent, leaf);
			}
		}
	}
}

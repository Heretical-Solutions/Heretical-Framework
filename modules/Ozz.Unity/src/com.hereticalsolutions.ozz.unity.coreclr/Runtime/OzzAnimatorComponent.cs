using System.Collections.Generic;
using UnityEngine;
using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Drives skeletal animation from an <see cref="OzzSkeletonAsset"/> and a
	/// set of <see cref="OzzAnimationAsset"/> layers. Owns an
	/// <see cref="OzzAnimationPlayer"/> and pushes the result to an optional
	/// <see cref="OzzBoneTransformDriver"/> (and, later, a skinned-mesh path).
	/// </summary>
	[DisallowMultipleComponent]
	public class OzzAnimatorComponent : MonoBehaviour
	{
		[Header("Skeleton")]
		[SerializeField] private OzzSkeletonAsset skeleton;

		[Header("Layers (base blend)")]
		[SerializeField] private OzzAnimLayerEntry[] layers = System.Array.Empty<OzzAnimLayerEntry>();

		[Header("Additive layers")]
		[SerializeField] private OzzAnimLayerEntry[] additiveLayers = System.Array.Empty<OzzAnimLayerEntry>();

		[Header("Output")]
		[SerializeField] private OzzBoneTransformDriver boneDriver;
		[SerializeField] private bool applyRootMotion;
		[SerializeField] private Transform rootBoneOverride;

		private OzzAnimationPlayer player;
		private float[] trackSampleBuf = new float[4];
		private bool started;

		public OzzSkeletonAsset Skeleton => skeleton;
		public OzzAnimationPlayer Player => player;

		private void Awake()
		{
			if (boneDriver == null) boneDriver = GetComponent<OzzBoneTransformDriver>();
		}

		private void Start()
		{
			if (started) return;
			if (skeleton == null)
			{
				Debug.LogError($"[{nameof(OzzAnimatorComponent)}] {name}: no skeleton assigned", this);
				return;
			}
			try
			{
				var skelHandle = skeleton.Handle;
				player = new OzzAnimationPlayer(skelHandle);
				foreach (var e in layers)
					if (e != null && e.clip != null)
						player.AddLayer(e.clip.AnimationHandle, e.weight, e.loop, e.speed);
				foreach (var e in additiveLayers)
					if (e != null && e.clip != null)
						player.AddAdditiveLayer(e.clip.AnimationHandle, e.weight, e.speed);
			}
			catch (System.Exception ex)
			{
				Debug.LogException(ex, this);
				enabled = false;
				return;
			}
			started = true;
		}

		private void Update()
		{
			if (!started || player == null) return;
			try
			{
				player.Update(Time.deltaTime);
				if (boneDriver != null)
					boneDriver.ApplyModels(player.Buffers.ModelsFlat, player.NumJoints);
			}
			catch (System.Exception ex)
			{
				Debug.LogException(ex, this);
				enabled = false;
			}
		}

		private void OnDestroy()
		{
			player?.Dispose();
			player = null;
		}

		// ---- Public control API ----

		public void SetLayerWeight(int index, float weight) =>
			player?.SetLayerWeight(index, weight);

		public void SetAdditiveLayerWeight(int index, float weight) =>
			player?.SetAdditiveLayerWeight(index, weight);

		public float GetLayerTimeRatio(int index) =>
			player?.GetLayerTimeRatio(index) ?? 0f;

		public void SetLayerTimeRatio(int index, float ratio) =>
			player?.SetLayerTimeRatio(index, ratio);

		/// <summary>Samples a user-track asset at its current playhead ratio.
		/// Returns the 4-float sample. Track-only assets.</summary>
		public float[] SampleTrack(OzzAnimationAsset trackAsset, float ratio)
		{
			if (trackAsset == null || !trackAsset.IsTrack) return null;
			trackAsset.SampleTrack(ratio, trackSampleBuf);
			return trackSampleBuf;
		}
	}

	/// <summary>Serialized layer entry: a clip + blend weight + loop/speed.</summary>
	[System.Serializable]
	public sealed class OzzAnimLayerEntry
	{
		public OzzAnimationAsset clip;
		[Range(0f, 1f)] public float weight = 1f;
		public bool loop = true;
		public float speed = 1f;
	}
}

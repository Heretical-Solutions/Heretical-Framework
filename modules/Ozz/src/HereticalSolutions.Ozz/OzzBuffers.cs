using OzzC;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Reusable scratch buffers for the ozz per-frame pipeline. Each animated
	/// instance owns one set; buffers are sized to the skeleton joint count and
	/// reused every frame to avoid per-frame GC allocations.
	///
	/// Buffer-length contracts (from ozz_c.h):
	/// - <c>ozzc_sampling_job</c> / <c>ozzc_blending_job</c> /
	///   <c>ozzc_local_to_model_job</c>: <c>num_joints()</c> entries (AoS).
	/// - <c>ozzc_float4x4_from_affine</c> / <c>ozzc_float4x4_mul</c> /
	///   <c>ozzc_float4x4_invert</c>: operate on <c>ozzc_Float4x4[]</c> whose
	///   length is the matrix count (typically <c>num_joints()</c> for
	///   model/skin matrices).
	/// </summary>
	public sealed class OzzBuffers
	{
		/// <summary>Local-space transforms, length = NumJoints. Output of
		/// sampling and blending; input to local-to-model.</summary>
		public ozzc_Transform[] Locals { get; private set; }

		/// <summary>Model-space matrices as a flat column-major float buffer,
		/// length = NumJoints * 16. Output of local-to-model. This is a flat
		/// <c>float[]</c> rather than <c>ozzc_Float4x4[]</c> because the
		/// generated <c>ozzc_Float4x4</c> uses a <c>float[] cols</c> reference
		/// field, which cannot receive native output via pinning (the native
		/// call would overwrite the object references, not inline floats).
		/// Read element (r,c) of joint j as <c>ModelsFlat[j*16 + c*4 + r]</c>.</summary>
		public float[] ModelsFlat { get; private set; }

		/// <summary>Skin-pose matrices (model * inverse-bind), flat column-major,
		/// length = NumJoints * 16. Uploaded to the skinned-mesh shader.</summary>
		public float[] SkinMatricesFlat { get; private set; }

		/// <summary>Rest-pose local transforms, length = NumJoints. Cached
		/// from the skeleton once; input as <c>rest_pose</c> to blending.</summary>
		public ozzc_Transform[] RestPoses { get; private set; }

		public int NumJoints { get; private set; }

		public OzzBuffers(int numJoints)
		{
			Resize(numJoints);
		}

		/// <summary>Reallocates all buffers to <paramref name="numJoints"/>.
		/// Call when the skeleton changes. Does not refill
		/// <see cref="RestPoses"/> — the caller must do that.</summary>
		public void Resize(int numJoints)
		{
			NumJoints = numJoints;
			Locals = new ozzc_Transform[numJoints];
			ModelsFlat = new float[numJoints * 16];
			SkinMatricesFlat = new float[numJoints * 16];
			RestPoses = new ozzc_Transform[numJoints];
		}

		/// <summary>Fills <see cref="RestPoses"/> from the skeleton and caches
		/// them. Call once after creation/resize.</summary>
		public void CacheRestPoses(OzzSkeletonHandle skeleton)
		{
			skeleton.RestPoses(RestPoses);
		}
	}

	/// <summary>
	/// A sampling layer slot: one animation clip plus its per-layer locals
	/// buffer, weight, current time ratio, loop/speed flags. Owned by the
	/// player; the locals buffer is reused across frames.
	/// </summary>
	public sealed class OzzPlaybackLayer
	{
		public OzzAnimationHandle Animation;

		/// <summary>Blend weight, 0..1. Negative or >1 allowed by ozz for
		/// additive layers.</summary>
		public float Weight;

		/// <summary>Current playhead in 0..1 of the clip duration.</summary>
		public float TimeRatio;

		public float Speed = 1f;

		public bool Loop = true;

		/// <summary>True for an additive layer (blended into the additive slot
		/// of <c>ozzc_blending_job</c>).</summary>
		public bool Additive;

		/// <summary>Per-layer sampled locals, length = NumJoints. Reused across
		/// frames.</summary>
		public ozzc_Transform[] Locals;

		public OzzPlaybackLayer(int numJoints)
		{
			Locals = new ozzc_Transform[numJoints];
		}

		public void Resize(int numJoints)
		{
			if (Locals == null || Locals.Length != numJoints)
				Locals = new ozzc_Transform[numJoints];
		}
	}
}

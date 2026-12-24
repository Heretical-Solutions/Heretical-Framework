using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using OzzC;
using UnityEngine;

namespace HereticalSolutions.Ozz.Runtime
{
	/// <summary>
	/// Per-frame skeletal-animation orchestrator. Pure C# (no MonoBehaviour)
	/// so it can be driven from any host and unit-tested in isolation.
	///
	/// Pipeline each <see cref="Update"/>:
	/// 1. advance each layer's time ratio;
	/// 2. sample each layer's animation into its locals buffer;
	/// 3. blend layers (base + additive) into the shared locals buffer;
	/// 4. local-to-model into the models buffer;
	/// (skin matrices / IK / tracks are done by the host after Update).
	///
	/// Threading: one <see cref="OzzSamplingContextHandle"/> per player; each
	/// player is single-threaded. Multiple players may run in parallel if each
	/// owns its own context and buffers (per ozz_c.h).
	/// </summary>
	public sealed class OzzAnimationPlayer : IDisposable
	{
		private readonly OzzSkeletonHandle skeleton;
		private readonly OzzBuffers buffers;
		private readonly List<OzzPlaybackLayer> layers = new List<OzzPlaybackLayer>();
		private readonly List<OzzPlaybackLayer> additiveLayers = new List<OzzPlaybackLayer>();
		private OzzSamplingContextHandle samplingCtx;
		private int samplingCtxCapacity;
		private bool disposed;

		private readonly IOzzLogger logger;

		public OzzSkeletonHandle Skeleton => skeleton;
		public OzzBuffers Buffers => buffers;
		public int NumJoints => buffers.NumJoints;
		public IReadOnlyList<OzzPlaybackLayer> Layers => layers;
		public IReadOnlyList<OzzPlaybackLayer> AdditiveLayers => additiveLayers;

		public OzzAnimationPlayer(OzzSkeletonHandle skeleton, IOzzLogger logger = null)
		{
			if (!skeleton.IsValid)
				throw new ArgumentException("Skeleton handle is invalid", nameof(skeleton));
			this.skeleton = skeleton;
			this.logger = logger ?? NullOzzLogger.Instance;
			int n = skeleton.NumJoints;
			buffers = new OzzBuffers(n);
			buffers.CacheRestPoses(skeleton);
			EnsureSamplingContext(8);
		}

		/// <summary>Adds a base blend layer playing <paramref name="anim"/>.
		/// Returns the layer index (use <see cref="SetLayerWeight"/> /
		/// <see cref="SetLayerTimeRatio"/> to drive it).</summary>
		public int AddLayer(OzzAnimationHandle anim, float weight = 1f,
			bool loop = true, float speed = 1f)
		{
			if (!anim.IsValid)
				throw new ArgumentException("Animation handle is invalid", nameof(anim));
			var layer = new OzzPlaybackLayer(NumJoints)
			{
				Animation = anim,
				Weight = weight,
				Loop = loop,
				Speed = speed
			};
			layers.Add(layer);
			EnsureSamplingContext(System.Math.Max(samplingCtxCapacity, anim.NumTracks));
			return layers.Count - 1;
		}

		/// <summary>Adds an additive blend layer.</summary>
		public int AddAdditiveLayer(OzzAnimationHandle anim, float weight = 1f,
			float speed = 1f)
		{
			if (!anim.IsValid)
				throw new ArgumentException("Animation handle is invalid", nameof(anim));
			var layer = new OzzPlaybackLayer(NumJoints)
			{
				Animation = anim,
				Weight = weight,
				Loop = true,
				Speed = speed,
				Additive = true
			};
			additiveLayers.Add(layer);
			EnsureSamplingContext(System.Math.Max(samplingCtxCapacity, anim.NumTracks));
			return additiveLayers.Count - 1;
		}

		public void SetLayerWeight(int index, float weight)
		{
			if (index >= 0 && index < layers.Count) layers[index].Weight = weight;
		}

		public void SetAdditiveLayerWeight(int index, float weight)
		{
			if (index >= 0 && index < additiveLayers.Count)
				additiveLayers[index].Weight = weight;
		}

		public void SetLayerTimeRatio(int index, float ratio)
		{
			if (index >= 0 && index < layers.Count) layers[index].TimeRatio = ratio;
		}

		public float GetLayerTimeRatio(int index) =>
			(index >= 0 && index < layers.Count) ? layers[index].TimeRatio : 0f;

		/// <summary>Reads joint <paramref name="joint"/>'s model-space matrix
		/// from <see cref="OzzBuffers.ModelsFlat"/> (column-major, 16 floats per
		/// joint). Call after <see cref="Update"/>.</summary>
		public Matrix4x4 GetModelMatrix(int joint)
		{
			var f = buffers.ModelsFlat;
			int b = joint * 16;
			var m = Matrix4x4.identity;
			for (int c = 0; c < 4; c++)
				for (int r = 0; r < 4; r++)
					m[r, c] = f[b + c * 4 + r];
			return m;
		}

		/// <summary>Main per-frame step. Advances time, samples, blends, and runs
		/// local-to-model. After this returns, <see cref="OzzBuffers.ModelsFlat"/>
		/// holds the model-space matrices ready for skinning / bone driving. Read a joint's matrix via <see cref="GetModelMatrix"/>.</summary>
		/// <param name="dt">Delta time in seconds.</param>
		/// <param name="rootTransform">Optional root world matrix; null = identity.
		/// Applied as the <c>root</c> argument to local-to-model.</param>
		public void Update(float dt, ozzc_Float4x4? rootTransform = null)
		{
			ThrowIfDisposed();
			// 1. Advance ratios + sample each base layer.
			foreach (var layer in layers)
				SampleLayer(layer, dt);
			foreach (var layer in additiveLayers)
				SampleLayer(layer, dt);

			// 2. Blend base + additive into buffers.Locals.
			if (layers.Count == 0 && additiveLayers.Count == 0)
			{
				Array.Copy(buffers.RestPoses, buffers.Locals, NumJoints);
			}
			else
			{
				BlendLayers();
			}

			// 3. Local-to-model. Use the OzzNative IntPtr overload: the OzzC
			// array overload takes ozzc_Float4x4[] whose float[] cols field does
			// not marshal by value (would SIGSEGV). Pin the buffers here.
			// root may be IntPtr.Zero (identity).
			ozzc_Float4x4[] rootArr = rootTransform.HasValue
				? new ozzc_Float4x4[] { rootTransform.Value }
				: null;
			IntPtr skelPtr = skeleton.Ptr;
			GCHandle rootPin = default;
			IntPtr rootPtr = IntPtr.Zero;
			if (rootArr != null)
			{
				rootPin = GCHandle.Alloc(rootArr, GCHandleType.Pinned);
				rootPtr = rootPin.AddrOfPinnedObject();
			}
			try
			{
				MarshalUtils.WithPinned(buffers.Locals, localsPtr =>
				MarshalUtils.WithPinned(buffers.ModelsFlat, modelsPtr =>
				{
					var r = OzzNative.ozzc_local_to_model_job(
						skelPtr, localsPtr, rootPtr,
						0, NumJoints, 0, modelsPtr);
					if (r != ozzc_Result.OZZC_OK)
						logger.LogError($"ozzc_local_to_model_job failed: {r}");
				}));
			}
			finally
			{
				if (rootArr != null) rootPin.Free();
			}
		}

		private void SampleLayer(OzzPlaybackLayer layer, float dt)
		{
			var anim = layer.Animation;
			if (!anim.IsValid) return;
			float dur = anim.Duration;
			if (dur > 0f && layer.Speed != 0f)
			{
				layer.TimeRatio += (dt * layer.Speed) / dur;
				if (layer.Loop)
				{
					layer.TimeRatio = layer.TimeRatio % 1f;
					if (layer.TimeRatio < 0f) layer.TimeRatio += 1f;
				}
				else
				{
					if (layer.TimeRatio > 1f) layer.TimeRatio = 1f;
					if (layer.TimeRatio < 0f) layer.TimeRatio = 0f;
				}
			}
			// ozzc_sampling_job takes the out_locals array directly; the
			// marshaler pins it. anim and ctx are IntPtr handles.
			var r = OzzC.NativeMethods.ozzc_sampling_job(
				anim.Ptr, layer.TimeRatio, samplingCtx.Ptr, layer.Locals);
			if (r != ozzc_Result.OZZC_OK)
				logger.LogError($"ozzc_sampling_job failed: {r}");
		}

		private void BlendLayers()
		{
			// Build native BlendLayerN[] for base and additive, pinned, then call.
			BlendInto(buffers.Locals, layers, additiveLayers, buffers.RestPoses);
		}

		private void BlendInto(
			ozzc_Transform[] outLocals,
			List<OzzPlaybackLayer> baseLayers,
			List<OzzPlaybackLayer> addLayers,
			ozzc_Transform[] restPoses)
		{
			int n = NumJoints;
			// Pack base layers.
			OzzNative.BlendLayerN[] baseN = null;
			GCHandle[] basePins = null;
			IntPtr basePtr = IntPtr.Zero;
			int numBase = baseLayers.Count;
			if (numBase > 0)
			{
				baseN = new OzzNative.BlendLayerN[numBase];
				basePins = new GCHandle[numBase];
				for (int i = 0; i < numBase; i++)
				{
					var l = baseLayers[i];
					basePins[i] = GCHandle.Alloc(l.Locals, GCHandleType.Pinned);
					baseN[i] = new OzzNative.BlendLayerN
					{
						weight = l.Weight,
						transform = basePins[i].AddrOfPinnedObject()
					};
				}
			}

			OzzNative.BlendLayerN[] addN = null;
			GCHandle[] addPins = null;
			IntPtr addPtr = IntPtr.Zero;
			int numAdd = addLayers.Count;
			if (numAdd > 0)
			{
				addN = new OzzNative.BlendLayerN[numAdd];
				addPins = new GCHandle[numAdd];
				for (int i = 0; i < numAdd; i++)
				{
					var l = addLayers[i];
					addPins[i] = GCHandle.Alloc(l.Locals, GCHandleType.Pinned);
					addN[i] = new OzzNative.BlendLayerN
					{
						weight = l.Weight,
						transform = addPins[i].AddrOfPinnedObject()
					};
				}
			}

			GCHandle baseNPin = default, addNPin = default;
			if (baseN != null) baseNPin = GCHandle.Alloc(baseN, GCHandleType.Pinned);
			if (addN != null) addNPin = GCHandle.Alloc(addN, GCHandleType.Pinned);
			try
			{
				basePtr = baseN != null ? baseNPin.AddrOfPinnedObject() : IntPtr.Zero;
				addPtr = addN != null ? addNPin.AddrOfPinnedObject() : IntPtr.Zero;
				MarshalUtils.WithPinned(restPoses, restPtr =>
				{
					MarshalUtils.WithPinned(outLocals, outPtr =>
					{
						var r = OzzNative.ozzc_blending_job(
							n, basePtr, numBase, addPtr, numAdd,
							restPtr, 0.1f, outPtr);
						if (r != ozzc_Result.OZZC_OK)
							logger.LogError($"ozzc_blending_job failed: {r}");
					});
				});
			}
			finally
			{
				if (baseN != null) baseNPin.Free();
				if (addN != null) addNPin.Free();
				if (basePins != null) for (int i = 0; i < basePins.Length; i++) basePins[i].Free();
				if (addPins != null) for (int i = 0; i < addPins.Length; i++) addPins[i].Free();
			}
		}

		/// <summary>Computes skin-pose matrices: <c>SkinMatrices[i] =
		/// Models[i] * InverseBind[i]</c>. TODO: not yet implemented — the
		/// inverse-bind source and the per-joint matrix math need the flat
		/// buffer approach used by <see cref="GetModelMatrix"/>. The skinning
		/// matrices live in <see cref="OzzBuffers.SkinMatricesFlat"/>.</summary>
		public void ComputeSkinMatrices(ozzc_Float4x4[] inverseBind)
		{
			throw new NotImplementedException(
				"ComputeSkinMatrices is not yet wired (skin matrices use flat " +
				"float[] buffers; inverse-bind source TODO). See PROGRESS.md §7.");
		}

		private void EnsureSamplingContext(int maxTracks)
		{
			if (maxTracks <= samplingCtxCapacity && samplingCtx.IsValid) return;
			int target = System.Math.Max(maxTracks, samplingCtxCapacity * 2);
			if (!samplingCtx.IsValid)
			{
				samplingCtx = new OzzSamplingContextHandle(
					OzzC.NativeMethods.ozzc_sampling_context_create(target));
				samplingCtxCapacity = target;
			}
			else
			{
				samplingCtx.Resize(target);
				samplingCtxCapacity = target;
			}
		}

		private void ThrowIfDisposed()
		{
			if (disposed) throw new ObjectDisposedException(nameof(OzzAnimationPlayer));
		}

		public void Dispose()
		{
			if (disposed) return;
			samplingCtx.Destroy();
			samplingCtx = default;
			disposed = true;
		}
	}
}

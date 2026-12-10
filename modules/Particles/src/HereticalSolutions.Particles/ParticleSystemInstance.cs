using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The live, transport-controllable particle system instance. Host pumps
	/// <see cref="Tick"/> from Update and <see cref="EmitRenderCommands"/> from Render.
	/// Simulation advances on a fixed-step accumulator so Play, Simulate, and Rewind all
	/// share one deterministic integrator (Rewind = reset to seed + re-simulate to t).
	/// Instance-scoped; no mutable statics, no background threads.
	/// </summary>
	public sealed class ParticleSystemInstance : IParticleSystemInstance
	{
		private readonly ParticleSystemSettings settings;
		private readonly ParticleEmitterRuntime emitter;
		private readonly ParticleBufferView bufferView;
		private readonly ParticleSystemStats stats = new ParticleSystemStats();

		private readonly float fixedStep;
		private readonly uint initialSeed;

		private ParticleRng rng;
		private ParticlePlaybackState state = ParticlePlaybackState.Stopped;
		private float time;
		private float accumulator;
		private float timeScale = 1f;
		private ParticleEmitterTransform emitterTransform;
		private readonly Stopwatch tickWatch = new Stopwatch();
		private bool disposed;

		/// <inheritdoc/>
		public event System.Action OnStarted;

		/// <inheritdoc/>
		public event System.Action OnStopped;

		/// <inheritdoc/>
		public event System.Action<int> OnParticlesDied;

		/// <inheritdoc/>
		public event System.Action OnPoolExhausted;

		/// <inheritdoc/>
		public float TimeScale
		{
			get { return timeScale; }
			set { timeScale = value < 0f ? 0f : value; }
		}

		// CPU-expand scratch, created lazily on the first CPU-path EmitRenderCommands.
		private ParticleCpuExpander cpuExpander;

		// Mesh-mode CPU-expand scratch, created lazily when RenderMode == Mesh.
		private ParticleMeshExpander meshExpander;

		// Sub-emitter children (created lazily on Play when the module is enabled).
		private List<SubEmitterChild> subEmitterChildren;

		public ParticleSystemInstance(ParticleSystemSettings settings)
		{
			if (settings == null)
				throw new System.ArgumentNullException(nameof(settings));

			if (!settings.Validate(out string reason))
				throw new System.ArgumentException(reason, nameof(settings));

			this.settings = settings;
			fixedStep = 1f / settings.Main.FixedStepHz;
			initialSeed = settings.Main.RandomSeed;
			rng = new ParticleRng(initialSeed);
			emitterTransform = ParticleEmitterTransform.FromPosition(settings.Main.EmitterPosition);

			emitter = new ParticleEmitterRuntime(settings);
			bufferView = new ParticleBufferView(emitter.Pool);
		}

		public ParticlePlaybackState State
		{
			get { return state; }
		}

		public ParticleExecutionMode ExecutionMode
		{
			get { return ParticleExecutionMode.Cpu; }
		}

		public bool SupportsDeterministicRewind
		{
			get { return true; } // CPU path: Rewind is exact (reset to seed + re-simulate).
		}

		public float Time
		{
			get { return time; }
		}

		public bool IsAlive
		{
			get { return state == ParticlePlaybackState.Playing || emitter.Pool.AliveCount > 0; }
		}

		public IParticleSystemStats Stats
		{
			get { return stats; }
		}

		/// <inheritdoc/>
		public ParticleBounds Bounds
		{
			get { return new ParticleBounds(emitter.BoundsMin, emitter.BoundsMax); }
		}

		public IParticleBufferView Buffer
		{
			get { return bufferView; }
		}

		private static readonly IParticleSystemInstance[] NoChildren = new IParticleSystemInstance[0];
		private readonly List<IParticleSystemInstance> subEmitterChildrenView = new List<IParticleSystemInstance>();

		/// <summary>Live sub-emitter child instances for the host to render.</summary>
		public System.Collections.Generic.IReadOnlyList<IParticleSystemInstance> SubEmitterChildren
		{
			get
			{
				if (subEmitterChildren == null || subEmitterChildren.Count == 0)
					return NoChildren;

				subEmitterChildrenView.Clear();
				foreach (var child in subEmitterChildren)
					subEmitterChildrenView.Add(child.Instance);
				return subEmitterChildrenView;
			}
		}

		public void Play()
		{
			if (state == ParticlePlaybackState.Paused)
			{
				state = ParticlePlaybackState.Playing;
				return;
			}

			// Fresh start: reset clock, RNG, and pool.
			time = 0f;
			accumulator = 0f;
			rng = new ParticleRng(initialSeed);
			emitter.Pool.ClearAll();
			// Keep the emitter transform as-is (host may have moved it since construction).
			state = ParticlePlaybackState.Playing;

			if (settings.Main.Prewarm)
				Simulate(settings.Main.Duration, fixedStep);

			SyncStatsFromPool();
			OnStarted?.Invoke();
		}

		public void Pause()
		{
			if (state == ParticlePlaybackState.Playing)
				state = ParticlePlaybackState.Paused;
		}

		/// <summary>
		/// Update the emitter's world transform. Hosts call this every frame from their
		/// transform so moving/rotating/scaling the emitter is reflected in simulation and
		/// rendering. Drives spawn placement, emitter-velocity (rate-over-distance,
		/// inherit-velocity), and the localToWorld matrix for local-space rendering.
		/// </summary>
		public void SetEmitterTransform(in ParticleEmitterTransform transform)
		{
			emitterTransform = transform;
		}

		/// <summary>The emitter transform currently used by the simulation.</summary>
		public ParticleEmitterTransform CurrentEmitterTransform
		{
			get { return emitterTransform; }
		}

		/// <summary>
		/// Mesh source resolver for <see cref="ParticleRenderMode.Mesh"/>. Set by the host
		/// driver (e.g. the Unity mesh registry). Null when no mesh provider is available.
		/// </summary>
		public IParticleMeshProvider MeshProvider { get; set; }

		/// <summary>
		/// Apply new settings. If the change is non-structural (no module toggles, same
		/// capacity/space/step/seed), the values are hot-applied in place with no rebuild —
		/// they take effect next tick. If structural, the instance must be rebuilt by the
		/// host; this returns true and does NOT apply them (so the host can decide).
		/// </summary>
		/// <returns>True if the change is structural and a rebuild is required.</returns>
		public bool ApplyHotSettings(ParticleSystemSettings newSettings)
		{
			if (newSettings == null)
				throw new System.ArgumentNullException(nameof(newSettings));

			if (ParticleSettingsDiff.RequiresRebuild(settings, newSettings))
				return true;

			ParticleSettingsDiff.ApplyHotValues(settings, newSettings);
			return false;
		}

		public void Stop(bool clearParticles)
		{
			state = ParticlePlaybackState.Stopped;
			if (clearParticles)
				emitter.Pool.ClearAll();

			time = 0f;
			accumulator = 0f;
			rng = new ParticleRng(initialSeed);

			SyncStatsFromPool();
			OnStopped?.Invoke();
		}

		public void Rewind(float toTime = 0f)
		{
			// Deterministic re-simulation: reset and fast-forward on the fixed step.
			time = 0f;
			accumulator = 0f;
			rng = new ParticleRng(initialSeed);
			emitter.Pool.ClearAll();

			if (toTime > 0f)
				Simulate(toTime, fixedStep);

			if (state == ParticlePlaybackState.Stopped)
				state = ParticlePlaybackState.Paused;
		}

		public void Simulate(float toTime, float step)
		{
			if (step <= 0f)
				step = fixedStep;

			float target = time + toTime;
			while (time < target - 1e-6f)
			{
				StepOnce(step);
			}
		}

		public void Tick(float deltaTime)
		{
			if (state != ParticlePlaybackState.Playing)
				return;

			tickWatch.Restart();

			// TimeScale scales the delta fed into the accumulator (playback speed).
			accumulator += deltaTime * timeScale;

			// Clamp runaway accumulation (e.g. after a breakpoint) to avoid a spiral of
			// death; a configurable cap could be added to settings later.
			float maxAccumulated = fixedStep * 8f;
			if (accumulator > maxAccumulated)
				accumulator = maxAccumulated;

			while (accumulator >= fixedStep)
			{
				StepOnce(fixedStep);
				accumulator -= fixedStep;
			}

			tickWatch.Stop();
			stats.LastTickMicros = tickWatch.ElapsedTicks * 1000000L / Stopwatch.Frequency;
		}

		private void StepOnce(float dt)
		{
			// Advance the simulated clock and run the emitter's fixed step. The emitter
			// owns the emission budget (rate/distance/bursts); looping-vs-done gating is
			// handled there via cycle time.
			time += dt;

			emitter.SimulateStep(dt, time, in emitterTransform, ref rng);

			stats.TicksSimulated++;
			stats.SpawnedThisTick = emitter.SpawnedThisTick;
			stats.KilledThisTick = emitter.KilledThisTick;
			stats.DroppedOnOverflow = emitter.DroppedOnOverflow;
			SyncStatsFromPool();

			// Lifecycle events.
			if (emitter.KilledThisTick > 0)
				OnParticlesDied?.Invoke(emitter.KilledThisTick);
			if (emitter.DroppedOnOverflow > 0)
				OnPoolExhausted?.Invoke();

			// Sub-emitters: fire children at the trigger positions captured this step, then
			// advance each child on the same fixed step (keeping them in lockstep).
			FireSubEmitters();
			PumpSubEmitterChildren(dt);
		}

		/// <summary>A live child sub-emitter instance plus its binding.</summary>
		private sealed class SubEmitterChild
		{
			public ParticleSystemInstance Instance;
			public SubEmitterBinding Binding;
		}

		private void EnsureSubEmitterChildren()
		{
			if (subEmitterChildren != null)
				return;

			subEmitterChildren = new List<SubEmitterChild>();
			if (!settings.SubEmitters.Enabled || settings.SubEmitters.Bindings == null)
				return;

			foreach (var binding in settings.SubEmitters.Bindings)
			{
				if (binding?.Child == null)
					continue;

				var childSettings = binding.Child;
				// Children run single-shot (non-looping) bursts by default for triggers.
				childSettings.Main.Looping = false;

				var child = new ParticleSystemInstance(childSettings);
				subEmitterChildren.Add(new SubEmitterChild { Instance = child, Binding = binding });
			}
		}

		private void FireSubEmitters()
		{
			EnsureSubEmitterChildren();
			if (subEmitterChildren.Count == 0)
				return;

			foreach (var child in subEmitterChildren)
			{
				var positions = child.Binding.Trigger == SubEmitterTrigger.OnDeath
					? emitter.DeathPositions
					: emitter.BirthPositions;

				if (positions.Count == 0)
					continue;

				foreach (var pos in positions)
				{
					// Position the child at the trigger point and fire a burst.
					child.Instance.SetEmitterTransform(
						ParticleEmitterTransform.FromPosition(pos));
					child.Instance.Stop(true);
					child.Instance.Play();
				}
			}
		}

		private void PumpSubEmitterChildren(float dt)
		{
			if (subEmitterChildren == null)
				return;

			foreach (var child in subEmitterChildren)
				child.Instance.Tick(dt);
		}

		private void SyncStatsFromPool()
		{
			stats.AliveCount = emitter.Pool.AliveCount;
			stats.PoolCapacity = emitter.Pool.Capacity;
			stats.PoolBytes = emitter.Pool.PoolBytes;
		}

		public void EmitRenderCommands(in ParticleRenderContext ctx, IParticleRenderCommandBuffer sink)
		{
			if (sink == null || !settings.Renderer.Enabled)
				return;

			var pool = emitter.Pool;
			if (pool.AliveCount == 0)
				return;

			if (sink.SupportsGpuExpansion)
			{
				// GPU-expand path: hand the raw pool slice to the driver; the vertex
				// shader expands billboards from the structured buffer.
				var slice = new ParticleBufferSlice(
					pool.BasePointer, pool.AliveCount, pool.Layout.Stride, pool.Layout);
				sink.SetParticleBuffer(0, in slice);
			}
			else
			{
				// For local-space systems, build the emitter's localToWorld matrix so the
				// expander can transform emitter-relative particles to world space.
				ParticleRenderContext effectiveCtx = ctx;
				if (settings.Main.SimulationSpace == ParticleSimulationSpace.Local)
				{
					Matrix4x4 emitterLocalToWorld = Matrix4x4.CreateScale(emitterTransform.Scale)
						* Matrix4x4.CreateFromQuaternion(emitterTransform.Rotation)
						* Matrix4x4.CreateTranslation(emitterTransform.Position);

					effectiveCtx = new ParticleRenderContext(
						ctx.CameraPosition, ctx.CameraForward, ctx.CameraUp, emitterLocalToWorld);
				}

				if (settings.Renderer.RenderMode == ParticleRenderMode.Mesh)
				{
					// Mesh mode: append the source mesh's triangles per particle.
					if (meshExpander == null)
						meshExpander = new ParticleMeshExpander();

					ParticleVertexSlice meshSlice = meshExpander.Expand(
						pool, in effectiveCtx, settings.Renderer, MeshProvider,
						settings.Main.SimulationSpace);

					if (meshSlice.VertexCount > 0)
						sink.SetVertexStream(0, in meshSlice);
					else
						return; // invalid mesh handle — draw nothing
				}
				else
				{
					// Billboard modes.
					if (cpuExpander == null)
						cpuExpander = new ParticleCpuExpander(pool.Capacity > 0 ? pool.Capacity : 64);

					ParticleVertexSlice vertexSlice = cpuExpander.Expand(
						pool, in effectiveCtx, settings.Renderer, settings.Main.SimulationSpace,
						in settings.TextureSheetAnimation);
					sink.SetVertexStream(0, in vertexSlice);
				}
			}

			var draw = new ParticleDrawCommand(
				bufferSlot: 0,
				particleCount: pool.AliveCount,
				renderMode: settings.Renderer.RenderMode,
				materialHandle: settings.Renderer.MaterialHandle,
				textureHandle: settings.Renderer.TextureHandle,
				blendMode: settings.Renderer.BlendMode,
				boundsMin: emitter.BoundsMin,
				boundsMax: emitter.BoundsMax,
				lengthScale: settings.Renderer.LengthScale,
				velocityScale: settings.Renderer.VelocityScale,
				pivot: settings.Renderer.Pivot);

			sink.Draw(in draw);
		}

		/// <summary>
		/// Fill <paramref name="output"/> with light descriptors for the lights-enabled subset
		/// of alive particles (first-N after the current sort). The host driver turns these
		/// into pooled lights. No-op when the Lights module is off.
		/// </summary>
		public int GetLightDescriptors(System.Collections.Generic.List<ParticleLightDescriptor> output)
		{
			output.Clear();
			if (!settings.Lights.Enabled || output == null)
				return 0;

			var pool = emitter.Pool;
			int alive = pool.AliveCount;
			if (alive == 0)
				return 0;

			int target = Math.Min(
				settings.Lights.MaxLights,
				Math.Max(1, (int)(alive * settings.Lights.Ratio)));

			int count = Math.Min(target, alive);

			bool hasColor = pool.HasField(ParticleFields.Color);
			bool hasSize = pool.HasField(ParticleFields.Size);

			for (int i = 0; i < count; i++)
			{
				Vector3 position = pool.GetVector3(i, ParticleFields.Position);
				float seed = pool.GetScalar(i, ParticleFields.RandomSeed);

				Vector4 color = hasColor
					? pool.GetVector4(i, ParticleFields.Color)
					: new Vector4(1f, 1f, 1f, 1f);

				float intensity = MinMaxCurveEvaluator.Evaluate(settings.Lights.Intensity, 0f, seed);
				float range = MinMaxCurveEvaluator.Evaluate(settings.Lights.Range, 0f, seed);

				if (!settings.Lights.UseParticleColor)
					color = new Vector4(1f, 1f, 1f, 1f);

				// Scale range by particle size when available.
				if (hasSize)
					range *= pool.GetScalar(i, ParticleFields.Size);

				output.Add(new ParticleLightDescriptor(position, color, intensity, range));
			}

			return output.Count;
		}

		public void Dispose()
		{
			if (disposed)
				return;

			if (subEmitterChildren != null)
			{
				foreach (var child in subEmitterChildren)
					child.Instance?.Dispose();
				subEmitterChildren.Clear();
			}

			cpuExpander?.Scratch.Dispose();
			meshExpander?.Dispose();
			emitter?.Dispose();
			disposed = true;
		}
	}
}

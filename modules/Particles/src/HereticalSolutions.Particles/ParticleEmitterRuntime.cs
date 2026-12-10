using System;
using System.Collections.Generic;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// The emitter pipeline: owns the particle pool and runs one fixed simulation step.
	/// Pipeline order per step (deterministic):
	///   AgeAndKill → ApplyUpdaters → Emission (rate/burst budget) → Spawn → PostSpawn.
	/// Computes the pool layout from the union of all enabled modules' required fields.
	/// Tracks emitter velocity (for InheritVelocity) and travel (for RateOverDistance).
	/// </summary>
	public sealed class ParticleEmitterRuntime : IDisposable
	{
		private readonly ParticleSystemSettings settings;
		private readonly List<IParticleUpdater> updaters = new List<IParticleUpdater>();
		private readonly InheritVelocityInitializer inheritVelocity;
		private readonly ShapeSampler shapeSampler;
		private readonly bool emissionEnabled;

		// Emission accumulators (deterministic fractional spawning).
		private float rateOverTimeAccumulator;
		private float rateOverDistanceAccumulator;
		private Vector3 previousEmitterPosition;
		private bool hasPreviousEmitterPosition;

		// Burst schedule: expanded into absolute trigger times per cycle.
		private readonly List<float> burstTimes = new List<float>();
		private float previousCycleTime;

		// Stats.
		private int spawnedThisTick;
		private int killedThisTick;
		private int droppedOnOverflow;

		// Trigger capture for sub-emitters: positions where particles died / spawned this
		// step. Reused buffers (no per-step allocation).
		private readonly List<Vector3> deathPositions = new List<Vector3>();
		private readonly List<Vector3> birthPositions = new List<Vector3>();

		public ParticlePool Pool { get; }

		/// <summary>Positions where particles died during the last step (for OnDeath sub-emitters).</summary>
		public IReadOnlyList<Vector3> DeathPositions
		{
			get { return deathPositions; }
		}

		/// <summary>Positions where particles spawned during the last step (for OnBirth sub-emitters).</summary>
		public IReadOnlyList<Vector3> BirthPositions
		{
			get { return birthPositions; }
		}

		/// <summary>Bounds of alive particles this step (min/max corners).</summary>
		public Vector3 BoundsMin { get; private set; }
		public Vector3 BoundsMax { get; private set; }

		public ParticleEmitterRuntime(ParticleSystemSettings settings)
		{
			if (settings == null)
				throw new ArgumentNullException(nameof(settings));

			this.settings = settings;

			// Build modules from enabled settings.
			if (settings.ColorOverLifetime.Enabled)
				updaters.Add(new ColorOverLifetimeUpdater(settings.ColorOverLifetime));
			if (settings.SizeOverLifetime.Enabled)
				updaters.Add(new SizeOverLifetimeUpdater(settings.SizeOverLifetime));
			if (settings.RotationOverLifetime.Enabled)
				updaters.Add(new RotationOverLifetimeUpdater(settings.RotationOverLifetime));
			if (settings.VelocityOverLifetime.Enabled)
				updaters.Add(new VelocityOverLifetimeUpdater(settings.VelocityOverLifetime));
			if (settings.ForceOverLifetime.Enabled)
				updaters.Add(new ForceOverLifetimeUpdater(settings.ForceOverLifetime));
			if (settings.LimitVelocity.Enabled)
				updaters.Add(new LimitVelocityUpdater(settings.LimitVelocity));
			if (settings.Noise.Enabled)
				updaters.Add(new NoiseUpdater(settings.Noise));
			if (settings.ColorBySpeed.Enabled)
				updaters.Add(new ColorBySpeedUpdater(settings.ColorBySpeed));
			if (settings.SizeBySpeed.Enabled)
				updaters.Add(new SizeBySpeedUpdater(settings.SizeBySpeed));
			if (settings.RotationBySpeed.Enabled)
				updaters.Add(new RotationBySpeedUpdater(settings.RotationBySpeed));
			if (settings.ExternalForces.Enabled)
				updaters.Add(new ExternalForcesUpdater(settings.ExternalForces));
			if (settings.Collision.Enabled)
				updaters.Add(new CollisionUpdater(settings.Collision));

			if (settings.InheritVelocity.Enabled)
				inheritVelocity = new InheritVelocityInitializer(settings.InheritVelocity);

			shapeSampler = settings.Shape.Enabled ? new ShapeSampler(settings.Shape) : null;

			emissionEnabled = settings.Emission.Enabled;

			// Compute required-fields union: always need the core spawn fields plus
			// whatever the modules declare.
			var required = new List<ParticleField>
			{
				ParticleFields.Position,
				ParticleFields.Velocity,
				ParticleFields.Age,
				ParticleFields.Lifetime,
				ParticleFields.RemainingLife,
				ParticleFields.RandomSeed,
			};

			// Renderer-facing fields that the main spawn always populates.
			if (settings.ColorOverLifetime.Enabled || settings.Renderer.Enabled)
			{
				required.Add(ParticleFields.Color);
			}
			if (settings.ColorOverLifetime.Enabled)
				required.Add(ParticleFields.StartColor);

			if (settings.SizeOverLifetime.Enabled || settings.Renderer.Enabled)
				required.Add(ParticleFields.Size);
			if (settings.SizeOverLifetime.Enabled)
				required.Add(ParticleFields.StartSize);

			if (settings.RotationOverLifetime.Enabled || settings.Renderer.Enabled)
				required.Add(ParticleFields.Rotation);
			if (settings.RotationOverLifetime.Enabled)
				required.Add(ParticleFields.StartRotation);

			foreach (var updater in updaters)
				required.AddRange(updater.GetRequiredFields());

			if (inheritVelocity != null)
				required.AddRange(inheritVelocity.GetRequiredFields());

			var layout = new ParticleLayout(required);
			Pool = new ParticlePool(layout, settings.Main.MaxParticles);

			// Expand burst schedule into absolute trigger times within one cycle.
			if (settings.Emission.Bursts != null)
			{
				foreach (var burst in settings.Emission.Bursts)
				{
					int cycles = burst.CycleCount <= 0 ? 1 : burst.CycleCount;
					for (int c = 0; c < cycles; c++)
					{
						float t = burst.Time + c * burst.RepeatInterval;
						if (t <= settings.Main.Duration)
							burstTimes.Add(t);
					}
				}
				burstTimes.Sort();
			}
		}

		/// <summary>Particles spawned during the last step.</summary>
		public int SpawnedThisTick
		{
			get { return spawnedThisTick; }
		}

		/// <summary>Particles killed during the last step.</summary>
		public int KilledThisTick
		{
			get { return killedThisTick; }
		}

		/// <summary>Particles dropped on spawn (pool full) during the last step.</summary>
		public int DroppedOnOverflow
		{
			get { return droppedOnOverflow; }
		}

		/// <summary>
		/// Run one fixed simulation step. <paramref name="emitterTransform"/> is the
		/// emitter's current world transform (drives spawn placement, world-space storage,
		/// rate-over-distance, and inherit-velocity).
		/// </summary>
		public void SimulateStep(float dt, float totalTime, in ParticleEmitterTransform emitterTransform, ref ParticleRng rng)
		{
			spawnedThisTick = 0;
			killedThisTick = 0;
			droppedOnOverflow = 0;
			totalTimeSafe = totalTime;
			deathPositions.Clear();
			birthPositions.Clear();

			Vector3 emitterPosition = emitterTransform.Position;

			// 1. Integrate: apply gravity to velocity, then advance position (semi-implicit
			//    Euler — velocity first, then position uses the updated velocity).
			Integrate(dt);

			// 2. Age and kill.
			AgeAndKill(dt);

			// 2. Apply updaters to the surviving particles.
			int count = Pool.AliveCount;
			if (settings.Main.ParallelUpdaters && count > ParallelThreshold)
			{
				// Parallel path: each updater runs over disjoint index partitions via
				// Parallel.For. Per-particle results are identical regardless of thread
				// count (updaters touch only their own particle), so determinism holds.
				for (int u = 0; u < updaters.Count; u++)
				{
					var updater = updaters[u];
					System.Threading.Tasks.Parallel.For(
						0,
						PartitionCount(count),
						partition =>
						{
							PartitionRange(count, partition, out int start, out int end);
							updater.UpdateRange(Pool, start, end, dt, totalTime);
						});
				}
			}
			else
			{
				for (int u = 0; u < updaters.Count; u++)
					updaters[u].Update(Pool, count, dt, totalTime);
			}

			// 3. Emission: compute spawn budget from rate over time, rate over distance,
			//    and bursts.
			int spawnBudget = ComputeEmissionBudget(dt, emitterPosition, ref rng);

			// 4. Spawn.
			Vector3 emitterVelocity = ComputeEmitterVelocity(emitterPosition, dt);
			Spawn(spawnBudget, in emitterTransform, emitterVelocity, ref rng);

			// 5. Update bounds and remember the emitter position for next step.
			RebuildBounds();
			previousEmitterPosition = emitterPosition;
			hasPreviousEmitterPosition = true;
		}

		private void Integrate(float dt)
		{
			// Unity-compatible gravity: gravityModifier scales the standard -9.81 Y pull.
			// Fast path: a constant modifier is evaluated once, not per particle.
			var gravityCurve = settings.Main.GravityModifier;
			bool hasGravity = gravityCurve.Mode != MinMaxCurveMode.Constant
				|| gravityCurve.ConstantMin != 0f;

			bool gravityConstantOverTime = MinMaxCurveEvaluator.IsConstantOverTime(gravityCurve);
			float constantGravity = gravityConstantOverTime
				? gravityCurve.ConstantMin
				: 0f;
			Vector3 constantGravityAccel = GravityVector * (constantGravity * dt);

			int count = Pool.AliveCount;
			for (int i = 0; i < count; i++)
			{
				ref var velocity = ref Pool.GetVector3(i, ParticleFields.Velocity);

				if (hasGravity)
				{
					if (gravityConstantOverTime)
					{
						velocity += constantGravityAccel;
					}
					else
					{
						float age = Pool.GetScalar(i, ParticleFields.Age);
						float lifetime = Pool.GetScalar(i, ParticleFields.Lifetime);
						float seed = Pool.GetScalar(i, ParticleFields.RandomSeed);
						float t = ParticleModuleUtility.NormalizedLife(age, lifetime);

						float gravity = MinMaxCurveEvaluator.Evaluate(gravityCurve, t, seed);
						velocity += GravityVector * (gravity * dt);
					}
				}

				Pool.GetVector3(i, ParticleFields.Position) += velocity * dt;
			}
		}

		private static readonly Vector3 GravityVector = new Vector3(0f, -9.81f, 0f);

		private void AgeAndKill(float dt)
		{
			int i = 0;
			while (i < Pool.AliveCount)
			{
				float remaining = Pool.GetScalar(i, ParticleFields.RemainingLife);
				remaining -= dt;
				Pool.GetScalar(i, ParticleFields.RemainingLife) = remaining;

				if (remaining <= 0f)
				{
					// Record the death position before the swap-back overwrites the record.
					if (Pool.HasField(ParticleFields.Position))
						deathPositions.Add(Pool.GetVector3(i, ParticleFields.Position));

					Pool.Kill(i);
					killedThisTick++;
					// Do not advance i: the swapped-in record at i is unexamined.
					continue;
				}

				Pool.GetScalar(i, ParticleFields.Age) += dt;
				i++;
			}
		}

		private int ComputeEmissionBudget(float dt, Vector3 emitterPosition, ref ParticleRng rng)
		{
			if (!emissionEnabled)
				return 0;

			int budget = 0;
			float duration = settings.Main.Duration;
			float cycleTime = duration > 0f ? totalTimeSafe % duration : 0f;

			// Rate over time.
			float rate = MinMaxCurveEvaluator.Evaluate(settings.Emission.RateOverTime, cycleTime / duration, rng.NextFloat());
			rateOverTimeAccumulator += rate * dt;
			int fromRate = (int)rateOverTimeAccumulator;
			rateOverTimeAccumulator -= fromRate;
			budget += fromRate;

			// Rate over distance (emitter travel). Skip when the rate is a constant zero.
			float rateOverDistanceValue = MinMaxCurveEvaluator.Evaluate(
				settings.Emission.RateOverDistance, cycleTime / duration, rng.NextFloat());
			if (hasPreviousEmitterPosition && rateOverDistanceValue > 0f)
			{
				float distance = Vector3.Distance(emitterPosition, previousEmitterPosition);
				rateOverDistanceAccumulator += rateOverDistanceValue * distance;
				int fromDistance = (int)rateOverDistanceAccumulator;
				rateOverDistanceAccumulator -= fromDistance;
				budget += fromDistance;
			}

			// Bursts: trigger any scheduled times crossed since last step.
			if (burstTimes.Count > 0)
			{
				foreach (float burstTime in burstTimes)
				{
					bool crossed = previousCycleTime <= burstTime && cycleTime > burstTime;
					// Handle loop wrap (cycleTime < previousCycleTime means we wrapped).
					if (cycleTime < previousCycleTime)
						crossed = burstTime >= previousCycleTime || burstTime < cycleTime;

					if (crossed)
					{
						// Find the matching burst definition to get the count range.
						foreach (var burst in settings.Emission.Bursts)
						{
							int cycles = burst.CycleCount <= 0 ? 1 : burst.CycleCount;
							for (int c = 0; c < cycles; c++)
							{
								float t = burst.Time + c * burst.RepeatInterval;
								if (Math.Abs(t - burstTime) < 1e-4f)
								{
									int count = burst.CountMax > burst.CountMin
										? rng.NextInt(burst.CountMin, burst.CountMax + 1)
										: burst.CountMin;
									budget += count;
								}
							}
						}
					}
				}
			}

			previousCycleTime = cycleTime;
			return budget;
		}

		private float totalTimeSafe;

		/// <summary>Minimum alive count before the parallel updater path is worth the overhead.</summary>
		private const int ParallelThreshold = 2000;

		/// <summary>Number of index partitions for parallel updates (scaled to cores).</summary>
		private static int PartitionCount(int count)
		{
			int cores = Environment.ProcessorCount;
			// Aim for a few partitions per core, but at least 1, and not more than count.
			int partitions = cores * 2;
			if (partitions > count)
				partitions = count;
			if (partitions < 1)
				partitions = 1;
			return partitions;
		}

		private static void PartitionRange(int count, int partition, out int start, out int end)
		{
			int partitions = PartitionCount(count);
			int perPartition = count / partitions;
			int remainder = count % partitions;

			// Distribute the remainder across the first partitions.
			start = partition * perPartition + Math.Min(partition, remainder);
			end = start + perPartition + (partition < remainder ? 1 : 0);
		}

		private Vector3 ComputeEmitterVelocity(Vector3 emitterPosition, float dt)
		{
			if (!hasPreviousEmitterPosition || dt <= 1e-6f)
				return Vector3.Zero;

			return (emitterPosition - previousEmitterPosition) / dt;
		}

		private void Spawn(int budget, in ParticleEmitterTransform emitterTransform, Vector3 emitterVelocity, ref ParticleRng rng)
		{
			float emitterScale = settings.Main.EmitterScale;
			bool worldSpace = settings.Main.SimulationSpace == ParticleSimulationSpace.World;

			for (int n = 0; n < budget; n++)
			{
				if (!Pool.TrySpawn(out ParticleHandle handle))
				{
					droppedOnOverflow += budget - n;
					break;
				}

				int i = handle.Index;

				// Per-particle seed drives all spawn-time randomization.
				float seed = rng.NextFloat();
				Pool.GetScalar(i, ParticleFields.RandomSeed) = seed;

				// Shape → local position + direction.
				Vector3 localPosition;
				Vector3 direction;
				if (shapeSampler != null)
				{
					shapeSampler.Sample(ref rng, out localPosition, out direction);
				}
				else
				{
					localPosition = Vector3.Zero;
					direction = Vector3.UnitY;
				}

				localPosition *= emitterScale;

				// Position: world space bakes the emitter transform in at spawn; local space
				// stores emitter-relative (the emitter matrix is applied at render time).
				Vector3 spawnPosition;
				Vector3 spawnDirection;
				if (worldSpace)
				{
					spawnPosition = emitterTransform.TransformPoint(localPosition);
					spawnDirection = emitterTransform.TransformDirection(direction);
				}
				else
				{
					spawnPosition = localPosition;
					spawnDirection = direction;
				}

				Pool.GetVector3(i, ParticleFields.Position) = spawnPosition;

				// Velocity from start speed along the (transformed) spawn direction.
				float startSpeed = MinMaxCurveEvaluator.Evaluate(settings.Main.StartSpeed, 0f, seed);
				Pool.GetVector3(i, ParticleFields.Velocity) = spawnDirection * startSpeed;

				// Lifetime.
				float lifetime = MinMaxCurveEvaluator.Evaluate(settings.Main.StartLifetime, 0f, seed);
				if (lifetime < 1e-4f)
					lifetime = 1e-4f;
				Pool.GetScalar(i, ParticleFields.Lifetime) = lifetime;
				Pool.GetScalar(i, ParticleFields.RemainingLife) = lifetime;
				Pool.GetScalar(i, ParticleFields.Age) = 0f;

				// Color / size / rotation (always-populated if their fields exist).
				if (Pool.HasField(ParticleFields.Color))
				{
					var color = MinMaxGradientEvaluator.EvaluateAtSpawn(settings.Main.StartColor, seed);

					// HDR intensity: scale RGB (alpha unchanged) so particles can drive bloom.
					float intensity = settings.Main.StartColorIntensity;
					if (intensity != 1f)
						color = new Vector4(color.X * intensity, color.Y * intensity, color.Z * intensity, color.W);

					Pool.GetVector4(i, ParticleFields.Color) = color;
					if (Pool.HasField(ParticleFields.StartColor))
						Pool.GetVector4(i, ParticleFields.StartColor) = color;
				}

				if (Pool.HasField(ParticleFields.Size))
				{
					float size = MinMaxCurveEvaluator.Evaluate(settings.Main.StartSize, 0f, seed);
					Pool.GetScalar(i, ParticleFields.Size) = size;
					if (Pool.HasField(ParticleFields.StartSize))
						Pool.GetScalar(i, ParticleFields.StartSize) = size;
				}

				if (Pool.HasField(ParticleFields.Rotation))
				{
					float rotation = MinMaxCurveEvaluator.Evaluate(settings.Main.StartRotation, 0f, seed);
					Pool.GetScalar(i, ParticleFields.Rotation) = rotation;
					if (Pool.HasField(ParticleFields.StartRotation))
						Pool.GetScalar(i, ParticleFields.StartRotation) = rotation;
				}

				// Post-spawn: inherit velocity.
				inheritVelocity?.Apply(Pool, i, emitterVelocity);

				// Record the birth position for OnBirth sub-emitters.
				birthPositions.Add(spawnPosition);

				spawnedThisTick++;
			}
		}

		private void RebuildBounds()
		{
			int count = Pool.AliveCount;
			if (count == 0)
			{
				BoundsMin = Vector3.Zero;
				BoundsMax = Vector3.Zero;
				return;
			}

			Vector3 min = Pool.GetVector3(0, ParticleFields.Position);
			Vector3 max = min;

			for (int i = 1; i < count; i++)
			{
				Vector3 p = Pool.GetVector3(i, ParticleFields.Position);
				min = Vector3.Min(min, p);
				max = Vector3.Max(max, p);
			}

			BoundsMin = min;
			BoundsMax = max;
		}

		public void Dispose()
		{
			Pool?.Dispose();
		}
	}
}

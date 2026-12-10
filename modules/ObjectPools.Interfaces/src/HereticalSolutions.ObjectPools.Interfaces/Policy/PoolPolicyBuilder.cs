using System;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// Fluent, validating builder for <see cref="PoolPolicy"/>. <see cref="Build"/>
	/// validates all combinations and throws <see cref="PoolPolicyException"/> on
	/// illegal ones, so invalid policies fail at build time, not at runtime.
	/// </summary>
	public sealed class PoolPolicyBuilder
	{
		private AllocationAmount initialPopulation = AllocationAmount.Fixed(8);

		private EPopulationTiming populationTiming = EPopulationTiming.EAGER;

		private EValueInit valueInit = EValueInit.LAZY;

		private EDrainResponse drainResponse = EDrainResponse.EXPAND;

		private EDrainResponse onMaxCapacity = EDrainResponse.THROW;

		private GrowthRule growth = GrowthRule.Double();

		private int? maxCapacity = null;

		private int minCapacity = 0;

		private EShrinkTrigger shrinkTrigger = EShrinkTrigger.NEVER;

		private float shrinkRatio = 0f;

		private TimeSpan idleDuration = TimeSpan.Zero;

		private EShrinkAmount shrinkAmount = EShrinkAmount.DOWN_TO_MIN;

		private int shrinkFixedAmount = 0;

		private EElementDisposal shrinkDisposal = EElementDisposal.DISPOSE;

		private bool trackPoppedOnDispose = false;

		/// <summary>Sets the initial population amount.</summary>
		public PoolPolicyBuilder WithInitialPopulation(
			AllocationAmount amount)
		{
			initialPopulation = amount;

			return this;
		}

		/// <summary>Sets when the initial population is allocated.</summary>
		public PoolPolicyBuilder WithPopulationTiming(
			EPopulationTiming timing)
		{
			populationTiming = timing;

			return this;
		}

		/// <summary>Sets when a lease's value is allocated.</summary>
		public PoolPolicyBuilder WithValueInit(
			EValueInit init)
		{
			valueInit = init;

			return this;
		}

		/// <summary>Sets the drain response.</summary>
		public PoolPolicyBuilder WithDrainResponse(
			EDrainResponse response)
		{
			drainResponse = response;

			return this;
		}

		/// <summary>Sets the fallback drain response at maximum capacity.</summary>
		public PoolPolicyBuilder OnMaxCapacity(
			EDrainResponse response)
		{
			onMaxCapacity = response;

			return this;
		}

		/// <summary>Sets the growth rule.</summary>
		public PoolPolicyBuilder WithGrowth(
			GrowthRule rule)
		{
			growth = rule;

			return this;
		}

		/// <summary>Sets the maximum capacity (null for unbounded).</summary>
		public PoolPolicyBuilder WithMaxCapacity(
			int? capacity)
		{
			maxCapacity = capacity;

			return this;
		}

		/// <summary>Sets the minimum capacity (shrink floor).</summary>
		public PoolPolicyBuilder WithMinCapacity(
			int capacity)
		{
			minCapacity = capacity;

			return this;
		}

		/// <summary>Configures ratio-triggered shrink.</summary>
		public PoolPolicyBuilder WithShrinkOnPushRatio(
			float ratio,
			EShrinkAmount amount,
			int fixedAmount = 0,
			EElementDisposal disposal = EElementDisposal.DISPOSE)
		{
			shrinkTrigger = EShrinkTrigger.ON_PUSH_RATIO;
			shrinkRatio = ratio;
			shrinkAmount = amount;
			shrinkFixedAmount = fixedAmount;
			shrinkDisposal = disposal;

			return this;
		}

		/// <summary>Configures idle-triggered shrink.</summary>
		public PoolPolicyBuilder WithShrinkOnIdle(
			TimeSpan duration,
			EShrinkAmount amount,
			int fixedAmount = 0,
			EElementDisposal disposal = EElementDisposal.DISPOSE)
		{
			shrinkTrigger = EShrinkTrigger.ON_IDLE;
			idleDuration = duration;
			shrinkAmount = amount;
			shrinkFixedAmount = fixedAmount;
			shrinkDisposal = disposal;

			return this;
		}

		/// <summary>Configures manual-only shrink.</summary>
		public PoolPolicyBuilder WithManualShrink(
			EShrinkAmount amount,
			int fixedAmount = 0,
			EElementDisposal disposal = EElementDisposal.DISPOSE)
		{
			shrinkTrigger = EShrinkTrigger.MANUAL_ONLY;
			shrinkAmount = amount;
			shrinkFixedAmount = fixedAmount;
			shrinkDisposal = disposal;

			return this;
		}

		/// <summary>Enables tracking (and disposing) of popped elements on pool dispose.</summary>
		public PoolPolicyBuilder TrackPoppedOnDispose()
		{
			trackPoppedOnDispose = true;

			return this;
		}

		/// <summary>
		/// Validates and builds the policy.
		/// </summary>
		/// <param name="isAsync">True if the pool is async (permits <c>WAIT</c>).</param>
		/// <param name="isLease">True if the pool is a lease pool (permits <c>RECYCLE_*</c>).</param>
		/// <returns>The validated, immutable policy.</returns>
		/// <exception cref="PoolPolicyException">On any illegal combination.</exception>
		public PoolPolicy Build(
			bool isAsync = false,
			bool isLease = false)
		{
			Validate(isAsync, isLease);

			return new PoolPolicy(
				initialPopulation,
				populationTiming,
				valueInit,
				drainResponse,
				onMaxCapacity,
				growth,
				maxCapacity,
				minCapacity,
				shrinkTrigger,
				shrinkRatio,
				idleDuration,
				shrinkAmount,
				shrinkFixedAmount,
				shrinkDisposal,
				trackPoppedOnDispose);
		}

		private void Validate(
			bool isAsync,
			bool isLease)
		{
			if (minCapacity < 0)
				throw new PoolPolicyException(
					$"MinCapacity ({minCapacity}) cannot be negative.");

			if (minCapacity > initialPopulation.Count)
				throw new PoolPolicyException(
					$"MinCapacity ({minCapacity}) cannot exceed InitialPopulation ({initialPopulation.Count}).");

			if (maxCapacity.HasValue && maxCapacity.Value < minCapacity)
				throw new PoolPolicyException(
					$"MaxCapacity ({maxCapacity.Value}) cannot be below MinCapacity ({minCapacity}).");

			if (onMaxCapacity == EDrainResponse.EXPAND)
				throw new PoolPolicyException(
					"OnMaxCapacity cannot be EXPAND (it would recurse).");

			ValidateDrain(drainResponse, isAsync, isLease, "DrainResponse");
			ValidateDrain(onMaxCapacity, isAsync, isLease, "OnMaxCapacity");

			if (growth.Rule == EGrowthRule.ADD_FIXED && growth.FixedAmount < 1)
				throw new PoolPolicyException(
					$"Growth ADD_FIXED amount ({growth.FixedAmount}) must be ≥ 1.");

			if (growth.Rule == EGrowthRule.SCALE_BY && growth.Factor < 1f)
				throw new PoolPolicyException(
					$"Growth SCALE_BY factor ({growth.Factor}) must be ≥ 1.0.");

			if (growth.Rule == EGrowthRule.CUSTOM && growth.CustomResolver == null)
				throw new PoolPolicyException(
					"Growth CUSTOM requires a resolver delegate.");

			if (shrinkTrigger == EShrinkTrigger.ON_PUSH_RATIO
				&& (shrinkRatio <= 0f || shrinkRatio >= 1f))
				throw new PoolPolicyException(
					$"Shrink ratio ({shrinkRatio}) must be in (0, 1).");

			if (shrinkTrigger == EShrinkTrigger.ON_IDLE && idleDuration <= TimeSpan.Zero)
				throw new PoolPolicyException(
					"Shrink ON_IDLE requires a positive idle duration.");

			if (shrinkAmount == EShrinkAmount.REMOVE_FIXED && shrinkFixedAmount < 1)
				throw new PoolPolicyException(
					$"Shrink REMOVE_FIXED amount ({shrinkFixedAmount}) must be ≥ 1.");
		}

		private static void ValidateDrain(
			EDrainResponse response,
			bool isAsync,
			bool isLease,
			string member)
		{
			if (response == EDrainResponse.WAIT && !isAsync)
				throw new PoolPolicyException(
					$"{member}: WAIT drain is only valid on async pools.");

			if ((response == EDrainResponse.RECYCLE_OLDEST
				|| response == EDrainResponse.RECYCLE_LRU)
				&& !isLease)
				throw new PoolPolicyException(
					$"{member}: {response} drain is only valid on lease pools (it requires status tracking).");
		}
	}
}

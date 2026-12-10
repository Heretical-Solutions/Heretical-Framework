using System;

namespace HereticalSolutions.ObjectPools
{
	/// <summary>
	/// The immutable lifecycle policy driving every resize/lifecycle decision a
	/// pool makes: population, drain response, growth, capacity, shrink, element
	/// disposal, and dispose tracking. Built once via <see cref="PoolPolicyBuilder"/>
	/// and consumed by the pool core. No behaviour is hardcoded in the core.
	/// </summary>
	public readonly struct PoolPolicy
	{
		// A. Population

		/// <summary>How many elements to allocate at build time.</summary>
		public AllocationAmount InitialPopulation { get; }

		/// <summary>When the initial population is allocated (build vs first drain).</summary>
		public EPopulationTiming PopulationTiming { get; }

		/// <summary>When a lease's value is allocated (population vs first pop).</summary>
		public EValueInit ValueInit { get; }

		// B. Drain

		/// <summary>What <c>Pop</c> does when no pushed element is available.</summary>
		public EDrainResponse DrainResponse { get; }

		/// <summary>Fallback drain response when <see cref="MaxCapacity"/> is reached.</summary>
		public EDrainResponse OnMaxCapacity { get; }

		// C. Growth

		/// <summary>How many elements to add when expanding.</summary>
		public GrowthRule Growth { get; }

		// D. Capacity

		/// <summary>Hard ceiling on total elements, or null for unbounded.</summary>
		public int? MaxCapacity { get; }

		/// <summary>Floor the shrink never crosses.</summary>
		public int MinCapacity { get; }

		// E. Shrink

		/// <summary>When the pool shrinks.</summary>
		public EShrinkTrigger ShrinkTrigger { get; }

		/// <summary>Ratio for <see cref="EShrinkTrigger.ON_PUSH_RATIO"/> (0..1).</summary>
		public float ShrinkRatio { get; }

		/// <summary>Duration for <see cref="EShrinkTrigger.ON_IDLE"/>.</summary>
		public TimeSpan IdleDuration { get; }

		/// <summary>How many elements a shrink removes.</summary>
		public EShrinkAmount ShrinkAmount { get; }

		/// <summary>Fixed amount for <see cref="EShrinkAmount.REMOVE_FIXED"/>.</summary>
		public int ShrinkFixedAmount { get; }

		/// <summary>What happens to elements evicted by shrink or recycle.</summary>
		public EElementDisposal ShrinkDisposal { get; }

		// G. Dispose tracking

		/// <summary>
		/// If true, the pool tracks currently-popped elements and disposes them on
		/// pool dispose. Off by default (small bookkeeping cost).
		/// </summary>
		public bool TrackPoppedOnDispose { get; }

		/// <summary>
		/// Creates a policy. Use <see cref="PoolPolicyBuilder"/> for validated
		/// construction; this constructor performs no validation.
		/// </summary>
		public PoolPolicy(
			AllocationAmount initialPopulation,
			EPopulationTiming populationTiming,
			EValueInit valueInit,
			EDrainResponse drainResponse,
			EDrainResponse onMaxCapacity,
			GrowthRule growth,
			int? maxCapacity,
			int minCapacity,
			EShrinkTrigger shrinkTrigger,
			float shrinkRatio,
			TimeSpan idleDuration,
			EShrinkAmount shrinkAmount,
			int shrinkFixedAmount,
			EElementDisposal shrinkDisposal,
			bool trackPoppedOnDispose)
		{
			InitialPopulation = initialPopulation;
			PopulationTiming = populationTiming;
			ValueInit = valueInit;
			DrainResponse = drainResponse;
			OnMaxCapacity = onMaxCapacity;
			Growth = growth;
			MaxCapacity = maxCapacity;
			MinCapacity = minCapacity;
			ShrinkTrigger = shrinkTrigger;
			ShrinkRatio = shrinkRatio;
			IdleDuration = idleDuration;
			ShrinkAmount = shrinkAmount;
			ShrinkFixedAmount = shrinkFixedAmount;
			ShrinkDisposal = shrinkDisposal;
			TrackPoppedOnDispose = trackPoppedOnDispose;
		}

		/// <summary>A sensible default policy: eager population of 8, expand-on-drain, double growth, no capacity limits, no shrink, no dispose tracking.</summary>
		public static PoolPolicy Default =>
			new PoolPolicy(
				initialPopulation: AllocationAmount.Fixed(8),
				populationTiming: EPopulationTiming.EAGER,
				valueInit: EValueInit.LAZY,
				drainResponse: EDrainResponse.EXPAND,
				onMaxCapacity: EDrainResponse.THROW,
				growth: GrowthRule.Double(),
				maxCapacity: null,
				minCapacity: 0,
				shrinkTrigger: EShrinkTrigger.NEVER,
				shrinkRatio: 0f,
				idleDuration: TimeSpan.Zero,
				shrinkAmount: EShrinkAmount.DOWN_TO_MIN,
				shrinkFixedAmount: 0,
				shrinkDisposal: EElementDisposal.DISPOSE,
				trackPoppedOnDispose: false);
	}
}

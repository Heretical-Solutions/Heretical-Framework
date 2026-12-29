using System;

using HereticalSolutions.Entities.Prototypes;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// Deep-copy policies for the probe component defaults: every spawn
	/// receives an independent copy, so replicated probe/pawn/marker state is
	/// per-entity even though the prototype defaults themselves are shared.
	/// Class-valued prototype defaults are rejected at spawn time without a
	/// registered policy, so these declarations are required for the probe
	/// fixtures to spawn at all.
	/// </summary>
	public static class ProbeDefaultPolicies
	{
		public static PrototypeDefaultPolicies Create()
		{
			var policies = new PrototypeDefaultPolicies();

			policies.RegisterCopier<ProbeStateComponent>(new DelegateCopier<ProbeStateComponent>(
				source => new ProbeStateComponent
				{
					Score = source.Score,
					Integrity = source.Integrity
				}));

			policies.RegisterCopier<PawnStateComponent>(new DelegateCopier<PawnStateComponent>(
				source => new PawnStateComponent
				{
					X = source.X,
					Y = source.Y
				}));

			policies.RegisterCopier<PulseMarkerComponent>(new DelegateCopier<PulseMarkerComponent>(
				source => new PulseMarkerComponent
				{
					Owner = source.Owner,
					Tick = source.Tick
				}));

			return policies;
		}

		private sealed class DelegateCopier<T> : IComponentCopier
			where T : class
		{
			private readonly Func<T, T> clone;

			public DelegateCopier(Func<T, T> clone)
			{
				this.clone = clone;
			}

			public object Copy(object prototypeDefault)
			{
				return clone((T)prototypeDefault);
			}
		}
	}
}
using HereticalSolutions.Entities;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The authoritative probe state component: the proof's replicated pair.
	/// </summary>
	public class ProbeStateComponent
	{
		/// <summary>The probe score.</summary>
		public int Score;

		/// <summary>The probe integrity.</summary>
		public float Integrity;
	}

	/// <summary>
	/// The authoritative pawn state component: position driven by validated input.
	/// </summary>
	public class PawnStateComponent
	{
		/// <summary>The world X.</summary>
		public float X;

		/// <summary>The world Y.</summary>
		public float Y;
	}

	/// <summary>
	/// The projected pulse marker state component: the projection-domain anchor of
	/// a predicted (and later server-confirmed) pulse marker.
	/// </summary>
	public class PulseMarkerComponent
	{
		/// <summary>The owner player id stamped at spawn.</summary>
		public int Owner;

		/// <summary>The spawning tick stamped at spawn.</summary>
		public int Tick;
	}

	/// <summary>
	/// Component access through the non-generic descriptor hub, following the
	/// repository's <c>IEntityWithComponents</c> cast pattern.
	/// </summary>
	public static class ProbeDescriptorExtensions
	{
		/// <summary>
		/// Tries to read a component through a descriptor.
		/// </summary>
		public static bool TryGetComponent<T>(this IEntityDescriptor descriptor, out T component)
		{
			component = default;
			return descriptor is IEntityWithComponents withComponents
				&& withComponents.TryGetComponent(out component);
		}
	}
}
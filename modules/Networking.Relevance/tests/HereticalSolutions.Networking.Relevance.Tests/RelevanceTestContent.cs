using LiteEntitySystem;

namespace HereticalSolutions.Networking.Relevance.Tests
{
	/// <summary>
	/// The relevance probe network schema: the class-id enum both sides register
	/// identically.
	/// </summary>
	public enum RelevanceEntities : ushort
	{
		RelevanceProbe,
		RelevancePawn,
		RelevanceController,
	}

	/// <summary>
	/// Builds the shared relevance probe schema for server and clients.
	/// </summary>
	public static class RelevanceTypes
	{
		/// <summary>The replicated prototype key the probe entity carries.</summary>
		public const int ProbePrototypeKey = 1;

		/// <summary>The replicated prototype key the pawn entity carries.</summary>
		public const int PawnPrototypeKey = 2;

		/// <summary>Builds the relevance probe schema.</summary>
		public static EntityTypesMap<RelevanceEntities> Build() =>
			new EntityTypesMap<RelevanceEntities>()
				.Register(RelevanceEntities.RelevanceProbe, e => new RelevanceProbe(e))
				.Register(RelevanceEntities.RelevancePawn, e => new RelevancePawn(e))
				.Register(RelevanceEntities.RelevanceController, e => new RelevanceController(e));
	}

	/// <summary>
	/// The continuous input struct: unmanaged, replicated to the server every tick.
	/// The default (zero) input keeps each player active without any explicit input.
	/// </summary>
	public struct RelevanceInput
	{
		/// <summary>The horizontal move intent.</summary>
		public float MoveX;

		/// <summary>The vertical move intent.</summary>
		public float MoveY;
	}

	/// <summary>
	/// The replicated relevance probe network object: an ungrouped synced value
	/// (the every-tick control field), one group-gated synced value (the field
	/// visibility lever acts on), and the per-field client delivery counters the
	/// throttling and gating proofs measure.
	/// </summary>
	public sealed class RelevanceProbe : EntityLogic
	{
		/// <summary>The ungrouped synced score value (control field).</summary>
		public SyncVar<int> Score = new SyncVar<int>();

		/// <summary>The synced integrity value, gated by the first sync group.</summary>
		[SyncVarFlags(SyncFlags.SyncGroup1)]
		public SyncVar<float> Integrity = new SyncVar<float>();

		/// <summary>The replicated prototype key resolved against the client registry.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		/// <summary>The ungrouped synced tag value published by a second component type.</summary>
		public SyncVar<int> TagValue = new SyncVar<int>();

		/// <summary>The ungrouped score updates delivered to this instance.</summary>
		public int ScoreOnSyncCount;

		/// <summary>The gated integrity updates delivered to this instance.</summary>
		public int IntegrityOnSyncCount;

		/// <summary>The tag updates delivered to this instance.</summary>
		public int TagOnSyncCount;

		/// <summary>Creates the probe network object.</summary>
		public RelevanceProbe(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		protected override void RegisterRPC(ref RPCRegistrator r)
		{
			base.RegisterRPC(ref r);
			r.BindOnChange(this, ref Score, OnScoreSynced);
			r.BindOnChange(this, ref Integrity, OnIntegritySynced);
			r.BindOnChange(this, ref TagValue, OnTagSynced);
		}

		private void OnScoreSynced(int value)
		{
			ScoreOnSyncCount++;
		}

		private void OnIntegritySynced(float value)
		{
			IntegrityOnSyncCount++;
		}

		private void OnTagSynced(int value)
		{
			TagOnSyncCount++;
		}
	}

	/// <summary>
	/// The owned pawn network object: a controlled entity that carries the player's
	/// controller so the player becomes active and state flows. Its synced fields
	/// are irrelevant to relevance enforcement.
	/// </summary>
	public sealed class RelevancePawn : PawnLogic
	{
		/// <summary>The replicated world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>The replicated prototype key resolved against the client registry.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		/// <summary>Creates the pawn network object.</summary>
		public RelevancePawn(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}

	/// <summary>
	/// The human controller: continuous input toward the server. Its default (zero)
	/// input is sent automatically by the client, which keeps the player active.
	/// </summary>
	public sealed class RelevanceController : HumanControllerLogic<RelevanceInput>
	{
		/// <summary>Creates the controller.</summary>
		public RelevanceController(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}

	/// <summary>
	/// The authoritative probe state component: the replicated pair the consumer
	/// policy and the publication handler read from.
	/// </summary>
	public class RelevanceProbeStateComponent
	{
		/// <summary>The probe score.</summary>
		public int Score;

		/// <summary>The probe integrity.</summary>
		public float Integrity;
	}

	/// <summary>
	/// A second authoritative component type on the same entity: its own
	/// publication handler proves the update-interval throttle keeps a separate
	/// pending-publish slot per component type, so suppressed writes of one
	/// component type are never overwritten by another's.
	/// </summary>
	public class RelevanceProbeTagComponent
	{
		/// <summary>The probe tag value.</summary>
		public int Tag;
	}

	/// <summary>
	/// The authoritative pawn state component.
	/// </summary>
	public class RelevancePawnStateComponent
	{
		/// <summary>The world X.</summary>
		public float X;

		/// <summary>The world Y.</summary>
		public float Y;
	}

	/// <summary>
	/// Component access through the non-generic descriptor hub, following the
	/// repository's <c>IEntityWithComponents</c> cast pattern.
	/// </summary>
	public static class RelevanceDescriptorExtensions
	{
		/// <summary>
		/// Tries to read a component through a descriptor.
		/// </summary>
		public static bool TryGetComponent<T>(this HereticalSolutions.Entities.IEntityDescriptor descriptor, out T component)
		{
			component = default;
			return descriptor is HereticalSolutions.Entities.IEntityWithComponents withComponents
				&& withComponents.TryGetComponent(out component);
		}
	}
}
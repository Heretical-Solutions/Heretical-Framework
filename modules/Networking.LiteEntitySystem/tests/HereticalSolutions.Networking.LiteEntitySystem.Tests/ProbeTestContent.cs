using System;
using System.Collections.Generic;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The probe network schema: the class-id enum both sides register identically.
	/// </summary>
	public enum ProbeEntities : ushort
	{
		ReplicatedProbe,
		ProbePawn,
		ProbeController,
		PredictedPulseMarker,
	}

	/// <summary>
	/// Builds the shared probe schema for server and clients.
	/// </summary>
	public static class ProbeTypes
	{
		/// <summary>The replicated prototype key the probe entity carries.</summary>
		public const int ProbePrototypeKey = 1;

		/// <summary>The replicated prototype key the pawn entity carries.</summary>
		public const int PawnPrototypeKey = 2;

		/// <summary>The replicated prototype key the predicted pulse marker carries.</summary>
		public const int MarkerPrototypeKey = 3;

		/// <summary>Builds the probe schema.</summary>
		public static EntityTypesMap<ProbeEntities> Build() =>
			new EntityTypesMap<ProbeEntities>()
				.Register(ProbeEntities.ReplicatedProbe, e => new ReplicatedProbe(e))
				.Register(ProbeEntities.ProbePawn, e => new ProbePawn(e))
				.Register(ProbeEntities.ProbeController, e => new ProbeController(e))
				.Register(ProbeEntities.PredictedPulseMarker, e => new PredictedPulseMarker(e));
	}

	/// <summary>
	/// The continuous input struct: unmanaged, replicated to the server every tick.
	/// </summary>
	public struct ProbeInput
	{
		/// <summary>The horizontal move intent.</summary>
		public float MoveX;

		/// <summary>The vertical move intent.</summary>
		public float MoveY;

		/// <summary>The fire intent.</summary>
		public bool Fire;
	}

	/// <summary>
	/// The reliable class request: exercises the reflective serialization path of
	/// the transport (the compatibility-critical path for the LiteNetLib floor).
	/// </summary>
	public class ProbeActionRequest
	{
		/// <summary>The requested action code.</summary>
		public int ActionCode { get; set; }

		/// <summary>The target code the action concerns.</summary>
		public int TargetCode { get; set; }
	}

	/// <summary>
	/// The replicated probe network object: three synced values (two of them the
	/// proof's replicated pair, one group-gated) plus one server RPC.
	/// </summary>
	public sealed class ReplicatedProbe : EntityLogic
	{
		/// <summary>The synced score value.</summary>
		public SyncVar<int> Score = new SyncVar<int>();

		/// <summary>The synced integrity value, gated by the first sync group.</summary>
		[SyncVarFlags(SyncFlags.SyncGroup1)]
		public SyncVar<float> Integrity = new SyncVar<float>();

		/// <summary>The replicated prototype key resolved against the client registry.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		private static RemoteCall<int> PulseAction;

		/// <summary>The last pulse code observed by this instance.</summary>
		public int LastPulseCode = -1;

		/// <summary>The pulse count observed by this instance.</summary>
		public int PulseCount;

		/// <summary>The sync-group-change count observed by this instance.</summary>
		public int SyncGroupsChangedCount;

		/// <summary>The replicated integrity updates delivered to this instance.</summary>
		public int IntegrityOnSyncCount;

		/// <summary>Creates the probe network object.</summary>
		public ReplicatedProbe(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <summary>Triggers the server RPC toward every client.</summary>
		public void Pulse(int code) => ExecuteRPC(PulseAction, code);

		/// <inheritdoc/>
		protected override void RegisterRPC(ref RPCRegistrator r)
		{
			base.RegisterRPC(ref r);
			r.CreateRPCAction(this, OnPulse, ref PulseAction, ExecuteFlags.SendToAll);
			r.BindOnChange(this, ref Score, OnScoreSynced);
			r.BindOnChange(this, ref Integrity, OnIntegritySynced);
		}

		/// <inheritdoc/>
		protected override void OnSyncGroupsChanged(SyncGroup enabledGroups)
		{
			SyncGroupsChangedCount++;
		}

		private void OnPulse(int code)
		{
			LastPulseCode = code;
			PulseCount++;
		}

		private void OnScoreSynced(int value)
		{
			LesProbeProjection.WriteScore(this, value);
		}

		private void OnIntegritySynced(float value)
		{
			IntegrityOnSyncCount++;
		}
	}

	/// <summary>
	/// The owned pawn network object: position replicated from the server's
	/// validated input application, and — when the harness enables local
	/// prediction — position advanced locally from the controller's current
	/// input ahead of server reconciliation.
	/// </summary>
	public sealed class ProbePawn : PawnLogic
	{
		/// <summary>The replicated world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>The replicated prototype key resolved against the client registry.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		/// <summary>
		/// Harness flag (owner-only): when set, this pawn applies its controller's
		/// current input to its synced position locally (prediction) instead of
		/// waiting for the server's authoritative application.
		/// </summary>
		[SyncVarFlags(SyncFlags.OnlyForOwner)]
		public SyncVar<bool> PredictsLocally = new SyncVar<bool>();

		/// <summary>The logic ticks at which this instance updated (ordering measurement).</summary>
		public readonly List<int> UpdateTicks = new List<int>();

		/// <summary>The rollback boundary observations of this instance.</summary>
		public int BeforeRollbackCount;

		/// <summary>The rollback completion observations of this instance.</summary>
		public int RollbackCount;

		/// <summary>The updates observed while the manager was in a rollback window.</summary>
		public int UpdatesInRollBackState;

		/// <summary>The updates observed in normal (non-rollback) simulation.</summary>
		public int UpdatesInNormalState;

		/// <summary>Creates the pawn network object.</summary>
		public ProbePawn(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <summary>
		/// Spawns a pulse marker through the predicted-entity path: on a client
		/// this creates the locally predicted marker; on the server this creates
		/// the authoritative marker that recreates the client's prediction.
		/// </summary>
		public PredictedPulseMarker SpawnPulseMarker()
			=> AddPredictedEntity<PredictedPulseMarker>(marker =>
			{
				marker.PrototypeKey.Value = ProbeTypes.MarkerPrototypeKey;
				marker.MarkerOwner.Value = OwnerId;
				marker.MarkerTick.Value = EntityManager.Tick;
			});

		/// <inheritdoc/>
		protected override void Update()
		{
			UpdateTicks.Add(EntityManager.Tick);

			if (PredictsLocally.Value && IsLocalControlled)
			{
				var controller = Controller as ProbeController;
				if (controller != null)
				{
					var input = controller.CurrentInput;
					WorldX.Value += input.MoveX * LesIntegrationFixture.MoveStep;
					WorldY.Value += input.MoveY * LesIntegrationFixture.MoveStep;
				}
			}

			if (EntityManager.InRollBackState)
				UpdatesInRollBackState++;
			else
				UpdatesInNormalState++;

			base.Update();
		}

		/// <inheritdoc/>
		protected override void OnBeforeRollback()
		{
			BeforeRollbackCount++;
			base.OnBeforeRollback();
		}

		/// <inheritdoc/>
		protected override void OnRollback()
		{
			RollbackCount++;
			base.OnRollback();
		}
	}

	/// <summary>
	/// The human controller: continuous input toward the server, and the reliable
	/// class request with its result callback.
	/// </summary>
	public sealed class ProbeController : HumanControllerLogic<ProbeInput>
	{
		/// <summary>The server-side request handler; set before requests arrive.</summary>
		public Func<ProbeActionRequest, bool> ServerRequestHandler;

		/// <summary>Creates the controller.</summary>
		public ProbeController(EntityParams entityParams)
			: base(entityParams)
		{
			if (IsServer)
				SubscribeToClientRequest<ProbeActionRequest>(OnServerRequest);
		}

		/// <summary>Queues the pending input for the next send (client side).</summary>
		public void SetInput(float moveX, float moveY, bool fire)
		{
			ref var input = ref ModifyPendingInput();
			input.MoveX = moveX;
			input.MoveY = moveY;
			input.Fire = fire;
			LesProbeProjection.NoteInputProduced(EntityManager);
		}

		/// <summary>Sends the reliable class request with its result callback (client side).</summary>
		public void SendProbeAction(ProbeActionRequest request, Action<bool> onResult)
			=> SendRequest(request, onResult);

		private bool OnServerRequest(ProbeActionRequest request)
			=> ServerRequestHandler?.Invoke(request) ?? false;
	}

	/// <summary>
	/// The client-predicted pulse marker: spawned through the predicted-entity
	/// path on the client and recreated by the server's authoritative counterpart.
	/// Records the rollback and recreation observations the prediction proofs
	/// measure, and reconciles the recreated identity through the projection seam.
	/// </summary>
	public sealed class PredictedPulseMarker : PredictableEntityLogic
	{
		/// <summary>The replicated prototype key resolved against the client registry.</summary>
		public SyncVar<int> PrototypeKey = new SyncVar<int>();

		/// <summary>The owner player id stamped at spawn.</summary>
		public SyncVar<int> MarkerOwner = new SyncVar<int>();

		/// <summary>The spawning tick stamped at spawn.</summary>
		public SyncVar<int> MarkerTick = new SyncVar<int>();

		/// <summary>The rollback boundary observations of this instance.</summary>
		public int BeforeRollbackCount;

		/// <summary>The rollback completion observations of this instance.</summary>
		public int RollbackCount;

		/// <summary>The server-confirmed recreation observations of this instance.</summary>
		public int RecreatedCount;

		/// <summary>Creates the predicted pulse marker.</summary>
		public PredictedPulseMarker(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		protected override void OnBeforeRollback()
		{
			BeforeRollbackCount++;
			base.OnBeforeRollback();
		}

		/// <inheritdoc/>
		protected override void OnRollback()
		{
			RollbackCount++;
			base.OnRollback();
		}

		/// <inheritdoc/>
		protected override void OnEntityRecreated(PredictableEntityLogic localPredictedEntity)
		{
			RecreatedCount++;
			LesProbeProjection.ReconcilePredictedRecreation(EntityManager, this, localPredictedEntity);
			base.OnEntityRecreated(localPredictedEntity);
		}
	}
}
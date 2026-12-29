using System;

using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// A vitality intrinsic component for the dynamic-catalog proof: a second
	/// deviable component so the sparse deviation shape can be measured against
	/// the full-record baseline.
	/// </summary>
	public struct FlyweightVitalityComponent
	{
		public int Health;
		public int MaxHealth;
		public int Shield;
	}

	/// <summary>
	/// A movement intrinsic component for the dynamic-catalog proof.
	/// </summary>
	public struct FlyweightMovementComponent
	{
		public float MoveSpeed;
		public float RotationSpeed;
	}

	/// <summary>
	/// An appearance intrinsic component for the dynamic-catalog proof.
	/// </summary>
	public struct FlyweightAppearanceComponent
	{
		public int ColorR;
		public int ColorG;
		public int ColorB;
		public int Style;
	}

	/// <summary>
	/// The full record payload as one fixed unmanaged packing — the full-
	/// replication baseline arm's wire shape: any deviation change rewrites the
	/// whole packing, so the replication stream resends the entire record
	/// payload instead of only the deviation.
	/// </summary>
	public struct FlyweightFullRecordWire
	{
		public float StatsSpeed;
		public int StatsFootwear;
		public int StatsArmor;
		public int VitalityHealth;
		public int VitalityMaxHealth;
		public int VitalityShield;
		public float MovementMoveSpeed;
		public float MovementRotationSpeed;
		public int AppearanceColorR;
		public int AppearanceColorG;
		public int AppearanceColorB;
		public int AppearanceStyle;
	}

	/// <summary>
	/// The dynamic-catalog proof schema: the class-id enum both sides register
	/// identically. The static anchor carries the baseline catalog manifest; the
	/// dynamic anchor carries runtime catalog updates; the deviation replica and
	/// the predicted pawn carry the sparse per-component deviation wire fields;
	/// the full-record replica carries the full-payload baseline shape.
	/// </summary>
	public enum FlyweightDynamicEntities : ushort
	{
		StaticCatalogAnchor,
		DynamicCatalogAnchor,
		DeviationReplica,
		FullRecordReplica,
		DeviationPawn,
		FullRecordPawn,
		DeviationController,
	}

	/// <summary>
	/// Builds the shared dynamic-catalog proof schema for server and clients.
	/// </summary>
	public static class FlyweightDynamicTypes
	{
		/// <summary>Builds the proof schema.</summary>
		public static EntityTypesMap<FlyweightDynamicEntities> Build() =>
			new EntityTypesMap<FlyweightDynamicEntities>()
				.Register(FlyweightDynamicEntities.StaticCatalogAnchor, e => new FlyweightCatalogAnchorEntity(e))
				.Register(FlyweightDynamicEntities.DynamicCatalogAnchor, e => new DynamicCatalogAnchorEntity(e))
				.Register(FlyweightDynamicEntities.DeviationReplica, e => new DeviationReplicaEntity(e))
				.Register(FlyweightDynamicEntities.FullRecordReplica, e => new FullRecordReplicaEntity(e))
				.Register(FlyweightDynamicEntities.DeviationPawn, e => new DeviationPawnEntity(e))
				.Register(FlyweightDynamicEntities.FullRecordPawn, e => new FullRecordPawnEntity(e))
				.Register(FlyweightDynamicEntities.DeviationController, e => new DeviationControllerEntity(e));
	}

	/// <summary>
	/// The replicated dynamic-catalog anchor: carries the runtime catalog update
	/// wire packing over the reliable replication stream. The anchor type owns
	/// the replicated field shape; the seam keeps the library independent of it.
	/// </summary>
	public sealed class DynamicCatalogAnchorEntity : EntityLogic, IFlyweightDynamicCatalogAnchor
	{
		/// <summary>The replicated catalog update wire packing.</summary>
		public SyncVar<FlyweightCatalogUpdateWire> CatalogUpdate = new SyncVar<FlyweightCatalogUpdateWire>();

		/// <summary>Creates the dynamic catalog anchor.</summary>
		public DynamicCatalogAnchorEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		public void WriteCatalogUpdate(FlyweightCatalogUpdateWire wire)
		{
			CatalogUpdate.Value = wire;
		}

		/// <inheritdoc/>
		public bool TryReadCatalogUpdate(out FlyweightCatalogUpdateWire wire)
		{
			wire = CatalogUpdate.Value;
			return true;
		}
	}

	/// <summary>
	/// The sparse deviation replica: carries the compact catalog alias, the
	/// binding's inline suppression mask, the per-component deviation wire
	/// fields (overridden state + override value per deviable component), and
	/// the ordinary local state. Inherited components send their state only —
	/// the full intrinsic record never rides the entity.
	/// </summary>
	public sealed class DeviationReplicaEntity : EntityLogic
	{
		/// <summary>The replicated catalog alias the binding references.</summary>
		public SyncVar<int> CatalogAlias = new SyncVar<int>();

		/// <summary>The replicated inline suppression mask of the binding.</summary>
		public SyncVar<ulong> SuppressionMask = new SyncVar<ulong>();

		/// <summary>The stats component's overridden deviation state.</summary>
		public SyncVar<bool> StatsOverridden = new SyncVar<bool>();

		/// <summary>The stats component's override value.</summary>
		public SyncVar<FlyweightStatsComponent> StatsValue = new SyncVar<FlyweightStatsComponent>();

		/// <summary>The vitality component's overridden deviation state.</summary>
		public SyncVar<bool> VitalityOverridden = new SyncVar<bool>();

		/// <summary>The vitality component's override value.</summary>
		public SyncVar<FlyweightVitalityComponent> VitalityValue = new SyncVar<FlyweightVitalityComponent>();

		/// <summary>The movement component's overridden deviation state.</summary>
		public SyncVar<bool> MovementOverridden = new SyncVar<bool>();

		/// <summary>The movement component's override value.</summary>
		public SyncVar<FlyweightMovementComponent> MovementValue = new SyncVar<FlyweightMovementComponent>();

		/// <summary>The appearance component's overridden deviation state.</summary>
		public SyncVar<bool> AppearanceOverridden = new SyncVar<bool>();

		/// <summary>The appearance component's override value.</summary>
		public SyncVar<FlyweightAppearanceComponent> AppearanceValue = new SyncVar<FlyweightAppearanceComponent>();

		/// <summary>The replicated local world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated local world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>Creates the deviation replica.</summary>
		public DeviationReplicaEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}

	/// <summary>
	/// The full-record replica (full-replication baseline arm): carries the
	/// compact catalog alias, the suppression mask, and the entire record
	/// payload as one synced packing. Any deviation change rewrites the whole
	/// packing — the cost the sparse deviation shape avoids.
	/// </summary>
	public sealed class FullRecordReplicaEntity : EntityLogic
	{
		/// <summary>The replicated catalog alias the binding references.</summary>
		public SyncVar<int> CatalogAlias = new SyncVar<int>();

		/// <summary>The replicated inline suppression mask of the binding.</summary>
		public SyncVar<ulong> SuppressionMask = new SyncVar<ulong>();

		/// <summary>The full record payload packing.</summary>
		public SyncVar<FlyweightFullRecordWire> FullRecord = new SyncVar<FlyweightFullRecordWire>();

		/// <summary>The replicated local world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated local world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>Creates the full-record replica.</summary>
		public FullRecordReplicaEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}
	}

	/// <summary>
	/// The pawn input for the deviation prediction proof.
	/// </summary>
	public struct DeviationPawnInput
	{
		/// <summary>The horizontal move intent.</summary>
		public float MoveX;

		/// <summary>The vertical move intent.</summary>
		public float MoveY;
	}

	/// <summary>
	/// The predicted deviation pawn: a client-owned pawn carrying the sparse
	/// per-component deviation wire fields plus the prediction lifecycle's
	/// position prediction and rollback boundary observations. The client's
	/// local deviation writes are prediction-lifecycle-tracked state; the
	/// rollback window restores them to the server-confirmed state and the
	/// projection converges through the tick-driven deviation application.
	/// </summary>
	public sealed class DeviationPawnEntity : PawnLogic
	{
		/// <summary>The replicated catalog alias the pawn's binding references.</summary>
		public SyncVar<int> CatalogAlias = new SyncVar<int>();

		/// <summary>The replicated world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>
		/// Harness flag (owner-only): when set, this pawn applies its
		/// controller's current input to its synced position locally (prediction)
		/// instead of waiting for the server's authoritative application.
		/// </summary>
		[SyncVarFlags(SyncFlags.OnlyForOwner)]
		public SyncVar<bool> PredictsLocally = new SyncVar<bool>();

		/// <summary>The stats component's overridden deviation state.</summary>
		public SyncVar<bool> StatsOverridden = new SyncVar<bool>();

		/// <summary>The stats component's override value.</summary>
		public SyncVar<FlyweightStatsComponent> StatsValue = new SyncVar<FlyweightStatsComponent>();

		/// <summary>The vitality component's overridden deviation state.</summary>
		public SyncVar<bool> VitalityOverridden = new SyncVar<bool>();

		/// <summary>The vitality component's override value.</summary>
		public SyncVar<FlyweightVitalityComponent> VitalityValue = new SyncVar<FlyweightVitalityComponent>();

		/// <summary>The rollback boundary observations of this instance.</summary>
		public int BeforeRollbackCount;

		/// <summary>The rollback completion observations of this instance.</summary>
		public int RollbackCount;

		/// <summary>Creates the deviation pawn.</summary>
		public DeviationPawnEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			if (PredictsLocally.Value && IsLocalControlled)
			{
				var controller = Controller as DeviationControllerEntity;
				if (controller != null)
				{
					var input = controller.CurrentInput;
					WorldX.Value += input.MoveX * FlyweightDynamicNetworkFixture.MoveStep;
					WorldY.Value += input.MoveY * FlyweightDynamicNetworkFixture.MoveStep;
				}
			}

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
	/// The predicted full-record pawn (full-replication baseline arm): carries
	/// the entire record payload as one synced packing. Any deviation change
	/// rewrites the whole packing — the replication cost the sparse deviation
	/// shape avoids — while the prediction lifecycle exercises identically.
	/// </summary>
	public sealed class FullRecordPawnEntity : PawnLogic
	{
		/// <summary>The replicated catalog alias the pawn's binding references.</summary>
		public SyncVar<int> CatalogAlias = new SyncVar<int>();

		/// <summary>The replicated world X.</summary>
		public SyncVar<float> WorldX = new SyncVar<float>();

		/// <summary>The replicated world Y.</summary>
		public SyncVar<float> WorldY = new SyncVar<float>();

		/// <summary>
		/// Harness flag (owner-only): when set, this pawn applies its
		/// controller's current input to its synced position locally (prediction).
		/// </summary>
		[SyncVarFlags(SyncFlags.OnlyForOwner)]
		public SyncVar<bool> PredictsLocally = new SyncVar<bool>();

		/// <summary>The full record payload packing.</summary>
		public SyncVar<FlyweightFullRecordWire> FullRecord = new SyncVar<FlyweightFullRecordWire>();

		/// <summary>The rollback boundary observations of this instance.</summary>
		public int BeforeRollbackCount;

		/// <summary>The rollback completion observations of this instance.</summary>
		public int RollbackCount;

		/// <summary>Creates the full-record pawn.</summary>
		public FullRecordPawnEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <inheritdoc/>
		protected override void Update()
		{
			if (PredictsLocally.Value && IsLocalControlled)
			{
				var controller = Controller as DeviationControllerEntity;
				if (controller != null)
				{
					var input = controller.CurrentInput;
					WorldX.Value += input.MoveX * FlyweightDynamicNetworkFixture.MoveStep;
					WorldY.Value += input.MoveY * FlyweightDynamicNetworkFixture.MoveStep;
				}
			}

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
	/// The pawn controller: continuous move input toward the server.
	/// </summary>
	public sealed class DeviationControllerEntity : HumanControllerLogic<DeviationPawnInput>
	{
		/// <summary>Creates the controller.</summary>
		public DeviationControllerEntity(EntityParams entityParams)
			: base(entityParams)
		{
		}

		/// <summary>Queues the pending move input for the next send (client side).</summary>
		public void SetInput(float moveX, float moveY)
		{
			ref var input = ref ModifyPendingInput();
			input.MoveX = moveX;
			input.MoveY = moveY;
		}
	}
}
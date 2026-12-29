using System;
using System.Collections.Generic;

using HereticalSolutions.Entities;
using LiteEntitySystem;

namespace HereticalSolutions.Networking.LiteEntitySystem
{
	/// <summary>
	/// Server-side sparse deviation publication: replicates the deviations a
	/// bound domain entity carries — and only those — over the replication
	/// stream. For every component type the consumer registered, the publisher
	/// asks the consumer whether the source entity currently deviates that
	/// component, writes the overridden state to the network entity's declared
	/// wire fields, and — only when the component deviates — writes the full
	/// current override value. An inherited component sends its state (the
	/// overridden flag) and never the shared intrinsic payload, so the
	/// intrinsic record itself never rides the entity: the replicated binding's
	/// catalog alias already names it.
	/// <para>
	/// The registered component set is the consumer's bounded deviation schema:
	/// a deviated component the consumer did not register is not replicated,
	/// and a large deviation value is bounded by the consumer's own wire field
	/// shape. Reverting a deviation is conveyed by the overridden state
	/// returning to its inherited value — an explicit replicated state the
	/// client applies, never an omission.
	/// </para>
	/// <para>
	/// The consumer supplies the typed bindings (reading the source entity's
	/// deviations and writing the network entity's fields); the publisher
	/// orchestrates the sparse shape and reports honestly what it published.
	/// </para>
	/// </summary>
	/// <typeparam name="TNetworkEntity">The consumer's replicated network entity type.</typeparam>
	public sealed class LesFlyweightDeviationPublisher<TNetworkEntity>
		where TNetworkEntity : EntityLogic
	{
		private readonly List<DeviationFieldRegistration> registrations =
			new List<DeviationFieldRegistration>();

		/// <summary>
		/// Registers one deviation-capable component type: how to read the
		/// source entity's deviation state and value, and how to write the
		/// network entity's overridden state and override value wire fields.
		/// </summary>
		/// <typeparam name="T">The deviable component type.</typeparam>
		/// <param name="hasDeviation">
		/// Whether the source entity currently carries a local deviation of the
		/// component.
		/// </param>
		/// <param name="readDeviation">The source entity's current override value.</param>
		/// <param name="writeOverridden">Writes the network entity's overridden state.</param>
		/// <param name="writeOverride">Writes the network entity's override value.</param>
		/// <exception cref="ArgumentException">The component type is already registered.</exception>
		public void RegisterDeviationField<T>(
			Func<EntityRef, bool> hasDeviation,
			Func<EntityRef, T> readDeviation,
			Action<TNetworkEntity, bool> writeOverridden,
			Action<TNetworkEntity, T> writeOverride)
		{
			if (hasDeviation == null)
				throw new ArgumentNullException(nameof(hasDeviation));

			if (readDeviation == null)
				throw new ArgumentNullException(nameof(readDeviation));

			if (writeOverridden == null)
				throw new ArgumentNullException(nameof(writeOverridden));

			if (writeOverride == null)
				throw new ArgumentNullException(nameof(writeOverride));

			lock (registrations)
			{
				foreach (var existing in registrations)
				{
					if (existing.ComponentType == typeof(T))
						throw new ArgumentException(
							$"Deviation wire fields for component '{typeof(T)}' are already registered.",
							nameof(writeOverridden));
				}

				registrations.Add(new DeviationFieldRegistration
				{
					ComponentType = typeof(T),
					HasDeviation = hasDeviation,
					ReadDeviation = reference => readDeviation(reference),
					WriteOverridden = writeOverridden,
					WriteOverride = (entity, value) => writeOverride(entity, (T)value),
				});
			}
		}

		/// <summary>
		/// Publishes the source entity's current deviation state to the network
		/// entity: every registered component's overridden state is written, and
		/// every deviated component's full current override value is written
		/// beside it. Inherited components write their state only — the shared
		/// intrinsic payload never rides the entity.
		/// </summary>
		/// <param name="sourceEntity">The bound domain entity whose deviations are published.</param>
		/// <param name="target">The network entity carrying the deviation wire fields.</param>
		/// <param name="publishedCount">The number of deviated components published.</param>
		/// <param name="failureReason">The honest failure reason when publication fails.</param>
		/// <returns>Whether the deviation state was published.</returns>
		/// <exception cref="ArgumentNullException">The target is null.</exception>
		public bool TryPublish(
			EntityRef sourceEntity,
			TNetworkEntity target,
			out int publishedCount,
			out string failureReason)
		{
			publishedCount = 0;
			failureReason = null;

			if (target == null)
			{
				failureReason = "The network entity carrying the deviation wire fields is null.";
				return false;
			}

			List<DeviationFieldRegistration> snapshot;
			lock (registrations)
			{
				snapshot = new List<DeviationFieldRegistration>(registrations);
			}

			foreach (var registration in snapshot)
			{
				var hasDeviation = registration.HasDeviation(sourceEntity);

				registration.WriteOverridden(target, hasDeviation);

				if (hasDeviation)
				{
					registration.WriteOverride(target, registration.ReadDeviation(sourceEntity));
					publishedCount++;
				}
			}

			return true;
		}

		private sealed class DeviationFieldRegistration
		{
			public Type ComponentType;
			public Func<EntityRef, bool> HasDeviation;
			public Func<EntityRef, object> ReadDeviation;
			public Action<TNetworkEntity, bool> WriteOverridden;
			public Action<TNetworkEntity, object> WriteOverride;
		}
	}

	/// <summary>
	/// Client-side sparse deviation application: reads the deviation state a
	/// replicated (or locally predicted) network entity carries and applies it
	/// to the consumer's projection entity — setting or replacing a deviation
	/// where the wire state reports an override, and reverting to the shared
	/// intrinsic value where the wire state reports the inherited state. The
	/// application is state-based and idempotent: a full state and an
	/// incremental change converge the projection to identical content, and a
	/// replayed application never double-applies.
	/// <para>
	/// The overridden state is authoritative replicated state, never derived
	/// from comparing values: an override equal to the intrinsic value is still
	/// an override, and a revert is the state returning to inherited — an
	/// explicit replicated state, never an omitted value. Reverting a component
	/// the projection does not deviate is a no-op, not a failure.
	/// </para>
	/// <para>
	/// The consumer supplies the typed bindings (reading the wire fields and
	/// applying the deviation to the projection); the applier orchestrates the
	/// sparse shape and reports honestly what it applied. Predicted deviation
	/// state rides the prediction lifecycle's rollback-tracked fields: when the
	/// lifecycle rolls the fields back, the consumer re-applies them through
	/// this surface and the projection converges to the server-authoritative
	/// state.
	/// </para>
	/// </summary>
	/// <typeparam name="TNetworkEntity">The consumer's network entity type carrying the deviation wire fields.</typeparam>
	public sealed class LesFlyweightDeviationApplier<TNetworkEntity>
		where TNetworkEntity : EntityLogic
	{
		private readonly List<DeviationApplyRegistration> registrations =
			new List<DeviationApplyRegistration>();

		/// <summary>
		/// Registers one deviation-capable component type: how to read the
		/// network entity's overridden state and override value wire fields, how
		/// to apply an override to the projection entity, and how to revert the
		/// projection's deviation of the component.
		/// </summary>
		/// <typeparam name="T">The deviable component type.</typeparam>
		/// <param name="readOverridden">Reads the wire state's overridden flag.</param>
		/// <param name="readOverride">Reads the wire state's override value.</param>
		/// <param name="applyOverride">
		/// Applies the override to the projection entity; false when the
		/// projection rejects it.
		/// </param>
		/// <param name="revertOverride">
		/// Reverts the projection's deviation of the component; a component
		/// without a local deviation is a no-op.
		/// </param>
		/// <exception cref="ArgumentException">The component type is already registered.</exception>
		public void RegisterDeviationField<T>(
			Func<TNetworkEntity, bool> readOverridden,
			Func<TNetworkEntity, T> readOverride,
			Func<EntityRef, T, bool> applyOverride,
			Action<EntityRef> revertOverride)
		{
			if (readOverridden == null)
				throw new ArgumentNullException(nameof(readOverridden));

			if (readOverride == null)
				throw new ArgumentNullException(nameof(readOverride));

			if (applyOverride == null)
				throw new ArgumentNullException(nameof(applyOverride));

			if (revertOverride == null)
				throw new ArgumentNullException(nameof(revertOverride));

			lock (registrations)
			{
				foreach (var existing in registrations)
				{
					if (existing.ComponentType == typeof(T))
						throw new ArgumentException(
							$"Deviation application for component '{typeof(T)}' is already registered.",
							nameof(readOverridden));
				}

				registrations.Add(new DeviationApplyRegistration
				{
					ComponentType = typeof(T),
					ReadOverridden = readOverridden,
					ReadOverride = entity => readOverride(entity),
					ApplyOverride = (entity, value) => applyOverride(entity, (T)value),
					RevertOverride = revertOverride,
				});
			}
		}

		/// <summary>
		/// Applies the network entity's current deviation state to the
		/// projection entity: every deviated component's override is set or
		/// replaced, and every component whose wire state reports the inherited
		/// state is reverted. The projection's resulting content is identical
		/// whether it arrived as one full state or as incremental changes.
		/// </summary>
		/// <param name="targetEntity">The projection entity carrying the flyweight binding.</param>
		/// <param name="source">The network entity carrying the deviation wire fields.</param>
		/// <param name="appliedCount">The number of deviated components applied.</param>
		/// <param name="failureReason">The honest failure reason when application fails.</param>
		/// <returns>Whether the deviation state was applied.</returns>
		/// <exception cref="ArgumentNullException">The source is null.</exception>
		public bool TryApply(
			EntityRef targetEntity,
			TNetworkEntity source,
			out int appliedCount,
			out string failureReason)
		{
			appliedCount = 0;
			failureReason = null;

			if (source == null)
			{
				failureReason = "The network entity carrying the deviation wire fields is null.";
				return false;
			}

			List<DeviationApplyRegistration> snapshot;
			lock (registrations)
			{
				snapshot = new List<DeviationApplyRegistration>(registrations);
			}

			foreach (var registration in snapshot)
			{
				if (registration.ReadOverridden(source))
				{
					var value = registration.ReadOverride(source);

					if (!registration.ApplyOverride(targetEntity, value))
					{
						failureReason =
							$"The projection rejected the replicated deviation of component '{registration.ComponentType}'.";
						return false;
					}

					appliedCount++;
				}
				else
				{
					registration.RevertOverride(targetEntity);
				}
			}

			return true;
		}

		private sealed class DeviationApplyRegistration
		{
			public Type ComponentType;
			public Func<TNetworkEntity, bool> ReadOverridden;
			public Func<TNetworkEntity, object> ReadOverride;
			public Func<EntityRef, object, bool> ApplyOverride;
			public Action<EntityRef> RevertOverride;
		}
	}
}
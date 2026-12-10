using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Default visitor: delegates to the current command's format via a
	/// <see cref="FormatContext"/> built from the command (never passes the
	/// command down — P13 fix kept). Its populate path uses the compiled
	/// member accessor plan.
	/// </summary>
	public partial class DefaultVisitor
		: ISerializationVisitor
	{
		private readonly ILogger logger;

		public DefaultVisitor(
			ILogger logger = null)
		{
			this.logger = logger;
		}

		#region ISerializationVisitor

		#region CanVisit

		/// <inheritdoc/>
		public bool CanVisit<TVisitable>(
			TVisitable visitable)
		{
			return true;
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return true;
		}

		#endregion

		#region VisitSave

		/// <inheritdoc/>
		public bool VisitSave<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitSave(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitSave(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			return command
				.FormatSerializer
				.Serialize(
					formatContext,
					visitableType,
					visitableObject);
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public bool VisitLoad<TVisitable>(
			ISerializer serializer,
			out TVisitable visitable)
		{
			var result = VisitLoad(
				serializer,
				typeof(TVisitable),
				out var visitableObject);

			visitable = result
				? (TVisitable)visitableObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool VisitLoad(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject)
		{
			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			return command
				.FormatSerializer
				.Deserialize(
					formatContext,
					visitableType,
					out visitableObject);
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public bool VisitPopulate<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitPopulate(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitPopulate(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			// Population strategy selection (Stage 12.2):
			// P1 (registered visitor) is handled upstream by TypeVisitor.
			// P3 (immutable) — produce-new + holder assignment — is handled by
			// the containing visitor; at root level immutable populate is a
			// documented no-op failure.
			// P2 (compiled accessor plan) is this visitor's path.
			if (visitableType.IsValueType && !IsMutableStruct(visitableType))
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning(
						$"POPULATE ON IMMUTABLE ROOT VALUE TYPE {visitableType.Name} IS A NO-OP — " +
						$"use Deserialize and assign the result into the holder (Stage 12.2 P3)");

				return false;
			}

			var command = serializer.CurrentCommand;

			var formatContext = new FormatContext(
				command.DataConverter,
				command.SerializationMedium,
				command.Arguments);

			// Deserialize a fresh instance through the format, then apply the
			// compiled accessor plan onto the target
			if (!command
				.FormatSerializer
				.Deserialize(
					formatContext,
					visitableType,
					out var freshInstance))
			{
				return false;
			}

			MemberAccessPlanCache
				.GetPlan(visitableType)
				.CopySerializableMembers(
					freshInstance,
					visitableObject);

			return true;
		}

		#endregion

		#endregion

		private static bool IsMutableStruct(
			Type type)
		{
			// A struct is treated as mutable for populate purposes only if it has
			// at least one settable public field/property (the plan can write to)
			return MemberAccessPlanCache
				.GetPlan(type)
				.HasWritableMembers;
		}
	}
}

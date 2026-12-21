using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence;

namespace HereticalSolutions.ProceduralEnums.Persistence
{
	/// <summary>
	/// Serialization visitor for a procedural enum <b>member</b>. Serializes the
	/// member by its <see cref="IProcEnum{TValue, TEnum}.Value"/> (never by Index
	/// — indices are build-order-dependent). Population resolves the value back
	/// to a member through the target registry supplied as a command argument
	/// (see <c>WithRegistry</c>) — an unknown value fails the operation; the
	/// resolved member is assigned into the holder by the containing populate
	/// context (members are immutable singletons).
	/// </summary>
	public class ProcEnumMemberVisitor<TValue, TEnum>
		: ISerializationVisitor
		where TEnum : IProcEnum<TValue, TEnum>
	{
		private readonly ILogger logger;

		public ProcEnumMemberVisitor(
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
			return CanVisit(
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return typeof(IProcEnum<TValue, TEnum>).IsAssignableFrom(visitableType);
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
			if (!(visitableObject is IProcEnum<TValue, TEnum> member))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT A PROC ENUM MEMBER: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			// Serialize by Value, never by Index — indices are build-order-dependent
			var valueString = member.Value?.ToString() ?? string.Empty;

			return serializer.Serialize<string>(valueString);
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
			visitableObject = default;

			if (!serializer.Deserialize<string>(out var valueString))
			{
				return false;
			}

			if (!TryResolveMember(
				serializer,
				valueString,
				out var member))
			{
				return false;
			}

			visitableObject = member;

			return true;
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
			// Members are immutable singletons — populate resolves the member
			// and the containing context assigns it into the holder. At this level
			// (the member itself is the target) populate is load-and-report; the
			// holder assignment happens in the containing visitor.
			if (!VisitLoad(
				serializer,
				visitableType,
				out var member))
			{
				return false;
			}

			// The resolved member is returned via the load path; the containing
			// visitor assigns it into the holder
			return true;
		}

		#endregion

		#endregion

		private bool TryResolveMember(
			ISerializer serializer,
			string valueString,
			out TEnum member)
		{
			member = default;

			// The registry comes from the command argument
			if (!(serializer.CurrentCommand.Arguments?.Has<IProcEnumRegistryArgument<TValue, TEnum>>() ?? false))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"NO PROC ENUM REGISTRY IN THE SERIALIZATION CONTEXT — " +
						$"push one via .WithRegistry(registry)");

				return false;
			}

			var registry = serializer
				.CurrentCommand
				.Arguments
				.Get<IProcEnumRegistryArgument<TValue, TEnum>>()
				.Registry;

			// The registry is keyed by TValue; the value string is the TValue's
			// string form. Convert the string back to TValue via the registry's
			// own value type (the registry resolves by value).
			// For string-valued enums (the common case) the value IS the string.
			TValue value;

			if (typeof(TValue) == typeof(string))
			{
				value = (TValue)(object)valueString;
			}
			else
			{
				try
				{
					value = (TValue)Convert.ChangeType(
						valueString,
						typeof(TValue),
						System.Globalization.CultureInfo.InvariantCulture);
				}
				catch (Exception exception)
				{
					logger?
						.Prepare(GetType(), ESeverity.ERROR)
						.LogError(
							$"COULD NOT CONVERT VALUE STRING '{valueString}' TO {typeof(TValue).Name}: {exception.Message}");

					return false;
				}
			}

			// Strict fail on unknown value
			if (!registry.TryGetByValue(
				value,
				out member))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"UNKNOWN PROC ENUM VALUE: '{valueString}' NOT IN REGISTRY");

				return false;
			}

			return true;
		}
	}
}

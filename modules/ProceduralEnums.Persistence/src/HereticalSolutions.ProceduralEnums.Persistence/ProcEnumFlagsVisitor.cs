using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence;

namespace HereticalSolutions.ProceduralEnums.Persistence
{
	/// <summary>
	/// Serialization visitor for a procedural enum <b>flag set</b>. Serializes one
	/// string per set member (its <see cref="IProcEnum{TValue, TEnum}.Value"/>),
	/// ascending index order. Population resolves each value through the target
	/// registry supplied as a command argument (see <c>WithRegistry</c>) and folds
	/// them into a new set — an unknown value fails the operation; the resolved set
	/// is assigned into the holder by the containing populate context
	/// (<see cref="ProcEnumFlags{TValue, TEnum}"/> is a readonly struct).
	/// </summary>
	public class ProcEnumFlagsVisitor<TValue, TEnum>
		: ISerializationVisitor
		where TEnum : IProcEnum<TValue, TEnum>
	{
		private readonly ILogger logger;

		public ProcEnumFlagsVisitor(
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
			return visitableType == typeof(ProcEnumFlags<TValue, TEnum>);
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
			if (!(visitableObject is ProcEnumFlags<TValue, TEnum> flags))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT A PROC ENUM FLAGS: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			// One string per set member (its Value), ascending index order
			var memberValues = new List<string>(flags.Count);

			foreach (var member in flags.Members)
			{
				memberValues.Add(member.Value?.ToString() ?? string.Empty);
			}

			return serializer.Serialize<string[]>(memberValues.ToArray());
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

			if (!serializer.Deserialize<string[]>(out var memberValues))
			{
				return false;
			}

			if (!TryResolveFlags(
				serializer,
				memberValues,
				out var flags))
			{
				return false;
			}

			visitableObject = flags;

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
			// ProcEnumFlags is a readonly struct — populate resolves the set
			// and the containing context assigns it into the holder
			if (!VisitLoad(
				serializer,
				visitableType,
				out var flags))
			{
				return false;
			}

			return true;
		}

		#endregion

		#endregion

		private bool TryResolveFlags(
			ISerializer serializer,
			string[] memberValues,
			out ProcEnumFlags<TValue, TEnum> flags)
		{
			flags = default;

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

			var result = registry.None;

			foreach (var valueString in memberValues)
			{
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
					out var member))
				{
					logger?
						.Prepare(GetType(), ESeverity.ERROR)
						.LogError(
							$"UNKNOWN PROC ENUM VALUE: '{valueString}' NOT IN REGISTRY");

					return false;
				}

				result = result.With(member);
			}

			flags = result;

			return true;
		}
	}
}

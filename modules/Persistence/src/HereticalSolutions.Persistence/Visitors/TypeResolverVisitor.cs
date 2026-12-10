using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Visitor for <see cref="Type"/> values: serializes a Type as its portable
	/// name via <see cref="ITypeResolver"/> (never
	/// AssemblyQualifiedName), deserializes by resolving the name back.
	/// Hand-written in all 4 variants.
	/// </summary>
	public partial class TypeResolverVisitor
		: ISerializationVisitor
	{
		private readonly ITypeResolver typeResolver;

		private readonly ILogger logger;

		public TypeResolverVisitor(
			ITypeResolver typeResolver,
			ILogger logger = null)
		{
			this.typeResolver = typeResolver;

			this.logger = logger;
		}

		#region ISerializationVisitor

		#region CanVisit

		/// <inheritdoc/>
		public bool CanVisit<TVisitable>(
			TVisitable visitable)
		{
			return typeof(TVisitable) == typeof(Type);
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return visitableType == typeof(Type);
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
			if (!(visitableObject is Type typeToSerialize))
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"VISITABLE OBJECT IS NOT A TYPE: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var shortName = typeResolver.Resolve(typeToSerialize);

			if (string.IsNullOrEmpty(shortName))
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE TYPE TO PORTABLE NAME: {typeToSerialize.Name}");

				return false;
			}

			return serializer.Serialize<string>(shortName);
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

			if (!serializer.Deserialize<string>(out var shortName))
			{
				return false;
			}

			var resolvedType = typeResolver.Resolve(shortName);

			if (resolvedType == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"COULD NOT RESOLVE PORTABLE NAME TO TYPE: {shortName}");

				return false;
			}

			visitableObject = resolvedType;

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
			// Type is immutable — populate is produce-new + holder assignment,
			// which only the containing visitor can do (Stage 12.2 P3). At this
			// level it is a documented failure.
			logger?
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning(
					"POPULATE ON Type IS NOT SUPPORTED — Type is immutable; deserialize and assign into the holder");

			return false;
		}

		#endregion

		#endregion
	}
}

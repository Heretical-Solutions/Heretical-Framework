using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence.Codegen;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Visitor for arrays (<see cref="Array"/> — base-type match catches all
	/// array types). Save: element type name + length + per-element re-entry.
	/// Load: <see cref="Array.CreateInstance"/>. Populate: arrays cannot be
	/// resized in place — root-level populate is a documented failure;
	/// the containing visitor assigns the new array into the holder.
	/// </summary>
	[GenerateVariants(Family = "Visitor")]
	public partial class ArrayVisitor
		: ISerializationVisitor
	{
		private readonly ITypeResolver typeResolver;

		private readonly ILogger logger;

		public ArrayVisitor(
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
			return typeof(TVisitable).IsArray;
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return visitableType.IsArray;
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
			if (!(visitableObject is Array array))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT AN ARRAY: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var elementType = visitableType.GetElementType() ?? typeof(object);

			// Element type name
			if (!serializer.Serialize<string>(typeResolver.Resolve(elementType)))
			{
				return false;
			}

			// Length
			if (!serializer.Serialize<int>(array.Length))
			{
				return false;
			}

			// Elements
			foreach (var element in array)
			{
				if (!ObjectDiscriminator.WriteDiscriminated(
					serializer,
					elementType,
					element,
					typeResolver,
					logger))
				{
					return false;
				}
			}

			return true;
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

			if (!serializer.Deserialize<string>(out var elementTypeName))
			{
				return false;
			}

			var elementType = typeResolver.Resolve(elementTypeName);

			if (elementType == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"COULD NOT RESOLVE ARRAY ELEMENT TYPE: {elementTypeName}");

				return false;
			}

			if (!serializer.Deserialize<int>(out var length))
			{
				return false;
			}

			var array = Array.CreateInstance(elementType, length);

			for (int i = 0; i < length; i++)
			{
				if (!ObjectDiscriminator.ReadDiscriminated(
					serializer,
					elementType,
					out var element,
					typeResolver,
					logger))
				{
					return false;
				}

				array.SetValue(element, i);
			}

			visitableObject = array;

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
			// Arrays cannot be resized in place (Stage 4.2 ruling). Populate on a
			// root array is a documented failure; the containing visitor assigns
			// the new array into the holder (Stage 12.2 P3).
			logger?
				.Prepare(GetType(), ESeverity.WARNING)
				.LogWarning(
					$"POPULATE ON ROOT ARRAY {visitableType.Name} IS NOT SUPPORTED — " +
					$"arrays cannot be resized in place; deserialize and assign into the holder");

			return false;
		}

		#endregion

		#endregion
	}
}

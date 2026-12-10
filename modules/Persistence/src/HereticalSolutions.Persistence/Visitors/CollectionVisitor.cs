using System;
using System.Collections;

using HereticalSolutions.Logging;
using HereticalSolutions.Persistence.Codegen;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Visitor for <see cref="System.Collections.Generic.List{T}"/> and
	/// <see cref="System.Collections.Generic.ICollection{T}"/> implementations.
	/// Fills the empty placeholder. Save: element type name + count +
	/// per-element re-entry. Populate:
	/// Clear + re-add.
	/// </summary>
	[GenerateVariants(Family = "Visitor")]
	public partial class CollectionVisitor
		: ISerializationVisitor
	{
		private readonly ITypeResolver typeResolver;

		private readonly ILogger logger;

		public CollectionVisitor(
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
			return CanVisit(
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			return IsCollectionType(visitableType);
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
			if (!(visitableObject is IList list))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"VISITABLE OBJECT IS NOT A LIST: {visitableObject?.GetType()?.Name ?? "null"}");

				return false;
			}

			var elementType = GetElementType(visitableType);

			if (!serializer.Serialize<string>(typeResolver.Resolve(elementType)))
			{
				return false;
			}

			if (!serializer.Serialize<int>(list.Count))
			{
				return false;
			}

			foreach (var element in list)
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
					.LogError($"COULD NOT RESOLVE COLLECTION ELEMENT TYPE: {elementTypeName}");

				return false;
			}

			if (!serializer.Deserialize<int>(out var count))
			{
				return false;
			}

			var listType = typeof(System.Collections.Generic.List<>).MakeGenericType(elementType);

			var list = (IList)Activator.CreateInstance(listType);

			for (int i = 0; i < count; i++)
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

				list.Add(element);
			}

			visitableObject = list;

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
			// D3: load fresh, then Clear + re-add into the existing target
			if (!VisitLoad(
				serializer,
				visitableType,
				out var freshObject))
			{
				return false;
			}

			if (!(visitableObject is IList targetList)
				|| !(freshObject is IList freshList))
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"POPULATE TARGET OR FRESH VALUE IS NOT A LIST: {visitableType.Name}");

				return false;
			}

			targetList.Clear();

			foreach (var element in freshList)
			{
				targetList.Add(element);
			}

			return true;
		}

		#endregion

		#endregion

		#region Helpers

		private static bool IsCollectionType(
			Type type)
		{
			if (type.IsArray)
			{
				return false; // arrays have their own visitor
			}

			if (type.IsGenericType
				&& type.GetGenericTypeDefinition() == typeof(System.Collections.Generic.List<>))
			{
				return true;
			}

			foreach (var iface in type.GetInterfaces())
			{
				if (iface.IsGenericType
					&& iface.GetGenericTypeDefinition() == typeof(System.Collections.Generic.ICollection<>))
				{
					return true;
				}
			}

			return false;
		}

		private static Type GetElementType(
			Type collectionType)
		{
			if (collectionType.IsGenericType
				&& collectionType.GetGenericTypeDefinition() == typeof(System.Collections.Generic.List<>))
			{
				return collectionType.GetGenericArguments()[0];
			}

			foreach (var iface in collectionType.GetInterfaces())
			{
				if (iface.IsGenericType
					&& iface.GetGenericTypeDefinition() == typeof(System.Collections.Generic.ICollection<>))
				{
					return iface.GetGenericArguments()[0];
				}
			}

			return typeof(object);
		}

		#endregion
	}
}

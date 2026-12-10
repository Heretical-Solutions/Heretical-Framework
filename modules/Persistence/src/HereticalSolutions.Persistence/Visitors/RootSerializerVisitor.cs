using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Root visitor: the dispatch chain head. Order:
	/// visitable self-dispatch → type visitor → embedding visitor (nullable) →
	/// default visitor. Hand-written in all 4 variants.
	/// </summary>
	public partial class RootSerializerVisitor
		: ISerializationVisitor
	{
		private readonly TypeVisitor typeVisitor;

		private readonly ISerializationVisitor embeddingVisitor; // nullable

		private readonly DefaultVisitor defaultVisitor;

		private readonly ILogger logger;

		public RootSerializerVisitor(
			TypeVisitor typeVisitor,
			ISerializationVisitor embeddingVisitor,
			DefaultVisitor defaultVisitor,
			ILogger logger = null)
		{
			this.typeVisitor = typeVisitor;

			this.embeddingVisitor = embeddingVisitor;

			this.defaultVisitor = defaultVisitor;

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
			// The root visitor always has the default visitor as terminal fallback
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
			// 1. Visitable self-dispatch
			if (visitableObject is ISerializationVisitable visitable)
			{
				return visitable.AcceptSave(
					this,
					serializer);
			}

			// 2. Type-registered visitors
			if (typeVisitor.CanVisit(
				visitableType,
				visitableObject))
			{
				return typeVisitor.VisitSave(
					serializer,
					visitableType,
					visitableObject);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor != null
				&& embeddingVisitor.CanVisit(
					visitableType,
					visitableObject))
			{
				return embeddingVisitor.VisitSave(
					serializer,
					visitableType,
					visitableObject);
			}

			// 4. Default (format-delegating) visitor
			return defaultVisitor.VisitSave(
				serializer,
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
			// 1. Type-registered visitors
			if (typeVisitor.CanVisit(
				visitableType,
				null))
			{
				return typeVisitor.VisitLoad(
					serializer,
					visitableType,
					out visitableObject);
			}

			// 2. Embedding visitor (nullable)
			if (embeddingVisitor != null
				&& embeddingVisitor.CanVisit(
					visitableType,
					null))
			{
				return embeddingVisitor.VisitLoad(
					serializer,
					visitableType,
					out visitableObject);
			}

			// 3. Default visitor
			return defaultVisitor.VisitLoad(
				serializer,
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
			// 1. Visitable self-dispatch
			if (visitableObject is ISerializationVisitable visitable)
			{
				return visitable.AcceptPopulate(
					this,
					serializer);
			}

			// 2. Type-registered visitors
			if (typeVisitor.CanVisit(
				visitableType,
				visitableObject))
			{
				return typeVisitor.VisitPopulate(
					serializer,
					visitableType,
					visitableObject);
			}

			// 3. Embedding visitor (nullable)
			if (embeddingVisitor != null
				&& embeddingVisitor.CanVisit(
					visitableType,
					visitableObject))
			{
				return embeddingVisitor.VisitPopulate(
					serializer,
					visitableType,
					visitableObject);
			}

			// 4. Default visitor
			return defaultVisitor.VisitPopulate(
				serializer,
				visitableType,
				visitableObject);
		}

		#endregion

		#endregion
	}
}

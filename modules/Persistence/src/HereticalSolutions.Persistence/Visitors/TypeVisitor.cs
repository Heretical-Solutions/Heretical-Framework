using System;

using HereticalSolutions.Logging;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.TypeExtensions;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Type-dispatch visitor: resolves the concrete visitor for a type from the
	/// repository (exact → generic definition → interfaces → base types via
	/// <see cref="RepositoryTypeExtensions.TryGetByTypeOrDerivative{TValue}"/>).
	/// Hand-written in all 4 variants.
	/// </summary>
	public partial class TypeVisitor
		: ISerializationVisitor
	{
		private readonly IReadOnlyRepository<Type, ISerializationVisitor>
			concreteTypeVisitorRepository;

		private readonly ILogger logger;

		public TypeVisitor(
			IReadOnlyRepository<Type, ISerializationVisitor> concreteTypeVisitorRepository,
			ILogger logger = null)
		{
			this.concreteTypeVisitorRepository = concreteTypeVisitorRepository;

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
			return concreteTypeVisitorRepository.TryGetByTypeOrDerivative(
				visitableType,
				out _);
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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			return concreteVisitor.VisitSave(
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
			if (!TryGetVisitor(
				visitableType,
				null,
				out var concreteVisitor))
			{
				visitableObject = default;

				return false;
			}

			return concreteVisitor.VisitLoad(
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
			if (!TryGetVisitor(
				visitableType,
				visitableObject,
				out var concreteVisitor))
			{
				return false;
			}

			return concreteVisitor.VisitPopulate(
				serializer,
				visitableType,
				visitableObject);
		}

		#endregion

		#endregion

		private bool TryGetVisitor(
			Type visitableType,
			object visitableObject,
			out ISerializationVisitor concreteVisitor)
		{
			// Resolve the first candidate by type-or-derivative walk
			if (!concreteTypeVisitorRepository.TryGetByTypeOrDerivative(
				visitableType,
				out concreteVisitor))
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.WARNING)
					.LogWarning(
						$"NO VISITOR REGISTERED FOR TYPE: {visitableType.Name}");

				return false;
			}

			// The derivative walk matches interfaces before base types — the first
			// candidate may reject the type (e.g. CollectionVisitor rejects arrays,
			// which implement ICollection<>). Verify CanVisit; on rejection, walk
			// base types for an alternative that accepts it.
			if (concreteVisitor.CanVisit(
				visitableType,
				visitableObject))
			{
				return true;
			}

			var currentBaseType = visitableType.BaseType;

			while (currentBaseType != null)
			{
				if (concreteTypeVisitorRepository.TryGet(
					currentBaseType,
					out var baseVisitor)
					&& baseVisitor.CanVisit(
						visitableType,
						visitableObject))
				{
					concreteVisitor = baseVisitor;

					return true;
				}

				currentBaseType = currentBaseType.BaseType;
			}

			logger?
				.Prepare(
					GetType(),
					ESeverity.WARNING)
				.LogWarning(
					$"RESOLVED VISITOR {concreteVisitor.GetType().Name} REJECTED TYPE {visitableType.Name} AND NO BASE-TYPE ALTERNATIVE ACCEPTED IT");

			concreteVisitor = default;

			return false;
		}
	}
}

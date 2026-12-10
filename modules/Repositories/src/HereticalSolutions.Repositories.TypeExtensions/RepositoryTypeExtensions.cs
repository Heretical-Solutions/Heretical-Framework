using System;

namespace HereticalSolutions.Repositories.TypeExtensions
{
	/// <summary>
	/// <see cref="Type"/>-key lookup extensions over the read-only
	/// repository contract: probe by exact type, generic type definition,
	/// implemented interfaces, then base types.
	/// </summary>
	/// <remarks>
	/// O(interfaces + base-chain) per call — convenience/diagnostic
	/// helpers, not hot-path APIs. Uses only
	/// <see cref="IReadOnlyRepository{TKey, TValue}.Has"/> and
	/// <see cref="IReadOnlyRepository{TKey, TValue}.Get"/> — the portable
	/// surface — so it works on any backing, including ones that do not
	/// support enumeration.
	/// </remarks>
	public static class RepositoryTypeExtensions
	{
		/// <summary>
		/// Determines whether the repository contains a value registered
		/// under <c>typeof(TKey)</c>, its generic type definition, one of
		/// its interfaces, or one of its base types.
		/// </summary>
		public static bool HasTypeOrDerivatives<TKey, TValue>(
			this IReadOnlyRepository<Type, TValue> repository)
		{
			return repository.HasTypeOrDerivatives(
				typeof(TKey));
		}

		/// <summary>
		/// Determines whether the repository contains a value registered
		/// under the specified type, its generic type definition, one of
		/// its interfaces, or one of its base types.
		/// </summary>
		public static bool HasTypeOrDerivatives<TValue>(
			this IReadOnlyRepository<Type, TValue> repository,
			Type key)
		{
			// Type itself
			// IRepository<TKey, TValue>
			if (repository.Has(
				key))
			{
				return true;
			}

			// Type without generic parameters
			// IRepository<,>
			if (key.IsGenericType)
			{
				var genericTypeDefinition = key
					.GetGenericTypeDefinition();

				if (repository.Has(
					genericTypeDefinition))
				{
					return true;
				}
			}

			// Type's interfaces
			// IReadOnlyRepository<Type, TValue>
			// (where IRepository<TKey, TValue> : IReadOnlyRepository<Type, TValue>)
			foreach (var interfaceType in key.GetInterfaces())
			{
				// Interface type itself
				// IReadOnlyRepository<Type, TValue>
				if (repository.Has(
					interfaceType))
				{
					return true;
				}

				// Interface type without generic parameters
				// IReadOnlyRepository<,>
				if (interfaceType.IsGenericType)
				{
					var genericTypeDefinition = interfaceType
						.GetGenericTypeDefinition();

					if (repository.Has(
						genericTypeDefinition))
					{
						return true;
					}
				}
			}

			// Base types
			var currentBaseType = key.BaseType;

			while (currentBaseType != null)
			{
				// Base type itself
				if (repository.Has(
					currentBaseType))
				{
					return true;
				}

				// Base type without generic parameters
				if (currentBaseType.IsGenericType)
				{
					var genericTypeDefinition = currentBaseType
						.GetGenericTypeDefinition();

					if (repository.Has(
						genericTypeDefinition))
					{
						return true;
					}
				}

				currentBaseType = currentBaseType.BaseType;
			}

			return false;
		}

		/// <summary>
		/// Tries to get the value registered under <c>typeof(TKey)</c>,
		/// its generic type definition, one of its interfaces, or one of
		/// its base types (first hit wins, in that probe order).
		/// </summary>
		public static bool TryGetByTypeOrDerivative<TKey, TValue>(
			this IReadOnlyRepository<Type, TValue> repository,
			out TValue value)
		{
			return TryGetByTypeOrDerivative(
				repository,
				typeof(TKey),
				out value);
		}

		/// <summary>
		/// Tries to get the value registered under the specified type, its
		/// generic type definition, one of its interfaces, or one of its
		/// base types (first hit wins, in that probe order).
		/// </summary>
		public static bool TryGetByTypeOrDerivative<TValue>(
			this IReadOnlyRepository<Type, TValue> repository,
			Type key,
			out TValue value)
		{
			// Type itself
			// IRepository<TKey, TValue>
			if (repository.Has(
				key))
			{
				value = repository.Get(key);

				return true;
			}

			// Type without generic parameters
			// IRepository<,>
			if (key.IsGenericType)
			{
				var genericTypeDefinition = key.GetGenericTypeDefinition();

				if (repository.Has(
					genericTypeDefinition))
				{
					value = repository.Get(genericTypeDefinition);

					return true;
				}
			}

			// Type's interfaces
			// IReadOnlyRepository<Type, TValue>
			// (when IRepository<TKey, TValue> : IReadOnlyRepository<Type, TValue>)
			foreach (var interfaceType in key.GetInterfaces())
			{
				// Interface type itself
				// IReadOnlyRepository<Type, TValue>
				if (repository.Has(
					interfaceType))
				{
					value = repository.Get(interfaceType);

					return true;
				}

				// Interface type without generic parameters
				// IReadOnlyRepository<,>
				if (interfaceType.IsGenericType)
				{
					var genericTypeDefinition = interfaceType
						.GetGenericTypeDefinition();

					if (repository.Has(
						genericTypeDefinition))
					{
						value = repository.Get(genericTypeDefinition);

						return true;
					}
				}
			}

			// Base types
			var currentBaseType = key.BaseType;

			while (currentBaseType != null)
			{
				// Base type itself
				if (repository.Has(
					currentBaseType))
				{
					value = repository.Get(currentBaseType);

					return true;
				}

				// Base type without generic parameters
				if (currentBaseType.IsGenericType)
				{
					var genericTypeDefinition = currentBaseType
						.GetGenericTypeDefinition();

					if (repository.Has(
						genericTypeDefinition))
					{
						value = repository.Get(genericTypeDefinition);

						return true;
					}
				}

				currentBaseType = currentBaseType.BaseType;
			}

			value = default;

			return false;
		}
	}
}

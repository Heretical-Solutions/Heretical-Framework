using System;
using System.Collections.Generic;

using HereticalSolutions.LifetimeManagement;

namespace HereticalSolutions.Repositories
{
	/// <summary>
	/// A mutable instance repository: a <see cref="Type"/>-keyed registry
	/// with strongly-typed generic sugar. Keys are <b>exact types</b> —
	/// <c>Add&lt;Foo&gt;(foo)</c> and <c>Add(typeof(Foo), foo)</c> key by
	/// <c>typeof(Foo)</c>; registering under an interface or base type
	/// requires passing that <see cref="Type"/> explicitly (lookup by
	/// interface/base type is what the repository type extensions are for).
	/// </summary>
	/// <remarks>
	/// Values are stored as <see cref="object"/>: value types are boxed on
	/// add/update and unboxed on generic get (inherent to a heterogeneous
	/// registry).
	/// <para/>
	/// Ownership semantics: <see cref="ICleanuppable.Cleanup"/> and
	/// <see cref="IDisposable.Dispose"/> cascade into contained values that
	/// are <see cref="ICleanuppable"/>/<see cref="IDisposable"/>, then clear
	/// the repository. Do not store instances whose lifetime is managed
	/// elsewhere.
	/// </remarks>
	public interface IInstanceRepository
		: IReadOnlyInstanceRepository,
		  ICleanuppable,
		  IDisposable
	{
		/// <summary>
		/// Registers an instance under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// An instance is already registered under the type.
		/// </exception>
		void Add<TValue>(TValue value);

		/// <summary>
		/// Registers an instance under the exact specified type.
		/// </summary>
		/// <exception cref="ArgumentException">
		/// An instance is already registered under the type.
		/// </exception>
		void Add(Type valueType, object valueObject);

		/// <summary>
		/// Tries to register an instance under <c>typeof(TValue)</c>.
		/// </summary>
		/// <returns><c>false</c> if the type is already registered.</returns>
		bool TryAdd<TValue>(TValue value);

		/// <summary>
		/// Tries to register an instance under the exact specified type.
		/// </summary>
		/// <returns><c>false</c> if the type is already registered.</returns>
		bool TryAdd(Type valueType, object valueObject);

		/// <summary>
		/// Replaces the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		void Update<TValue>(TValue value);

		/// <summary>
		/// Replaces the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		void Update(Type valueType, object valueObject);

		/// <summary>
		/// Tries to replace the instance registered under
		/// <c>typeof(TValue)</c>.
		/// </summary>
		/// <returns><c>false</c> if the type is not registered.</returns>
		bool TryUpdate<TValue>(TValue value);

		/// <summary>
		/// Tries to replace the instance registered under the exact
		/// specified type.
		/// </summary>
		/// <returns><c>false</c> if the type is not registered.</returns>
		bool TryUpdate(Type valueType, object valueObject);

		/// <summary>
		/// Registers or replaces the instance under
		/// <c>typeof(TValue)</c> (explicit upsert).
		/// </summary>
		void AddOrUpdate<TValue>(TValue value);

		/// <summary>
		/// Registers or replaces the instance under the exact specified
		/// type (explicit upsert).
		/// </summary>
		void AddOrUpdate(Type valueType, object valueObject);

		/// <summary>
		/// Gets or sets the instance registered under the exact specified
		/// type. The getter behaves per the read-only contract
		/// (<see cref="KeyNotFoundException"/> on a missing type); the
		/// setter is an upsert.
		/// </summary>
		new object this[Type valueType] { get; set; }

		/// <summary>
		/// Removes the instance registered under <c>typeof(TValue)</c>.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		void Remove<TValue>();

		/// <summary>
		/// Removes the instance registered under the exact specified type.
		/// </summary>
		/// <exception cref="KeyNotFoundException">
		/// The type is not present in the repository.
		/// </exception>
		void Remove(Type valueType);

		/// <summary>
		/// Tries to remove the instance registered under
		/// <c>typeof(TValue)</c>.
		/// </summary>
		/// <returns><c>false</c> if the type is not registered.</returns>
		bool TryRemove<TValue>();

		/// <summary>
		/// Tries to remove the instance registered under the exact
		/// specified type.
		/// </summary>
		/// <returns><c>false</c> if the type is not registered.</returns>
		bool TryRemove(Type valueType);

		/// <summary>
		/// Removes all registered instances.
		/// </summary>
		void Clear();
	}
}

using System;

namespace HereticalSolutions.Entities.Flyweight
{
	/// <summary>
	/// A lifetime lease on one intrinsic record. While a lease is held, the
	/// record cannot be retired. Disposing the lease releases it through its
	/// registry; releasing an unissued, duplicate, stale, or foreign lease is a
	/// contract failure reported by the releasing registry.
	/// </summary>
	public readonly struct IntrinsicLease : IDisposable
	{
		/// <summary>The lease's unique identity within its registry.</summary>
		public readonly long LeaseId;

		/// <summary>The issuing registry.</summary>
		public readonly IIntrinsicRegistry Registry;

		/// <summary>The exact record reference the lease was issued for.</summary>
		public readonly IntrinsicRef Reference;

		public IntrinsicLease(long leaseId, IIntrinsicRegistry registry, IntrinsicRef reference)
		{
			LeaseId = leaseId;
			Registry = registry;
			Reference = reference;
		}

		/// <summary>
		/// Release the lease through its registry.
		/// </summary>
		public void Dispose()
		{
			if (Registry == null)
				throw new InvalidOperationException(
					"Cannot release an intrinsic lease that was never issued.");

			Registry.ReleaseLease(this);
		}
	}
}
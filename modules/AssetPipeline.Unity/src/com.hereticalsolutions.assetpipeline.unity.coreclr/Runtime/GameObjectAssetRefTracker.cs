using System.Collections.Generic;

using UnityEngine;

namespace HereticalSolutions.AssetPipeline.Unity
{
	/// <summary>
	/// Holds <see cref="IAssetRef{T}"/> leases for the lifetime of the
	/// GameObject it is attached to and releases them on <c>OnDestroy</c>
	/// (Unity-side analog of the engine-side runtime asset tracker). Components
	/// built from runtime assets (mesh filters, renderers, …) outlive their
	/// acquire scope; this component is what keeps the payload leases alive
	/// exactly as long as the GameObject that uses them.
	/// </summary>
	[DisallowMultipleComponent]
	public sealed class GameObjectAssetRefTracker : MonoBehaviour
	{
		private readonly List<IAssetRef<object>> _leases = new List<IAssetRef<object>>();

		private bool _released;

		/// <summary>Number of live leases currently held.</summary>
		public int Count
		{
			get { return _leases.Count; }
		}

		/// <summary>
		/// Takes ownership of a lease: the tracker releases it when the
		/// GameObject is destroyed. Null or already-released leases are ignored.
		/// </summary>
		public void Track(IAssetRef<object> lease)
		{
			if (lease == null || !lease.IsValid)
				return;

			_leases.Add(lease);
		}

		/// <summary>
		/// Typed convenience — boxes the lease into the untyped slot without
		/// transferring ownership (the tracker releases it).
		/// </summary>
		public void Track<T>(IAssetRef<T> lease)
		{
			if (lease == null || !lease.IsValid)
				return;

			_leases.Add(new TypedLeaseAdapter<T>(lease));
		}

		/// <summary>
		/// Releases every held lease immediately (idempotent; also invoked from
		/// <c>OnDestroy</c>).
		/// </summary>
		public void ReleaseAll()
		{
			if (_released)
				return;

			_released = true;

			// Deepest-first mirrors the runtime's release walk order.
			for (int i = _leases.Count - 1; i >= 0; i--)
				_leases[i].Dispose();

			_leases.Clear();
		}

		private void OnDestroy()
		{
			ReleaseAll();
		}

		/// <summary>
		/// Boxes a typed lease into <see cref="IAssetRef{Object}"/> shape. The
		/// adapter owns nothing itself — disposing it disposes the wrapped lease
		/// exactly once (idempotence comes from the runtime's lease).
		/// </summary>
		private sealed class TypedLeaseAdapter<T> : IAssetRef<object>
		{
			private IAssetRef<T> _inner;

			public TypedLeaseAdapter(IAssetRef<T> inner)
			{
				_inner = inner;
			}

			public System.Guid Guid
			{
				get { return _inner.Guid; }
			}

			public bool IsValid
			{
				get { return _inner != null && _inner.IsValid; }
			}

			public object Value
			{
				get { return _inner.Value; }
			}

			public void Dispose()
			{
				IAssetRef<T> inner = _inner;

				if (inner == null)
					return;

				_inner = null;

				inner.Dispose();
			}
		}
	}
}

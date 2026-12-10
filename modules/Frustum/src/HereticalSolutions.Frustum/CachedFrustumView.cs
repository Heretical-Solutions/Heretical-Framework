using System.Numerics;

namespace HereticalSolutions.Frustum
{
	/// <summary>
	/// Version-stamped frustum cache over an <see cref="IFrustumView"/>:
	/// re-extracts the frustum only when the source view's
	/// <see cref="IFrustumView.Version"/> has changed since the last read.
	/// </summary>
	/// <remarks>
	/// NOT thread-safe: consumers reading from worker threads should either
	/// synchronize externally or call <see cref="Update"/> on the main
	/// thread and read <see cref="Frustum"/> afterwards.
	/// </remarks>
	public sealed class CachedFrustumView
	{
		private readonly IFrustumView _source;

		private Frustum3 _frustum;

		private long _cachedVersion;

		private bool _hasCached;

		public CachedFrustumView(IFrustumView source)
		{
			_source = source;

			_cachedVersion = 0;
			_hasCached = false;
		}

		/// <summary>
		/// The source view this cache reads from.
		/// </summary>
		public IFrustumView Source => _source;

		/// <summary>
		/// The cached frustum. Re-extracts from the source matrix when the
		/// source version has changed since the last read; otherwise returns
		/// the previously extracted value.
		/// </summary>
		public Frustum3 Frustum
		{
			get
			{
				Update();
				return _frustum;
			}
		}

		/// <summary>
		/// The version stamp of the cached frustum, or -1 when nothing has
		/// been extracted yet.
		/// </summary>
		public long CachedVersion => _hasCached ? _cachedVersion : -1L;

		/// <summary>
		/// Recomputes the cached frustum when the source
		/// <see cref="IFrustumView.Version"/> differs from
		/// <see cref="CachedVersion"/>. Returns true when a re-extraction
		/// happened.
		/// </summary>
		public bool Update()
		{
			long version = _source.Version;

			if (_hasCached && version == _cachedVersion)
			{
				return false;
			}

			Matrix4x4 viewProjection = _source.ViewProjectionMatrix;

			_frustum = Frustum3Ops.ExtractFromViewProjection(
				in viewProjection,
				_source.Convention);

			_cachedVersion = version;
			_hasCached = true;

			return true;
		}

		/// <summary>
		/// Drops the cached value; the next read re-extracts regardless of
		/// the version stamp.
		/// </summary>
		public void Invalidate()
		{
			_hasCached = false;
		}
	}
}

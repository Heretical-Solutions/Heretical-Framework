using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.Frustum;
using HereticalSolutions.SpacePartitioning;
using HereticalSolutions.Volumes;

namespace HereticalSolutions.Culling
{
	/// <summary>
	/// Snapshot of every parameter of one cull pass: view position, frustum,
	/// inclusion volumes, layer mask and distance bands. Built once by the
	/// caller (typically once per camera per frame) and passed by
	/// <c>in</c>-reference to <see cref="ICuller"/> implementations.
	/// </summary>
	/// <remarks>
	/// <para>
	/// Filter semantics per item:
	/// </para>
	/// <list type="bullet">
	/// <item>
	/// Mask: the item passes when
	/// <c>(CullingMask &amp; item.CullingMask) != 0</c>.
	/// </item>
	/// <item>
	/// Frustum: when <see cref="HasFrustum"/> is false the frustum filter is
	/// skipped; otherwise the item passes when its bounds are not
	/// <see cref="EFrustumClassification.Outside"/>.
	/// </item>
	/// <item>
	/// Volumes: when <see cref="Volumes"/> is null or empty the volume filter
	/// is skipped; otherwise the item must intersect EVERY volume in the
	/// list (each volume is an inclusion region; the list is AND-composed —
	/// a per-item classification of <see cref="EVolumeClassification.Outside"/>
	/// against any volume culls the item).
	/// </item>
	/// <item>
	/// Distance: the item passes when the distance from
	/// <see cref="ViewPosition"/> to the closest point of its bounds is
	/// within BOTH the view-wide <see cref="MaxDistance"/> band and the
	/// item's own <see cref="ICullable.MaxViewDistance"/>.
	/// </item>
	/// </list>
	/// <para>
	/// Composed views (split-screen, portal chains): issue one cull per view
	/// against a shared <see cref="ICullingGroup"/> with distinct view ids —
	/// the per-view state machine yields a correct OR over the views. One
	/// snapshot carries exactly one frustum.
	/// </para>
	/// <para>
	/// This is a readonly value type holding references: the referenced
	/// volume list is expected to be immutable for the duration of the cull.
	/// </para>
	/// </remarks>
	public readonly struct CullingView
	{
		/// <summary>
		/// World-space position distances are measured from (camera eye).
		/// </summary>
		public readonly Vector3 ViewPosition;

		/// <summary>
		/// The view frustum. Only meaningful when
		/// <see cref="HasFrustum"/> is true; a default
		/// <see cref="CullingView"/> (or one built without a frustum) applies
		/// no frustum filter.
		/// </summary>
		public readonly Frustum3 Frustum;

		/// <summary>
		/// True when the frustum filter is active. Construct through
		/// <see cref="CullingView(Vector3, in Frustum3, ulong, IReadOnlyList{IVolume}, float)"/>
		/// or <see cref="WithFrustum(in Frustum3)"/> to set it.
		/// </summary>
		public readonly bool HasFrustum;

		/// <summary>
		/// Layer/category bitmask of the view (Unity camera culling mask
		/// zero-extended to 64 bits). An item passes when
		/// <c>(CullingMask &amp; item.CullingMask) != 0</c>. Default (zero)
		/// culls everything, mirroring Unity's camera semantics.
		/// </summary>
		public readonly ulong CullingMask;

		/// <summary>
		/// Inclusion volumes the item must intersect (null or empty list
		/// disables the volume filter). Not copied; must not be mutated
		/// during a cull pass.
		/// </summary>
		public readonly IReadOnlyList<IVolume> Volumes;

		/// <summary>
		/// View-wide far distance band: items whose bounds' closest point is
		/// farther than this from <see cref="ViewPosition"/> are culled.
		/// <see cref="float.PositiveInfinity"/> (the default) disables the
		/// view-wide band.
		/// </summary>
		public readonly float MaxDistance;

		/// <summary>
		/// A view that applies no frustum and no volume filter, matches every
		/// layer and no view-wide distance limit.
		/// </summary>
		public static CullingView Everything => new CullingView(
			Vector3.Zero,
			ulong.MaxValue,
			null,
			float.PositiveInfinity);

		private CullingView(
			Vector3 viewPosition,
			Frustum3 frustum,
			bool hasFrustum,
			ulong cullingMask,
			IReadOnlyList<IVolume> volumes,
			float maxDistance)
		{
			ViewPosition = viewPosition;
			Frustum = frustum;
			HasFrustum = hasFrustum;
			CullingMask = cullingMask;
			Volumes = volumes;
			MaxDistance = maxDistance;
		}

		/// <summary>
		/// A view without a frustum filter.
		/// </summary>
		/// <param name="viewPosition">World-space view position.</param>
		/// <param name="cullingMask">Layer/category mask; zero culls everything.</param>
		/// <param name="volumes">Inclusion volumes (null disables the filter).</param>
		/// <param name="maxDistance">View-wide far band (Infinity disables).</param>
		public CullingView(
			Vector3 viewPosition,
			ulong cullingMask,
			IReadOnlyList<IVolume> volumes = null,
			float maxDistance = float.PositiveInfinity)
			: this(viewPosition, default, false, cullingMask, volumes, maxDistance)
		{
		}

		/// <summary>
		/// A view with a frustum filter.
		/// </summary>
		/// <param name="viewPosition">World-space view position.</param>
		/// <param name="frustum">The view frustum.</param>
		/// <param name="cullingMask">Layer/category mask; zero culls everything.</param>
		/// <param name="volumes">Inclusion volumes (null disables the filter).</param>
		/// <param name="maxDistance">View-wide far band (Infinity disables).</param>
		public CullingView(
			Vector3 viewPosition,
			in Frustum3 frustum,
			ulong cullingMask,
			IReadOnlyList<IVolume> volumes = null,
			float maxDistance = float.PositiveInfinity)
			: this(viewPosition, frustum, true, cullingMask, volumes, maxDistance)
		{
		}

		/// <summary>
		/// A copy of this view with the frustum filter enabled.
		/// </summary>
		public CullingView WithFrustum(in Frustum3 frustum)
		{
			return new CullingView(
				ViewPosition,
				frustum,
				true,
				CullingMask,
				Volumes,
				MaxDistance);
		}

		/// <summary>
		/// A copy of this view with the frustum filter disabled.
		/// </summary>
		public CullingView WithoutFrustum()
		{
			return new CullingView(
				ViewPosition,
				default,
				false,
				CullingMask,
				Volumes,
				MaxDistance);
		}
	}
}

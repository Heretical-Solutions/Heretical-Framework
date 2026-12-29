using System;
using System.Collections.Generic;
using System.Numerics;

using HereticalSolutions.SpacePartitioning;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Slice configuration produced by the layout and consumed by the
	/// manifest composer: the level-0 chunk grid (cell size, world origin,
	/// key prefix) plus the baked-bounds inset. Mirrors the framework's
	/// <c>WorldSliceSettings</c> field-for-field — deliberately NOT that
	/// type: it lives in the editor-only WorldStreaming.Unity.Editor
	/// assembly, whose BCL profile (System.Numerics assembly identity)
	/// differs from runtime assemblies', so a runtime sample assembly
	/// cannot consume its Vector3 members (CS7069). This engine-free,
	/// framework-editor-free struct keeps the whole level/runtime path
	/// compilable both in Unity and in the headless harness.
	/// </summary>
	public readonly struct MonorailSliceSettings
	{
		/// <summary>Level-0 chunk edge length in meters.</summary>
		public readonly float ChunkSize;

		/// <summary>World-space grid origin (cell minima align to it).</summary>
		public readonly Vector3 Origin;

		/// <summary>Cell key prefix ("{prefix}_L{level}_{x}_{y}_{z}").</summary>
		public readonly string GridPrefix;

		/// <summary>
		/// Baked cell bounds inset in meters: the max edge of every baked
		/// cell is pulled in by this amount so face-adjacent siblings never
		/// intersect under the inclusive AABB test (validator-clean).
		/// </summary>
		public readonly float BoundsInset;

		public MonorailSliceSettings(
			float chunkSize,
			in Vector3 origin,
			string gridPrefix,
			float boundsInset)
		{
			ChunkSize = chunkSize;
			Origin = origin;
			GridPrefix = gridPrefix;
			BoundsInset = boundsInset;
		}

		/// <summary>
		/// Formats a cell key in the framework slicer's grid format
		/// ("{prefix}_L{level}_{x}_{y}_{z}") — kept in lockstep with
		/// <c>WorldSliceCore.FormatGridCellKey</c>.
		/// </summary>
		public string FormatCellKey(int level, int x, int z)
		{
			return string.Concat(
				GridPrefix,
				"_L",
				level.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_",
				x.ToString(System.Globalization.CultureInfo.InvariantCulture),
				"_0_",
				z.ToString(System.Globalization.CultureInfo.InvariantCulture));
		}
	}

	/// <summary>
	/// One streamed placement in the assembled level: which baked mesh
	/// variant to instance, where to put it, and its precomputed world AABB
	/// (the bounds the slicer assigns cells from and the manifest bakes).
	/// </summary>
	/// <remarks>
	/// The layout keeps every mesh vertex at its authored X/Y and negates Z
	/// so the layout's North/South sense matches the materialized meshes
	/// verbatim (the engine-side materializer negates Z again for the
	/// RH → LH conversion; the two negations cancel, making the rendered
	/// world identical to the layout). The AABB is symmetric in Z, so the
	/// same axis-aligned box is correct in both conventions.
	/// </remarks>
	public readonly struct MonorailPlacement
	{
		/// <summary>Catalog variant name (e.g. "house_a", "landmark_tower").</summary>
		public readonly string Variant;

		/// <summary>LOD band the placement belongs to (0 near / 1 mid / 2 far).</summary>
		public readonly int LodLevel;

		/// <summary>Stable content key: the VFS guid of the mesh product in
		/// the baked .ap3 archives.</summary>
		public readonly string Key;

		/// <summary>World AABB of the rotated, translated mesh.</summary>
		public readonly AABB3 WorldBounds;

		/// <summary>Yaw around Y in degrees (0/90/180/270 only).</summary>
		public readonly float YawDegrees;

		public MonorailPlacement(
			string variant,
			int lodLevel,
			string key,
			in AABB3 worldBounds,
			float yawDegrees)
		{
			Variant = variant;
			LodLevel = lodLevel;
			Key = key;
			WorldBounds = worldBounds;
			YawDegrees = yawDegrees;
		}
	}

	/// <summary>
	/// One station on the monorail loop: anchor waypoint plus the dwell the
	/// car spends there per pass.
	/// </summary>
	public readonly struct MonorailStation
	{
		/// <summary>Anchor waypoint index into the closed loop.</summary>
		public readonly int WaypointIndex;

		/// <summary>Seconds the car waits at the station.</summary>
		public readonly float DwellSeconds;

		public MonorailStation(int waypointIndex, float dwellSeconds)
		{
			WaypointIndex = waypointIndex;
			DwellSeconds = dwellSeconds;
		}
	}

	/// <summary>
	/// The assembled, deterministic monorail city: placements (streets,
	/// avenues, lots, trees, landmarks), the monorail loop waypoints with
	/// stations, and the slice settings the bake consumes.
	/// </summary>
	public sealed class MonorailLevelPlan
	{
		public MonorailLevelPlan(
			MonorailPlacement[] placements,
			Vector3[] loopWaypoints,
			MonorailStation[] stations,
			in MonorailSliceSettings sliceSettings)
		{
			Placements = placements ?? throw new ArgumentNullException(nameof(placements));
			LoopWaypoints = loopWaypoints ?? throw new ArgumentNullException(nameof(loopWaypoints));
			Stations = stations ?? throw new ArgumentNullException(nameof(stations));
			SliceSettings = sliceSettings;
		}

		/// <summary>Every streamed placement (order is generation order).</summary>
		public MonorailPlacement[] Placements { get; }

		/// <summary>Closed monorail loop waypoints (Y = beam elevation).</summary>
		public Vector3[] LoopWaypoints { get; }

		/// <summary>Stations along the loop (ascending waypoint index).</summary>
		public MonorailStation[] Stations { get; }

		/// <summary>Slice settings the manifest bake consumes.</summary>
		public MonorailSliceSettings SliceSettings { get; }
	}
}

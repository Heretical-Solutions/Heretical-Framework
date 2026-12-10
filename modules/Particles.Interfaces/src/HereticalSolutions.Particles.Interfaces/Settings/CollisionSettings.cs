using System;
using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// A single collision plane (infinite plane defined by a point and a normal).
	/// </summary>
	[Serializable]
	public struct CollisionPlane
	{
		/// <summary>A point on the plane (world space).</summary>
		public Vector3 Point;

		/// <summary>Plane normal (normalized, pointing away from the solid side).</summary>
		public Vector3 Normal;

		public CollisionPlane(Vector3 point, Vector3 normal)
		{
			Point = point;
			Normal = normal;
		}
	}

	/// <summary>
	/// Collision module: particles bounce off (or die on) a set of infinite planes.
	/// CPU: a post-integration plane test reflects/dampens velocity and optionally kills.
	/// World/mesh collision is deferred (needs the `Collision/` module — ROADMAP §2.2).
	/// </summary>
	[Serializable]
	public struct CollisionSettings
	{
		public bool Enabled;

		/// <summary>The collision planes (world space).</summary>
		public CollisionPlane[] Planes;

		/// <summary>Fraction of velocity kept on the normal axis after a bounce [0..1].</summary>
		public float Bounce;

		/// <summary>Fraction of velocity removed on the tangent axes on a bounce [0..1].</summary>
		public float Dampen;

		/// <summary>Kill the particle on contact instead of bouncing.</summary>
		public bool KillOnContact;

		/// <summary>Whether the particle's size acts as a collision radius (offset from plane).</summary>
		public bool UseSizeAsRadius;

		public static CollisionSettings Default
		{
			get
			{
				return new CollisionSettings
				{
					Enabled = false,
					Planes = new CollisionPlane[0],
					Bounce = 0.5f,
					Dampen = 0f,
					KillOnContact = false,
					UseSizeAsRadius = true,
				};
			}
		}
	}
}

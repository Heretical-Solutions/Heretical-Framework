namespace HereticalSolutions.SpacePartitioning
{
	/// <summary>
	/// Witness (ops-struct) interface abstracting bounds/vector math so spatial structures
	/// can be written once and instantiated for 2D or 3D on C# 9.
	/// Implementations must be structs; calls through the generic constraint are direct.
	/// </summary>
	public interface IBoundsOps<TBounds, TVector>
		where TBounds : struct
		where TVector : struct
	{
		int Dimensions { get; }

		TBounds Create(in TVector min, in TVector max);

		bool Intersects(in TBounds a, in TBounds b);

		bool Contains(in TBounds outer, in TBounds inner);

		bool ContainsPoint(in TBounds bounds, in TVector point);

		TBounds Encapsulate(in TBounds a, in TBounds b);

		TBounds Expand(in TBounds bounds, float amount);

		/// <summary>Perimeter in 2D, surface area in 3D.</summary>
		float SurfaceMeasure(in TBounds bounds);

		int LongestAxis(in TBounds bounds);

		float GetMin(in TBounds bounds, int axis);

		float GetMax(in TBounds bounds, int axis);

		TVector Center(in TBounds bounds);

		float GetComponent(in TVector vector, int axis);

		/// <summary>Returns the vector with one axis component replaced.</summary>
		TVector WithComponent(in TVector vector, int axis, float value);

		bool RayIntersect(in TBounds bounds, in TVector origin, in TVector direction, out float t);

		float DistanceSquared(in TVector a, in TVector b);
	}
}

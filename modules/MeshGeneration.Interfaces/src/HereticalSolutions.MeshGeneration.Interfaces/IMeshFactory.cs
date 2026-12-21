using System.Numerics;

namespace HereticalSolutions.MeshGeneration
{
	public enum EPrimitive
	{
		Box, RoundedBox, UVSphere, Icosphere, Cylinder, Cone, Capsule, Torus,
		Tube, Plane, Grid, Prism, Pyramid, Arrow,
		Tetrahedron, Octahedron, Icosahedron, Dodecahedron,
		Quad, Disc, Ring, RegularPolygon
	}

	public interface IMeshFactory
	{
		MeshData Generate(EPrimitive type, object settings = null);

		MeshData Extrude(IProfile2D profile, float depth, bool capStart = true, bool capEnd = true);

		MeshData Lathe(IProfile2D profile, int segments, float angleRange = 360f);

		MeshData Sweep(
			Splines.ISpline path,
			IProfile2D profile,
			bool capStart = false,
			bool capEnd = true,
			bool uvDistanceNormalized = true);

		MeshData Ribbon(
			Splines.ISpline path,
			float width,
			bool faceUp = false);

		MeshData DeformAlongSpline(
			MeshData source,
			Splines.ISpline path,
			int axis = 0,
			float twistDegreesPerUnit = 0f);

		MeshData DeformLattice(MeshData source, ILattice lattice, bool cubic = true);
	}

	public interface ILattice
	{
		(int x, int y, int z) Resolution { get; }

		Vector3 GetHandleOffset(int x, int y, int z);

		void SetHandleOffset(int x, int y, int z, Vector3 offset);

		void Reset();

		Math.Bounds3 LocalBounds { get; }
	}
}

using System.Numerics;

using HereticalSolutions.Splines;

namespace HereticalSolutions.MeshGeneration
{
	public class MeshFactory : IMeshFactory
	{
		public MeshData Generate(EPrimitive type, object settings = null)
		{
			return type switch
			{
				EPrimitive.Box => PrimitiveGenerators.Box(Vector3.One),
				EPrimitive.RoundedBox => PrimitiveGeneratorsExtended.RoundedBox(Vector3.One, 0.1f),
				EPrimitive.Arrow => PrimitiveGeneratorsExtended.Arrow(),
				EPrimitive.UVSphere => PrimitiveGenerators3D.UVSphere(),
				EPrimitive.Icosphere => PrimitiveGenerators3D.Icosphere(),
				EPrimitive.Cylinder => PrimitiveGenerators3D.Cylinder(),
				EPrimitive.Cone => PrimitiveGenerators3D.Cone(),
				EPrimitive.Capsule => PrimitiveGenerators3D.Capsule(),
				EPrimitive.Torus => PrimitiveGenerators3D.Torus(),
				EPrimitive.Tube => PrimitiveGenerators3D.Tube(),
				EPrimitive.Plane => PrimitiveGenerators.Plane(),
				EPrimitive.Quad => PrimitiveGenerators.Quad(),
				EPrimitive.Disc => PrimitiveGenerators.Disc(),
				EPrimitive.Ring => PrimitiveGenerators.Ring(),
				EPrimitive.Prism => PrimitiveGenerators3D.Prism(),
				EPrimitive.Pyramid => PrimitiveGenerators3D.Pyramid(),
				EPrimitive.Tetrahedron => PrimitiveGenerators3D.Tetrahedron(),
				EPrimitive.Octahedron => PrimitiveGenerators3D.Octahedron(),
				EPrimitive.Icosahedron => PrimitiveGenerators3D.Icosahedron(),
				EPrimitive.Dodecahedron => PrimitiveGenerators3D.Dodecahedron(),
				_ => PrimitiveGenerators.Box(Vector3.One)
			};
		}

		public MeshData Extrude(IProfile2D profile, float depth, bool capStart = true, bool capEnd = true)
		{
			return ProfileGenerators.Extrude(profile, depth, capStart, capEnd);
		}

		public MeshData Lathe(IProfile2D profile, int segments, float angleRange = 360f)
		{
			return ProfileGenerators.Lathe(profile, segments, angleRange);
		}

		public MeshData Sweep(
			ISpline path,
			IProfile2D profile,
			bool capStart = false,
			bool capEnd = true,
			bool uvDistanceNormalized = true)
		{
			return SplineSweepGenerator.Sweep(
				path, profile, 32, capStart, capEnd, uvDistanceNormalized);
		}

		public MeshData Ribbon(ISpline path, float width, bool faceUp = false)
		{
			return RibbonGenerator.Ribbon(
				path, width, 32,
				faceUp ? RibbonGenerator.EFacing.Binormal : RibbonGenerator.EFacing.Normal);
		}

		public MeshData DeformAlongSpline(
			MeshData source,
			ISpline path,
			int axis = 0,
			float twistDegreesPerUnit = 0f)
		{
			return SplinePathDeformer.Deform(source, path, axis, twistDegreesPerUnit);
		}

		public MeshData DeformLattice(MeshData source, ILattice lattice, bool cubic = true)
		{
			return LatticeDeformer.Apply(source, lattice, cubic);
		}
	}
}

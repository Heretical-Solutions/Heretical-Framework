using System;
using System.Numerics;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Procedural builders for the small/medium monorail city assets: three
	/// house variants, two tree variants, and the tileable road segment.
	///
	/// <para>LOD policy: level 0 is the full model; level 1 drops minor parts
	/// (chimneys, windows, road markings) and reduces radial tessellation
	/// (~60 % of the LOD0 triangle count); level 2 keeps only the core mass
	/// (~30 %). Per-LOD palette shifts are applied in
	/// <see cref="MonorailAssetCatalog"/>.</para>
	/// </summary>
	public static class MonorailAssetBuilders
	{
		// ------------------------------------------------------------------
		// Houses
		// ------------------------------------------------------------------

		/// <summary>
		/// House variant A (~6×7×6 m): cottage body, pyramid roof, chimney,
		/// porch, door and four windows.
		/// </summary>
		public static ProceduralMesh BuildHouseA(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			Vector4 wall = Rgb(0.90f, 0.55f, 0.35f);
			Vector4 roof = Rgb(0.70f, 0.15f, 0.12f);
			Vector4 trim = Rgb(0.95f, 0.90f, 0.75f);
			Vector4 glass = Rgb(0.35f, 0.65f, 0.95f);
			Vector4 door = Rgb(0.25f, 0.45f, 0.20f);

			// Core mass: walls + roof (always present).
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 2.5f, 0f), new Vector3(6f, 5f, 5f), wall);
			ProceduralPrimitives.AddPyramid(mesh, new Vector3(0f, 0f, 0f), 5f, 7f, 6f, 2.5f, roof);

			if (lodLevel < 2)
			{
				// Door + porch.
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1.25f, 2.55f), new Vector3(1.2f, 2.5f, 0.15f), door);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 0.1f, 3.3f), new Vector3(2.6f, 0.2f, 1.4f), trim);

				// Windows (front pair + side pair).
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.8f, 3f, 2.55f), new Vector3(1.1f, 1.3f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.8f, 3f, 2.55f), new Vector3(1.1f, 1.3f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.05f, 3f, 0f), new Vector3(0.1f, 1.3f, 1.2f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(3.05f, 3f, 0f), new Vector3(0.1f, 1.3f, 1.2f), glass);
			}

			if (lodLevel == 0)
			{
				// Minor parts: chimney + two planter boxes (removed at LOD1+).
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.8f, 6.4f, -1f), new Vector3(0.8f, 1.8f, 0.8f), wall);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.8f, 0.35f, 3.2f), new Vector3(1.2f, 0.5f, 0.6f), trim);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.8f, 0.35f, 3.2f), new Vector3(1.2f, 0.5f, 0.6f), trim);
			}

			return mesh;
		}

		/// <summary>
		/// House variant B (~7×9×7 m): two-storey block with flat roof slab,
		/// balcony and rooftop antenna.
		/// </summary>
		public static ProceduralMesh BuildHouseB(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			Vector4 wall = Rgb(0.80f, 0.80f, 0.85f);
			Vector4 wall2 = Rgb(0.55f, 0.60f, 0.70f);
			Vector4 roof = Rgb(0.30f, 0.30f, 0.35f);
			Vector4 glass = Rgb(0.30f, 0.75f, 0.85f);
			Vector4 door = Rgb(0.60f, 0.35f, 0.20f);
			Vector4 antenna = Rgb(0.95f, 0.85f, 0.20f);

			// Core mass: two storeys + roof slab.
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 2f, 0f), new Vector3(7f, 4f, 7f), wall);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 6f, 0f), new Vector3(6f, 4f, 6f), wall2);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 8.15f, 0f), new Vector3(6.6f, 0.3f, 6.6f), roof);

			if (lodLevel < 2)
			{
				// Door, balcony and windows.
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1.4f, 3.55f), new Vector3(1.4f, 2.8f, 0.15f), door);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 4.05f, 3.9f), new Vector3(3.2f, 0.25f, 1.6f), roof);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.2f, 5.1f, 4.7f), new Vector3(0.2f, 2.1f, 0.2f), roof);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.2f, 5.1f, 4.7f), new Vector3(0.2f, 2.1f, 0.2f), roof);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 6.1f, 4.7f), new Vector3(3.2f, 0.2f, 0.2f), roof);

				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.5f, 6f, 3.05f), new Vector3(1.6f, 1.8f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.5f, 6f, 3.05f), new Vector3(1.6f, 1.8f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-2f, 2.6f, 3.55f), new Vector3(1.3f, 1.4f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(2f, 2.6f, 3.55f), new Vector3(1.3f, 1.4f, 0.1f), glass);
			}

			if (lodLevel == 0)
			{
				// Minor parts: rooftop antenna + side AC boxes (removed at LOD1+).
				ProceduralPrimitives.AddCylinder(mesh, new Vector3(2.2f, 0f, -2.2f), 8.3f, 0.08f, 1.6f, 6, antenna);
				ProceduralPrimitives.AddBox(mesh, new Vector3(2.2f, 9.6f, -2.2f), new Vector3(1.1f, 0.08f, 0.08f), antenna);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.6f, 2.6f, -1.5f), new Vector3(0.25f, 0.9f, 1.2f), roof);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.6f, 2.6f, 0.6f), new Vector3(0.25f, 0.9f, 1.2f), roof);
			}

			return mesh;
		}

		/// <summary>
		/// House variant C (~8×6×9 m): long L-feeling ranch with ridge roof
		/// (two sloped slabs), garage annex and three windows.
		/// </summary>
		public static ProceduralMesh BuildHouseC(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			Vector4 wall = Rgb(0.65f, 0.50f, 0.30f);
			Vector4 annexWall = Rgb(0.55f, 0.42f, 0.28f);
			Vector4 roof = Rgb(0.35f, 0.20f, 0.50f);
			Vector4 glass = Rgb(0.85f, 0.60f, 0.20f);
			Vector4 door = Rgb(0.35f, 0.20f, 0.15f);

			// Core mass: main wing + ridge roof + annex.
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 2f, 0f), new Vector3(8f, 4f, 6f), wall);

			// Ridge roof: two sloped boxes approximated by opposing wedges made
			// of a pyramid slice each (flat shaded, so wedges read as slopes).
			ProceduralPrimitives.AddPyramid(mesh, new Vector3(0f, 0f, 0f), 4f, 8.6f, 6.6f, 1.8f, roof);

			ProceduralPrimitives.AddBox(mesh, new Vector3(4.9f, 1.75f, 0.5f), new Vector3(2.2f, 3.5f, 4.5f), annexWall);
			ProceduralPrimitives.AddBox(mesh, new Vector3(4.9f, 3.65f, 0.5f), new Vector3(2.6f, 0.3f, 4.9f), roof);

			if (lodLevel < 2)
			{
				// Door + windows.
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1f, 1.3f, 3.05f), new Vector3(1.3f, 2.6f, 0.15f), door);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3f, 2.6f, 3.05f), new Vector3(1.4f, 1.3f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.6f, 2.6f, 3.05f), new Vector3(1.4f, 1.3f, 0.1f), glass);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-4.05f, 2.6f, 0f), new Vector3(0.1f, 1.3f, 1.4f), glass);

				// Garage door.
				ProceduralPrimitives.AddBox(mesh, new Vector3(4.9f, 1.4f, 2.8f), new Vector3(1.8f, 2.6f, 0.12f), Rgb(0.75f, 0.75f, 0.70f));
			}

			if (lodLevel == 0)
			{
				// Minor parts: driveway slab + mailbox post (removed at LOD1+).
				ProceduralPrimitives.AddBox(mesh, new Vector3(4.9f, 0.06f, 4.6f), new Vector3(2.4f, 0.12f, 3.4f), Rgb(0.60f, 0.60f, 0.62f));
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.4f, 0.7f, 3.4f), new Vector3(0.15f, 1.4f, 0.15f), door);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.4f, 1.5f, 3.4f), new Vector3(0.5f, 0.35f, 0.35f), glass);
			}

			return mesh;
		}

		// ------------------------------------------------------------------
		// Trees
		// ------------------------------------------------------------------

		/// <summary>
		/// Tree variant A (~7 m tall): cylinder trunk with three stacked cone
		/// foliage layers (pine). Radial segments drop 12 → 8 → 4 across LODs.
		/// </summary>
		public static ProceduralMesh BuildTreeA(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			int segments = lodLevel == 0 ? 12 : (lodLevel == 1 ? 8 : 4);

			Vector4 trunk = Rgb(0.45f, 0.25f, 0.12f);
			Vector4 foliageLow = Rgb(0.10f, 0.55f, 0.15f);
			Vector4 foliageMid = Rgb(0.15f, 0.65f, 0.20f);
			Vector4 foliageTop = Rgb(0.25f, 0.75f, 0.25f);

			// Core mass: trunk + the two largest foliage cones.
			ProceduralPrimitives.AddCylinder(mesh, Vector3.Zero, 0f, 0.35f, 1.8f, segments, trunk);
			ProceduralPrimitives.AddCone(mesh, Vector3.Zero, 1.4f, 2.6f, 2.2f, segments, foliageLow);
			ProceduralPrimitives.AddCone(mesh, Vector3.Zero, 3.0f, 1.9f, 2.0f, segments, foliageMid);

			if (lodLevel < 2)
			{
				// Minor part: the small top cone.
				ProceduralPrimitives.AddCone(mesh, Vector3.Zero, 4.5f, 1.2f, 2.0f, segments, foliageTop);
			}

			return mesh;
		}

		/// <summary>
		/// Tree variant B (~5.5 m tall): tapered trunk (cone) with two squashed
		/// foliage boxes (broadleaf stylized). Minor part: the smaller upper
		/// foliage box and the root flare.
		/// </summary>
		public static ProceduralMesh BuildTreeB(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			int segments = lodLevel == 0 ? 10 : (lodLevel == 1 ? 6 : 4);

			Vector4 trunk = Rgb(0.55f, 0.35f, 0.20f);
			Vector4 foliageBig = Rgb(0.20f, 0.70f, 0.20f);
			Vector4 foliageSmall = Rgb(0.35f, 0.80f, 0.30f);

			// Core mass: trunk + big foliage box.
			ProceduralPrimitives.AddCone(mesh, Vector3.Zero, 0f, 0.45f, 2.6f, segments, trunk);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 4.1f, 0f), new Vector3(3.6f, 3.0f, 3.6f), foliageBig);

			if (lodLevel < 2)
			{
				// Minor parts: root flare + small upper foliage box.
				ProceduralPrimitives.AddCylinder(mesh, Vector3.Zero, 0f, 0.75f, 0.5f, segments, trunk);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0.4f, 6.0f, 0.2f), new Vector3(1.8f, 1.4f, 1.8f), foliageSmall);
			}

			return mesh;
		}

		// ------------------------------------------------------------------
		// Road
		// ------------------------------------------------------------------

		/// <summary>
		/// Tileable road segment: exactly 16 m along Z, 8 m wide, origin at the
		/// tile center. Copies placed at Z = n×16 tile seamlessly. Lane dashes
		/// avoid the end planes so no markings clip across tiles.
		/// </summary>
		public static ProceduralMesh BuildRoadSegment(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			Vector4 asphalt = Rgb(0.20f, 0.20f, 0.22f);
			Vector4 sidewalk = Rgb(0.55f, 0.55f, 0.58f);
			Vector4 marking = Rgb(0.95f, 0.85f, 0.25f);

			// Core mass: asphalt strip (tileable, ends flush at Z = ±8).
			ProceduralPrimitives.AddBoxMinMax(
				mesh,
				new Vector3(-3f, 0f, -8f),
				new Vector3(3f, 0.1f, 8f),
				asphalt);

			// Sidewalks (dropped only at LOD2 — they are part of the silhouette).
			ProceduralPrimitives.AddBoxMinMax(
				mesh,
				new Vector3(-4f, 0f, -8f),
				new Vector3(-3f, 0.22f, 8f),
				sidewalk);
			ProceduralPrimitives.AddBoxMinMax(
				mesh,
				new Vector3(3f, 0f, -8f),
				new Vector3(4f, 0.22f, 8f),
				sidewalk);

			if (lodLevel < 2)
			{
				// Lane dashes kept clear of the tile end planes (z within ±6.5
				// so neighbours tile seamlessly); dropped at LOD2.
				for (int i = -1; i <= 1; i++)
				{
					float z = i * 4.4f;

					ProceduralPrimitives.AddBoxMinMax(
						mesh,
						new Vector3(-0.15f, 0.1f, z - 1.2f),
						new Vector3(0.15f, 0.14f, z + 1.2f),
						marking);
				}
			}

			if (lodLevel == 0)
			{
				// Minor parts: two roadside reflector posts (removed at LOD1+).
				ProceduralPrimitives.AddBox(mesh, new Vector3(-3.7f, 0.62f, -2f), new Vector3(0.14f, 0.9f, 0.14f), marking);
				ProceduralPrimitives.AddBox(mesh, new Vector3(3.7f, 0.62f, 2f), new Vector3(0.14f, 0.9f, 0.14f), marking);
			}

			return mesh;
		}

		// ------------------------------------------------------------------
		// Shared helpers
		// ------------------------------------------------------------------

		/// <summary>Opaque RGBA color from 0..1 components.</summary>
		public static Vector4 Rgb(float r, float g, float b)
		{
			return new Vector4(r, g, b, 1f);
		}
	}
}

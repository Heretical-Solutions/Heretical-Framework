using System;
using System.Numerics;

namespace HereticalSolutions.Samples.WorldStreamingMonorail
{
	/// <summary>
	/// Procedural builders for the large monorail assets: the monorail car and
	/// the two deliberate multi-chunk landmarks (a tower and a bridge arch).
	/// One streaming chunk is 16 m; both landmarks deliberately exceed that on
	/// at least one axis so they span multiple cells.
	/// </summary>
	public static class MonorailLandmarkBuilders
	{
		/// <summary>
		/// Monorail car (~12 m long, 3 m wide, 3.6 m tall): hull, roof skirt
		/// that wraps the bogie beam, window band, underhung bogies and roof
		/// equipment. Radial parts drop 10 → 8 → 6 segments across LODs.
		/// </summary>
		public static ProceduralMesh BuildMonorailCar(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			int segments = lodLevel == 0 ? 10 : (lodLevel == 1 ? 8 : 6);

			Vector4 hull = MonorailAssetBuilders.Rgb(0.85f, 0.85f, 0.90f);
			Vector4 stripe = MonorailAssetBuilders.Rgb(0.10f, 0.45f, 0.85f);
			Vector4 roof = MonorailAssetBuilders.Rgb(0.60f, 0.60f, 0.65f);
			Vector4 glass = MonorailAssetBuilders.Rgb(0.15f, 0.35f, 0.55f);
			Vector4 bogie = MonorailAssetBuilders.Rgb(0.20f, 0.20f, 0.25f);
			Vector4 light = MonorailAssetBuilders.Rgb(1.0f, 0.90f, 0.50f);
			Vector4 equipment = MonorailAssetBuilders.Rgb(0.40f, 0.42f, 0.45f);

			// Core mass: hull + roof + window band.
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1.9f, 0f), new Vector3(3f, 2.6f, 12f), hull);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 3.35f, 0f), new Vector3(2.8f, 0.3f, 11.4f), roof);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 2.5f, 0f), new Vector3(3.05f, 0.8f, 10.5f), glass);

			// Nose and tail caps (slightly narrower, sloped by wedge boxes).
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1.6f, 6.1f), new Vector3(2.6f, 2.0f, 0.5f), stripe);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1.6f, -6.1f), new Vector3(2.6f, 2.0f, 0.5f), stripe);

			if (lodLevel < 2)
			{
				// Roof skirt that wraps around the guideway beam.
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.35f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 10f), roof);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.35f, 0.55f, 0f), new Vector3(0.3f, 1.1f, 10f), roof);

				// Underhung bogies.
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 0.55f, 3.6f), new Vector3(1.6f, 0.9f, 2.2f), bogie);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 0.55f, -3.6f), new Vector3(1.6f, 0.9f, 2.2f), bogie);

				// Head / tail lights.
				ProceduralPrimitives.AddBox(mesh, new Vector3(-0.9f, 1.2f, 6.4f), new Vector3(0.4f, 0.3f, 0.1f), light);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0.9f, 1.2f, 6.4f), new Vector3(0.4f, 0.3f, 0.1f), light);
			}

			if (lodLevel == 0)
			{
				// Minor parts: roof AC units, pantograph cylinder and side
				// destination boards (removed at LOD1+).
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 3.75f, 3f), new Vector3(1.4f, 0.5f, 2f), equipment);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 3.75f, -3f), new Vector3(1.4f, 0.5f, 2f), equipment);
				ProceduralPrimitives.AddCylinder(mesh, new Vector3(0f, 0f, 0f), 3.5f, 0.1f, 0.8f, segments, equipment);
				ProceduralPrimitives.AddBox(mesh, new Vector3(-1.56f, 3.0f, 4.8f), new Vector3(0.06f, 0.4f, 1.6f), light);
				ProceduralPrimitives.AddBox(mesh, new Vector3(1.56f, 3.0f, 4.8f), new Vector3(0.06f, 0.4f, 1.6f), light);
			}

			return mesh;
		}

		/// <summary>
		/// Landmark tower: 14×14 m footprint, ~30 m tall — deliberately bigger
		/// than one 16 m chunk. Podium, shaft, crown, antenna; scaffolding ribs
		/// and observation deck are the removable detail tiers.
		/// </summary>
		public static ProceduralMesh BuildLandmarkTower(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			int segments = lodLevel == 0 ? 16 : (lodLevel == 1 ? 10 : 6);

			Vector4 podium = MonorailAssetBuilders.Rgb(0.50f, 0.48f, 0.55f);
			Vector4 shaft = MonorailAssetBuilders.Rgb(0.80f, 0.55f, 0.20f);
			Vector4 band = MonorailAssetBuilders.Rgb(0.90f, 0.25f, 0.20f);
			Vector4 crown = MonorailAssetBuilders.Rgb(0.35f, 0.55f, 0.90f);
			Vector4 antenna = MonorailAssetBuilders.Rgb(0.95f, 0.95f, 0.95f);
			Vector4 rib = MonorailAssetBuilders.Rgb(0.65f, 0.40f, 0.15f);

			// Core mass: podium + shaft + crown pyramid + antenna.
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 1f, 0f), new Vector3(14f, 2f, 14f), podium);
			ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 12f, 0f), new Vector3(8f, 20f, 8f), shaft);
			ProceduralPrimitives.AddPyramid(mesh, Vector3.Zero, 22f, 9f, 9f, 3.5f, crown);
			ProceduralPrimitives.AddCylinder(mesh, Vector3.Zero, 25.5f, 0.3f, 5f, segments, antenna);

			if (lodLevel < 2)
			{
				// Mid shaft color band + observation deck.
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 17f, 0f), new Vector3(8.4f, 1.2f, 8.4f), band);
				ProceduralPrimitives.AddCylinder(mesh, Vector3.Zero, 21.2f, 5.4f, 1.6f, segments, crown);
			}

			if (lodLevel == 0)
			{
				// Minor parts: four corner scaffolding ribs on the podium, the
				// antenna tip beacon and the podium skirt.
				for (int sx = -1; sx <= 1; sx += 2)
				{
					for (int sz = -1; sz <= 1; sz += 2)
					{
						ProceduralPrimitives.AddBox(
							mesh,
							new Vector3(sx * 6.6f, 5f, sz * 6.6f),
							new Vector3(0.7f, 6f, 0.7f),
							rib);
					}
				}

				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 30.7f, 0f), new Vector3(0.8f, 0.5f, 0.8f), band);
				ProceduralPrimitives.AddBox(mesh, new Vector3(0f, 2.1f, 0f), new Vector3(14.6f, 0.25f, 14.6f), band);
			}

			return mesh;
		}

		/// <summary>
		/// Landmark bridge arch: 48 m span (three 16 m chunks end to end), two
		/// pylons and a segmented arch of chords between them, with hangers down
		/// to the implied deck line. Arch segments are the tessellation axis
		/// (16 → 10 → 6 chords).
		/// </summary>
		public static ProceduralMesh BuildLandmarkBridge(int lodLevel)
		{
			var mesh = new ProceduralMesh();

			int chords = lodLevel == 0 ? 16 : (lodLevel == 1 ? 10 : 6);

			Vector4 pylon = MonorailAssetBuilders.Rgb(0.45f, 0.50f, 0.60f);
			Vector4 arch = MonorailAssetBuilders.Rgb(0.85f, 0.30f, 0.15f);
			Vector4 hanger = MonorailAssetBuilders.Rgb(0.75f, 0.75f, 0.30f);
			Vector4 brace = MonorailAssetBuilders.Rgb(0.55f, 0.25f, 0.12f);

			const float halfSpan = 24f;
			const float archPeak = 15f;
			const float deckY = 4f;

			// Core mass: two pylons + the arch itself (built from chords between
			// consecutive parabola points — a polyline arch, no curves needed).
			for (int side = -1; side <= 1; side += 2)
			{
				float x = side * halfSpan;

				ProceduralPrimitives.AddBox(mesh, new Vector3(x, 8f, 0f), new Vector3(3f, 16f, 3.4f), pylon);
				ProceduralPrimitives.AddBox(mesh, new Vector3(x, 0.6f, 0f), new Vector3(5f, 1.2f, 5f), pylon);
			}

			for (int i = 0; i < chords; i++)
			{
				float t0 = (float)i / chords;
				float t1 = (float)(i + 1) / chords;

				float x0 = -halfSpan + t0 * halfSpan * 2f;
				float x1 = -halfSpan + t1 * halfSpan * 2f;

				// Parabola: y = peak * (1 - (x/halfSpan)^2) + springY.
				float y0 = deckY + archPeak * (1f - (x0 * x0) / (halfSpan * halfSpan));
				float y1 = deckY + archPeak * (1f - (x1 * x1) / (halfSpan * halfSpan));

				AddSlantedChord(mesh, x0, y0, x1, y1, 1.2f, 1.6f, arch);
			}

			if (lodLevel < 2)
			{
				// Hangers from arch down to the deck line at every other chord
				// point (minor structural detail).
				int step = lodLevel == 0 ? 2 : 3;

				for (int i = step; i < chords; i += step)
				{
					float t = (float)i / chords;

					float x = -halfSpan + t * halfSpan * 2f;

					float y = deckY + archPeak * (1f - (x * x) / (halfSpan * halfSpan));

					float length = y - deckY;

					if (length < 0.5f)
						continue;

					ProceduralPrimitives.AddBox(
						mesh,
						new Vector3(x, deckY + length * 0.5f, 0f),
						new Vector3(0.3f, length, 0.3f),
						hanger);
				}
			}

			if (lodLevel == 0)
			{
				// Minor parts: cross-braces between pylon legs at both ends,
				// plus warning beacons on the pylon tops.
				for (int side = -1; side <= 1; side += 2)
				{
					float x = side * halfSpan;

					ProceduralPrimitives.AddBox(mesh, new Vector3(x, 12f, 0f), new Vector3(3.6f, 0.8f, 0.8f), brace);
					ProceduralPrimitives.AddBox(mesh, new Vector3(x, 5f, 0f), new Vector3(3.6f, 0.8f, 0.8f), brace);
					ProceduralPrimitives.AddBox(mesh, new Vector3(x, 16.4f, 0f), new Vector3(0.9f, 0.7f, 0.9f), hanger);
				}
			}

			return mesh;
		}

		/// <summary>
		/// One arch chord: a box between two (x, y) points, extruded in Z.
		/// Emitted as two sloped quads per face so the slant is real geometry.
		/// </summary>
		private static void AddSlantedChord(
			ProceduralMesh mesh,
			float x0,
			float y0,
			float x1,
			float y1,
			float thickness,
			float depth,
			Vector4 color)
		{
			float halfT = thickness * 0.5f;
			float halfD = depth * 0.5f;

			Vector3 b0 = new Vector3(x0, y0 - halfT, -halfD);
			Vector3 b1 = new Vector3(x1, y1 - halfT, -halfD);
			Vector3 b2 = new Vector3(x1, y1 - halfT, halfD);
			Vector3 b3 = new Vector3(x0, y0 - halfT, halfD);
			Vector3 t0 = new Vector3(x0, y0 + halfT, -halfD);
			Vector3 t1 = new Vector3(x1, y1 + halfT, -halfD);
			Vector3 t2 = new Vector3(x1, y1 + halfT, halfD);
			Vector3 t3 = new Vector3(x0, y0 + halfT, halfD);

			mesh.AddQuad(t3, t2, t1, t0, color); // top
			mesh.AddQuad(b0, b1, b2, b3, color); // bottom
			mesh.AddQuad(b3, b2, t2, t3, color); // +Z
			mesh.AddQuad(b1, b0, t0, t1, color); // -Z
			mesh.AddQuad(b2, b1, t1, t2, color); // +X end
			mesh.AddQuad(b0, b3, t3, t0, color); // -X end
		}
	}
}

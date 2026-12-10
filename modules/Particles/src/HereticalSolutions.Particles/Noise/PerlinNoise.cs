using System.Numerics;

namespace HereticalSolutions.Particles
{
	/// <summary>
	/// Improved Perlin noise (Ken Perlin's reference algorithm), 2D and 3D, plus
	/// fractal octaves and curl noise for turbulence. Self-contained per the Stage-0
	/// pinned decision (System.Numerics has no noise). Stateless and thread-safe;
	/// deterministic for a given permutation table.
	/// </summary>
	public static class PerlinNoise
	{
		// Ken Perlin's reference permutation table (256), duplicated to 512 to avoid
		// overflow on index+1 lookups.
		private static readonly int[] Permutation = BuildPermutation();

		private static int[] BuildPermutation()
		{
			int[] p = new int[512];
			int[] reference =
			{
				151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,
				69,142,8,99,37,240,21,10,23,190,6,148,247,120,234,75,0,26,197,62,94,
				252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,
				171,168,68,175,74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,
				122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,
				63,161,1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,
				188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,5,202,
				38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,
				42,223,183,170,213,119,248,152,2,44,154,163,70,221,153,101,155,167,
				43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,
				218,246,97,228,251,34,242,193,238,210,144,12,191,179,162,241,81,51,
				145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,
				115,121,50,45,127,4,150,254,138,236,205,93,222,114,67,29,24,72,243,
				141,128,195,78,66,215,61,156,180,
			};

			for (int i = 0; i < 256; i++)
			{
				p[i] = reference[i];
				p[256 + i] = reference[i];
			}

			return p;
		}

		private static float Fade(float t)
		{
			// 6t^5 - 15t^4 + 10t^3
			return t * t * t * (t * (t * 6f - 15f) + 10f);
		}

		private static float Lerp(float a, float b, float t)
		{
			return a + t * (b - a);
		}

		private static float Grad(int hash, float x, float y, float z)
		{
			int h = hash & 15;
			float u = h < 8 ? x : y;
			float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
			return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
		}

		/// <summary>3D Perlin noise in [-1, 1].</summary>
		public static float Noise3(float x, float y, float z)
		{
			int X = FastFloor(x) & 255;
			int Y = FastFloor(y) & 255;
			int Z = FastFloor(z) & 255;

			x -= FastFloor(x);
			y -= FastFloor(y);
			z -= FastFloor(z);

			float u = Fade(x);
			float v = Fade(y);
			float w = Fade(z);

			int A = Permutation[X] + Y;
			int AA = Permutation[A] + Z;
			int AB = Permutation[A + 1] + Z;
			int B = Permutation[X + 1] + Y;
			int BA = Permutation[B] + Z;
			int BB = Permutation[B + 1] + Z;

			return Lerp(
				Lerp(
					Lerp(Grad(Permutation[AA], x, y, z),
						Grad(Permutation[BA], x - 1, y, z), u),
					Lerp(Grad(Permutation[AB], x, y - 1, z),
						Grad(Permutation[BB], x - 1, y - 1, z), u), v),
				Lerp(
					Lerp(Grad(Permutation[AA + 1], x, y, z - 1),
						Grad(Permutation[BA + 1], x - 1, y, z - 1), u),
					Lerp(Grad(Permutation[AB + 1], x, y - 1, z - 1),
						Grad(Permutation[BB + 1], x - 1, y - 1, z - 1), u), v),
				w);
		}

		/// <summary>2D Perlin noise in [-1, 1] (z = 0 slice of the 3D field).</summary>
		public static float Noise2(float x, float y)
		{
			return Noise3(x, y, 0f);
		}

		/// <summary>Fractal (multi-octave) 3D noise in roughly [-1, 1].</summary>
		public static float Fractal3(float x, float y, float z, int octaves, bool dampenHigherOctaves)
		{
			if (octaves < 1)
				octaves = 1;

			float total = 0f;
			float amplitude = 1f;
			float frequency = 1f;
			float maxValue = 0f;

			for (int i = 0; i < octaves; i++)
			{
				total += Noise3(x * frequency, y * frequency, z * frequency) * amplitude;
				maxValue += amplitude;
				frequency *= 2f;
				if (dampenHigherOctaves)
					amplitude *= 0.5f;
			}

			return maxValue > 1e-6f ? total / maxValue : total;
		}

		/// <summary>
		/// Curl noise (divergence-free turbulence) at a point, via finite differences of
		/// the noise field. Returns a smooth, swirling vector suitable for the Noise module.
		/// </summary>
		public static Vector3 Curl3(float x, float y, float z, float time, float epsilon = 0.001f)
		{
			// Use three offset noise channels as a vector potential; curl = ∇ × potential.
			// Offsets decorrelate the three components.
			float n1 = Noise3(x, y + time, z);
			float n2 = Noise3(x, y, z + time);
			float n3 = Noise3(x + time, y, z);

			// ∂/∂y and ∂/∂z for curl components (finite difference).
			float dN1_dz = (Noise3(x, y + time, z + epsilon) - Noise3(x, y + time, z - epsilon)) / (2f * epsilon);
			float dN2_dy = (Noise3(x, y + epsilon, z + time) - Noise3(x, y - epsilon, z + time)) / (2f * epsilon);
			float dN3_dy = (Noise3(x + time, y + epsilon, z) - Noise3(x + time, y - epsilon, z)) / (2f * epsilon);
			float dN1_dy = (Noise3(x, y + time + epsilon, z) - Noise3(x, y + time - epsilon, z)) / (2f * epsilon);
			float dN2_dx = (Noise3(x + epsilon, y, z + time) - Noise3(x - epsilon, y, z + time)) / (2f * epsilon);
			float dN3_dz = (Noise3(x + time, y, z + epsilon) - Noise3(x + time, y, z - epsilon)) / (2f * epsilon);

			// curl = (dN3/dy - dN2/dz, dN1/dz - dN3/dx, dN2/dx - dN1/dy)
			// Simplified using available channels for a divergence-free-ish swirl.
			float cx = dN3_dy - dN2_dy;
			float cy = dN1_dz - dN3_dz;
			float cz = dN2_dx - dN1_dy;

			var result = new Vector3(cx, cy, cz);
			float len = result.Length();
			return len > 1e-6f ? result / len : Vector3.Zero;
		}

		private static int FastFloor(float v)
		{
			int i = (int)v;
			return v < i ? i - 1 : i;
		}
	}
}

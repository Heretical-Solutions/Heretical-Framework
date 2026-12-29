using OzzC;

namespace HereticalSolutions.CharacterAnimation.Tests
{
	/// <summary>
	/// Headless skeleton fixtures built through <see cref="OzzSkeletonBridge"/>
	/// (the pure-managed core, no native library), so the unified pipeline can be
	/// exercised deterministically.
	/// </summary>
	public static class TestSkeletons
	{
		/// <summary>
		/// A four-bone leg: hip → thigh → shin → foot, a straight vertical chain
		/// with rest world positions hip (0,1,0), thigh (0,0.5,0), shin (0,0,0),
		/// foot (0,-0.2,0). The IK-solvable leg chain is [thigh, shin, foot]
		/// (joints thigh + shin, end effector foot).
		/// </summary>
		/// <returns>The leg skeleton bridge.</returns>
		public static OzzSkeletonBridge CreateLegSkeleton()
		{
			string[] names = { "hip", "thigh", "shin", "foot" };

			int[] parents = { -1, 0, 1, 2 };

			var rests = new ozzc_Transform[names.Length];

			rests[0] = MakeLocal(0f, 1f, 0f);
			rests[1] = MakeLocal(0f, -0.5f, 0f);
			rests[2] = MakeLocal(0f, -0.5f, 0f);
			rests[3] = MakeLocal(0f, -0.2f, 0f);

			return OzzSkeletonBridge.FromJoints(names, parents, rests);
		}

		private static ozzc_Transform MakeLocal(float x, float y, float z)
		{
			return new ozzc_Transform
			{
				translation = new ozzc_Float3 { x = x, y = y, z = z },
				rotation = new ozzc_Quaternion { x = 0f, y = 0f, z = 0f, w = 1f },
				scale = new ozzc_Float3 { x = 1f, y = 1f, z = 1f }
			};
		}
	}
}
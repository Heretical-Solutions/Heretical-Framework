using System.Collections.Generic;

using NUnit.Framework;

using System.Numerics;

namespace HereticalSolutions.Navmesh.Tests
{
	[TestFixture]
	public class NavmeshValidationTests
	{
		[Test]
		public void NaNVertex_IsRejected()
		{
			var issues = new List<string>();

			bool valid = NavmeshValidation.Validate(
				new[]
				{
					new Vector3(float.NaN, 0f, 0f),
					new Vector3(1f, 0f, 0f),
					new Vector3(0f, 0f, 1f),
				},
				new[] { 0, 1, 2 },
				issues);

			Assert.IsFalse(valid);
		}

		[Test]
		public void OutOfRangeIndex_IsRejected()
		{
			bool valid = NavmeshValidation.Validate(
				new[]
				{
					new Vector3(0f, 0f, 0f),
					new Vector3(1f, 0f, 0f),
					new Vector3(0f, 0f, 1f),
				},
				new[] { 0, 1, 99 });

			Assert.IsFalse(valid);
		}

		[Test]
		public void EmptyBuffers_AreRejected()
		{
			Assert.IsFalse(NavmeshValidation.Validate(new Vector3[0], new int[0]));
			Assert.IsFalse(NavmeshValidation.Validate(null, null));
		}

		[Test]
		public void ValidTriangle_Passes()
		{
			bool valid = NavmeshValidation.Validate(
				new[]
				{
					new Vector3(0f, 0f, 0f),
					new Vector3(1f, 0f, 0f),
					new Vector3(0f, 0f, 1f),
				},
				new[] { 0, 1, 2 });

			Assert.IsTrue(valid);
		}
	}
}
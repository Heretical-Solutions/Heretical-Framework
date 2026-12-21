using System;
using NUnit.Framework;
using UnityEngine;

using HereticalSolutions.Ozz.Runtime;

namespace HereticalSolutions.Ozz.Unity.Tests
{
	/// <summary>
	/// EditMode tests for the asset guard surface: the no-data
	/// <see cref="InvalidOperationException"/> contract on both ScriptableObjects
	/// (the guard fires before any P/Invoke, so the suite is hermetic and needs
	/// no native library) and the <see cref="OzzAssetKind"/> enum contract.
	/// Execution requires the Unity editor (owner-gated; Unity MCP was
	/// unavailable at landing).
	/// </summary>
	public class OzzAssetGuardTests
	{
		[Test]
		public void OzzAnimationAsset_Load_WithoutData_ThrowsInvalidOperation()
		{
			var asset = ScriptableObject.CreateInstance<OzzAnimationAsset>();
			try
			{
				Assert.IsNull(asset.Data);
				Assert.Throws<InvalidOperationException>(() => asset.Load());
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(asset);
			}
		}

		[Test]
		public void OzzSkeletonAsset_Load_WithoutData_ThrowsInvalidOperation()
		{
			var asset = ScriptableObject.CreateInstance<OzzSkeletonAsset>();
			try
			{
				Assert.IsNull(asset.Data);
				Assert.Throws<InvalidOperationException>(() => asset.Load());
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(asset);
			}
		}

		[Test]
		public void OzzAssetKind_Values_MatchSource()
		{
			Assert.AreEqual(0, (int)OzzAssetKind.Skeleton);
			Assert.AreEqual(1, (int)OzzAssetKind.Animation);
			Assert.AreEqual(2, Enum.GetValues(typeof(OzzAssetKind)).Length);
		}

		[Test]
		public void OzzAnimationAsset_SetData_RoundTrips_Bytes()
		{
			var asset = ScriptableObject.CreateInstance<OzzAnimationAsset>();
			try
			{
				byte[] data = { 1, 2, 3, 4 };
				asset.SetData(data);
				CollectionAssert.AreEqual(data, asset.Data);
				// Load() with invalid (non-ozz) data would call the native; only
				// the byte round-trip is exercised here (hermetic).
			}
			finally
			{
				UnityEngine.Object.DestroyImmediate(asset);
			}
		}
	}
}
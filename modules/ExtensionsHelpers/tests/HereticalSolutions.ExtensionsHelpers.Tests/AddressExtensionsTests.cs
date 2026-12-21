using System;

using NUnit.Framework;

namespace HereticalSolutions.ExtensionsHelpers.Tests
{
	[TestFixture]
	public class AddressExtensionsTests
	{
		[Test]
		public void SplitAddressBySeparator_SplitsOnSlash()
		{
			string[] parts = "alpha/beta/gamma".SplitAddressBySeparator();

			Assert.AreEqual(3, parts.Length);
			Assert.AreEqual("alpha", parts[0]);
			Assert.AreEqual("beta", parts[1]);
			Assert.AreEqual("gamma", parts[2]);
		}

		[Test]
		public void SplitAddressBySeparator_EmptyAndNullReturnEmptyArray()
		{
			Assert.IsEmpty(string.Empty.SplitAddressBySeparator());
			Assert.IsEmpty(((string)null).SplitAddressBySeparator());
		}

		[Test]
		public void SplitAddressBySeparator_SinglePart()
		{
			string[] parts = "alpha".SplitAddressBySeparator();

			Assert.AreEqual(1, parts.Length);
			Assert.AreEqual("alpha", parts[0]);
		}

		[Test]
		public void SplitAddressBySeparator_EmptyPartBetweenSeparatorsIsPreserved()
		{
			string[] parts = "alpha//beta".SplitAddressBySeparator();

			Assert.AreEqual(3, parts.Length);
			Assert.AreEqual(string.Empty, parts[1]);
		}

		[Test]
		public void AddressToHash_MatchesStringHashCode()
		{
			const string address = "alpha/beta";

			Assert.AreEqual(
				address.GetHashCode(),
				address.AddressToHash());
		}

		[Test]
		public void AddressToHashes_SplitsAndHashesEachPart()
		{
			const string address = "alpha/beta";

			int[] hashes = address.AddressToHashes();

			Assert.AreEqual(2, hashes.Length);
			Assert.AreEqual("alpha".GetHashCode(), hashes[0]);
			Assert.AreEqual("beta".GetHashCode(), hashes[1]);
		}

		[Test]
		public void AddressToHashes_EmptyAndNullReturnEmptyArray()
		{
			Assert.IsEmpty(string.Empty.AddressToHashes());
			Assert.IsEmpty(((string)null).AddressToHashes());
		}

		[Test]
		public void PartialAddressHashes_ClampsDepthToLength()
		{
			int[] hashes = new[] { 1, 2, 3 };

			int[] partial = hashes.PartialAddressHashes(2);

			Assert.AreEqual(2, partial.Length);
			Assert.AreEqual(1, partial[0]);
			Assert.AreEqual(2, partial[1]);

			int[] clamped = hashes.PartialAddressHashes(10);

			Assert.AreEqual(3, clamped.Length);
			Assert.AreEqual(3, clamped[2]);
		}

		[Test]
		public void PartialAddressHashes_ZeroDepthReturnsEmpty()
		{
			int[] hashes = new[] { 1, 2, 3 };

			Assert.IsEmpty(hashes.PartialAddressHashes(0));
		}

		[Test]
		public void PartialAddressHashes_NegativeDepthThrowsOverflow()
		{
			int[] hashes = new[] { 1, 2, 3 };

			Assert.Throws<OverflowException>(
				() => hashes.PartialAddressHashes(-1));
		}

		[Test]
		public void AddressAtDepth_ReturnsPart()
		{
			string[] parts = new[] { "alpha", "beta", "gamma" };

			Assert.AreEqual("beta", parts.AddressAtDepth(1));
		}

		[Test]
		public void AddressAtDepth_OutOfRangeThrows()
		{
			string[] parts = new[] { "alpha" };

			Assert.Throws<IndexOutOfRangeException>(
				() => parts.AddressAtDepth(5));
		}

		[Test]
		public void PartialAddress_JoinsUpToDepth()
		{
			string[] parts = new[] { "alpha", "beta", "gamma" };

			Assert.AreEqual("alpha/beta", parts.PartialAddress(2));
		}

		[Test]
		public void PartialAddress_ClampsDepthToLength()
		{
			string[] parts = new[] { "alpha", "beta" };

			Assert.AreEqual("alpha/beta", parts.PartialAddress(10));
		}

		[Test]
		public void PartialAddress_ZeroDepthReturnsEmpty()
		{
			string[] parts = new[] { "alpha", "beta" };

			Assert.AreEqual(string.Empty, parts.PartialAddress(0));
		}

		[Test]
		public void ReplaceLast_ReplacesLastPart()
		{
			Assert.AreEqual("alpha/beta/x", "alpha/beta/gamma".ReplaceLast("x"));
		}

		[Test]
		public void ReplaceLast_EmptyAndNullReturnEmpty()
		{
			Assert.AreEqual(string.Empty, string.Empty.ReplaceLast("x"));
			Assert.AreEqual(string.Empty, ((string)null).ReplaceLast("x"));
		}

		[Test]
		public void ReplaceLast_SinglePartReplacesWhole()
		{
			Assert.AreEqual("x", "alpha".ReplaceLast("x"));
		}

		[Test]
		public void ReplaceLast_TrailingEmptyPartIsReplaced()
		{
			Assert.AreEqual("alpha/x", "alpha/".ReplaceLast("x"));
		}
	}
}
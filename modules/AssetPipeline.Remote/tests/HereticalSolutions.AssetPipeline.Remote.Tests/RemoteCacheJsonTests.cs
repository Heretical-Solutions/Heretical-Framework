using System.Collections.Generic;
using System.Text;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Remote.Tests
{
	/// <summary>
	/// Unit tests for the cache-index JSON codec: escaping round-trips, the
	/// supported value subset, and the deterministic rejection of malformed
	/// input.
	/// </summary>
	[TestFixture]
	public class RemoteCacheJsonTests
	{
		[Test]
		public void WriteString_EscapesSpecialCharacters_RoundTrips()
		{
			string value = "a\"b\\c\nd\te\u0001\u20ac";

			var builder = new StringBuilder();

			RemoteCacheJson.WriteString(builder, value);

			object parsed = RemoteCacheJson.ReadValue(builder.ToString());

			Assert.AreEqual(value, parsed);
		}

		[Test]
		public void WriteString_Null_WritesEmptyQuotedString()
		{
			var builder = new StringBuilder();

			RemoteCacheJson.WriteString(builder, null);

			Assert.AreEqual("\"\"", builder.ToString());
		}

		[Test]
		public void ReadValue_RoundTripsTheSupportedSubset()
		{
			object root = RemoteCacheJson.ReadValue(
				"{\"url\":\"http://example.com/a.ap3\",\"totalBytes\":1234,"
				+ "\"done\":true,\"missing\":null,\"tags\":[1,-2,\"x\",false]}");

			var rootObject = (Dictionary<string, object>)root;

			Assert.AreEqual("http://example.com/a.ap3", rootObject["url"]);
			Assert.AreEqual(1234L, rootObject["totalBytes"]);
			Assert.AreEqual(true, rootObject["done"]);
			Assert.IsNull(rootObject["missing"]);

			var tags = (List<object>)rootObject["tags"];

			Assert.AreEqual(4, tags.Count);
			Assert.AreEqual(1L, tags[0]);
			Assert.AreEqual(-2L, tags[1]);
			Assert.AreEqual("x", tags[2]);
			Assert.AreEqual(false, tags[3]);
		}

		[Test]
		public void ReadValue_NullInput_Throws()
		{
			Assert.Throws<RemoteCacheIndexException>(() => RemoteCacheJson.ReadValue(null));
		}

		[Test]
		public void ReadValue_TrailingCharacters_Throws()
		{
			Assert.Throws<RemoteCacheIndexException>(() => RemoteCacheJson.ReadValue("1 2"));
		}

		[Test]
		public void ReadValue_UnterminatedArray_Throws()
		{
			Assert.Throws<RemoteCacheIndexException>(() => RemoteCacheJson.ReadValue("[1,2,"));
		}

		[Test]
		public void ReadValue_NestingBeyondDepthCap_Throws()
		{
			string deep = new string('[', 18) + new string(']', 18);

			Assert.Throws<RemoteCacheIndexException>(() => RemoteCacheJson.ReadValue(deep));
		}

		[Test]
		public void ReadValue_UnknownEscape_Throws()
		{
			Assert.Throws<RemoteCacheIndexException>(() => RemoteCacheJson.ReadValue("\"\\q\""));
		}

		[Test]
		public void ReadValue_NumberOutOfRange_Throws()
		{
			Assert.Throws<RemoteCacheIndexException>(
				() => RemoteCacheJson.ReadValue("99999999999999999999"));
		}
	}
}
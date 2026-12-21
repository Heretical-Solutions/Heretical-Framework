using System;

using HereticalSolutions.AssetPipeline;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Interfaces.Tests
{
	/// <summary>
	/// Behavior tests for the baked link-kind tag representation: the tag
	/// constants, the kind-to-tag mapping, tag parsing (including the
	/// null/empty plain-archive-payload rule), and the round trip.
	/// </summary>
	[TestFixture]
	public sealed class AssetLinkTagsTests
	{
		[Test]
		public void TagConstantsAreTheStableBakedRepresentation()
		{
			Assert.That(AssetLinkTags.VFSLink, Is.EqualTo("VFSLink"));
			Assert.That(AssetLinkTags.OSLink, Is.EqualTo("OSLink"));
			Assert.That(AssetLinkTags.RTLink, Is.EqualTo("RTLink"));
			Assert.That(AssetLinkTags.Symlink, Is.EqualTo("Symlink"));
			Assert.That(AssetLinkTags.Hardlink, Is.EqualTo("Hardlink"));
			Assert.That(AssetLinkTags.Chainlink, Is.EqualTo("Chainlink"));
		}

		[Test]
		public void ToTagMapsEveryKindToItsTag()
		{
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.VFSLink), Is.EqualTo("VFSLink"));
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.OSLink), Is.EqualTo("OSLink"));
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.RTLink), Is.EqualTo("RTLink"));
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.Symlink), Is.EqualTo("Symlink"));
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.Hardlink), Is.EqualTo("Hardlink"));
			Assert.That(AssetLinkTags.ToTag(AssetLinkKind.Chainlink), Is.EqualTo("Chainlink"));
		}

		[Test]
		public void ToTagRejectsAnUnknownKind()
		{
			Assert.That(
				() => AssetLinkTags.ToTag((AssetLinkKind)99),
				Throws.TypeOf<ArgumentOutOfRangeException>());
		}

		[Test]
		public void TryParseTreatsNullAndEmptyTagsAsThePlainArchivePayload()
		{
			AssetLinkKind kind;

			Assert.That(AssetLinkTags.TryParse(null, out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.VFSLink));

			Assert.That(AssetLinkTags.TryParse(string.Empty, out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.VFSLink));
		}

		[Test]
		public void TryParseResolvesEveryKnownTag()
		{
			AssetLinkKind kind;

			Assert.That(AssetLinkTags.TryParse("VFSLink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.VFSLink));
			Assert.That(AssetLinkTags.TryParse("OSLink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.OSLink));
			Assert.That(AssetLinkTags.TryParse("RTLink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.RTLink));
			Assert.That(AssetLinkTags.TryParse("Symlink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.Symlink));
			Assert.That(AssetLinkTags.TryParse("Hardlink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.Hardlink));
			Assert.That(AssetLinkTags.TryParse("Chainlink", out kind), Is.True);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.Chainlink));
		}

		[Test]
		public void TryParseRejectsAnUnknownTagWithoutGuessing()
		{
			AssetLinkKind kind;

			Assert.That(AssetLinkTags.TryParse("ZipLink", out kind), Is.False);
			Assert.That(kind, Is.EqualTo(AssetLinkKind.VFSLink));
		}

		[Test]
		public void TagsRoundTripForEveryKind()
		{
			foreach (AssetLinkKind kind in (AssetLinkKind[])Enum.GetValues(typeof(AssetLinkKind)))
			{
				AssetLinkKind parsed;
				Assert.That(AssetLinkTags.TryParse(AssetLinkTags.ToTag(kind), out parsed), Is.True);
				Assert.That(parsed, Is.EqualTo(kind));
			}
		}
	}
}
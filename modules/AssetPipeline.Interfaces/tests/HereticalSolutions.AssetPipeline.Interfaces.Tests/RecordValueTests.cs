using System;

using HereticalSolutions.AssetPipeline;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Interfaces.Tests
{
	/// <summary>
	/// Behavior tests for the immutable record carriers: the archive directory
	/// records, the chainlink variant records, the dependency edge, the
	/// offending-asset record, the unmount result, and the six link records.
	/// </summary>
	[TestFixture]
	public sealed class RecordValueTests
	{
		[Test]
		public void ArchiveCodecIdPinsTheTwoCodecIds()
		{
			Assert.That(Enum.GetUnderlyingType(typeof(ArchiveCodecId)), Is.EqualTo(typeof(byte)));
			Assert.That((byte)ArchiveCodecId.None, Is.EqualTo((byte)0));
			Assert.That((byte)ArchiveCodecId.Lz4, Is.EqualTo((byte)1));
		}

		[Test]
		public void AssetLinkKindPinsTheSixLinkKinds()
		{
			Assert.That(Enum.GetUnderlyingType(typeof(AssetLinkKind)), Is.EqualTo(typeof(byte)));
			Assert.That((byte)AssetLinkKind.VFSLink, Is.EqualTo((byte)0));
			Assert.That((byte)AssetLinkKind.OSLink, Is.EqualTo((byte)1));
			Assert.That((byte)AssetLinkKind.RTLink, Is.EqualTo((byte)2));
			Assert.That((byte)AssetLinkKind.Symlink, Is.EqualTo((byte)3));
			Assert.That((byte)AssetLinkKind.Hardlink, Is.EqualTo((byte)4));
			Assert.That((byte)AssetLinkKind.Chainlink, Is.EqualTo((byte)5));
		}

		[Test]
		public void ArchiveEntryConstructorPopulatesEveryField()
		{
			Guid guid = Guid.Parse("11111111-2222-3333-4444-555555555555");

			ArchiveEntry entry = new ArchiveEntry(
				guid,
				"Hero",
				"json",
				"VFSLink",
				"assets/hero.bytes",
				4096,
				2048,
				1536,
				0xDEADBEEFUL,
				ArchiveCodecId.Lz4);

			Assert.That(entry.Guid, Is.EqualTo(guid));
			Assert.That(entry.Name, Is.EqualTo("Hero"));
			Assert.That(entry.TypeTag, Is.EqualTo("json"));
			Assert.That(entry.LinkKind, Is.EqualTo("VFSLink"));
			Assert.That(entry.Path, Is.EqualTo("assets/hero.bytes"));
			Assert.That(entry.DataOffset, Is.EqualTo(4096));
			Assert.That(entry.RawLength, Is.EqualTo(2048));
			Assert.That(entry.StoredLength, Is.EqualTo(1536));
			Assert.That(entry.ContentHash, Is.EqualTo(0xDEADBEEFUL));
			Assert.That(entry.Codec, Is.EqualTo(ArchiveCodecId.Lz4));
		}

		[Test]
		public void ArchiveInfoCreatedUtcConvertsTicksToAUtcDateTime()
		{
			ArchiveInfo info = new ArchiveInfo(
				"heroes",
				3,
				ArchiveCodecId.None,
				65536,
				638000000000000000L,
				12345UL,
				7);

			Assert.That(info.Name, Is.EqualTo("heroes"));
			Assert.That(info.FormatVersion, Is.EqualTo((ushort)3));
			Assert.That(info.DefaultCodecId, Is.EqualTo(ArchiveCodecId.None));
			Assert.That(info.BlockSize, Is.EqualTo(65536));
			Assert.That(info.RecipeContentHash, Is.EqualTo(12345UL));
			Assert.That(info.EntryCount, Is.EqualTo(7));
			Assert.That(info.CreatedUtc.Ticks, Is.EqualTo(638000000000000000L));
			Assert.That(info.CreatedUtc.Kind, Is.EqualTo(DateTimeKind.Utc));
		}

		[Test]
		public void ChainlinkVariantAndRecordHoldAuthoredValues()
		{
			Guid guid = Guid.Parse("AAAAAAAA-BBBB-CCCC-DDDD-EEEEEEEEEEEE");

			ChainlinkVariant variant = new ChainlinkVariant(2, guid);
			Assert.That(variant.Priority, Is.EqualTo(2));
			Assert.That(variant.Guid, Is.EqualTo(guid));

			ChainlinkVariant[] variants = { new ChainlinkVariant(0, guid), new ChainlinkVariant(1, guid) };
			ChainlinkRecord record = new ChainlinkRecord("hero", variants);
			Assert.That(record.Name, Is.EqualTo("hero"));
			Assert.That(record.Variants, Is.SameAs(variants));
		}

		[Test]
		public void DependencyEdgeHoldsFromAndDependencies()
		{
			Guid from = Guid.Parse("11111111-1111-1111-1111-111111111111");
			Guid[] dependencies =
			{
				Guid.Parse("22222222-2222-2222-2222-222222222222"),
				Guid.Parse("33333333-3333-3333-3333-333333333333"),
			};

			DependencyEdge edge = new DependencyEdge(from, dependencies);

			Assert.That(edge.From, Is.EqualTo(from));
			Assert.That(edge.Dependencies, Is.SameAs(dependencies));
			Assert.That(edge.Dependencies.Length, Is.EqualTo(2));
		}

		[Test]
		public void OffendingAssetToStringNamesTheAsset()
		{
			Guid guid = Guid.Parse("ABCDEFAB-CDEF-ABCD-EFAB-CDEFABCDEFAB");

			OffendingAsset offender = new OffendingAsset(guid, "hero", 3);

			Assert.That(
				offender.ToString(),
				Is.EqualTo("'hero' (" + guid.ToString("N") + ", 3 refs)"));
			Assert.That(
				new OffendingAsset(guid, null, 0).ToString(),
				Is.EqualTo("'' (" + guid.ToString("N") + ", 0 refs)"));
		}

		[Test]
		public void UnmountResultSucceededCarriesNoOffenders()
		{
			UnmountResult result = UnmountResult.Succeeded();

			Assert.That(result.Success, Is.True);
			Assert.That(result.Offenders.Length, Is.EqualTo(0));
			Assert.That(result.ToString(), Is.EqualTo("Unmount succeeded."));
		}

		[Test]
		public void UnmountResultRefusedNamesTheOffenders()
		{
			Guid guid = Guid.Parse("12345678-9ABC-DEF0-1234-56789ABCDEF0");
			OffendingAsset[] offenders = { new OffendingAsset(guid, "hero", 2) };

			UnmountResult result = UnmountResult.Refused(offenders);

			Assert.That(result.Success, Is.False);
			Assert.That(result.Offenders, Is.SameAs(offenders));
			Assert.That(
				result.ToString(),
				Is.EqualTo("Unmount refused; still-referenced assets: 'hero' (" + guid.ToString("N") + ", 2 refs)"));
		}

		[Test]
		public void UnmountResultRefusedRejectsAnEmptyOffenderList()
		{
			Assert.That(
				() => UnmountResult.Refused(null),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => UnmountResult.Refused(new OffendingAsset[0]),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void LinkRecordsExposeTheirKindAndPayload()
		{
			VFSLink vfs = new VFSLink("assets/hero.bytes");
			Assert.That(vfs.Kind, Is.EqualTo(AssetLinkKind.VFSLink));
			Assert.That(vfs.Path, Is.EqualTo("assets/hero.bytes"));

			OSLink os = new OSLink("content/hero.bytes");
			Assert.That(os.Kind, Is.EqualTo(AssetLinkKind.OSLink));
			Assert.That(os.RelativePath, Is.EqualTo("content/hero.bytes"));

			object instance = new object();
			RTLink rt = new RTLink(instance);
			Assert.That(rt.Kind, Is.EqualTo(AssetLinkKind.RTLink));
			Assert.That(rt.Instance, Is.SameAs(instance));
			Assert.That(new RTLink(null).Instance, Is.Null);

			Symlink symlink = new Symlink("hero");
			Assert.That(symlink.Kind, Is.EqualTo(AssetLinkKind.Symlink));
			Assert.That(symlink.TargetName, Is.EqualTo("hero"));

			Guid target = Guid.Parse("99999999-8888-7777-6666-555555555555");
			Hardlink hard = new Hardlink(target);
			Assert.That(hard.Kind, Is.EqualTo(AssetLinkKind.Hardlink));
			Assert.That(hard.TargetGuid, Is.EqualTo(target));
		}

		[Test]
		public void ChainlinkCopiesTheVariantsArray()
		{
			Guid guid = Guid.Parse("AAAAAAAA-AAAA-AAAA-AAAA-AAAAAAAAAAAA");
			ChainlinkVariant[] variants = { new ChainlinkVariant(0, guid) };

			Chainlink chain = new Chainlink("hero", variants);

			variants[0] = new ChainlinkVariant(9, guid);
			Assert.That(chain.Variants[0].Priority, Is.EqualTo(0), "The chainlink must copy the caller's array.");

			Chainlink empty = new Chainlink("empty", null);
			Assert.That(empty.Variants.Length, Is.EqualTo(0));
			Assert.That(empty.Name, Is.EqualTo("empty"));
			Assert.That(empty.Kind, Is.EqualTo(AssetLinkKind.Chainlink));
		}

		[Test]
		public void LinkRecordToStringFormatsThePayload()
		{
			Assert.That(new VFSLink("a/b").ToString(), Is.EqualTo("VFSLink(a/b)"));
			Assert.That(new OSLink("c/d").ToString(), Is.EqualTo("OSLink(c/d)"));
			Assert.That(new RTLink(null).ToString(), Is.EqualTo("RTLink(<unbound>)"));
			Assert.That(new RTLink(42).ToString(), Is.EqualTo("RTLink(Int32)"));
			Assert.That(new Symlink("hero").ToString(), Is.EqualTo("Symlink(hero)"));
			Assert.That(
				new Hardlink(Guid.Empty).ToString(),
				Is.EqualTo("Hardlink(" + Guid.Empty.ToString("N") + ")"));
			Assert.That(
				new Chainlink("hero", new ChainlinkVariant[2]).ToString(),
				Is.EqualTo("Chainlink(hero, 2 variants)"));
		}
	}
}
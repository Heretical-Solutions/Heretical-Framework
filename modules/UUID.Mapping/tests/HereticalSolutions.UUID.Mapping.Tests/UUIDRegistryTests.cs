using System;
using System.Collections.Generic;

using NUnit.Framework;

using HereticalSolutions.Repositories.Factories;

using HereticalSolutions.UUID.Mapping;

namespace HereticalSolutions.UUID.Mapping.Tests
{
	[TestFixture]
	public class UUIDRegistryTests
	{
		private static UUIDRegistry<Guid> BuildGuidRegistry()
		{
			return new UUIDRegistry<Guid>(
				new OneToOneMapFactory(null)
					.BuildDictionaryOneToOneMap<string, Guid>());
		}

		private static UUIDRegistry<int> BuildIntRegistry()
		{
			return new UUIDRegistry<int>(
				new OneToOneMapFactory(null)
					.BuildDictionaryOneToOneMap<string, int>());
		}

		[Test]
		public void HasUUID_ResolvesByRightUuid()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.HasUUID(uuid));
			Assert.IsFalse(registry.HasUUID(Guid.NewGuid()));
		}

		[Test]
		public void HasPath_ResolvesByLeftPath()
		{
			var registry = BuildGuidRegistry();

			registry.TryAdd("/a", Guid.NewGuid());

			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsFalse(registry.HasPath("/b"));
		}

		[Test]
		public void TryGetUUIDByPath_ReadsRightFromLeftKey()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var resolved));
			Assert.AreEqual(uuid, resolved);

			Assert.IsFalse(registry.TryGetUUIDByPath("/missing", out var missing));
			Assert.AreEqual(Guid.Empty, missing);
		}

		[Test]
		public void TryGetPathByUUID_ReadsLeftFromRightKey()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.TryGetPathByUUID(uuid, out var resolved));
			Assert.AreEqual("/a", resolved);

			Assert.IsFalse(registry.TryGetPathByUUID(Guid.NewGuid(), out var missing));
			Assert.IsNull(missing);
		}

		[Test]
		public void TryAdd_InsertsPairInCorrectOrientation()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			Assert.IsTrue(registry.TryAdd("/a", uuid));

			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.HasUUID(uuid));
			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var byPath));
			Assert.AreEqual(uuid, byPath);
			Assert.IsTrue(registry.TryGetPathByUUID(uuid, out var byUuid));
			Assert.AreEqual("/a", byUuid);
		}

		[Test]
		public void TryAdd_RejectsDuplicateOnEitherSide_WithoutPartialInsert()
		{
			var registry = BuildGuidRegistry();

			var firstUuid = Guid.NewGuid();
			var secondUuid = Guid.NewGuid();

			Assert.IsTrue(registry.TryAdd("/a", firstUuid));

			Assert.IsFalse(registry.TryAdd("/a", secondUuid));
			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.HasUUID(firstUuid));
			Assert.IsFalse(registry.HasUUID(secondUuid));

			Assert.IsFalse(registry.TryAdd("/b", firstUuid));
			Assert.IsFalse(registry.HasPath("/b"));
			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.HasUUID(firstUuid));
		}

		[Test]
		public void TryModifyPath_UpdatesByRight()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.TryModifyPath(uuid, "/b"));

			Assert.IsTrue(registry.HasPath("/b"));
			Assert.IsFalse(registry.HasPath("/a"));
			Assert.IsTrue(registry.HasUUID(uuid));
			Assert.IsTrue(registry.TryGetUUIDByPath("/b", out var resolved));
			Assert.AreEqual(uuid, resolved);
		}

		[Test]
		public void TryModifyPath_ReturnsFalse_ForUnknownUuid()
		{
			var registry = BuildGuidRegistry();

			registry.TryAdd("/a", Guid.NewGuid());

			Assert.IsFalse(registry.TryModifyPath(Guid.NewGuid(), "/b"));
			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsFalse(registry.HasPath("/b"));
		}

		[Test]
		public void TryModifyUUID_UpdatesByLeft()
		{
			var registry = BuildGuidRegistry();

			var originalUuid = Guid.NewGuid();
			var replacementUuid = Guid.NewGuid();

			registry.TryAdd("/a", originalUuid);

			Assert.IsTrue(registry.TryModifyUUID("/a", replacementUuid));

			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.HasUUID(replacementUuid));
			Assert.IsFalse(registry.HasUUID(originalUuid));
			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var resolved));
			Assert.AreEqual(replacementUuid, resolved);
		}

		[Test]
		public void TryModifyUUID_ReturnsFalse_ForUnknownPath()
		{
			var registry = BuildGuidRegistry();

			registry.TryAdd("/a", Guid.NewGuid());

			Assert.IsFalse(registry.TryModifyUUID("/missing", Guid.NewGuid()));
			Assert.IsTrue(registry.HasPath("/a"));
		}

		[Test]
		public void TryRemoveByUuid_RemovesBothSides()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.TryRemove(uuid));
			Assert.IsFalse(registry.HasUUID(uuid));
			Assert.IsFalse(registry.HasPath("/a"));
			Assert.IsFalse(registry.TryRemove(uuid));
		}

		[Test]
		public void TryRemoveByPath_RemovesBothSides()
		{
			var registry = BuildGuidRegistry();

			var uuid = Guid.NewGuid();

			registry.TryAdd("/a", uuid);

			Assert.IsTrue(registry.TryRemove("/a"));
			Assert.IsFalse(registry.HasPath("/a"));
			Assert.IsFalse(registry.HasUUID(uuid));
			Assert.IsFalse(registry.TryRemove("/a"));
		}

		[Test]
		public void AllUUIDs_YieldsRightValues_AndAllPaths_YieldsLeftValues()
		{
			var registry = BuildGuidRegistry();

			var firstUuid = Guid.NewGuid();
			var secondUuid = Guid.NewGuid();

			registry.TryAdd("/a", firstUuid);
			registry.TryAdd("/b", secondUuid);

			Assert.AreEqual(
				new HashSet<Guid> { firstUuid, secondUuid },
				new HashSet<Guid>(registry.AllUUIDs));

			Assert.AreEqual(
				new HashSet<string> { "/a", "/b" },
				new HashSet<string>(registry.AllPaths));
		}

		[Test]
		public void GenericStruct_UUID_WithInt_RoundTrips()
		{
			var registry = BuildIntRegistry();

			Assert.IsTrue(registry.TryAdd("/a", 7));

			Assert.IsTrue(registry.HasUUID(7));
			Assert.IsTrue(registry.HasPath("/a"));
			Assert.IsTrue(registry.TryGetUUIDByPath("/a", out var uuid));
			Assert.AreEqual(7, uuid);
			Assert.IsTrue(registry.TryGetPathByUUID(7, out var path));
			Assert.AreEqual("/a", path);
			Assert.IsTrue(registry.TryModifyPath(7, "/b"));
			Assert.IsTrue(registry.HasPath("/b"));
			Assert.IsTrue(registry.TryModifyUUID("/b", 9));
			Assert.IsTrue(registry.HasUUID(9));
		}

		[Test]
		public void AddressDescriptor_IsSerializableStruct_WithGuidAndPath()
		{
			var type = typeof(AddressDescriptor);

			Assert.IsTrue(type.IsValueType);
			Assert.IsTrue(Attribute.IsDefined(type, typeof(SerializableAttribute)));

			var uuidField = type.GetField("UUID");
			var pathField = type.GetField("Path");

			Assert.IsNotNull(uuidField);
			Assert.IsNotNull(pathField);
			Assert.AreEqual(typeof(Guid), uuidField.FieldType);
			Assert.AreEqual(typeof(string), pathField.FieldType);

			var descriptor = new AddressDescriptor
			{
				UUID = Guid.NewGuid(),
				Path = "/a"
			};

			Assert.AreEqual("/a", descriptor.Path);
			Assert.AreNotEqual(Guid.Empty, descriptor.UUID);
		}
	}
}

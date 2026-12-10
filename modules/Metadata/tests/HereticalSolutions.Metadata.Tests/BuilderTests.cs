using System;

using NUnit.Framework;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.Metadata.Tests
{
	[TestFixture]
	public class BuilderTests
	{
		private interface IContainsNumber
		{
			int Number { get; set; }
		}

		private class NumberMetadata : IContainsNumber
		{
			public int Number { get; set; }
		}

		private class Unrelated
		{
		}

		[Test]
		public void Builder_PrepopulatesSlots()
		{
			var metadata = new MetadataBuilder()
				.WithSlot<IContainsNumber, NumberMetadata>()
				.Build();

			Assert.IsTrue(metadata.Has<IContainsNumber>());

			var slot = metadata.Get<IContainsNumber>();

			Assert.NotNull(slot);
			Assert.IsInstanceOf<NumberMetadata>(slot);
		}

		[Test]
		public void Builder_ValidatesAssignability()
		{
			var builder = new MetadataBuilder()
				.WithSlot<IContainsNumber>(() => new Unrelated());

			Assert.Throws<InvalidOperationException>(() => builder.Build());
		}

		[Test]
		public void Builder_SlotIsMutableThroughBindingInterface()
		{
			var metadata = new MetadataBuilder()
				.WithSlot<IContainsNumber, NumberMetadata>()
				.Build();

			metadata.Get<IContainsNumber>().Number = 7;

			Assert.AreEqual(7, metadata.Get<IContainsNumber>().Number);
		}

		[Test]
		public void MetadataSlot_TracksHasValue()
		{
			var slot = new MetadataSlot<int>();

			Assert.IsFalse(slot.HasValue);

			slot.Value = 3;

			Assert.IsTrue(slot.HasValue);
			Assert.AreEqual(3, slot.Value);

			slot.Clear();

			Assert.IsFalse(slot.HasValue);
			Assert.AreEqual(0, slot.Value);
		}

	}
}

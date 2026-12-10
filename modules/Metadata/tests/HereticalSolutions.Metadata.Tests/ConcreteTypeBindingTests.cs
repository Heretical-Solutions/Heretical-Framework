using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using NUnit.Framework;

using HereticalSolutions.Metadata;

namespace HereticalSolutions.Metadata.Tests
{
	[TestFixture]
	public class ConcreteTypeBindingTests
	{
		private interface IContainsNumber
		{
			int Number { get; set; }
		}

		private class NumberMetadata : IContainsNumber
		{
			public int Number { get; set; }
		}

		private interface IContainsText
		{
			string Text { get; set; }
		}

		private class TextMetadata : IContainsText
		{
			public string Text { get; set; }
		}

		private interface IMarker
		{
		}

		private class Marker : IMarker
		{
		}

		private class Unrelated
		{
		}

		private static MetadataBindingDescriptor[] Descriptors(MetadataBuilder builder)
		{
			var field = typeof(MetadataBuilder).GetField(
				"descriptors",
				BindingFlags.NonPublic | BindingFlags.Instance);

			var descriptors = (IEnumerable<MetadataBindingDescriptor>)field.GetValue(builder);

			return descriptors.ToArray();
		}

		[Test]
		public void Descriptor_ConcreteTypeDefaultsToNull()
		{
			var descriptor = new MetadataBindingDescriptor();

			Assert.IsNull(descriptor.ConcreteType);
		}

		[Test]
		public void WithSlotGeneric_SetsConcreteType()
		{
			var builder = new MetadataBuilder()
				.WithSlot<IContainsNumber, NumberMetadata>();

			var descriptor = Descriptors(builder).Single();

			Assert.AreEqual(typeof(NumberMetadata), descriptor.ConcreteType);
			Assert.AreEqual(typeof(IContainsNumber), descriptor.BindingType);
			Assert.NotNull(descriptor.ValueFactory);
		}

		[Test]
		public void WithSlotUntyped_SetsConcreteType()
		{
			var builder = new MetadataBuilder()
				.WithSlotUntyped(typeof(IContainsText), typeof(TextMetadata));

			var descriptor = Descriptors(builder).Single();

			Assert.AreEqual(typeof(TextMetadata), descriptor.ConcreteType);
			Assert.AreEqual(typeof(IContainsText), descriptor.BindingType);
			Assert.NotNull(descriptor.ValueFactory);
		}

		[Test]
		public void WithSlotFactory_LeavesConcreteTypeNullAndSetsValueFactory()
		{
			var builder = new MetadataBuilder()
				.WithSlot<IMarker>(() => new Marker());

			var descriptor = Descriptors(builder).Single();

			Assert.IsNull(descriptor.ConcreteType);
			Assert.AreEqual(typeof(IMarker), descriptor.BindingType);
			Assert.NotNull(descriptor.ValueFactory);
		}

		[Test]
		public void WithSlotUntyped_RejectsNullBindingType()
		{
			Assert.Throws<ArgumentNullException>(
				() => new MetadataBuilder().WithSlotUntyped(null, typeof(TextMetadata)));
		}

		[Test]
		public void WithSlotUntyped_RejectsNullConcreteType()
		{
			Assert.Throws<ArgumentNullException>(
				() => new MetadataBuilder().WithSlotUntyped(typeof(IContainsText), null));
		}

		[Test]
		public void WithSlotUntyped_RejectsNonAssignableConcreteType()
		{
			Assert.Throws<InvalidOperationException>(
				() => new MetadataBuilder().WithSlotUntyped(typeof(IContainsNumber), typeof(Unrelated)));
		}

		[Test]
		public void Builder_ResolvesEveryRegistrationKind()
		{
			var metadata = new MetadataBuilder()
				.WithSlot<IContainsNumber, NumberMetadata>()
				.WithSlotUntyped(typeof(IContainsText), typeof(TextMetadata))
				.WithSlot<IMarker>(() => new Marker())
				.Build();

			Assert.IsTrue(metadata.Has<IContainsNumber>());
			Assert.IsInstanceOf<NumberMetadata>(metadata.Get<IContainsNumber>());

			Assert.IsTrue(metadata.Has<IContainsText>());
			Assert.IsInstanceOf<TextMetadata>(metadata.Get<IContainsText>());

			Assert.IsTrue(metadata.Has<IMarker>());
			Assert.IsInstanceOf<Marker>(metadata.Get<IMarker>());
		}
	}
}

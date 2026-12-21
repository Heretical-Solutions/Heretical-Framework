using NUnit.Framework;

using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Builders;
using HereticalSolutions.Persistence.Factories;
using HereticalSolutions.ProceduralEnums.Factories;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Builder-extension tests: <c>WithRegistry</c> supplies the target registry
	/// as a command argument on the real serialization command builder.
	/// </summary>
	[TestFixture]
	public class SerializerBuilderExtensionsProcEnumTests
	{
		private PersistenceFactory persistenceFactory;

		[SetUp]
		public void SetUp()
		{
			persistenceFactory = new PersistenceFactory(
				new RepositoryFactory(null));
		}

		private static IProcEnumRegistry<string, EPerm> BuildStringRegistry()
		{
			return new ProcEnumFactory()
				.Build<string, EPerm>(
					new[]
					{
						("READ", 0),
						("WRITE", 0),
						("EXEC", 0),
					});
		}

		private static IProcEnumRegistry<int, ECode> BuildIntRegistry()
		{
			return new ProcEnumFactory()
				.Build<int, ECode>(
					new[]
					{
						(1, 0),
						(2, 0),
						(4, 0),
					});
		}

		[Test]
		public void B1_WithRegistry_InstallsTheArgumentOnTheBuiltCommand()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			var builder = persistenceFactory.BuildSerializerBuilder();

			builder.NewCommand();

			builder.WithRegistry(registry);

			builder.AsMedium(() => medium);

			builder.Build(serializer);

			Assert.That(
				serializer.CurrentCommand.Arguments
					.Has<IProcEnumRegistryArgument<string, EPerm>>(),
				Is.True);

			Assert.AreSame(
				registry,
				serializer.CurrentCommand.Arguments
					.Get<IProcEnumRegistryArgument<string, EPerm>>()
					.Registry);
		}

		[Test]
		public void B2_WithRegistry_KeepsTheBuilderChainable()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			var builder = persistenceFactory.BuildSerializerBuilder();

			builder.NewCommand();

			builder.WithRegistry(registry)
				.WithVisitor(new HereticalSolutions.Persistence.Visitors.DefaultVisitor())
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);

			Assert.That(
				serializer.CurrentCommand.Arguments
					.Has<IProcEnumRegistryArgument<string, EPerm>>(),
				Is.True);

			Assert.That(
				serializer.CurrentCommand.FormatSerializer,
				Is.InstanceOf<HereticalSolutions.Persistence.SequentialBinaryFormatSerializer>());

			Assert.AreSame(medium, serializer.CurrentCommand.SerializationMedium);
		}

		[Test]
		public void B3_Without_RemovesTheArgument()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			var builder = persistenceFactory.BuildSerializerBuilder();

			builder.NewCommand();

			builder.WithRegistry(registry);

			builder.Without<IProcEnumRegistryArgument<string, EPerm>>();

			builder.AsMedium(() => medium);

			builder.Build(serializer);

			Assert.That(
				serializer.CurrentCommand.Arguments
					.Has<IProcEnumRegistryArgument<string, EPerm>>(),
				Is.False);
		}

		[Test]
		public void B4_ArgumentKeys_AreIndependentPerRegistryType()
		{
			var serializer = persistenceFactory.BuildSerializer();

			var medium = persistenceFactory.BuildMemoryStreamMedium();

			var builder = persistenceFactory.BuildSerializerBuilder();

			builder.NewCommand();

			builder.WithRegistry(BuildStringRegistry());

			builder.AsMedium(() => medium);

			builder.Build(serializer);

			Assert.That(
				serializer.CurrentCommand.Arguments
					.Has<IProcEnumRegistryArgument<int, ECode>>(),
				Is.False);

			Assert.That(
				serializer.CurrentCommand.Arguments
					.Has<IProcEnumRegistryArgument<string, EPerm>>(),
				Is.True);
		}
	}
}

using System;

using NUnit.Framework;

using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Builders;
using HereticalSolutions.Persistence.Factories;
using HereticalSolutions.Persistence.Visitors;
using HereticalSolutions.ProceduralEnums.Factories;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Full-pipeline round-trips: the visitors are registered in the root
	/// visitor chain's type-visitor repository, the registry rides the command's
	/// arguments via <c>WithRegistry</c>, and values cross a sequential-binary
	/// command over a memory-stream medium.
	/// </summary>
	[TestFixture]
	public class ProcEnumPipelineRoundTripTests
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

		private HereticalSolutions.Persistence.MemoryStreamMedium BuildMedium()
		{
			return persistenceFactory.BuildMemoryStreamMedium();
		}

		private void BuildCommand(
			Serializer serializer,
			HereticalSolutions.Persistence.MemoryStreamMedium medium,
			IProcEnumRegistry<string, EPerm> stringRegistry,
			IProcEnumRegistry<int, ECode> intRegistry,
			bool installRegistries)
		{
			var typeVisitors = new RepositoryFactory(null)
				.BuildDictionaryRepository<Type, ISerializationVisitor>();

			typeVisitors.Add(
				typeof(EPerm),
				new ProcEnumMemberVisitor<string, EPerm>());

			typeVisitors.Add(
				typeof(ProcEnumFlags<string, EPerm>),
				new ProcEnumFlagsVisitor<string, EPerm>());

			typeVisitors.Add(
				typeof(ECode),
				new ProcEnumMemberVisitor<int, ECode>());

			typeVisitors.Add(
				typeof(ProcEnumFlags<int, ECode>),
				new ProcEnumFlagsVisitor<int, ECode>());

			// The flag payload crosses as a string[]; the product's array visitor
			// decomposes it element-by-element onto the sequential format.
			typeVisitors.Add(
				typeof(string[]),
				new ArrayVisitor(new TypeResolver()));

			var rootVisitor = new RootSerializerVisitor(
				new TypeVisitor(typeVisitors),
				embeddingVisitor: null,
				new DefaultVisitor());

			var builder = persistenceFactory.BuildSerializerBuilder();

			builder.NewCommand();

			if (installRegistries)
			{
				if (stringRegistry != null)
				{
					builder.WithRegistry(stringRegistry);
				}

				if (intRegistry != null)
				{
					builder.WithRegistry(intRegistry);
				}
			}

			builder.WithVisitor(rootVisitor)
				.ToSequentialBinary()
				.AsMedium(() => medium)
				.Build(serializer);
		}

		[Test]
		public void P1_Member_RoundTrips_ToTheSameSingleton()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, registry, null, installRegistries: true);

			Assert.IsTrue(serializer.Serialize(registry["READ"]));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<EPerm>(out var loaded));

			Assert.AreSame(registry["READ"], loaded);
		}

		[Test]
		public void P2_Member_RoundTrips_ForANonStringValue()
		{
			var registry = BuildIntRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, null, registry, installRegistries: true);

			Assert.IsTrue(serializer.Serialize(registry[2]));

			medium.InitializeRead();

			Assert.IsTrue(serializer.Deserialize<ECode>(out var loaded));

			Assert.AreSame(registry[2], loaded);
		}

		[Test]
		public void P3_Flags_RoundTrip_ToAnEqualSet()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, registry, null, installRegistries: true);

			var flags = registry.None
				.With(registry["EXEC"])
				.With(registry["READ"]);

			Assert.IsTrue(serializer.Serialize(flags));

			medium.InitializeRead();

			Assert.IsTrue(
				serializer.Deserialize<ProcEnumFlags<string, EPerm>>(
					out var loaded));

			Assert.That(
				loaded,
				Is.EqualTo(registry.None.With(registry["READ"]).With(registry["EXEC"])));

			Assert.That(loaded.Has(registry["READ"]), Is.True);

			Assert.That(loaded.Has(registry["EXEC"]), Is.True);

			Assert.That(loaded.Has(registry["WRITE"]), Is.False);
		}

		[Test]
		public void P4_EmptyFlags_RoundTrip_StaysEmpty()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, registry, null, installRegistries: true);

			Assert.IsTrue(serializer.Serialize(registry.None));

			medium.InitializeRead();

			Assert.IsTrue(
				serializer.Deserialize<ProcEnumFlags<string, EPerm>>(
					out var loaded));

			Assert.That(loaded.IsEmpty, Is.True);
		}

		[Test]
		public void P5_Load_WithoutRegistry_Fails()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, registry, null, installRegistries: false);

			// Saving needs no registry; loading does.
			Assert.IsTrue(serializer.Serialize(registry["READ"]));

			medium.InitializeRead();

			Assert.IsFalse(serializer.Deserialize<EPerm>(out var loaded));

			Assert.That(loaded, Is.Null);
		}

		[Test]
		public void P6_Populate_WithRegistry_Succeeds_WithoutRegistry_Fails()
		{
			var registry = BuildStringRegistry();

			var serializer = persistenceFactory.BuildSerializer();

			var medium = BuildMedium();

			BuildCommand(serializer, medium, registry, null, installRegistries: true);

			Assert.IsTrue(serializer.Serialize(registry["WRITE"]));

			medium.InitializeRead();

			// Root-level populate on an immutable member is load-and-report: the
			// containing populate context assigns the resolved member into the
			// holder.
			Assert.IsTrue(serializer.Populate(default(EPerm)));

			var noRegistrySerializer = persistenceFactory.BuildSerializer();

			var noRegistryMedium = BuildMedium();

			BuildCommand(noRegistrySerializer, noRegistryMedium, registry, null, installRegistries: false);

			Assert.IsTrue(noRegistrySerializer.Serialize(registry["WRITE"]));

			noRegistryMedium.InitializeRead();

			Assert.IsFalse(noRegistrySerializer.Populate(default(EPerm)));
		}
	}
}

using System;
using System.Linq;

using NUnit.Framework;

using HereticalSolutions.Persistence;
using HereticalSolutions.Persistence.Codegen;
using HereticalSolutions.Repositories;
using HereticalSolutions.Repositories.Factories;
using HereticalSolutions.Repositories.Persistence;

namespace HereticalSolutions.Repositories.Persistence.Tests
{
	[TestFixture]
	public class RepositoryVisitorTests
	{
		private RepositoryFactory factory;

		private RepositoryVisitor<string, int> visitor;

		[SetUp]
		public void SetUp()
		{
			factory = new RepositoryFactory(null);

			visitor = new RepositoryVisitor<string, int>(
				new StubTypeResolver(),
				factory,
				null);
		}

		private IRepository<string, int> BuildRepository(
			params (string Key, int Value)[] entries)
		{
			var repository = factory.BuildDictionaryRepository<string, int>();

			foreach (var entry in entries)
			{
				repository.Add(entry.Key, entry.Value);
			}

			return repository;
		}

		[Test]
		public void CanVisit_Generic_AcceptsRepositoryOfVisitableType()
		{
			var repository = BuildRepository(("a", 1));

			Assert.That(visitor.CanVisit(repository), Is.True);
		}

		[Test]
		public void CanVisit_Generic_RejectsNonRepository()
		{
			Assert.That(visitor.CanVisit(new object()), Is.False);
			Assert.That(visitor.CanVisit("not a repository"), Is.False);
		}

		[Test]
		public void CanVisit_Type_AcceptsMatchingRepository()
		{
			var repository = BuildRepository(("a", 1));

			Assert.That(visitor.CanVisit(typeof(IRepository<string, int>), repository), Is.True);
			Assert.That(visitor.CanVisit(typeof(IReadOnlyRepository<string, int>), repository), Is.True);
		}

		[Test]
		public void CanVisit_Type_RejectsNonMatchingRepositoryType()
		{
			var other = factory.BuildDictionaryRepository<int, string>();

			Assert.That(visitor.CanVisit(typeof(IRepository<int, string>), other), Is.False);
			Assert.That(visitor.CanVisit(typeof(string), "x"), Is.False);
		}

		[Test]
		public void VisitSave_ProducesRepositoryDtoReflectingSourceEntries()
		{
			var repository = BuildRepository(("a", 1), ("b", 2));

			var serializer = new StubSerializer();

			var result = visitor.VisitSave(serializer, repository);

			Assert.That(result, Is.True);
			Assert.That(serializer.SerializedType, Is.EqualTo(typeof(RepositoryDTO)));

			var dto = (RepositoryDTO)serializer.SerializedValue;

			Assert.That(dto.Entries.Length, Is.EqualTo(2));
			Assert.That(dto.Entries.Single(entry => (string)entry.Key == "a").Value, Is.EqualTo(1));
			Assert.That(dto.Entries.Single(entry => (string)entry.Key == "b").Value, Is.EqualTo(2));
		}

		[Test]
		public void VisitSave_UsesTypeResolverForPortableTypeNames()
		{
			var repository = BuildRepository(("a", 1));

			var serializer = new StubSerializer();

			visitor.VisitSave(serializer, repository);

			var dto = (RepositoryDTO)serializer.SerializedValue;

			Assert.That(dto.KeyTypeName, Is.EqualTo(typeof(string).FullName));
			Assert.That(dto.ValueTypeName, Is.EqualTo(typeof(int).FullName));
		}

		[Test]
		public void VisitSave_NonRepository_ReturnsFalseWithoutSerializing()
		{
			var serializer = new StubSerializer();

			var result = visitor.VisitSave(serializer, (object)"not a repository");

			Assert.That(result, Is.False);
			Assert.That(serializer.SerializedType, Is.Null);
		}

		[Test]
		public void VisitPopulate_ClearsTargetThenReAddsFreshEntries()
		{
			var target = BuildRepository(("stale", 999));

			var serializer = new StubSerializer
			{
				DeserializeResult = new RepositoryDTO
				{
					KeyTypeName = typeof(string).FullName,
					ValueTypeName = typeof(int).FullName,
					Entries = new[]
					{
						new KeyValuePairDTO { Key = "a", Value = 1 },
						new KeyValuePairDTO { Key = "b", Value = 2 }
					}
				}
			};

			var result = visitor.VisitPopulate(serializer, target);

			Assert.That(result, Is.True);
			Assert.That(serializer.DeserializeTypeSeen, Is.EqualTo(typeof(RepositoryDTO)));
			Assert.That(target.Count, Is.EqualTo(2));
			Assert.That(target.Has("stale"), Is.False);
			Assert.That(target.Get("a"), Is.EqualTo(1));
			Assert.That(target.Get("b"), Is.EqualTo(2));
		}

		[Test]
		public void Visitor_ImplementsSerializationVisitorContract()
		{
			Assert.That(
				typeof(ISerializationVisitor).IsAssignableFrom(typeof(RepositoryVisitor<string, int>)),
				Is.True);
		}

		[Test]
		public void ProductAssembly_ContainsOnlyTheVisitorType()
		{
			var exported = typeof(RepositoryVisitor<,>).Assembly.GetExportedTypes();

			Assert.That(exported.Length, Is.EqualTo(1));
			Assert.That(exported[0], Is.EqualTo(typeof(RepositoryVisitor<,>)));
		}

		[Test]
		public void GenerateVariantsMarker_BindsCanonicalCodegenType()
		{
			var attribute = (GenerateVariantsAttribute)typeof(RepositoryVisitor<,>)
				.GetCustomAttributes(typeof(GenerateVariantsAttribute), false)
				.Single();

			Assert.That(attribute.Family, Is.EqualTo("Visitor"));
			Assert.That(
				attribute.GetType().Namespace,
				Is.EqualTo("HereticalSolutions.Persistence.Codegen"));
			Assert.That(
				attribute.GetType().Assembly.GetName().Name,
				Is.EqualTo("HereticalSolutions.Persistence.Codegen.Interfaces"));
		}

		private sealed class StubTypeResolver
			: ITypeResolver
		{
			public string Resolve(Type type)
			{
				return type.FullName;
			}

			public Type Resolve(string typeName)
			{
				return Type.GetType(typeName);
			}

			public void Register(string alias, Type type)
			{
			}
		}

		private sealed class StubSerializer
			: ISerializer
		{
			public Type SerializedType;

			public object SerializedValue;

			public Type DeserializeTypeSeen;

			public object DeserializeResult;

			public bool Serialize<TValue>(TValue value)
			{
				return Serialize(typeof(TValue), value);
			}

			public bool Serialize(Type valueType, object valueObject)
			{
				SerializedType = valueType;

				SerializedValue = valueObject;

				return true;
			}

			public bool Deserialize<TValue>(out TValue value)
			{
				var result = Deserialize(typeof(TValue), out var valueObject);

				value = result ? (TValue)valueObject : default;

				return result;
			}

			public bool Deserialize(Type valueType, out object valueObject)
			{
				DeserializeTypeSeen = valueType;

				valueObject = DeserializeResult;

				return true;
			}

			public bool Populate<TValue>(TValue target)
			{
				return true;
			}

			public bool Populate(Type valueType, object target)
			{
				return true;
			}

			public ISerializationCommand CurrentCommand
			{
				get { return null; }
			}

			public ISerializationCommandBuilder New()
			{
				return null;
			}

			public ISerializationCommandBuilder Modify()
			{
				return null;
			}

			public bool SupportsSimultaneousReadAndWrite
			{
				get { return false; }
			}

			public void InitializeRead()
			{
			}

			public void FinalizeRead()
			{
			}

			public void InitializeWrite()
			{
			}

			public void FinalizeWrite()
			{
			}

			public void InitializeAppend()
			{
			}

			public void FinalizeAppend()
			{
			}

			public void InitializeReadAndWrite()
			{
			}

			public void FinalizeReadAndWrite()
			{
			}

			public void EnsureMediumInitializedForDeserialization()
			{
			}

			public void EnsureMediumFinalizedForDeserialization()
			{
			}

			public void EnsureMediumInitializedForSerialization()
			{
			}

			public void EnsureMediumFinalizedForSerialization()
			{
			}

			public void EnsureIODestinationExists()
			{
			}

			public bool IODestinationExists()
			{
				return false;
			}

			public void CreateIODestination()
			{
			}

			public void EraseIODestination()
			{
			}
		}
	}
}

using NUnit.Framework;

using HereticalSolutions.Persistence;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Flag-set visitor behavior tests against a capturing serializer whose
	/// command carries a real metadata container.
	/// </summary>
	[TestFixture]
	public class ProcEnumFlagsVisitorTests
	{
		private StubSerializer serializer;

		private ProcEnumFlagsVisitor<string, EPerm> visitor;

		private IProcEnumRegistry<string, EPerm> registry;

		[SetUp]
		public void SetUp()
		{
			serializer = new StubSerializer();

			visitor = new ProcEnumFlagsVisitor<string, EPerm>();

			registry = new ProcEnumFactory()
				.Build<string, EPerm>(
					new[]
					{
						("READ", 0),
						("WRITE", 0),
						("EXEC", 0),
					});
		}

		private void PushRegistry()
		{
			serializer.Command.Arguments.Set<IProcEnumRegistryArgument<string, EPerm>>(
				new ProcEnumRegistryArgument<string, EPerm>(registry));
		}

		[Test]
		public void F1_CanVisit_AcceptsTheFlagSetType_RejectsEverythingElse()
		{
			var flags = registry.None.With(registry["READ"]);

			Assert.That(visitor.CanVisit(flags), Is.True);

			Assert.That(
				visitor.CanVisit(typeof(ProcEnumFlags<string, EPerm>), flags),
				Is.True);

			Assert.That(visitor.CanVisit(registry["READ"]), Is.False);

			var intRegistry = new ProcEnumFactory()
				.Build<int, ECode>(
					new[]
					{
						(1, 0),
					});

			Assert.That(
				visitor.CanVisit(
					typeof(ProcEnumFlags<int, ECode>),
					intRegistry.None),
				Is.False);
		}

		[Test]
		public void F2_VisitSave_NonFlags_FailsWithoutSerializing()
		{
			var result = visitor.VisitSave(
				serializer,
				typeof(string),
				"READ");

			Assert.That(result, Is.False);

			Assert.That(serializer.SerializedType, Is.Null);
		}

		[Test]
		public void F3_VisitSave_SerializesMemberValuesInAscendingIndexOrder()
		{
			// Built out of order on purpose: the payload must follow the members'
			// ascending index order, not the insertion order.
			var flags = registry.None
				.With(registry["EXEC"])
				.With(registry["READ"]);

			var result = visitor.VisitSave(
				serializer,
				flags);

			Assert.That(result, Is.True);

			Assert.That(serializer.SerializedType, Is.EqualTo(typeof(string[])));

			Assert.That(
				serializer.SerializedValue,
				Is.EquivalentTo(new[] { "READ", "EXEC" }));
		}

		[Test]
		public void F4_VisitSave_EmptySet_SerializesAnEmptyArray()
		{
			var result = visitor.VisitSave(
				serializer,
				registry.None);

			Assert.That(result, Is.True);

			Assert.That(
				serializer.SerializedValue,
				Is.EquivalentTo(new string[0]));
		}

		[Test]
		public void F5_VisitLoad_WithRegistry_ResolvesAnEqualSet()
		{
			PushRegistry();

			serializer.DeserializeResult = new[] { "READ", "EXEC" };

			var result = visitor.VisitLoad<ProcEnumFlags<string, EPerm>>(
				serializer,
				out var loaded);

			Assert.That(result, Is.True);

			Assert.That(loaded, Is.EqualTo(registry.None.With(registry["READ"]).With(registry["EXEC"])));

			Assert.That(loaded.Has(registry["READ"]), Is.True);

			Assert.That(loaded.Has(registry["EXEC"]), Is.True);

			Assert.That(loaded.Has(registry["WRITE"]), Is.False);

			Assert.That(serializer.DeserializeTypeSeen, Is.EqualTo(typeof(string[])));
		}

		[Test]
		public void F6_VisitLoad_WithoutRegistry_Fails()
		{
			serializer.DeserializeResult = new[] { "READ" };

			var result = visitor.VisitLoad<ProcEnumFlags<string, EPerm>>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded.IsEmpty, Is.True);
		}

		[Test]
		public void F7_VisitLoad_UnknownValue_Fails()
		{
			PushRegistry();

			serializer.DeserializeResult = new[] { "READ", "DENIED" };

			var result = visitor.VisitLoad<ProcEnumFlags<string, EPerm>>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded.IsEmpty, Is.True);
		}

		[Test]
		public void F8_VisitPopulate_WithRegistry_Succeeds_WithoutRegistry_Fails()
		{
			serializer.DeserializeResult = new[] { "READ" };

			var flags = registry.None.With(registry["WRITE"]);

			Assert.That(
				visitor.VisitPopulate(serializer, flags),
				Is.False);

			PushRegistry();

			Assert.That(
				visitor.VisitPopulate(serializer, flags),
				Is.True);
		}
	}

	/// <summary>
	/// Flag-set visitor behavior for a non-string value type: each value string
	/// is converted back to the member value type before registry resolution.
	/// </summary>
	[TestFixture]
	public class ProcEnumFlagsVisitorIntValueTests
	{
		[Test]
		public void F9_VisitLoad_ConvertsTheValueStrings()
		{
			var registry = new ProcEnumFactory()
				.Build<int, ECode>(
					new[]
					{
						(1, 0),
						(2, 0),
						(4, 0),
					});

			var serializer = new StubSerializer();

			serializer.Command.Arguments.Set<IProcEnumRegistryArgument<int, ECode>>(
				new ProcEnumRegistryArgument<int, ECode>(registry));

			serializer.DeserializeResult = new[] { "1", "4" };

			var visitor = new ProcEnumFlagsVisitor<int, ECode>();

			var result = visitor.VisitLoad<ProcEnumFlags<int, ECode>>(
				serializer,
				out var loaded);

			Assert.That(result, Is.True);

			Assert.That(registry.TryGetByValue(1, out var first), Is.True);

			Assert.That(registry.TryGetByValue(4, out var second), Is.True);

			Assert.That(
				loaded,
				Is.EqualTo(registry.None.With(first).With(second)));
		}

		[Test]
		public void F10_VisitLoad_UnconvertibleValueString_Fails()
		{
			var registry = new ProcEnumFactory()
				.Build<int, ECode>(
					new[]
					{
						(1, 0),
						(2, 0),
						(4, 0),
					});

			var serializer = new StubSerializer();

			serializer.Command.Arguments.Set<IProcEnumRegistryArgument<int, ECode>>(
				new ProcEnumRegistryArgument<int, ECode>(registry));

			serializer.DeserializeResult = new[] { "1", "oops" };

			var visitor = new ProcEnumFlagsVisitor<int, ECode>();

			var result = visitor.VisitLoad<ProcEnumFlags<int, ECode>>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded.IsEmpty, Is.True);
		}
	}
}

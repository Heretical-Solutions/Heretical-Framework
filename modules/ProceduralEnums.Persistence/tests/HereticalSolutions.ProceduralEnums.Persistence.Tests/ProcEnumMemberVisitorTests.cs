using NUnit.Framework;

using HereticalSolutions.Persistence;
using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Member visitor behavior tests against a capturing serializer whose command
	/// carries a real metadata container.
	/// </summary>
	[TestFixture]
	public class ProcEnumMemberVisitorTests
	{
		private StubSerializer serializer;

		private ProcEnumMemberVisitor<string, EPerm> visitor;

		private IProcEnumRegistry<string, EPerm> registry;

		[SetUp]
		public void SetUp()
		{
			serializer = new StubSerializer();

			visitor = new ProcEnumMemberVisitor<string, EPerm>();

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
		public void M1_CanVisit_AcceptsMembers_RejectsEverythingElse()
		{
			Assert.That(visitor.CanVisit(registry["READ"]), Is.True);

			Assert.That(
				visitor.CanVisit(typeof(EPerm), registry["READ"]),
				Is.True);

			Assert.That(visitor.CanVisit("not a member"), Is.False);

			Assert.That(
				visitor.CanVisit(typeof(string), "READ"),
				Is.False);
		}

		[Test]
		public void M2_VisitSave_NonMember_FailsWithoutSerializing()
		{
			var result = visitor.VisitSave(
				serializer,
				typeof(string),
				"READ");

			Assert.That(result, Is.False);

			Assert.That(serializer.SerializedType, Is.Null);
		}

		[Test]
		public void M3_VisitSave_Member_SerializesItsValueString()
		{
			var result = visitor.VisitSave(
				serializer,
				registry["WRITE"]);

			Assert.That(result, Is.True);

			Assert.That(serializer.SerializedType, Is.EqualTo(typeof(string)));

			Assert.That(serializer.SerializedValue, Is.EqualTo("WRITE"));
		}

		[Test]
		public void M4_VisitLoad_WithRegistry_ResolvesTheSameSingleton()
		{
			PushRegistry();

			serializer.DeserializeResult = "EXEC";

			var result = visitor.VisitLoad<EPerm>(
				serializer,
				out var loaded);

			Assert.That(result, Is.True);

			Assert.AreSame(registry["EXEC"], loaded);

			Assert.That(serializer.DeserializeTypeSeen, Is.EqualTo(typeof(string)));
		}

		[Test]
		public void M5_VisitLoad_WithoutRegistry_Fails()
		{
			serializer.DeserializeResult = "READ";

			var result = visitor.VisitLoad<EPerm>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded, Is.Null);
		}

		[Test]
		public void M6_VisitLoad_UnknownValue_Fails()
		{
			PushRegistry();

			serializer.DeserializeResult = "DENIED";

			var result = visitor.VisitLoad<EPerm>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded, Is.Null);
		}

		[Test]
		public void M7_VisitPopulate_WithRegistry_Succeeds_WithoutRegistry_Fails()
		{
			serializer.DeserializeResult = "READ";

			Assert.That(
				visitor.VisitPopulate(serializer, registry["READ"]),
				Is.False);

			PushRegistry();

			Assert.That(
				visitor.VisitPopulate(serializer, registry["READ"]),
				Is.True);
		}
	}

	/// <summary>
	/// Member visitor behavior for a non-string value type: the value string is
	/// converted back to the member value type before registry resolution.
	/// </summary>
	[TestFixture]
	public class ProcEnumMemberVisitorIntValueTests
	{
		private StubSerializer serializer;

		private ProcEnumMemberVisitor<int, ECode> visitor;

		private IProcEnumRegistry<int, ECode> registry;

		[SetUp]
		public void SetUp()
		{
			serializer = new StubSerializer();

			visitor = new ProcEnumMemberVisitor<int, ECode>();

			registry = new ProcEnumFactory()
				.Build<int, ECode>(
					new[]
					{
						(1, 0),
						(2, 0),
						(4, 0),
					});
		}

		[Test]
		public void M8_VisitLoad_ConvertsTheValueString()
		{
			serializer.Command.Arguments.Set<IProcEnumRegistryArgument<int, ECode>>(
				new ProcEnumRegistryArgument<int, ECode>(registry));

			serializer.DeserializeResult = "2";

			var result = visitor.VisitLoad<ECode>(
				serializer,
				out var loaded);

			Assert.That(result, Is.True);

			Assert.That(registry.TryGetByValue(2, out var expected), Is.True);

			Assert.AreSame(expected, loaded);
		}

		[Test]
		public void M9_VisitLoad_UnconvertibleValueString_Fails()
		{
			serializer.Command.Arguments.Set<IProcEnumRegistryArgument<int, ECode>>(
				new ProcEnumRegistryArgument<int, ECode>(registry));

			serializer.DeserializeResult = "not-a-number";

			var result = visitor.VisitLoad<ECode>(
				serializer,
				out var loaded);

			Assert.That(result, Is.False);

			Assert.That(loaded, Is.Null);
		}
	}
}

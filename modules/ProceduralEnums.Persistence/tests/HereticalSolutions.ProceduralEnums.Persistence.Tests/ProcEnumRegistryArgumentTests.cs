using NUnit.Framework;

using HereticalSolutions.ProceduralEnums.Factories;

namespace HereticalSolutions.ProceduralEnums.Persistence.Tests
{
	/// <summary>
	/// Registry command-argument pair tests: the argument carries the target
	/// registry for the visitors to read from the command's arguments.
	/// </summary>
	[TestFixture]
	public class ProcEnumRegistryArgumentTests
	{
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
		public void A1_Constructor_StoresTheRegistry()
		{
			var registry = BuildStringRegistry();

			var argument = new ProcEnumRegistryArgument<string, EPerm>(registry);

			Assert.AreSame(registry, argument.Registry);
		}

		[Test]
		public void A2_Argument_ImplementsItsInterface()
		{
			Assert.That(
				typeof(IProcEnumRegistryArgument<string, EPerm>)
					.IsAssignableFrom(typeof(ProcEnumRegistryArgument<string, EPerm>)),
				Is.True);
		}

		[Test]
		public void A3_Argument_IsIndependentPerValueTypeAndMemberType()
		{
			var stringArgument = new ProcEnumRegistryArgument<string, EPerm>(
				BuildStringRegistry());

			var intArgument = new ProcEnumRegistryArgument<int, ECode>(
				BuildIntRegistry());

			Assert.That(
				!typeof(IProcEnumRegistryArgument<string, EPerm>)
					.IsAssignableFrom(intArgument.GetType()),
				Is.True);

			Assert.That(
				!typeof(IProcEnumRegistryArgument<int, ECode>)
					.IsAssignableFrom(stringArgument.GetType()),
				Is.True);
		}
	}
}

using HereticalSolutions.Stateful;

using NUnit.Framework;

namespace HereticalSolutions.Stateful.Interfaces.Tests
{
	[TestFixture]
	public class GenericClonableTests
	{
		[Test]
		public void Contract_IsInterfaceWithExpectedAssemblyAndMethod()
		{
			var type = typeof(IGenericClonable<object>);

			Assert.IsTrue(type.IsInterface);
			Assert.AreEqual("HereticalSolutions.Stateful.Interfaces", type.Assembly.GetName().Name);
			Assert.AreEqual("Clone", type.GetMethod("Clone")?.Name);
		}

		[Test]
		public void Clone_ReturnsSuppliedCloneType()
		{
			IGenericClonable<string> source = new StringClonable("snapshot");

			Assert.AreEqual("snapshot", source.Clone());
		}

		[Test]
		public void Clone_ReturnsIndependentValueSnapshot()
		{
			var original = new Snapshot { Value = 42 };

			var clone = original.Clone();

			Assert.AreEqual(42, clone.Value);
			Assert.AreNotSame(original, clone);
		}

		private sealed class StringClonable : IGenericClonable<string>
		{
			private readonly string value;

			public StringClonable(string value)
			{
				this.value = value;
			}

			public string Clone()
			{
				return value;
			}
		}

		private sealed class Snapshot : IGenericClonable<Snapshot>
		{
			public int Value { get; set; }

			public Snapshot Clone()
			{
				return new Snapshot { Value = Value };
			}
		}
	}
}

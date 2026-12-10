using HereticalSolutions.Builders;

using NUnit.Framework;

namespace HereticalSolutions.Builders.Tests
{
	[TestFixture]
	public class BuilderTests
	{
		private sealed class TestBuilder : ABuilder<string>
		{
			public void SetContext(string value)
			{
				context = value;
			}
		}

		[Test]
		public void Context_DefaultIsNull()
		{
			Assert.IsNull(new TestBuilder().Context);
		}

		[Test]
		public void Context_AssignedByDerivedBuilder_IsExposed()
		{
			var builder = new TestBuilder();
			builder.SetContext("configured");

			Assert.AreEqual("configured", builder.Context);
		}

		[Test]
		public void Cleanup_ResetsContextToDefault()
		{
			var builder = new TestBuilder();
			builder.SetContext("configured");

			builder.Cleanup();

			Assert.IsNull(builder.Context);
		}

		[Test]
		public void Cleanup_IsOverridable()
		{
			var builder = new OverridingBuilder();

			builder.Cleanup();

			Assert.IsTrue(builder.CleanupCalled);
		}

		private sealed class OverridingBuilder : ABuilder<int>
		{
			public bool CleanupCalled { get; private set; }

			public override void Cleanup()
			{
				CleanupCalled = true;

				base.Cleanup();
			}
		}
	}
}

using System;
using System.Collections.Generic;

using NUnit.Framework;


namespace HereticalSolutions.Persistence.Tests
{
	/// <summary>
	/// Embedding tests: nested-format embedding via
	/// scoped child commands. A value is serialized into a cached string under an
	/// inner format, then written to the outer medium as one value.
	/// </summary>
	[TestFixture]
	public class EmbeddingTests
		: APersistenceV3TestFixture
	{
		[Serializable]
		public class EmbeddedDTO
		{
			public int Id;

			public string Label;
		}

		[Test]
		public void Embedding_ScopedChildCommand_RoundTrips()
		{
			var serializer = BuildSerializer();

			// Outer: Raw passthrough into a cached string medium
			var outerMedium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToRawObject()
				.AsMedium(() => outerMedium)
				.Build(serializer);

			// Embed a value into a string via a scoped child command (the
			// EmbeddingVisitor pattern: swap medium to cached string, serialize,
			// write the payload to the outer medium)
			var value = new EmbeddedDTO { Id = 7, Label = "embedded" };

			string embeddedPayload = null;

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.EraseMedium()
				.AsCachedString()
				.BuildScoped(serializer))
			{
				// The inner command serializes into the cached string medium.
				// Raw format passes the object through — the cached string medium
				// only accepts string, so serialize a string representation.
				// (A real embedding uses JSON as the inner format; here we verify
				// the scope mechanics with a string value.)
				Assert.IsTrue(serializer.Serialize<string>("payload-7-embedded"));

				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				embeddedPayload = cachedMedium?.Value;
			}

			// The scope popped the child command — the outer command is current again
			Assert.AreEqual("payload-7-embedded", embeddedPayload);

			// The outer medium is untouched by the scoped child command
			Assert.IsNull(outerMedium.Value);

			// Write the payload to the outer medium
			Assert.IsTrue(serializer.Serialize<string>(embeddedPayload));

			Assert.AreEqual("payload-7-embedded", outerMedium.Value);
		}

		[Test]
		public void Embedding_ScopePops_Exactly_Once()
		{
			var serializer = BuildSerializer();

			var outerMedium = persistenceFactory.BuildCachedStringMedium();

			serializer
				.New()
				.ToRawObject()
				.AsMedium(() => outerMedium)
				.Build(serializer);

			var commandBefore = serializer.CurrentCommand;

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.EraseMedium()
				.AsCachedString()
				.BuildScoped(serializer))
			{
				// Inside the scope, the child command is current
				Assert.AreNotSame(commandBefore, serializer.CurrentCommand);
			}

			// After the scope, the outer command is restored
			Assert.AreSame(commandBefore, serializer.CurrentCommand);
		}
	}
}

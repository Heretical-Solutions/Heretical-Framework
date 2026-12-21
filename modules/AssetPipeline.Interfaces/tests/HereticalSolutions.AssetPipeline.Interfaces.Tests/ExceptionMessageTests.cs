using System;

using HereticalSolutions.AssetPipeline;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Interfaces.Tests
{
	/// <summary>
	/// Behavior tests for the typed runtime exceptions: the message formats
	/// and the carried members.
	/// </summary>
	[TestFixture]
	public sealed class ExceptionMessageTests
	{
		[Test]
		public void AssetMountExceptionNamesTheArchiveAndTheErrors()
		{
			string[] errors = { "duplicate guid", "dangling chainlink target" };
			AssetMountException exception = new AssetMountException("heroes", errors);

			Assert.That(exception.ArchiveName, Is.EqualTo("heroes"));
			Assert.That(exception.Errors, Is.SameAs(errors));
			Assert.That(
				exception.Message,
				Is.EqualTo("Mount of archive 'heroes' rejected: duplicate guid; dangling chainlink target"));
		}

		[Test]
		public void AssetLoadExceptionNamesTheAssetAndTheReason()
		{
			Guid guid = Guid.Parse("11112222-3333-4444-5555-666677778888");
			AssetLoadException exception = new AssetLoadException(guid, "hero", "missing link target");

			Assert.That(exception.Guid, Is.EqualTo(guid));
			Assert.That(exception.AssetName, Is.EqualTo("hero"));
			Assert.That(exception.Reason, Is.EqualTo("missing link target"));
			Assert.That(
				exception.Message,
				Is.EqualTo("Failed to load asset 'hero' (" + guid.ToString("N") + "): missing link target"));
		}

		[Test]
		public void AssetLoadExceptionHandlesANullAssetName()
		{
			AssetLoadException exception = new AssetLoadException(Guid.Empty, null, "boom");

			Assert.That(exception.AssetName, Is.Null);
			Assert.That(
				exception.Message,
				Is.EqualTo("Failed to load asset '' (" + Guid.Empty.ToString("N") + "): boom"));
		}

		[Test]
		public void AssetTypeMismatchExceptionNamesTheTypes()
		{
			Guid guid = Guid.Parse("AAAABBBB-CCCC-DDDD-EEEE-FFFF00001111");
			AssetTypeMismatchException exception = new AssetTypeMismatchException(
				guid,
				"hero",
				typeof(string),
				typeof(int));

			Assert.That(exception.RequestedType, Is.EqualTo(typeof(string)));
			Assert.That(exception.ActualType, Is.EqualTo(typeof(int)));
			Assert.That(
				exception.Message,
				Is.EqualTo(
					"Asset 'hero' (" + guid.ToString("N")
					+ ") payload of type 'System.Int32' is not assignable to the requested type 'System.String'."));
		}

		[Test]
		public void AssetTypeMismatchExceptionHandlesNullPayloadTypes()
		{
			AssetTypeMismatchException exception = new AssetTypeMismatchException(
				Guid.Empty,
				"hero",
				null,
				null);

			Assert.That(exception.RequestedType, Is.Null);
			Assert.That(exception.ActualType, Is.Null);
			Assert.That(
				exception.Message,
				Is.EqualTo(
					"Asset 'hero' (" + Guid.Empty.ToString("N")
					+ ") payload of type '<null>' is not assignable to the requested type '<null>'."));
		}

		[Test]
		public void AssetRuntimeExceptionCarriesAnInnerException()
		{
			Exception inner = new InvalidOperationException("inner");
			AssetRuntimeException exception = new AssetRuntimeException("outer", inner);

			Assert.That(exception.Message, Is.EqualTo("outer"));
			Assert.That(exception.InnerException, Is.SameAs(inner));
		}
	}
}
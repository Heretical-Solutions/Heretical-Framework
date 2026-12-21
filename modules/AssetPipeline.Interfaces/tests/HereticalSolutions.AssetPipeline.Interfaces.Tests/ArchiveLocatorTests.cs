using System;

using HereticalSolutions.AssetPipeline;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Interfaces.Tests
{
	/// <summary>
	/// Behavior tests for the archive locator: the file and URI constructor
	/// paths, the http/https-only URI guard, the string-overload guards, and
	/// the locator formatting.
	/// </summary>
	[TestFixture]
	public sealed class ArchiveLocatorTests
	{
		[Test]
		public void FromFileProducesAFileLocator()
		{
			ArchiveLocator locator = ArchiveLocator.FromFile("archives/heroes.bundle");

			Assert.That(locator.IsUri, Is.False);
			Assert.That(locator.Path, Is.EqualTo("archives/heroes.bundle"));
			Assert.That(locator.Uri, Is.Null);
			Assert.That(locator.ToString(), Is.EqualTo("archives/heroes.bundle"));
		}

		[Test]
		public void FromFileRejectsNullAndEmptyPaths()
		{
			Assert.That(
				() => ArchiveLocator.FromFile(null),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromFile(string.Empty),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void ThePathConstructorProducesAFileLocator()
		{
			ArchiveLocator locator = new ArchiveLocator("local.bundle");

			Assert.That(locator.IsUri, Is.False);
			Assert.That(locator.Path, Is.EqualTo("local.bundle"));
		}

		[Test]
		public void FromUriAcceptsAbsoluteHttpAndHttpsUris()
		{
			ArchiveLocator http = ArchiveLocator.FromUri(new Uri("http://cdn/heroes.bundle"));
			Assert.That(http.IsUri, Is.True);
			Assert.That(http.Uri.Scheme, Is.EqualTo(Uri.UriSchemeHttp));
			Assert.That(http.Path, Is.Null);

			ArchiveLocator https = ArchiveLocator.FromUri(new Uri("https://cdn/heroes.bundle"));
			Assert.That(https.IsUri, Is.True);
			Assert.That(https.Uri.Scheme, Is.EqualTo(Uri.UriSchemeHttps));
		}

		[Test]
		public void FromUriRejectsRelativeAndNonHttpSchemes()
		{
			Assert.That(
				() => ArchiveLocator.FromUri(new Uri("relative/path.bundle", UriKind.Relative)),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromUri(new Uri("ftp://cdn/heroes.bundle")),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromUri((Uri)null),
				Throws.TypeOf<ArgumentNullException>());
		}

		[Test]
		public void FromUriStringGuardsInvalidInput()
		{
			Assert.That(
				() => ArchiveLocator.FromUri((string)null),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromUri(string.Empty),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromUri("not a uri at all"),
				Throws.TypeOf<ArgumentException>());
			Assert.That(
				() => ArchiveLocator.FromUri("relative/path.bundle"),
				Throws.TypeOf<ArgumentException>());
		}

		[Test]
		public void FromUriStringAcceptsAnAbsoluteHttpUri()
		{
			ArchiveLocator locator = ArchiveLocator.FromUri("https://cdn/heroes.bundle");

			Assert.That(locator.IsUri, Is.True);
			Assert.That(locator.ToString(), Is.EqualTo("https://cdn/heroes.bundle"));
		}

		[Test]
		public void ToStringFallsBackToThePlaceholderForANullPath()
		{
			Assert.That(new ArchiveLocator(null).ToString(), Is.EqualTo("<null>"));
		}
	}
}
using System.Reflection;
using LiteEntitySystem;
using LiteEntitySystem.Transport;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// The OPEN-NET-01 runtime compatibility proof: the test process resolves the
	/// elected versions — LiteEntitySystem 1.3.0 consuming the LiteNetLib 2.1.5
	/// floor — and the reflective class-request path (the compatibility-critical
	/// LiteNetLib binding) is exercised by the integration suite over real
	/// loopback transport. The net10.0 consumer resolution is proven by this
	/// net10.0 test project running the LES net8.0/netstandard2.1 assets.
	/// </summary>
	[TestFixture]
	public class LesCompatTests
	{
		[Test]
		public void ResolvedAssemblyVersionsAreTheElectedOnes()
		{
			var lesAssembly = typeof(EntityManager).Assembly;
			var lnlAssembly = typeof(LiteNetLib.LiteNetManager).Assembly;

			Assert.That(lesAssembly.GetName().Version, Is.EqualTo(new System.Version(1, 3, 0, 0)));
			Assert.That(lnlAssembly.GetName().Version, Is.EqualTo(new System.Version(2, 1, 5, 0)));

			TestContext.WriteLine(
				$"OPEN-NET-01 runtime proof: {lesAssembly.GetName().Name} " +
				$"{lesAssembly.GetName().Version} over {lnlAssembly.GetName().Name} " +
				$"{lnlAssembly.GetName().Version} on net10.0; " +
				$"LiteEntitySystem informational {lesAssembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion}.");
		}

		[Test]
		public void LiteNetLibTransportAdapterIsPresentInTheElectedAssembly()
		{
			// The LES transport adapter the session composition binds exists and is
			// loadable from the elected assembly pair.
			Assert.That(typeof(LiteNetLibNetPeer), Is.Not.Null);
			Assert.That(typeof(LiteNetLib.LiteNetManager), Is.Not.Null);
			Assert.That(typeof(LiteNetLib.LiteNetPeer), Is.Not.Null);
			Assert.That(typeof(LiteNetLib.LiteConnectionRequest), Is.Not.Null);
		}
	}
}
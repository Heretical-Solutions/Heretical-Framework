using System;
using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Universe;
using NUnit.Framework;

namespace HereticalSolutions.Networking.LiteEntitySystem.Tests
{
	/// <summary>
	/// Identity-map contract tests: generation-safe registration, full-key
	/// resolution, duplicate rejection, tombstoning, and epoch scoping.
	/// </summary>
	[TestFixture]
	public class LesNetworkIdentityMapTests
	{
		private static readonly UniverseEntityRef CanonicalA = new UniverseEntityRef(10, 0, 1);
		private static readonly UniverseEntityRef CanonicalB = new UniverseEntityRef(11, 0, 1);
		private static readonly EntityRef DomainA = new EntityRef(100, 0, 0);
		private static readonly EntityRef DomainB = new EntityRef(101, 0, 0);
		private static readonly LesNetworkEntityKey KeyA = new LesNetworkEntityKey(7, 1);
		private static readonly LesNetworkEntityKey KeyB = new LesNetworkEntityKey(7, 2);

		[Test]
		public void RegisterResolvesInAllThreeDirections()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 5);

			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(map.Count, Is.EqualTo(1));

			Assert.That(map.TryResolve(KeyA, out var identity), Is.True);
			Assert.That(identity.Canonical, Is.EqualTo(CanonicalA));
			Assert.That(identity.DomainRef, Is.EqualTo(DomainA));

			Assert.That(map.TryResolveCanonical(KeyA, out var canonical), Is.True);
			Assert.That(canonical, Is.EqualTo(CanonicalA));

			Assert.That(map.TryGetKey(CanonicalA, out var key), Is.True);
			Assert.That(key, Is.EqualTo(KeyA));

			Assert.That(map.TryResolveByDomainRef(DomainA, out var byDomain), Is.True);
			Assert.That(byDomain.Canonical, Is.EqualTo(CanonicalA));
		}

		[Test]
		public void DuplicateKeyIsRejected()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(map.TryRegister(CanonicalB, DomainB, KeyA), Is.False);
			Assert.That(map.Count, Is.EqualTo(1));
		}

		[Test]
		public void DuplicateCanonicalIsRejected()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(map.TryRegister(CanonicalA, DomainB, KeyB), Is.False);
			Assert.That(map.Count, Is.EqualTo(1));
		}

		[Test]
		public void DuplicateDomainRefIsRejected()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(map.TryRegister(CanonicalB, DomainA, KeyB), Is.False);
			Assert.That(map.Count, Is.EqualTo(1));
		}

		[Test]
		public void InvalidPartsAreRejected()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);

			Assert.That(map.TryRegister(UniverseEntityRef.None, DomainA, KeyA), Is.False);
			Assert.That(map.TryRegister(CanonicalA, EntityRef.None, KeyA), Is.False);
			Assert.That(map.TryRegister(CanonicalA, DomainA, LesNetworkEntityKey.None), Is.False);
			Assert.That(map.Count, Is.EqualTo(0));
		}

		[Test]
		public void StaleVersionFailsToResolve()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);

			Assert.That(map.TryResolve(KeyB, out _), Is.False);
			Assert.That(map.TryResolveCanonical(KeyB, out _), Is.False);
		}

		[Test]
		public void RemoveTombstonesAllDirections()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyA), Is.True);

			Assert.That(map.TryRemove(KeyA), Is.True);
			Assert.That(map.TryRemove(KeyA), Is.False);
			Assert.That(map.Count, Is.EqualTo(0));
			Assert.That(map.TryResolve(KeyA, out _), Is.False);
			Assert.That(map.TryGetKey(CanonicalA, out _), Is.False);
			Assert.That(map.TryResolveByDomainRef(DomainA, out _), Is.False);

			// The removed generation cannot contaminate a fresh registration.
			Assert.That(map.TryRegister(CanonicalA, DomainA, KeyB), Is.True);
		}

		[Test]
		public void EpochScopesMapsIndependently()
		{
			var first = new LesNetworkIdentityMap(sessionEpoch: 1);
			var second = new LesNetworkIdentityMap(sessionEpoch: 2);

			Assert.That(first.SessionEpoch, Is.EqualTo(1));
			Assert.That(second.SessionEpoch, Is.EqualTo(2));
			Assert.That(first.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(second.TryRegister(CanonicalA, DomainA, KeyA), Is.True);
			Assert.That(first.Count, Is.EqualTo(1));
			Assert.That(second.Count, Is.EqualTo(1));
		}

		[Test]
		public void NonPositiveEpochThrows()
		{
			Assert.Throws<ArgumentOutOfRangeException>(() => new LesNetworkIdentityMap(0));
			Assert.Throws<ArgumentOutOfRangeException>(() => new LesNetworkIdentityMap(-1));
		}

		[Test]
		public void ClearRemovesEverything()
		{
			var map = new LesNetworkIdentityMap(sessionEpoch: 1);
			map.TryRegister(CanonicalA, DomainA, KeyA);
			map.TryRegister(CanonicalB, DomainB, KeyB);

			map.Clear();

			Assert.That(map.Count, Is.EqualTo(0));
			Assert.That(map.TryResolve(KeyA, out _), Is.False);
			Assert.That(map.TryResolve(KeyB, out _), Is.False);
		}
	}
}
using System;

using NUnit.Framework;

using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	/// <summary>
	/// Universe contracts shape: the canonical reference semantics
	/// (validity, full-triple equality, generation safety, no wildcard), the
	/// domain membership record round-trip and equality, the membership state
	/// vocabulary, and the public contract surface.
	/// </summary>
	public class UniverseContractsTests
	{
		[Test]
		public void UniverseEntityRef_None_IsInvalid()
		{
			Assert.IsFalse(UniverseEntityRef.None.IsValid);
			Assert.AreEqual("UniverseEntity(None)", UniverseEntityRef.None.ToString());
		}

		[Test]
		public void UniverseEntityRef_ValidityRules()
		{
			Assert.IsTrue(new UniverseEntityRef(0, 0, 1).IsValid,
				"Slot id 0 is valid — ids are non-negative");
			Assert.IsFalse(new UniverseEntityRef(-1, 0, 1).IsValid,
				"A negative slot id is invalid");
			Assert.IsFalse(new UniverseEntityRef(5, 0, 0).IsValid,
				"Universe id 0 is invalid — universe ids are positive");
			Assert.IsFalse(new UniverseEntityRef(5, 0, -1).IsValid,
				"A negative universe id is invalid — there is no wildcard");
		}

		[Test]
		public void UniverseEntityRef_Equality_CoversTheFullTriple()
		{
			var reference = new UniverseEntityRef(5, 2, 1);

			Assert.AreEqual(reference, new UniverseEntityRef(5, 2, 1));
			Assert.IsTrue(reference == new UniverseEntityRef(5, 2, 1));
			Assert.IsTrue(reference.Equals((object)new UniverseEntityRef(5, 2, 1)));
			Assert.AreEqual(reference.GetHashCode(),
				new UniverseEntityRef(5, 2, 1).GetHashCode());

			Assert.IsTrue(reference != new UniverseEntityRef(5, 3, 1),
				"Generation must participate in equality — a recycled slot differs");
			Assert.IsTrue(reference != new UniverseEntityRef(6, 2, 1),
				"Slot id must participate in equality");
			Assert.IsTrue(reference != new UniverseEntityRef(5, 2, 2),
				"Universe id must participate in equality — another universe's " +
				"colliding reference is a different identity");
		}

		[Test]
		public void DomainMembershipState_Vocabulary()
		{
			Assert.AreEqual(0, (int)EDomainMembershipState.CREATING);
			Assert.AreEqual(1, (int)EDomainMembershipState.ACTIVE);
			Assert.AreEqual(2, (int)EDomainMembershipState.DETACHING);
			Assert.AreEqual(3, (int)EDomainMembershipState.DESTROYED);
		}

		[Test]
		public void DomainMembership_RoundTripAndEquality()
		{
			var entity = new UniverseEntityRef(3, 1, 7);
			var domainRef = new EntityRef(9, 4, 2);

			var membership = new DomainMembership(
				entity, 5, domainRef, EDomainMembershipState.ACTIVE, 11);

			Assert.AreEqual(entity, membership.Entity);
			Assert.AreEqual(5, membership.DomainId);
			Assert.AreEqual(domainRef, membership.DomainRef);
			Assert.AreEqual(EDomainMembershipState.ACTIVE, membership.State);
			Assert.AreEqual(11, membership.OperationToken);
			Assert.IsTrue(membership.ToString().Contains("Membership"));

			Assert.AreEqual(membership, new DomainMembership(
				entity, 5, domainRef, EDomainMembershipState.ACTIVE, 11));
			Assert.IsTrue(membership != new DomainMembership(
				entity, 5, domainRef, EDomainMembershipState.DETACHING, 11),
				"State must participate in equality");
			Assert.IsTrue(membership != new DomainMembership(
				entity, 5, domainRef, EDomainMembershipState.ACTIVE, 12),
				"The operation token must participate in equality");
		}

		[Test]
		public void UniverseContracts_PublicSurface()
		{
			Assert.IsTrue(typeof(UniverseEntityRef).IsValueType);
			Assert.IsTrue(typeof(DomainMembership).IsValueType);
			Assert.IsTrue(typeof(EDomainMembershipState).IsEnum);

			Assert.AreEqual("HereticalSolutions.Entities.Universe",
				typeof(UniverseEntityRef).Namespace);
			Assert.AreEqual("HereticalSolutions.Entities.Universe",
				typeof(DomainMembership).Namespace);

			var idField = typeof(UniverseEntityRef).GetField(nameof(UniverseEntityRef.Id));
			var generationField = typeof(UniverseEntityRef).GetField(nameof(UniverseEntityRef.Generation));
			var universeField = typeof(UniverseEntityRef).GetField(nameof(UniverseEntityRef.UniverseId));

			Assert.IsNotNull(idField);
			Assert.IsNotNull(generationField);
			Assert.IsNotNull(universeField);
			Assert.AreEqual(typeof(long), idField.FieldType);
			Assert.AreEqual(typeof(int), generationField.FieldType);
			Assert.AreEqual(typeof(int), universeField.FieldType);
			Assert.IsTrue(idField.IsInitOnly && generationField.IsInitOnly && universeField.IsInitOnly,
				"Canonical reference fields must be readonly");
		}
	}
}
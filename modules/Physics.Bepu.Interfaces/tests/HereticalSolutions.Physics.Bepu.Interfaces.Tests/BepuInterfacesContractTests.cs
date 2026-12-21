using System;
using System.Linq;
using System.Reflection;
using System.Runtime.Serialization;

using Heretical.Bepu;

using NUnit.Framework;

namespace HereticalSolutions.Physics.Bepu.Interfaces.Tests
{
    /// <summary>
    /// Pure-contract tests for the Bepu physics contracts package. The package
    /// carries no engine implementation, so the surface is pinned by reflection:
    /// the contact material contract shape and the zero-dependency package boundary.
    /// </summary>
    [TestFixture]
    public class BepuMaterialContractTests
    {
        [Test]
        public void Contract_IsASerializableStructValueType()
        {
            Type material = typeof(BepuMaterial);

            Assert.That(material.IsValueType, Is.True);
            Assert.That(material.IsEnum, Is.False);
            Assert.That(material.IsInterface, Is.False);
            Assert.That(material.IsClass, Is.False);
            Assert.That(
                material.IsDefined(typeof(SerializableAttribute), false),
                Is.True,
                "BepuMaterial must carry [Serializable].");
        }

        [Test]
        public void Contract_ExposesExactlyThreePublicFloatInstanceFields()
        {
            FieldInfo[] fields = typeof(BepuMaterial).GetFields(BindingFlags.Public | BindingFlags.Instance);

            Assert.That(fields.Length, Is.EqualTo(3), "BepuMaterial must expose exactly three public instance fields.");
            CollectionAssert.AreEquivalent(
                new[] { "Friction", "Bounciness", "GravityScale" },
                fields.Select(field => field.Name).ToArray());
            foreach (FieldInfo field in fields)
            {
                Assert.That(field.FieldType, Is.EqualTo(typeof(float)), $"{field.Name} must be a float.");
                Assert.That(field.IsStatic, Is.False);
                Assert.That(field.IsInitOnly, Is.False);
            }

            Assert.That(
                typeof(BepuMaterial).GetFields(BindingFlags.Public | BindingFlags.Static).Length,
                Is.EqualTo(0),
                "The contract must not carry static fields.");
        }

        [Test]
        public void Contract_IsAPureFieldDtoWithoutOtherMembers()
        {
            Type material = typeof(BepuMaterial);

            Assert.That(
                material.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length,
                Is.EqualTo(0),
                "BepuMaterial must not declare methods.");
            Assert.That(
                material.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length,
                Is.EqualTo(0),
                "BepuMaterial must not declare properties.");
            Assert.That(
                material.GetEvents(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length,
                Is.EqualTo(0),
                "BepuMaterial must not declare events.");
            Assert.That(
                material.GetConstructors(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Length,
                Is.EqualTo(0),
                "BepuMaterial must not declare constructors (implicit zero-initialization only).");
        }

        [Test]
        public void Contract_DefaultInstanceIsAllZero()
        {
            BepuMaterial material = default(BepuMaterial);

            Assert.That(material.Friction, Is.EqualTo(0f));
            Assert.That(material.Bounciness, Is.EqualTo(0f));
            Assert.That(material.GravityScale, Is.EqualTo(0f));
        }

        [Test]
        public void Contract_FieldsRoundTrip()
        {
            BepuMaterial material = new BepuMaterial { Friction = 0.25f, Bounciness = 0.5f, GravityScale = 2f };

            Assert.That(material.Friction, Is.EqualTo(0.25f));
            Assert.That(material.Bounciness, Is.EqualTo(0.5f));
            Assert.That(material.GravityScale, Is.EqualTo(2f));
        }

        [Test]
        public void Contract_CopiesAreIndependentValueSemantics()
        {
            BepuMaterial original = new BepuMaterial { Friction = 0.75f, Bounciness = 0.25f, GravityScale = 1.5f };
            BepuMaterial copy = original;
            copy.Friction = 0f;
            copy.Bounciness = 0f;
            copy.GravityScale = 0f;

            Assert.That(original.Friction, Is.EqualTo(0.75f));
            Assert.That(original.Bounciness, Is.EqualTo(0.25f));
            Assert.That(original.GravityScale, Is.EqualTo(1.5f));
        }
    }

    /// <summary>
    /// Pins the contracts package boundary itself: the package identity, the single
    /// exported contract in the preserved source namespace, and the absence of any
    /// first-party, third-party, or Unity assembly reference.
    /// </summary>
    [TestFixture]
    public class ContractsPackageSurfaceTests
    {
        [Test]
        public void Package_IdentityIsTheContractsAssembly()
        {
            Assembly assembly = typeof(BepuMaterial).Assembly;

            Assert.That(assembly.GetName().Name, Is.EqualTo("HereticalSolutions.Physics.Bepu.Interfaces"));
        }

        [Test]
        public void Package_ExposesExactlyBepuMaterialInThePreservedNamespace()
        {
            Type[] exported = typeof(BepuMaterial).Assembly.GetExportedTypes();

            Assert.That(exported.Length, Is.EqualTo(1), "The contracts package must expose exactly one public type.");
            Assert.That(exported[0], Is.EqualTo(typeof(BepuMaterial)));
            Assert.That(exported[0].Namespace, Is.EqualTo("Heretical.Bepu"));
        }

        [Test]
        public void Package_ReferencesNoFirstPartyThirdPartyOrUnityAssemblies()
        {
            AssemblyName[] referenced = typeof(BepuMaterial).Assembly.GetReferencedAssemblies();

            Assert.That(
                referenced.Any(name => name.Name.StartsWith("HereticalSolutions", StringComparison.Ordinal)),
                Is.False,
                "The contracts package must not reference any first-party assembly.");
            Assert.That(
                referenced.Any(name => name.Name.IndexOf("Bepu", StringComparison.OrdinalIgnoreCase) >= 0),
                Is.False,
                "No BepuPhysics or BepuUtilities assembly may be referenced.");
            Assert.That(
                referenced.Any(name => name.Name.IndexOf("Unity", StringComparison.OrdinalIgnoreCase) >= 0),
                Is.False,
                "No Unity assembly may be referenced.");
        }
    }
}
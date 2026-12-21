using Heretical.Bepu;
using NUnit.Framework;

namespace HereticalSolutions.Physics.Bepu.Tests
{
    [TestFixture]
    public class BepuMaterialTests
    {
        [Test]
        public void DefaultStruct_IsAllZero()
        {
            var material = default(BepuMaterial);

            Assert.That(material.Friction, Is.EqualTo(0f));
            Assert.That(material.Bounciness, Is.EqualTo(0f));
            Assert.That(material.GravityScale, Is.EqualTo(0f));
        }

        [Test]
        public void Fields_RoundTrip()
        {
            var material = new BepuMaterial { Friction = 0.25f, Bounciness = 0.5f, GravityScale = 2f };

            Assert.That(material.Friction, Is.EqualTo(0.25f));
            Assert.That(material.Bounciness, Is.EqualTo(0.5f));
            Assert.That(material.GravityScale, Is.EqualTo(2f));
        }
    }
}
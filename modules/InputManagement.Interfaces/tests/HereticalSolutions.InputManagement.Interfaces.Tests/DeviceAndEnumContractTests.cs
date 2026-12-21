using System;

using HereticalSolutions.InputManagement;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the device metadata factory and the enumeration
	/// surface: the device-class flag layout the backends and the class filter
	/// consume, the value-kind and phase orders, and the connection-state and
	/// interaction enumerations.
	/// </summary>
	[TestFixture]
	public sealed class DeviceAndEnumContractTests
	{
		[Test]
		public void CreateDefaultProducesUnknownMetadata()
		{
			DeviceMetadata metadata = DeviceMetadata.CreateDefault("Test Pad");

			Assert.That(metadata.Manufacturer, Is.EqualTo("Unknown"));
			Assert.That(metadata.ProductName, Is.EqualTo("Test Pad"));
			Assert.That(metadata.ConnectionType, Is.EqualTo("Unknown"));
			Assert.That(metadata.SerialId, Is.EqualTo(string.Empty));
			Assert.That(metadata.VendorId, Is.EqualTo((ushort)0));
			Assert.That(metadata.ProductId, Is.EqualTo((ushort)0));
			Assert.That(metadata.BatteryLevel, Is.EqualTo(-1f));
		}

		[Test]
		public void CreateDefaultCoalescesNullProductName()
		{
			DeviceMetadata metadata = DeviceMetadata.CreateDefault(null);

			Assert.That(metadata.ProductName, Is.EqualTo("Unknown"));
		}

		[Test]
		public void DeviceClassIsAFlagLayoutWithAnAllAggregate()
		{
			Assert.That((byte)EDeviceClass.None, Is.EqualTo((byte)0));
			Assert.That((byte)EDeviceClass.Keyboard, Is.EqualTo((byte)1));
			Assert.That((byte)EDeviceClass.Mouse, Is.EqualTo((byte)2));
			Assert.That((byte)EDeviceClass.Gamepad, Is.EqualTo((byte)4));
			Assert.That((byte)EDeviceClass.Touch, Is.EqualTo((byte)8));
			Assert.That((byte)EDeviceClass.Sensor, Is.EqualTo((byte)16));
			Assert.That(
				EDeviceClass.All,
				Is.EqualTo(
					EDeviceClass.Keyboard
					| EDeviceClass.Mouse
					| EDeviceClass.Gamepad
					| EDeviceClass.Touch
					| EDeviceClass.Sensor));
			Assert.That((byte)EDeviceClass.All, Is.EqualTo((byte)31));
		}

		[Test]
		public void ValueKindOrderIsStable()
		{
			Assert.That((int)EInputValueKind.None, Is.EqualTo(0));
			Assert.That((int)EInputValueKind.Button, Is.EqualTo(1));
			Assert.That((int)EInputValueKind.Float, Is.EqualTo(2));
			Assert.That((int)EInputValueKind.Vector2, Is.EqualTo(3));
			Assert.That((int)EInputValueKind.Vector3, Is.EqualTo(4));
		}

		[Test]
		public void PhaseAndConnectionStateOrdersAreStable()
		{
			Assert.That((int)EActionPhase.Started, Is.EqualTo(0));
			Assert.That((int)EActionPhase.Performed, Is.EqualTo(1));
			Assert.That((int)EActionPhase.Canceled, Is.EqualTo(2));

			Assert.That((int)EInputDeviceConnectionState.Disconnected, Is.EqualTo(0));
			Assert.That((int)EInputDeviceConnectionState.Connecting, Is.EqualTo(1));
			Assert.That((int)EInputDeviceConnectionState.Connected, Is.EqualTo(2));
			Assert.That((int)EInputDeviceConnectionState.Error, Is.EqualTo(3));
		}

		[Test]
		public void InteractionAndCompositeKindsAreStable()
		{
			Assert.That((int)EInputInteraction.Press, Is.EqualTo(0));
			Assert.That((int)EInputInteraction.Release, Is.EqualTo(1));
			Assert.That((int)EInputInteraction.Hold, Is.EqualTo(2));
			Assert.That((int)EInputInteraction.Tap, Is.EqualTo(3));
			Assert.That((int)EInputInteraction.DoubleTap, Is.EqualTo(4));
			Assert.That((int)EInputInteraction.Continuous, Is.EqualTo(5));
			Assert.That((int)EInputInteraction.Chord, Is.EqualTo(6));
			Assert.That((int)EInputInteraction.Sequence, Is.EqualTo(7));

			Assert.That((int)ECompositeKind.Axis2D, Is.EqualTo(0));
			Assert.That((int)ECompositeKind.ButtonAxis, Is.EqualTo(1));
			Assert.That((int)ECompositeKind.DualAxis, Is.EqualTo(2));
		}

		[Test]
		public void DeviceCapabilitiesDefaultsAreZeroAndFalse()
		{
			DeviceCapabilities capabilities = default;

			Assert.That(capabilities.KeyCount, Is.EqualTo(0));
			Assert.That(capabilities.ButtonCount, Is.EqualTo(0));
			Assert.That(capabilities.AxisCount, Is.EqualTo(0));
			Assert.That(capabilities.Axis2DCount, Is.EqualTo(0));
			Assert.That(capabilities.TouchPointCount, Is.EqualTo(0));
			Assert.That(capabilities.PaddleCount, Is.EqualTo(0));
			Assert.That(capabilities.HasGyroscope, Is.False);
			Assert.That(capabilities.HasAccelerometer, Is.False);
			Assert.That(capabilities.HasMagnetometer, Is.False);
			Assert.That(capabilities.HasHaptics, Is.False);
			Assert.That(capabilities.HasLED, Is.False);
			Assert.That(capabilities.HasAdaptiveTriggers, Is.False);
		}
	}
}
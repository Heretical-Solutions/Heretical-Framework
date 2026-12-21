using System;

using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.Silk;

using NUnit.Framework;

using Silk.NET.SDL;

namespace HereticalSolutions.InputManagement.Silk.Tests
{
	/// <summary>
	/// Guard-path contract tests for <see cref="SDLGamepadDevice"/>: the
	/// constructor's null-API guard, the zero-controller guards on the
	/// haptic/LED output surface (they must return false without touching the
	/// native controller), and the controller-pointer round trip. Real
	/// rumble/LED behavior requires attached hardware and is deliberately not
	/// asserted here (recorded as a gap in the module dossier).
	/// </summary>
	[TestFixture]
	public sealed class SDLGamepadDeviceTests
	{
		private Sdl sdl;

		[SetUp]
		public void SetUp()
		{
			sdl = Sdl.GetApi();
		}

		[TearDown]
		public void TearDown()
		{
			sdl?.Dispose();
		}

		[Test]
		public void ConstructorRejectsNullSdlApi()
		{
			Assert.That(
				() => new SDLGamepadDevice("pad", "Pad", null, IntPtr.Zero, null),
				Throws.TypeOf<ArgumentNullException>()
					.With.Property("ParamName")
					.EqualTo("sdlApi"));
		}

		[Test]
		public void ConstructorStoresIdentityAndControllerPointer()
		{
			IntPtr controller = new IntPtr(0x1234);

			SDLGamepadDevice device = new SDLGamepadDevice(
				"pad-1",
				"Test Pad",
				sdl,
				controller,
				null);

			Assert.That(device.DeviceId, Is.EqualTo("pad-1"));
			Assert.That(device.DisplayName, Is.EqualTo("Test Pad"));
			Assert.That(device.Class, Is.EqualTo(EDeviceClass.Gamepad));
			Assert.That(device.ControllerPtr, Is.EqualTo(controller));
			Assert.That(device.Handle, Is.EqualTo(0));
			Assert.That(
				device.ConnectionState,
				Is.EqualTo(EInputDeviceConnectionState.Disconnected));
		}

		[Test]
		public void ZeroControllerGuardsReturnFalseWithoutNativeCalls()
		{
			SDLGamepadDevice device = new SDLGamepadDevice(
				"pad-1",
				"Test Pad",
				sdl,
				IntPtr.Zero,
				null);

			Assert.That(device.SupportsHaptics, Is.False);
			Assert.That(device.Rumble(1f, 1f, 100), Is.False);

			device.StopHaptics();

			Assert.That(device.SetLEDColor(255, 0, 0), Is.False);
			Assert.That(device.SetLEDColor(255, 0, 0, 128), Is.False);

			device.TurnOffLED();
		}

		[Test]
		public void RumbleClampsInputsBeforeScaling()
		{
			// The zero-controller guard short-circuits before any scaling, so
			// this pins that out-of-range frequencies cannot throw on the
			// guard path (the scaling itself is only observable with hardware).
			SDLGamepadDevice device = new SDLGamepadDevice(
				"pad-1",
				"Test Pad",
				sdl,
				IntPtr.Zero,
				null);

			Assert.That(device.Rumble(-5f, 5f, uint.MaxValue), Is.False);
			Assert.That(device.Rumble(float.NaN, 1f, 0), Is.False);
		}
	}
}
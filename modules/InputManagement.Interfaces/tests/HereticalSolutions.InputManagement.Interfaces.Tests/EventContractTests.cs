using System.Numerics;

using HereticalSolutions.InputManagement;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Contract tests for the two event carriers: the raw
	/// <see cref="InputSourceEvent"/> the backends drain and the typed
	/// <see cref="ActionEvent"/> the manager dispatches. Both are readonly
	/// structs whose fields round-trip through their constructors.
	/// </summary>
	[TestFixture]
	public sealed class EventContractTests
	{
		[Test]
		public void InputSourceEventRoundTripsItsFields()
		{
			InputValue value = InputValue.FromVector2(new Vector2(0.25f, 0.75f));

			InputSourceEvent evt = new InputSourceEvent(
				deviceHandle: 7,
				sourceHandle: 3,
				value: value,
				time: 1.25,
				frameIndex: 42);

			Assert.That(evt.DeviceHandle, Is.EqualTo(7));
			Assert.That(evt.SourceHandle, Is.EqualTo(3));
			Assert.That(evt.Value, Is.EqualTo(value));
			Assert.That(evt.Time, Is.EqualTo(1.25));
			Assert.That(evt.FrameIndex, Is.EqualTo(42));
		}

		[Test]
		public void InputSourceEventDefaultCarriesNoDeviceAndNone()
		{
			InputSourceEvent evt = default;

			Assert.That(evt.DeviceHandle, Is.EqualTo(0));
			Assert.That(evt.SourceHandle, Is.EqualTo(0));
			Assert.That(evt.Value.Kind, Is.EqualTo(EInputValueKind.None));
			Assert.That(evt.Time, Is.EqualTo(0d));
			Assert.That(evt.FrameIndex, Is.EqualTo(0));
		}

		[Test]
		public void ActionEventRoundTripsItsFields()
		{
			InputValue value = InputValue.FromButton(true);

			ActionEvent evt = new ActionEvent(
				actionHandle: 5,
				phase: EActionPhase.Performed,
				value: value,
				deviceHandle: 2,
				time: 3.5);

			Assert.That(evt.ActionHandle, Is.EqualTo(5));
			Assert.That(evt.Phase, Is.EqualTo(EActionPhase.Performed));
			Assert.That(evt.Value, Is.EqualTo(value));
			Assert.That(evt.DeviceHandle, Is.EqualTo(2));
			Assert.That(evt.Time, Is.EqualTo(3.5));
		}
	}
}
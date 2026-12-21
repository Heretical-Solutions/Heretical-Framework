using System;
using System.Linq;
using System.Reflection;

using HereticalSolutions.InputManagement;
using HereticalSolutions.InputManagement.DTOs;

using NUnit.Framework;

namespace HereticalSolutions.InputManagement.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the interfaces package: the backend,
	/// device, context, action-map, rebinding, interaction, and output-device
	/// surfaces that the core and the backends bind to. These pin the contract
	/// shape (member presence and signatures) so a rename or a removed member
	/// in a future revision fails here before any consumer breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static MethodInfo RequireMethod(Type type, string name)
		{
			MethodInfo method = type.GetMethod(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				method,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return method;
		}

		private static PropertyInfo RequireProperty(Type type, string name)
		{
			PropertyInfo property = type.GetProperty(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				property,
				Is.Not.Null,
				$"I{type.Name} must expose '{name}'.");

			return property;
		}

		[Test]
		public void BackendContractExposesTheLifecycleSurface()
		{
			Type contract = typeof(IInputBackend);

			Assert.That(contract.IsInterface, Is.True);

			RequireProperty(contract, nameof(IInputBackend.IsInitialized));
			RequireProperty(contract, nameof(IInputBackend.DeviceClassFilter));
			RequireProperty(contract, nameof(IInputBackend.Devices));
			RequireProperty(contract, nameof(IInputBackend.SupportsThreadedPolling));

			RequireMethod(contract, nameof(IInputBackend.Initialize));
			RequireMethod(contract, nameof(IInputBackend.Shutdown));
			RequireMethod(contract, nameof(IInputBackend.PollEvents));

			MethodInfo drain = RequireMethod(contract, nameof(IInputBackend.DrainEvents));

			Assert.That(
				drain.GetParameters()[0].ParameterType,
				Is.EqualTo(typeof(Span<InputSourceEvent>)));

			Assert.That(
				contract.GetEvent(nameof(IInputBackend.DeviceConnected)),
				Is.Not.Null);

			Assert.That(
				contract.GetEvent(nameof(IInputBackend.DeviceDisconnected)),
				Is.Not.Null);
		}

		[Test]
		public void DeferredDeviceChangesContractExposesTheApplyHook()
		{
			Type contract = typeof(IDeferredDeviceChanges);

			Assert.That(contract.IsInterface, Is.True);
			RequireMethod(contract, nameof(IDeferredDeviceChanges.ApplyPendingDeviceChanges));
		}

		[Test]
		public void DeviceContractExposesTheSourceSurface()
		{
			Type contract = typeof(IInputDevice);

			Assert.That(contract.IsInterface, Is.True);

			RequireProperty(contract, nameof(IInputDevice.Handle));
			RequireProperty(contract, nameof(IInputDevice.DeviceId));
			RequireProperty(contract, nameof(IInputDevice.DisplayName));
			RequireProperty(contract, nameof(IInputDevice.Class));
			RequireProperty(contract, nameof(IInputDevice.ConnectionState));
			RequireProperty(contract, nameof(IInputDevice.Capabilities));
			RequireProperty(contract, nameof(IInputDevice.Metadata));
			RequireProperty(contract, nameof(IInputDevice.IsConnected));
			RequireProperty(contract, nameof(IInputDevice.SourceCount));

			RequireMethod(contract, nameof(IInputDevice.ReadSource));
			RequireMethod(contract, nameof(IInputDevice.GetSourceHandle));
			RequireMethod(contract, nameof(IInputDevice.GetSourceId));
			RequireMethod(contract, nameof(IInputDevice.GetSourceKind));
			RequireMethod(contract, nameof(IInputDevice.GetSourceIds));
		}

		[Test]
		public void OutputDeviceContractsExposeHapticsLedAndAdaptiveTriggers()
		{
			Type haptics = typeof(IHapticDevice);

			RequireMethod(haptics, nameof(IHapticDevice.Rumble));
			RequireMethod(haptics, nameof(IHapticDevice.StopHaptics));

			Type led = typeof(ILEDDevice);

			Assert.That(
				led.GetMethods()
					.Count(method => method.Name == nameof(ILEDDevice.SetLEDColor)),
				Is.EqualTo(2));

			RequireMethod(led, nameof(ILEDDevice.TurnOffLED));

			Type adaptive = typeof(IAdaptiveTriggerDevice);

			RequireMethod(adaptive, nameof(IAdaptiveTriggerDevice.SetTriggerEffect));
			RequireMethod(adaptive, nameof(IAdaptiveTriggerDevice.ResetTriggers));
		}

		[Test]
		public void ContextStackContractExposesTheGatingSurface()
		{
			Type contract = typeof(IInputContextStack);

			Assert.That(contract.IsInterface, Is.True);

			RequireMethod(contract, "Push");
			RequireMethod(contract, nameof(IInputContextStack.Remove));
			RequireMethod(contract, nameof(IInputContextStack.Contains));
			RequireMethod(contract, nameof(IInputContextStack.Clear));
			RequireMethod(contract, nameof(IInputContextStack.IsActionEnabled));

			Assert.That(
				contract.GetEvent(nameof(IInputContextStack.ContextActivated)),
				Is.Not.Null);

			Assert.That(
				contract.GetEvent(nameof(IInputContextStack.ContextDeactivated)),
				Is.Not.Null);
		}

		[Test]
		public void ActionMapContractExposesTheReadSurface()
		{
			Type contract = typeof(IInputActionMap);

			Assert.That(contract.IsInterface, Is.True);

			RequireProperty(contract, nameof(IInputActionMap.Devices));
			RequireMethod(contract, nameof(IInputActionMap.GetActionHandle));
			RequireMethod(contract, nameof(IInputActionMap.GetActionId));
			RequireMethod(contract, nameof(IInputActionMap.TryGetState));
			RequireMethod(contract, nameof(IInputActionMap.IsActionActive));
			RequireMethod(contract, nameof(IInputActionMap.GetActionValue));

			Assert.That(
				contract.GetMethods()
					.Count(method => method.Name == nameof(IInputActionMap.Subscribe)),
				Is.EqualTo(2));

			RequireMethod(contract, nameof(IInputActionMap.StartRebinding));
		}

		[Test]
		public void RebindingContractExposesTheOperationSurface()
		{
			Type contract = typeof(IRebindingOperation);

			Assert.That(contract.IsInterface, Is.True);

			RequireProperty(contract, nameof(IRebindingOperation.IsActive));
			RequireProperty(contract, nameof(IRebindingOperation.HasResult));

			Assert.That(
				contract.GetEvent(nameof(IRebindingOperation.Completed)),
				Is.Not.Null);

			Assert.That(
				contract.GetEvent(nameof(IRebindingOperation.Canceled)),
				Is.Not.Null);

			RequireMethod(contract, nameof(IRebindingOperation.Cancel));
		}

		[Test]
		public void InteractionContractExposesKindAndEvaluate()
		{
			Type contract = typeof(IInputInteraction);

			Assert.That(contract.IsInterface, Is.True);

			RequireProperty(contract, nameof(IInputInteraction.Kind));

			MethodInfo evaluate = RequireMethod(contract, nameof(IInputInteraction.Evaluate));

			Assert.That(evaluate.ReturnType, Is.EqualTo(typeof(InteractionResult)));

			ParameterInfo[] parameters = evaluate.GetParameters();

			Assert.That(parameters.Length, Is.EqualTo(4));
			Assert.That(parameters[0].ParameterType.IsByRef, Is.True);
			Assert.That(
				parameters[0].ParameterType.GetElementType(),
				Is.EqualTo(typeof(InteractionState)));
			Assert.That(parameters[1].ParameterType.IsByRef, Is.True);
			Assert.That(
				parameters[1].ParameterType.GetElementType(),
				Is.EqualTo(typeof(InputValue)));
			Assert.That(parameters[2].ParameterType, Is.EqualTo(typeof(double)));
			Assert.That(parameters[3].ParameterType.IsByRef, Is.True);
			Assert.That(
				parameters[3].ParameterType.GetElementType(),
				Is.EqualTo(typeof(InteractionParams)));
		}

		[Test]
		public void InterfacesPackageCarriesNoContractImplementations()
		{
			// The interfaces package must stay contract-only: no concrete type
			// in the package may implement one of its contracts (the DTOs and
			// the value structs are data; the stack, evaluator, and backends
			// live in the core/backend packages).
			Assembly package = typeof(IInputBackend).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.GreaterThan(0));

			foreach (Type contract in exported.Where(type => type.IsInterface))
			{
				foreach (Type type in exported)
				{
					if (type.IsInterface || type.IsValueType)
					{
						continue;
					}

					Assert.That(
						contract.IsAssignableFrom(type),
						Is.False,
						$"'{type.Name}' implements the '{contract.Name}' contract inside the contracts package.");
				}
			}
		}
	}
}
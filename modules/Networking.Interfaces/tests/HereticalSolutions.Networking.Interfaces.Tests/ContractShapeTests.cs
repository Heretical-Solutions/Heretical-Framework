using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Networking;

using NUnit.Framework;

namespace HereticalSolutions.Networking.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the netcode interfaces package: the
	/// engine, runtime-context, transport, handler-registry, packet,
	/// packet-codec, subsystem-state, and protocol-graph surfaces that the
	/// core engine and the transport adapters bind to. These pin the
	/// contract shape (member presence and signatures) so a rename or a
	/// removed member in a future revision fails here before any consumer
	/// breaks.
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
				$"{type.Name} must expose '{name}'.");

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
				$"{type.Name} must expose '{name}'.");

			return property;
		}

		private static EventInfo RequireEvent(Type type, string name)
		{
			EventInfo eventInfo = type.GetEvent(
				name,
				BindingFlags.Public | BindingFlags.Instance);

			Assert.That(
				eventInfo,
				Is.Not.Null,
				$"{type.Name} must expose event '{name}'.");

			return eventInfo;
		}

		[Test]
		public void NetworkEngineContractExposesTheEngineLifecycleSurface()
		{
			Type contract = typeof(INetworkEngine);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(INetworkEngine.IsRunning)).PropertyType,
				Is.EqualTo(typeof(bool)));

			Assert.That(
				RequireProperty(contract, nameof(INetworkEngine.GlobalState)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(INetworkEngine.SubSystems)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyList<ISubSystemGetContext>)));

			MethodInfo start = RequireMethod(contract, nameof(INetworkEngine.Start));

			Assert.That(start.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(start.GetParameters(), Has.Length.EqualTo(3));
			Assert.That(start.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ITransportAdapter)));
			Assert.That(start.GetParameters()[1].ParameterType, Is.EqualTo(typeof(IProtocolGraphConfig)));
			Assert.That(start.GetParameters()[2].ParameterType, Is.EqualTo(typeof(IHandlerRegistry)));

			Assert.That(RequireMethod(contract, nameof(INetworkEngine.Stop)).ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(RequireMethod(contract, nameof(INetworkEngine.Poll)).ReturnType, Is.EqualTo(typeof(void)));
		}

		[Test]
		public void NetworkEngineContractExposesTheStateChangeEvents()
		{
			Type contract = typeof(INetworkEngine);

			Assert.That(
				RequireEvent(contract, nameof(INetworkEngine.OnGlobalStateChanged)).EventHandlerType,
				Is.EqualTo(typeof(Action<string, string>)));

			Assert.That(
				RequireEvent(contract, nameof(INetworkEngine.OnSubSystemStateChanged)).EventHandlerType,
				Is.EqualTo(typeof(Action<string, string, string>)));

			Assert.That(
				RequireEvent(contract, nameof(INetworkEngine.OnConnectionEstablished)).EventHandlerType,
				Is.EqualTo(typeof(Action<int>)));

			Assert.That(
				RequireEvent(contract, nameof(INetworkEngine.OnConnectionLost)).EventHandlerType,
				Is.EqualTo(typeof(Action<int, string>)));
		}

		[Test]
		public void NetworkEngineContextContractExposesTheRuntimeSurface()
		{
			Type contract = typeof(INetworkEngineContext);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(INetworkEngineContext.GlobalState)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(INetworkEngineContext.HandlerRegistry)).PropertyType,
				Is.EqualTo(typeof(IHandlerRegistry)));

			MethodInfo transition = RequireMethod(
				contract,
				nameof(INetworkEngineContext.TransitionGlobalState));

			Assert.That(transition.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(transition.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));

			MethodInfo getSubSystem = RequireMethod(
				contract,
				nameof(INetworkEngineContext.GetSubSystem));

			Assert.That(getSubSystem.ReturnType, Is.EqualTo(typeof(ISubSystemGetContext)));
			Assert.That(getSubSystem.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));

			MethodInfo send = RequireMethod(contract, nameof(INetworkEngineContext.Send));

			Assert.That(send.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(send.GetParameters(), Has.Length.EqualTo(3));
			Assert.That(send.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));
			Assert.That(send.GetParameters()[1].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(send.GetParameters()[2].ParameterType, Is.EqualTo(typeof(EDeliveryIntent)));

			MethodInfo broadcast = RequireMethod(contract, nameof(INetworkEngineContext.Broadcast));

			Assert.That(broadcast.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(broadcast.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(broadcast.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(broadcast.GetParameters()[1].ParameterType, Is.EqualTo(typeof(EDeliveryIntent)));
		}

		[Test]
		public void TransportAdapterContractExposesTheTransportSurface()
		{
			Type contract = typeof(ITransportAdapter);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(ITransportAdapter.IsRunning)).PropertyType,
				Is.EqualTo(typeof(bool)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportAdapter.Connections)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyList<ITransportConnection>)));

			MethodInfo startHost = RequireMethod(contract, nameof(ITransportAdapter.StartHost));

			Assert.That(startHost.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(startHost.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(startHost.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));
			Assert.That(startHost.GetParameters()[1].ParameterType, Is.EqualTo(typeof(int)));

			MethodInfo startClient = RequireMethod(contract, nameof(ITransportAdapter.StartClient));

			Assert.That(startClient.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(startClient.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(startClient.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(startClient.GetParameters()[1].ParameterType, Is.EqualTo(typeof(int)));

			Assert.That(RequireMethod(contract, nameof(ITransportAdapter.Stop)).ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(RequireMethod(contract, nameof(ITransportAdapter.Poll)).ReturnType, Is.EqualTo(typeof(void)));

			MethodInfo dequeue = RequireMethod(contract, nameof(ITransportAdapter.TryDequeueEvent));

			Assert.That(dequeue.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(dequeue.GetParameters(), Has.Length.EqualTo(1));
			Assert.That(dequeue.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ITransportEvent).MakeByRefType()));
			Assert.That(dequeue.GetParameters()[0].IsOut, Is.True);

			MethodInfo send = RequireMethod(contract, nameof(ITransportAdapter.Send));

			Assert.That(send.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(send.GetParameters(), Has.Length.EqualTo(3));
			Assert.That(send.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));
			Assert.That(send.GetParameters()[1].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(send.GetParameters()[2].ParameterType, Is.EqualTo(typeof(EDeliveryIntent)));

			MethodInfo broadcast = RequireMethod(contract, nameof(ITransportAdapter.Broadcast));

			Assert.That(broadcast.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(broadcast.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(broadcast.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(broadcast.GetParameters()[1].ParameterType, Is.EqualTo(typeof(EDeliveryIntent)));
		}

		[Test]
		public void TransportConnectionContractPinsTheConnectionIdentity()
		{
			Type contract = typeof(ITransportConnection);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(ITransportConnection.ConnectionId)).PropertyType,
				Is.EqualTo(typeof(int)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportConnection.RemoteEndPoint)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportConnection.Latency)).PropertyType,
				Is.EqualTo(typeof(int)));
		}

		[Test]
		public void TransportEventContractPinsTheEventSurface()
		{
			Type contract = typeof(ITransportEvent);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(ITransportEvent.Kind)).PropertyType,
				Is.EqualTo(typeof(ETransportEventKind)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportEvent.ConnectionId)).PropertyType,
				Is.EqualTo(typeof(int)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportEvent.Payload)).PropertyType,
				Is.EqualTo(typeof(ReadOnlyMemory<byte>)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportEvent.DisconnectReason)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(ITransportEvent.Latency)).PropertyType,
				Is.EqualTo(typeof(int)));
		}

		[Test]
		public void HandlerRegistryContractPinsTheLookupSurface()
		{
			Type contract = typeof(IHandlerRegistry);

			Assert.That(contract.IsInterface, Is.True);

			MethodInfo getHandler = RequireMethod(contract, nameof(IHandlerRegistry.GetHandler));

			Assert.That(getHandler.ReturnType, Is.EqualTo(typeof(IPacketHandler)));
			Assert.That(getHandler.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));

			MethodInfo tryGetHandler = RequireMethod(contract, nameof(IHandlerRegistry.TryGetHandler));

			Assert.That(tryGetHandler.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(tryGetHandler.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(tryGetHandler.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
			Assert.That(tryGetHandler.GetParameters()[1].ParameterType, Is.EqualTo(typeof(IPacketHandler).MakeByRefType()));
			Assert.That(tryGetHandler.GetParameters()[1].IsOut, Is.True);

			MethodInfo isRegistered = RequireMethod(contract, nameof(IHandlerRegistry.IsRegistered));

			Assert.That(isRegistered.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(isRegistered.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
		}

		[Test]
		public void PacketHandlerContractPinsTheHandleSignature()
		{
			Type contract = typeof(IPacketHandler);

			Assert.That(contract.IsInterface, Is.True);

			MethodInfo handle = RequireMethod(contract, nameof(IPacketHandler.Handle));

			Assert.That(handle.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(handle.GetParameters(), Has.Length.EqualTo(3));
			Assert.That(handle.GetParameters()[0].ParameterType, Is.EqualTo(typeof(int)));
			Assert.That(handle.GetParameters()[1].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(handle.GetParameters()[2].ParameterType, Is.EqualTo(typeof(INetworkEngineContext)));
		}

		[Test]
		public void PacketHeaderParserContractPinsTheCodecSurface()
		{
			Type contract = typeof(IPacketHeaderParser);

			Assert.That(contract.IsInterface, Is.True);

			MethodInfo tryParse = RequireMethod(
				contract,
				nameof(IPacketHeaderParser.TryParsePacketId));

			Assert.That(tryParse.ReturnType, Is.EqualTo(typeof(bool)));
			Assert.That(tryParse.GetParameters(), Has.Length.EqualTo(3));
			Assert.That(tryParse.GetParameters()[0].ParameterType, Is.EqualTo(typeof(ReadOnlySpan<byte>)));
			Assert.That(tryParse.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string).MakeByRefType()));
			Assert.That(tryParse.GetParameters()[1].IsOut, Is.True);
			Assert.That(tryParse.GetParameters()[2].ParameterType, Is.EqualTo(typeof(int).MakeByRefType()));
			Assert.That(tryParse.GetParameters()[2].IsOut, Is.True);

			MethodInfo writeHeader = RequireMethod(contract, nameof(IPacketHeaderParser.WriteHeader));

			Assert.That(writeHeader.ReturnType, Is.EqualTo(typeof(int)));
			Assert.That(writeHeader.GetParameters(), Has.Length.EqualTo(2));
			Assert.That(writeHeader.GetParameters()[0].ParameterType, Is.EqualTo(typeof(Span<byte>)));
			Assert.That(writeHeader.GetParameters()[1].ParameterType, Is.EqualTo(typeof(string)));
		}

		[Test]
		public void SubSystemGetContextContractPinsTheSubsystemStateSurface()
		{
			Type contract = typeof(ISubSystemGetContext);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(ISubSystemGetContext.CurrentState)).PropertyType,
				Is.EqualTo(typeof(string)));

			MethodInfo transition = RequireMethod(contract, nameof(ISubSystemGetContext.TransitionTo));

			Assert.That(transition.ReturnType, Is.EqualTo(typeof(void)));
			Assert.That(transition.GetParameters()[0].ParameterType, Is.EqualTo(typeof(string)));
		}

		[Test]
		public void ProtocolGraphConfigContractPinsTheConfigurationGraph()
		{
			Type contract = typeof(IProtocolGraphConfig);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(IProtocolGraphConfig.ProtocolName)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(IProtocolGraphConfig.GlobalGuardState)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(IProtocolGraphConfig.SubSystems)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyDictionary<string, ISubSystemProtocolConfig>)));
		}

		[Test]
		public void ProtocolGraphConfigContractPinsTheSubsystemAndStateConfigs()
		{
			Type subSystemContract = typeof(ISubSystemProtocolConfig);

			Assert.That(subSystemContract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(subSystemContract, nameof(ISubSystemProtocolConfig.InitialState)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(subSystemContract, nameof(ISubSystemProtocolConfig.States)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyDictionary<string, IStateProtocolConfig>)));

			Type stateContract = typeof(IStateProtocolConfig);

			Assert.That(stateContract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(stateContract, nameof(IStateProtocolConfig.AllowedPackets)).PropertyType,
				Is.EqualTo(typeof(IReadOnlyDictionary<string, IPacketRoutingRule>)));
		}

		[Test]
		public void PacketRoutingRuleContractPinsTheRoutingRuleSurface()
		{
			Type contract = typeof(IPacketRoutingRule);

			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				RequireProperty(contract, nameof(IPacketRoutingRule.Handler)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(IPacketRoutingRule.NextState)).PropertyType,
				Is.EqualTo(typeof(string)));

			Assert.That(
				RequireProperty(contract, nameof(IPacketRoutingRule.DeliveryIntent)).PropertyType,
				Is.EqualTo(typeof(string)));
		}

		[Test]
		public void ContractsPackageExposesOnlyTheDeclaredContractSurface()
		{
			Assembly package = typeof(INetworkEngine).Assembly;

			Type[] exported = package.GetExportedTypes();

			Assert.That(exported.Length, Is.EqualTo(15));

			foreach (Type type in exported)
			{
				Assert.That(
					type.IsInterface || type.IsEnum,
					Is.True,
					$"'{type.FullName}' is neither an interface nor an enum.");

				Assert.That(
					type.Namespace,
					Is.EqualTo("HereticalSolutions.Networking"),
					$"'{type.FullName}' left the contracts namespace.");
			}
		}

		[Test]
		public void ContractsPackageCarriesNoImplementations()
		{
			Assembly package = typeof(INetworkEngine).Assembly;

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
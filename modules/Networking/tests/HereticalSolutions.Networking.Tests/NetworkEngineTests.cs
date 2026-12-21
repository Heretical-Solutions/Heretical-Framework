using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using HereticalSolutions.Networking;
using HereticalSolutions.Networking.Builders;
using HereticalSolutions.Networking.Core;
using HereticalSolutions.Networking.Factories;
using HereticalSolutions.Networking.Protocol;

using Newtonsoft.Json;

using NUnit.Framework;

namespace HereticalSolutions.Networking.Tests
{
	[TestFixture]
	public class NetcodeIntegrationTestsRehostedSuite
	{
		[Test]
		public void BasicPacketHandler_Passes()
		{
			var result = NetcodeIntegrationTests.Test_BasicPacketHandler();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void GlobalGuardBlocksPackets_Passes()
		{
			var result = NetcodeIntegrationTests.Test_GlobalGuardBlocksPackets();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void StateTransitionAfterPacket_Passes()
		{
			var result = NetcodeIntegrationTests.Test_StateTransitionAfterPacket();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void PacketWithNoNextStateDoesNotTransition_Passes()
		{
			var result = NetcodeIntegrationTests.Test_PacketWithNoNextStateDoesNotTransition();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void CannotHandlePacketSkipsSubSystem_Passes()
		{
			var result = NetcodeIntegrationTests.Test_CannotHandlePacketSkipsSubSystem();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void ProtocolGraphValidator_Passes()
		{
			var result = NetcodeIntegrationTests.Test_ProtocolGraphValidator();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void InterFlowCommunication_Passes()
		{
			var result = NetcodeIntegrationTests.Test_InterFlowCommunication();

			Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
		}

		[Test]
		public void RunAll_ReturnsSevenPassedResults()
		{
			var results = NetcodeIntegrationTests.RunAll();

			Assert.That(results, Has.Count.EqualTo(7));

			foreach (var result in results)
			{
				Assert.That(result.Passed, Is.True, string.Join("; ", result.Errors));
			}
		}
	}

	[TestFixture]
	public class NetworkEngineTests
	{
		private static ProtocolGraphConfig BuildSingleSubsystemConfig(
			string globalGuardState,
			Dictionary<string, StateConfig> states)
		{
			return new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = globalGuardState,
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["MainTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = states,
					}
				}
			};
		}

		private static byte[] BuildPacket(
			TestHeaderParser parser,
			string packetId,
			string payload = null)
		{
			var payloadBytes = payload != null
				? Encoding.ASCII.GetBytes(payload)
				: Array.Empty<byte>();

			var fullPacket = new byte[2 + Encoding.UTF8.GetByteCount(packetId) + payloadBytes.Length];

			parser.WriteHeader(fullPacket, packetId);

			payloadBytes.CopyTo(fullPacket, 2 + Encoding.UTF8.GetByteCount(packetId));

			return fullPacket;
		}

		private static INetworkEngine BuildEngine(
			ProtocolGraphConfig config,
			HandlerRegistry registry,
			TestHeaderParser parser)
		{
			var builder = new NetworkEngineBuilder(parser);

			builder.RegisterState("IDLE", new IdleState());

			return builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(registry)
				.Build();
		}

		[Test]
		public void HeaderParser_WriteThenParse_RoundTrips()
		{
			var parser = new TestHeaderParser();

			var buffer = new byte[32];

			var headerSize = parser.WriteHeader(buffer, "Ping");

			Assert.That(headerSize, Is.EqualTo(6));

			Assert.That(
				parser.TryParsePacketId(buffer, out var packetId, out var parsedHeaderSize),
				Is.True);

			Assert.That(packetId, Is.EqualTo("Ping"));
			Assert.That(parsedHeaderSize, Is.EqualTo(6));
		}

		[Test]
		public void HeaderParser_TooShortBuffer_Fails()
		{
			var parser = new TestHeaderParser();

			Assert.That(
				parser.TryParsePacketId(new byte[1], out _, out _),
				Is.False);

			var lying = new byte[4];

			System.Buffers.Binary.BinaryPrimitives.WriteUInt16LittleEndian(lying, 10);

			Assert.That(
				parser.TryParsePacketId(lying, out _, out _),
				Is.False);
		}

		[Test]
		public void HandlerRegistry_RegisterAndLookup_Work()
		{
			var registry = new HandlerRegistry();

			var handler = new EchoHandler(new TestHandlerData());

			registry.Register("Echo", handler);

			Assert.That(registry.IsRegistered("Echo"), Is.True);
			Assert.That(registry.IsRegistered("Missing"), Is.False);

			Assert.That(
				registry.TryGetHandler("Echo", out var found),
				Is.True);

			Assert.That(found, Is.SameAs(handler));
			Assert.That(registry.GetHandler("Echo"), Is.SameAs(handler));

			Assert.That(
				registry.TryGetHandler("Missing", out _),
				Is.False);
		}

		[Test]
		public void HandlerRegistry_GetHandlerUnknown_Throws()
		{
			var registry = new HandlerRegistry();

			Assert.Throws<KeyNotFoundException>(
				() => registry.GetHandler("Missing"));
		}

		[Test]
		public void HandlerRegistry_RegisterPairs_OverwritesAndBulkRegisters()
		{
			var registry = new HandlerRegistry();

			var first = new EchoHandler(new TestHandlerData());
			var second = new EchoHandler(new TestHandlerData());

			registry.Register("Echo", first);
			registry.Register("Echo", second);

			Assert.That(registry.GetHandler("Echo"), Is.SameAs(second));

			registry.Register(new List<KeyValuePair<string, IPacketHandler>>
			{
				new KeyValuePair<string, IPacketHandler>("A", first),
				new KeyValuePair<string, IPacketHandler>("B", second),
			});

			Assert.That(registry.IsRegistered("A"), Is.True);
			Assert.That(registry.IsRegistered("B"), Is.True);
		}

		[Test]
		public void Factory_BuildWithoutStateRegistration_ThrowsLandedSourceBehavior()
		{
			// NetworkEngineFactory.Build has no state-registration path: the
			// builder's ValidateConfiguration rejects every config because
			// stateTypeMap is empty. Pinned as landed source behavior (source
			// defect recorded in the dossier); a fix would be an owner-approved
			// API change, not a migration change.
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			registry.Register("EchoHandler", new EchoHandler(new TestHandlerData()));

			Assert.Throws<InvalidOperationException>(
				() => NetworkEngineFactory.Build(config, registry, parser));
		}

		[Test]
		public void EngineLifecycle_InitialStateStartTwiceStop()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			registry.Register("EchoHandler", new EchoHandler(new TestHandlerData()));

			var engine = BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();

			Assert.That(engine.IsRunning, Is.False);
			Assert.That(engine.GlobalState, Is.EqualTo("AUTHENTICATED"));
			Assert.That(engine.SubSystems, Has.Count.EqualTo(1));
			Assert.That(engine.SubSystems[0].CurrentState, Is.EqualTo("IDLE"));

			engine.Start(transport, config, registry);

			Assert.That(engine.IsRunning, Is.True);

			engine.Start(transport, config, registry);

			Assert.That(engine.IsRunning, Is.True);

			engine.Stop();

			Assert.That(engine.IsRunning, Is.False);
		}

		[Test]
		public void Poll_AfterStop_IsNoOp()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			var data = new TestHandlerData();
			registry.Register("EchoHandler", new EchoHandler(data));

			var engine = BuildEngine(config, registry, parser);

			engine.Poll();

			Assert.That(data.HandlerCalled, Is.False);
		}

		[Test]
		public void ConnectionEvents_FireFromTransportEvents()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			registry.Register("EchoHandler", new EchoHandler(new TestHandlerData()));

			var engine = BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();

			int establishedId = -1;
			int lostId = -1;
			string lostReason = null;

			engine.OnConnectionEstablished += id => establishedId = id;
			engine.OnConnectionLost += (id, reason) =>
			{
				lostId = id;
				lostReason = reason;
			};

			engine.Start(transport, config, registry);

			transport.InjectEvent(ETransportEventKind.Connected, 1, null, null, 0);
			engine.Poll();

			Assert.That(establishedId, Is.EqualTo(1));

			transport.InjectEvent(ETransportEventKind.Disconnected, 1, null, "test-reason", 0);
			engine.Poll();

			Assert.That(lostId, Is.EqualTo(1));
			Assert.That(lostReason, Is.EqualTo("test-reason"));

			engine.Stop();
		}

		[Test]
		public void SubSystemStateChanged_FiresAfterTransitionPacket()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Login"] = new PacketRoutingRule
							{
								Handler = "LoginHandler",
								NextState = "PLAYING",
							}
						}
					},
					["PLAYING"] = new StateConfig()
				});

			registry.Register("LoginHandler", new EchoHandler(new TestHandlerData()));

			var builder = new NetworkEngineBuilder(parser);

			builder.RegisterState("IDLE", new IdleState());
			builder.RegisterState("PLAYING", new PlayingState());

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(registry)
				.Build();

			var transport = new LoopbackTransportAdapter();

			var transitions = new List<string>();

			engine.OnSubSystemStateChanged += (name, previous, next) =>
				transitions.Add($"{name}:{previous}->{next}");

			engine.Start(transport, config, registry);

			transport.InjectEvent(
				ETransportEventKind.Packet,
				1,
				BuildPacket(parser, "Login"),
				null,
				0);

			engine.Poll();

			Assert.That(transitions, Contains.Item("MainTrack:IDLE->PLAYING"));
			Assert.That(engine.SubSystems[0].CurrentState, Is.EqualTo("PLAYING"));

			engine.Stop();
		}

		[Test]
		public void GlobalStateChanged_FiresFromHandlerContext()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Auth"] = new PacketRoutingRule { Handler = "AuthHandler" },
						}
					}
				});

			registry.Register("AuthHandler", new AuthTransitionHandler());

			var engine = BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();

			var stateChanges = new List<string>();

			engine.OnGlobalStateChanged += (previous, next) =>
				stateChanges.Add($"{previous}->{next}");

			engine.Start(transport, config, registry);

			transport.InjectEvent(
				ETransportEventKind.Packet,
				1,
				BuildPacket(parser, "Auth"),
				null,
				0);

			engine.Poll();

			Assert.That(stateChanges, Contains.Item("AUTHENTICATED->SESSION_OPEN"));
			Assert.That(engine.GlobalState, Is.EqualTo("SESSION_OPEN"));

			engine.Stop();
		}

		[Test]
		public void ThrowingHandler_IsContainedByRouter()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Boom"] = new PacketRoutingRule { Handler = "BoomHandler" },
						}
					}
				});

			var boomHandler = new ThrowingHandler();
			registry.Register("BoomHandler", boomHandler);

			var engine = BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();

			engine.Start(transport, config, registry);

			transport.InjectEvent(
				ETransportEventKind.Packet,
				1,
				BuildPacket(parser, "Boom"),
				null,
				0);

			Assert.DoesNotThrow(() => engine.Poll());

			Assert.That(boomHandler.Called, Is.True);
			Assert.That(engine.IsRunning, Is.True);

			engine.Stop();
		}

		[Test]
		public void HandlerSend_DeliversPayloadToPartnerTransport()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Send"] = new PacketRoutingRule { Handler = "SendHandler" },
						}
					}
				});

			registry.Register("SendHandler", new SendHandler());

			var engine = BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();
			var partner = new LoopbackTransportAdapter();

			transport.Partner = partner;

			engine.Start(transport, config, registry);

			transport.InjectEvent(
				ETransportEventKind.Packet,
				1,
				BuildPacket(parser, "Send"),
				null,
				0);

			engine.Poll();

			Assert.That(
				partner.TryDequeueEvent(out var received),
				Is.True);

			Assert.That(received.Kind, Is.EqualTo(ETransportEventKind.Packet));
			Assert.That(Encoding.ASCII.GetString(received.Payload.ToArray()), Is.EqualTo("HELLO"));

			engine.Stop();
		}

		[Test]
		public void ConfigLoader_RoundTripsSerializedConfig()
		{
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule
							{
								Handler = "EchoHandler",
								NextState = "PLAYING",
							}
						}
					}
				});

			var filePath = Path.GetTempFileName();

			try
			{
				File.WriteAllText(filePath, JsonConvert.SerializeObject(config));

				var loaded = ProtocolGraphConfigLoader.Load(filePath);

				Assert.That(loaded.ProtocolName, Is.EqualTo("TestProtocol"));
				Assert.That(loaded.GlobalGuardState, Is.EqualTo("AUTHENTICATED"));
				Assert.That(loaded.SubSystems, Has.Count.EqualTo(1));

				var subSystem = loaded.SubSystems["MainTrack"];

				Assert.That(subSystem.InitialState, Is.EqualTo("IDLE"));
				Assert.That(subSystem.States, Has.Count.EqualTo(1));
				Assert.That(
					subSystem.States["IDLE"].AllowedPackets["Echo"].Handler,
					Is.EqualTo("EchoHandler"));
				Assert.That(
					subSystem.States["IDLE"].AllowedPackets["Echo"].NextState,
					Is.EqualTo("PLAYING"));
			}
			finally
			{
				File.Delete(filePath);
			}
		}

		[Test]
		public void ConfigLoader_EmptyPath_Throws()
		{
			Assert.Throws<ArgumentNullException>(
				() => ProtocolGraphConfigLoader.Load(null));

			Assert.Throws<ArgumentNullException>(
				() => ProtocolGraphConfigLoader.Load(string.Empty));
		}

		[Test]
		public void ConfigLoader_JsonNull_Throws()
		{
			var filePath = Path.GetTempFileName();

			try
			{
				File.WriteAllText(filePath, "null");

				Assert.Throws<InvalidOperationException>(
					() => ProtocolGraphConfigLoader.Load(filePath));
			}
			finally
			{
				File.Delete(filePath);
			}
		}

		[Test]
		public void Validator_NullConfig_ReportsError()
		{
			var result = ProtocolGraphValidator.Validate(null, new HandlerRegistry());

			Assert.That(result.IsValid, Is.False);
			Assert.That(result.Errors, Contains.Item("PROTOCOL CONFIG IS NULL"));
		}

		[Test]
		public void GlobalGuard_RestrictiveState_FiltersUnregisteredPackets()
		{
			var guard = new GlobalGuard(GlobalGuard.RESTRICTIVE_STATE);

			Assert.That(guard.IsRestrictive, Is.True);
			Assert.That(guard.CanProcess("Login"), Is.False);

			guard.RegisterAllowedPacket("Login");

			Assert.That(guard.CanProcess("Login"), Is.True);
			Assert.That(guard.CanProcess("Other"), Is.False);

			guard.TransitionTo("AUTHENTICATED");

			Assert.That(guard.IsRestrictive, Is.False);
			Assert.That(guard.CanProcess("Other"), Is.True);
		}

		[Test]
		public void GlobalGuard_TransitionTrigger_FiresStateChanged()
		{
			var guard = new GlobalGuard(GlobalGuard.RESTRICTIVE_STATE);

			var changes = new List<string>();

			guard.OnStateChanged += (previous, next) => changes.Add($"{previous}->{next}");

			guard.RegisterAllowedPacket("Login");
			guard.RegisterTransitionTrigger("Login", "AUTHENTICATED");

			Assert.That(guard.TryProcessAndMaybeTransition("Login"), Is.True);
			Assert.That(guard.CurrentState, Is.EqualTo("AUTHENTICATED"));
			Assert.That(changes, Contains.Item("UNAUTHENTICATED->AUTHENTICATED"));

			Assert.That(guard.TryProcessAndMaybeTransition("Login"), Is.True);
			Assert.That(changes, Has.Count.EqualTo(1));
		}

		[Test]
		public void Executor_Dispose_ClearsRouting()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			registry.Register("EchoHandler", new EchoHandler(new TestHandlerData()));

			var engine = BuildEngine(config, registry, parser);

			var executor = (SubSystemExecutor)engine.SubSystems[0];

			Assert.That(executor.CanHandle("Echo"), Is.True);

			executor.Dispose();

			Assert.That(executor.CanHandle("Echo"), Is.False);
		}

		[Test]
		public void Engine_Dispose_StopsAndClearsSubSystems()
		{
			var parser = new TestHeaderParser();
			var registry = new HandlerRegistry();
			var config = BuildSingleSubsystemConfig(
				"AUTHENTICATED",
				new Dictionary<string, StateConfig>
				{
					["IDLE"] = new StateConfig
					{
						AllowedPackets = new Dictionary<string, PacketRoutingRule>
						{
							["Echo"] = new PacketRoutingRule { Handler = "EchoHandler" },
						}
					}
				});

			registry.Register("EchoHandler", new EchoHandler(new TestHandlerData()));

			var engine = (NetworkEngine)BuildEngine(config, registry, parser);
			var transport = new LoopbackTransportAdapter();

			engine.Start(transport, config, registry);

			engine.Dispose();

			Assert.That(engine.IsRunning, Is.False);
			Assert.That(engine.SubSystems, Is.Empty);

			Assert.DoesNotThrow(() => engine.Poll());
		}

		private class AuthTransitionHandler : IPacketHandler
		{
			public void Handle(
				int connectionId,
				ReadOnlySpan<byte> payload,
				INetworkEngineContext context)
			{
				context.TransitionGlobalState("SESSION_OPEN");
			}
		}

		private class ThrowingHandler : IPacketHandler
		{
			public bool Called { get; private set; }

			public void Handle(
				int connectionId,
				ReadOnlySpan<byte> payload,
				INetworkEngineContext context)
			{
				Called = true;

				throw new InvalidOperationException("TEST THROW");
			}
		}

		private class SendHandler : IPacketHandler
		{
			public void Handle(
				int connectionId,
				ReadOnlySpan<byte> payload,
				INetworkEngineContext context)
			{
				var response = Encoding.ASCII.GetBytes("HELLO");

				context.Send(connectionId, response, EDeliveryIntent.Unreliable);
			}
		}
	}
}
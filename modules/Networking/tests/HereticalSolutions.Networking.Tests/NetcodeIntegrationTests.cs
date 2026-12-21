using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;

using HereticalSolutions.Asynchronous;
using HereticalSolutions.FSM;
using HereticalSolutions.Networking.Core;
using HereticalSolutions.Networking.Extensions;
using HereticalSolutions.Networking.Protocol;

namespace HereticalSolutions.Networking.Tests
{
	public static class NetcodeIntegrationTests
	{
		public class TestResult
		{
			public bool Passed { get; set; } = true;
			public List<string> Errors { get; } = new List<string>();

			public void Fail(string message)
			{
				Passed = false;
				Errors.Add(message);
			}
		}

		public static TestResult Test_BasicPacketHandler()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();

			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("EchoHandler", new EchoHandler(testData));

			var state = new IdleState();

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["MainTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Echo"] = new PacketRoutingRule
									{
										Handler = "EchoHandler",
									}
								}
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", state);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			if (!engine.IsRunning) r.Fail("Engine should be running");
			if (engine.GlobalState != "AUTHENTICATED") r.Fail($"Expected AUTHENTICATED, got {engine.GlobalState}");
			if (engine.SubSystems.Count != 1) r.Fail($"Expected 1 subsystem, got {engine.SubSystems.Count}");
			if (engine.SubSystems[0].CurrentState != "IDLE") r.Fail($"Expected IDLE, got {engine.SubSystems[0].CurrentState}");

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "Echo");
			var fullPacket = new byte[headerSize + 4];
			headerParser.WriteHeader(fullPacket, "Echo");
			Encoding.ASCII.GetBytes("DATA").CopyTo(fullPacket, headerSize);

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (!testData.HandlerCalled) r.Fail("EchoHandler was not called");
			if (testData.LastConnectionId != 1) r.Fail($"Expected connection 1, got {testData.LastConnectionId}");
			if (Encoding.ASCII.GetString(testData.LastPayload) != "DATA") r.Fail($"Expected DATA, got {Encoding.ASCII.GetString(testData.LastPayload)}");

			return r;
		}

		public static TestResult Test_GlobalGuardBlocksPackets()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();
			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("EchoHandler", new EchoHandler(testData));

			var state = new IdleState();

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = "UNAUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["MainTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Echo"] = new PacketRoutingRule
									{
										Handler = "EchoHandler",
									}
								}
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", state);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "Echo");
			var fullPacket = new byte[headerSize + 4];
			headerParser.WriteHeader(fullPacket, "Echo");
			Encoding.ASCII.GetBytes("DATA").CopyTo(fullPacket, headerSize);

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (testData.HandlerCalled)
			{
				r.Fail("Handler should NOT have been called — global guard is UNAUTHENTICATED");
			}

			return r;
		}

		public static TestResult Test_StateTransitionAfterPacket()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();
			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("LoginHandler", new EchoHandler(testData));

			var idleState = new IdleState();
			var playingState = new PlayingState();

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["GameplayTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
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
							["PLAYING"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Move"] = new PacketRoutingRule
									{
										Handler = "LoginHandler",
									}
								}
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", idleState);
			builder.RegisterState("PLAYING", playingState);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			if (engine.SubSystems[0].CurrentState != "IDLE")
				r.Fail($"Expected IDLE initial state, got {engine.SubSystems[0].CurrentState}");

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "Login");
			var fullPacket = new byte[headerSize];
			headerParser.WriteHeader(fullPacket, "Login");

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (engine.SubSystems[0].CurrentState != "PLAYING")
				r.Fail($"Expected PLAYING after Login, got {engine.SubSystems[0].CurrentState}");

			if (!testData.HandlerCalled)
				r.Fail("LoginHandler was not called");

			return r;
		}

		public static TestResult Test_PacketWithNoNextStateDoesNotTransition()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();
			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("HeartbeatHandler", new EchoHandler(testData));

			var idleState = new IdleState();

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["MainTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Heartbeat"] = new PacketRoutingRule
									{
										Handler = "HeartbeatHandler",
									}
								}
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", idleState);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "Heartbeat");
			var fullPacket = new byte[headerSize];
			headerParser.WriteHeader(fullPacket, "Heartbeat");

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (engine.SubSystems[0].CurrentState != "IDLE")
				r.Fail($"Expected IDLE (no transition), got {engine.SubSystems[0].CurrentState}");

			if (!testData.HandlerCalled)
				r.Fail("HeartbeatHandler was not called");

			return r;
		}

		public static TestResult Test_CannotHandlePacketSkipsSubSystem()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();
			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("EchoHandler", new EchoHandler(testData));

			var idleState = new IdleState();

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "TestProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["MainTrack"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Echo"] = new PacketRoutingRule
									{
										Handler = "EchoHandler",
									}
								}
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", idleState);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "UnknownPacket");
			var fullPacket = new byte[headerSize];
			headerParser.WriteHeader(fullPacket, "UnknownPacket");

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (testData.HandlerCalled)
				r.Fail("Handler should NOT have been called for unregistered packet");

			return r;
		}

		public static TestResult Test_ProtocolGraphValidator()
		{
			var r = new TestResult();

			var handlerRegistry = new HandlerRegistry();
			handlerRegistry.Register("ValidHandler", new EchoHandler(new TestHandlerData()));

			var validConfig = new ProtocolGraphConfig
			{
				ProtocolName = "ValidProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["Main"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Echo"] = new PacketRoutingRule
									{
										Handler = "ValidHandler",
									}
								}
							}
						}
					}
				}
			};

			var result = Builders.ProtocolGraphValidator.Validate(validConfig, handlerRegistry);
			if (!result.IsValid)
				r.Fail($"Valid config should pass, but got errors: {string.Join(", ", result.Errors)}");

			var invalidConfig = new ProtocolGraphConfig
			{
				ProtocolName = "InvalidProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["Main"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["Login"] = new PacketRoutingRule
									{
										Handler = "ValidHandler",
										NextState = "NON_EXISTENT",
									}
								}
							}
						}
					}
				}
			};

			var result2 = Builders.ProtocolGraphValidator.Validate(invalidConfig, handlerRegistry);
			if (result2.IsValid)
				r.Fail("Invalid config with non-existent NextState should not pass validation");

			return r;
		}

		public static TestResult Test_InterFlowCommunication()
		{
			var r = new TestResult();

			var testData = new TestHandlerData();
			var headerParser = new TestHeaderParser();
			var handlerRegistry = new HandlerRegistry();

			var stateIdleA = new IdleState();
			var stateActiveA = new ActiveState();
			var stateIdleB = new IdleState();
			var statePlayingB = new PlayingState();

			handlerRegistry.Register("CrossFlowHandler", new CrossFlowHandler(testData));

			var config = new ProtocolGraphConfig
			{
				ProtocolName = "CrossFlowProtocol",
				GlobalGuardState = "AUTHENTICATED",
				SubSystems = new Dictionary<string, SubSystemConfig>
				{
					["SubSystemA"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>
								{
									["CrossTrigger"] = new PacketRoutingRule
									{
										Handler = "CrossFlowHandler",
										NextState = "ACTIVE",
									}
								}
							},
							["ACTIVE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>()
							}
						}
					},
					["SubSystemB"] = new SubSystemConfig
					{
						InitialState = "IDLE",
						States = new Dictionary<string, StateConfig>
						{
							["IDLE"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>()
							},
							["PLAYING"] = new StateConfig
							{
								AllowedPackets = new Dictionary<string, PacketRoutingRule>()
							}
						}
					}
				}
			};

			var builder = new Builders.NetworkEngineBuilder(headerParser);
			builder.RegisterState("IDLE", stateIdleA);
			builder.RegisterState("ACTIVE", stateActiveA);
			builder.RegisterState("IDLE", stateIdleB);
			builder.RegisterState("PLAYING", statePlayingB);

			var engine = builder
				.WithProtocolConfig(config)
				.WithHandlerRegistry(handlerRegistry)
				.Build();

			var transport = new LoopbackTransportAdapter();
			engine.Start(transport, config, handlerRegistry);

			if (engine.SubSystems[0].CurrentState != "IDLE" || engine.SubSystems[1].CurrentState != "IDLE")
				r.Fail("Both subsystems should start in IDLE");

			var headerSize = headerParser.WriteHeader(stackalloc byte[64], "CrossTrigger");
			var fullPacket = new byte[headerSize];
			headerParser.WriteHeader(fullPacket, "CrossTrigger");

			transport.InjectEvent(ETransportEventKind.Packet, 1, fullPacket, null, 0);
			engine.Poll();

			if (engine.SubSystems[0].CurrentState != "ACTIVE")
				r.Fail($"SubSystemA should be ACTIVE after CrossTrigger, got {engine.SubSystems[0].CurrentState}");

			if (engine.SubSystems[1].CurrentState != "PLAYING")
				r.Fail($"SubSystemB should be PLAYING after cross-flow transition, got {engine.SubSystems[1].CurrentState}");

			return r;
		}

		public static List<TestResult> RunAll()
		{
			return new List<TestResult>
			{
				Test_BasicPacketHandler(),
				Test_GlobalGuardBlocksPackets(),
				Test_StateTransitionAfterPacket(),
				Test_PacketWithNoNextStateDoesNotTransition(),
				Test_CannotHandlePacketSkipsSubSystem(),
				Test_ProtocolGraphValidator(),
				Test_InterFlowCommunication(),
			};
		}
	}

	public class EchoHandler : IPacketHandler
	{
		private readonly TestHandlerData data;

		public EchoHandler(TestHandlerData data)
		{
			this.data = data;
		}

		public void Handle(int connectionId, ReadOnlySpan<byte> payload, INetworkEngineContext context)
		{
			data.HandlerCalled = true;
			data.LastConnectionId = connectionId;
			data.LastPayload = payload.ToArray();
			data.LastGlobalState = context.GlobalState;
		}
	}

	public class CrossFlowHandler : IPacketHandler
	{
		private readonly TestHandlerData data;

		public CrossFlowHandler(TestHandlerData data)
		{
			this.data = data;
		}

		public void Handle(int connectionId, ReadOnlySpan<byte> payload, INetworkEngineContext context)
		{
			data.HandlerCalled = true;
			data.LastConnectionId = connectionId;

			var subsystemB = context.GetSubSystem("SubSystemB");
			if (subsystemB != null)
			{
				subsystemB.TransitionTo("PLAYING");
			}
		}
	}

	public class TestHandlerData
	{
		public bool HandlerCalled { get; set; }
		public int LastConnectionId { get; set; }
		public byte[] LastPayload { get; set; }
		public string LastPacketId { get; set; }
		public string LastGlobalState { get; set; }
	}

	public class IdleState : NamedStateBase
	{
		public IdleState()
			: base("IDLE")
		{
		}

		public override ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}

		public override ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}
	}

	public class PlayingState : NamedStateBase
	{
		public PlayingState()
			: base("PLAYING")
		{
		}

		public override ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}

		public override ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}
	}

	public class ActiveState : NamedStateBase
	{
		public ActiveState()
			: base("ACTIVE")
		{
		}

		public override ValueTask EnterState(
			IFSMState previousState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}

		public override ValueTask ExitState(
			IFSMState nextState,
			IFSMTransitionRequest request,
			AsyncExecutionContext ctx)
		{
			return default;
		}
	}
}

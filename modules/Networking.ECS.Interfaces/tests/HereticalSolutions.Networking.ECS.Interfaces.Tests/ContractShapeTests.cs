using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Entities;
using HereticalSolutions.Networking.ECS;
using HereticalSolutions.Networking.ECS.Batching;
using HereticalSolutions.Networking.ECS.Components.Serialization;
using HereticalSolutions.Networking.ECS.Config;
using HereticalSolutions.Networking.ECS.Discovery;
using HereticalSolutions.Networking.ECS.Events;
using HereticalSolutions.Networking.ECS.GameState;
using HereticalSolutions.Networking.ECS.Handshake;
using HereticalSolutions.Networking.ECS.Modes;
using HereticalSolutions.Networking.ECS.PVS;
using HereticalSolutions.Networking.ECS.Prediction;
using HereticalSolutions.Networking.ECS.Replication;
using HereticalSolutions.Networking.ECS.Time;
using HereticalSolutions.Networking.ECS.Transport;

using NUnit.Framework;

namespace HereticalSolutions.Networking.ECS.Interfaces.Tests
{
	/// <summary>
	/// Structural contract tests for the Networking.ECS contracts package:
	/// the exact public type surface, the transport/batching/serialization/
	/// game-state/handshake/discovery/PVS/prediction/replication contract
	/// shapes, the owner-approved boundary types (BitWriter, BitReader,
	/// DirtyView with its sibling records, and GameStatePacket), and the
	/// entity-identity binding to the landed Entities contracts. A rename or
	/// a removed member in a future revision fails here before any consumer
	/// breaks.
	/// </summary>
	[TestFixture]
	public sealed class ContractShapeTests
	{
		private static readonly Assembly Surface = typeof(EChannel).Assembly;

		private static readonly string[] ExpectedTypeNames =
		{
			"HereticalSolutions.Networking.ECS.INetworkEntityManager",
			"HereticalSolutions.Networking.ECS.INetworkPrototypeEntityRepository",
			"HereticalSolutions.Networking.ECS.Batching.IPacketBuilder",
			"HereticalSolutions.Networking.ECS.Batching.IPacketCompressor",
			"HereticalSolutions.Networking.ECS.Batching.IPacketFragmenter",
			"HereticalSolutions.Networking.ECS.Components.Serialization.BitReader",
			"HereticalSolutions.Networking.ECS.Components.Serialization.BitWriter",
			"HereticalSolutions.Networking.ECS.Components.Serialization.ComponentRegistration",
			"HereticalSolutions.Networking.ECS.Components.Serialization.EDiffMode",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IComponentSerializer",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IComponentSerializerRegistry",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IPrimitiveCodec",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IPrimitiveCodecRegistry",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IUntypedComponentSerializer",
			"HereticalSolutions.Networking.ECS.Components.Serialization.IUntypedPrimitiveCodec",
			"HereticalSolutions.Networking.ECS.Components.Serialization.NetworkedComponentAttribute",
			"HereticalSolutions.Networking.ECS.Config.INetworkConfig",
			"HereticalSolutions.Networking.ECS.Discovery.EDiscoverySource",
			"HereticalSolutions.Networking.ECS.Discovery.EProbeResult",
			"HereticalSolutions.Networking.ECS.Discovery.IServerDirectory",
			"HereticalSolutions.Networking.ECS.Discovery.IServerReachabilityProber",
			"HereticalSolutions.Networking.ECS.Discovery.ReconnectionTicket",
			"HereticalSolutions.Networking.ECS.Discovery.ServerListEntry",
			"HereticalSolutions.Networking.ECS.Events.INetworkEventEntityManager",
			"HereticalSolutions.Networking.ECS.Events.NetworkedEventComponent",
			"HereticalSolutions.Networking.ECS.GameState.ComponentChange",
			"HereticalSolutions.Networking.ECS.GameState.DirtyEntityRecord",
			"HereticalSolutions.Networking.ECS.GameState.DirtyTickEntry",
			"HereticalSolutions.Networking.ECS.GameState.DirtyView",
			"HereticalSolutions.Networking.ECS.GameState.EntityState",
			"HereticalSolutions.Networking.ECS.GameState.GameState",
			"HereticalSolutions.Networking.ECS.GameState.GameStatePacket",
			"HereticalSolutions.Networking.ECS.GameState.IAckTracker",
			"HereticalSolutions.Networking.ECS.GameState.IDeletionHistory",
			"HereticalSolutions.Networking.ECS.GameState.IDirtyTracker",
			"HereticalSolutions.Networking.ECS.GameState.IFullRepresentation",
			"HereticalSolutions.Networking.ECS.GameState.IGameStatePacker",
			"HereticalSolutions.Networking.ECS.GameState.IGameStateUnpacker",
			"HereticalSolutions.Networking.ECS.GameState.INetEntityRefMap",
			"HereticalSolutions.Networking.ECS.GameState.IStateBuffer",
			"HereticalSolutions.Networking.ECS.GameState.NetEntityID",
			"HereticalSolutions.Networking.ECS.GameState.NetEntityIdRanges",
			"HereticalSolutions.Networking.ECS.Handshake.AppDisconnectReason",
			"HereticalSolutions.Networking.ECS.Handshake.ComponentRegistryAckPacket",
			"HereticalSolutions.Networking.ECS.Handshake.ComponentRegistryPacket",
			"HereticalSolutions.Networking.ECS.Handshake.EHandshakeOutcome",
			"HereticalSolutions.Networking.ECS.Handshake.IHandshakeIO",
			"HereticalSolutions.Networking.ECS.Handshake.IHandshakePacket",
			"HereticalSolutions.Networking.ECS.Handshake.IHandshakeProtocol",
			"HereticalSolutions.Networking.ECS.Handshake.LoginRejectedPacket",
			"HereticalSolutions.Networking.ECS.Handshake.LoginStartPacket",
			"HereticalSolutions.Networking.ECS.Handshake.LoginSuccessPacket",
			"HereticalSolutions.Networking.ECS.Modes.ENetworkMode",
			"HereticalSolutions.Networking.ECS.Modes.IModeContext",
			"HereticalSolutions.Networking.ECS.Modes.INetworkRuntime",
			"HereticalSolutions.Networking.ECS.Modes.ModeContext",
			"HereticalSolutions.Networking.ECS.PVS.IPVSChunkProvider",
			"HereticalSolutions.Networking.ECS.PVS.IPotentiallyVisibleSet",
			"HereticalSolutions.Networking.ECS.PVS.NoopPVS",
			"HereticalSolutions.Networking.ECS.PVS.PvsBudget",
			"HereticalSolutions.Networking.ECS.PVS.PvsSession",
			"HereticalSolutions.Networking.ECS.PVS.PvsVector3",
			"HereticalSolutions.Networking.ECS.PVS.PvsViewBounds",
			"HereticalSolutions.Networking.ECS.Prediction.IClientDirtyTracker",
			"HereticalSolutions.Networking.ECS.Prediction.IInputBuffer",
			"HereticalSolutions.Networking.ECS.Prediction.IInterpolator",
			"HereticalSolutions.Networking.ECS.Prediction.IPredictor",
			"HereticalSolutions.Networking.ECS.Prediction.IReconciler",
			"HereticalSolutions.Networking.ECS.Prediction.InputCommand",
			"HereticalSolutions.Networking.ECS.Replication.INetworkEntityRepository",
			"HereticalSolutions.Networking.ECS.Replication.IReplicationClient",
			"HereticalSolutions.Networking.ECS.Replication.IReplicationScopeFilter",
			"HereticalSolutions.Networking.ECS.Replication.IReplicationServer",
			"HereticalSolutions.Networking.ECS.Replication.ISessionRegistry",
			"HereticalSolutions.Networking.ECS.Replication.Session",
			"HereticalSolutions.Networking.ECS.Time.INetworkClock",
			"HereticalSolutions.Networking.ECS.Transport.DisconnectReason",
			"HereticalSolutions.Networking.ECS.Transport.EChannel",
			"HereticalSolutions.Networking.ECS.Transport.EConnectResult",
			"HereticalSolutions.Networking.ECS.Transport.EConnectionStatus",
			"HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent",
			"HereticalSolutions.Networking.ECS.Transport.ENetEventKind",
			"HereticalSolutions.Networking.ECS.Transport.EPeerStatus",
			"HereticalSolutions.Networking.ECS.Transport.IConnection",
			"HereticalSolutions.Networking.ECS.Transport.INetEventListener",
			"HereticalSolutions.Networking.ECS.Transport.INetworkPeer",
			"HereticalSolutions.Networking.ECS.Transport.IRawPacket",
			"HereticalSolutions.Networking.ECS.Transport.NetEvent",
			"HereticalSolutions.Networking.ECS.Transport.NetworkPeerStats",
		};

		private static string CanonicalName(Type type)
		{
			string fullName = type.FullName;
			int tick = fullName.IndexOf('`');
			return tick >= 0 ? fullName.Substring(0, tick) : fullName;
		}

		[Test]
		public void AssemblyExposesExactlyTheExpectedPublicTypeSurface()
		{
			string[] actual = Surface.GetTypes()
				.Select(CanonicalName)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();

			string[] expected = ExpectedTypeNames
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();

			CollectionAssert.AreEqual(expected, actual);
		}

		[Test]
		public void EveryDeclaredContractNameResolvesToItsDeclaredKind()
		{
			Dictionary<string, TypeKind> expectedKinds = new Dictionary<string, TypeKind>
			{
				["HereticalSolutions.Networking.ECS.INetworkEntityManager"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.INetworkPrototypeEntityRepository"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Batching.IPacketBuilder"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Batching.IPacketCompressor"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Batching.IPacketFragmenter"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.BitReader"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Components.Serialization.BitWriter"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Components.Serialization.ComponentRegistration"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Components.Serialization.EDiffMode"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IComponentSerializer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IComponentSerializerRegistry"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IPrimitiveCodec"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IPrimitiveCodecRegistry"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IUntypedComponentSerializer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.IUntypedPrimitiveCodec"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Components.Serialization.NetworkedComponentAttribute"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.Config.INetworkConfig"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Discovery.EDiscoverySource"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Discovery.EProbeResult"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Discovery.IServerDirectory"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Discovery.IServerReachabilityProber"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Discovery.ReconnectionTicket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Discovery.ServerListEntry"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Events.INetworkEventEntityManager"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Events.NetworkedEventComponent"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.ComponentChange"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.DirtyEntityRecord"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.DirtyTickEntry"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.DirtyView"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.EntityState"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.GameState"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.GameStatePacket"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.GameState.IAckTracker"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IDeletionHistory"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IDirtyTracker"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IFullRepresentation"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IGameStatePacker"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IGameStateUnpacker"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.INetEntityRefMap"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.IStateBuffer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.GameState.NetEntityID"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.GameState.NetEntityIdRanges"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.Handshake.AppDisconnectReason"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Handshake.ComponentRegistryAckPacket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Handshake.ComponentRegistryPacket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Handshake.EHandshakeOutcome"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Handshake.IHandshakeIO"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Handshake.IHandshakePacket"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Handshake.IHandshakeProtocol"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Handshake.LoginRejectedPacket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Handshake.LoginStartPacket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Handshake.LoginSuccessPacket"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Modes.ENetworkMode"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Modes.IModeContext"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Modes.INetworkRuntime"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Modes.ModeContext"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.PVS.IPVSChunkProvider"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.PVS.IPotentiallyVisibleSet"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.PVS.NoopPVS"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.PVS.PvsBudget"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.PVS.PvsSession"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.PVS.PvsVector3"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.PVS.PvsViewBounds"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Prediction.IClientDirtyTracker"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Prediction.IInputBuffer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Prediction.IInterpolator"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Prediction.IPredictor"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Prediction.IReconciler"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Prediction.InputCommand"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Replication.INetworkEntityRepository"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Replication.IReplicationClient"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Replication.IReplicationScopeFilter"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Replication.IReplicationServer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Replication.ISessionRegistry"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Replication.Session"] = TypeKind.Class,
				["HereticalSolutions.Networking.ECS.Time.INetworkClock"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Transport.DisconnectReason"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.EChannel"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.EConnectResult"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.EConnectionStatus"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.ENetEventKind"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.EPeerStatus"] = TypeKind.Enum,
				["HereticalSolutions.Networking.ECS.Transport.IConnection"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Transport.INetEventListener"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Transport.INetworkPeer"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Transport.IRawPacket"] = TypeKind.Interface,
				["HereticalSolutions.Networking.ECS.Transport.NetEvent"] = TypeKind.Struct,
				["HereticalSolutions.Networking.ECS.Transport.NetworkPeerStats"] = TypeKind.Struct,
			};

			Assert.That(expectedKinds.Count, Is.EqualTo(ExpectedTypeNames.Length));

			IDictionary<string, Type> byName = Surface.GetTypes()
				.GroupBy(CanonicalName)
				.ToDictionary(group => group.Key, group => group.First());

			foreach (KeyValuePair<string, TypeKind> pair in expectedKinds)
			{
				Assert.That(byName, Does.ContainKey(pair.Key), $"{pair.Key} must be declared.");
				Type type = byName[pair.Key];
				switch (pair.Value)
				{
					case TypeKind.Interface:
						Assert.That(type.IsInterface, Is.True, $"{pair.Key} must be an interface.");
						break;
					case TypeKind.Struct:
						Assert.That(type.IsValueType && !type.IsEnum, Is.True, $"{pair.Key} must be a struct.");
						break;
					case TypeKind.Enum:
						Assert.That(type.IsEnum, Is.True, $"{pair.Key} must be an enum.");
						break;
					case TypeKind.Class:
						Assert.That(type.IsClass, Is.True, $"{pair.Key} must be a class.");
						break;
				}
			}
		}

		private enum TypeKind
		{
			Interface,
			Struct,
			Enum,
			Class,
		}

		[Test]
		public void BoundaryTypesAreValueTypeRefStructs()
		{
			Assert.That(typeof(BitWriter).IsValueType, Is.True, "BitWriter must be a ref struct (value type).");
			Assert.That(typeof(BitReader).IsValueType, Is.True, "BitReader must be a ref struct (value type).");
			Assert.That(typeof(BitWriter).IsAbstract, Is.False);
			Assert.That(typeof(BitReader).IsAbstract, Is.False);
		}

		[Test]
		public void BitWriterExposesTheWriteSurface()
		{
			Type type = typeof(BitWriter);
			foreach (string name in new[]
			{
				"WriteByte", "WriteBytes", "WriteBits", "WriteVarUInt",
				"WriteInt16", "WriteUInt16", "WriteInt32", "WriteUInt32",
				"WriteInt64", "WriteUInt64", "WriteSingle", "WriteDouble",
				"WriteBoolean", "WriteString", "WriteGuid",
			})
			{
				Assert.That(
					type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance),
					Is.Not.Null,
					$"BitWriter must expose '{name}'.");
			}

			Assert.That(type.GetProperty(nameof(BitWriter.BitPosition), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitWriter.BytePosition), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitWriter.MaxBits), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitWriter.RemainingBits), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitWriter.WrittenSpan), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitWriter.WrittenBytes), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
		}

		[Test]
		public void BitReaderExposesTheReadSurface()
		{
			Type type = typeof(BitReader);
			foreach (string name in new[]
			{
				"ReadByte", "ReadBytes", "ReadBits", "ReadVarUInt",
				"ReadInt16", "ReadUInt16", "ReadInt32", "ReadUInt32",
				"ReadInt64", "ReadUInt64", "ReadSingle", "ReadDouble",
				"ReadBoolean", "ReadString", "ReadGuid",
			})
			{
				Assert.That(
					type.GetMethod(name, BindingFlags.Public | BindingFlags.Instance),
					Is.Not.Null,
					$"BitReader must expose '{name}'.");
			}

			Assert.That(type.GetProperty(nameof(BitReader.BitPosition), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitReader.BytePosition), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitReader.MaxBits), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
			Assert.That(type.GetProperty(nameof(BitReader.RemainingBits), BindingFlags.Public | BindingFlags.Instance), Is.Not.Null);
		}

		[Test]
		public void SerializerContractsBindToTheBitReaderWriterSurface()
		{
			Type serializerType = typeof(IComponentSerializer<>);
			Type bitWriterType = typeof(BitWriter);
			Type bitReaderType = typeof(BitReader);

			MethodInfo serialize = serializerType.GetMethod("Serialize");
			Assert.That(serialize, Is.Not.Null);
			Assert.That(
				serialize.GetParameters().Any(p => p.ParameterType == bitWriterType.MakeByRefType()),
				Is.True,
				"IComponentSerializer<T>.Serialize must take 'ref BitWriter'.");

			MethodInfo deserialize = serializerType.GetMethod("Deserialize");
			Assert.That(
				deserialize.GetParameters().Any(p => p.ParameterType == bitReaderType.MakeByRefType()),
				Is.True,
				"IComponentSerializer<T>.Deserialize must take 'ref BitReader'.");

			MethodInfo codecWrite = typeof(IPrimitiveCodec<>).GetMethod("Write");
			Assert.That(
				codecWrite.GetParameters().Any(p => p.ParameterType == bitWriterType.MakeByRefType()),
				Is.True,
				"IPrimitiveCodec<T>.Write must take 'ref BitWriter'.");

			MethodInfo codecRead = typeof(IPrimitiveCodec<>).GetMethod("Read");
			Assert.That(
				codecRead.GetParameters().Any(p => p.ParameterType == bitReaderType.MakeByRefType()),
				Is.True,
				"IPrimitiveCodec<T>.Read must take 'ref BitReader'.");

			MethodInfo serializeUntyped = typeof(IUntypedComponentSerializer).GetMethod("SerializeUntyped");
			Assert.That(
				serializeUntyped.GetParameters().Any(p => p.ParameterType == bitWriterType.MakeByRefType()),
				Is.True,
				"IUntypedComponentSerializer.SerializeUntyped must take 'ref BitWriter'.");

			MethodInfo deserializeUntyped = typeof(IUntypedComponentSerializer).GetMethod("DeserializeUntyped");
			Assert.That(
				deserializeUntyped.GetParameters().Any(p => p.ParameterType == bitReaderType.MakeByRefType()),
				Is.True,
				"IUntypedComponentSerializer.DeserializeUntyped must take 'ref BitReader'.");

			MethodInfo writeUntyped = typeof(IUntypedPrimitiveCodec).GetMethod("WriteUntyped");
			Assert.That(
				writeUntyped.GetParameters().Any(p => p.ParameterType == bitWriterType.MakeByRefType()),
				Is.True,
				"IUntypedPrimitiveCodec.WriteUntyped must take 'ref BitWriter'.");

			MethodInfo readUntyped = typeof(IUntypedPrimitiveCodec).GetMethod("ReadUntyped");
			Assert.That(
				readUntyped.GetParameters().Any(p => p.ParameterType == bitReaderType.MakeByRefType()),
				Is.True,
				"IUntypedPrimitiveCodec.ReadUntyped must take 'ref BitReader'.");
		}

		[Test]
		public void DirtyTrackerReturnsTheDirtyViewContract()
		{
			MethodInfo getSince = typeof(IDirtyTracker).GetMethod("GetSince");
			Assert.That(getSince, Is.Not.Null);
			Assert.That(getSince.ReturnType, Is.EqualTo(typeof(DirtyView)));
		}

		[Test]
		public void DirtyViewCarriesTheEntityDeletionRecords()
		{
			Assert.That(typeof(DirtyView).GetField("Entities").FieldType, Is.EqualTo(typeof(List<DirtyEntityRecord>)));
			Assert.That(typeof(DirtyView).GetField("Deletions").FieldType, Is.EqualTo(typeof(List<NetEntityID>)));
			Assert.That(typeof(DirtyEntityRecord).GetField("Entity").FieldType, Is.EqualTo(typeof(object)));
			Assert.That(typeof(DirtyEntityRecord).GetField("DirtyCompTypeIds").FieldType, Is.EqualTo(typeof(List<ushort>)));
			Assert.That(typeof(DirtyTickEntry).GetField("Tick").FieldType, Is.EqualTo(typeof(uint)));
			Assert.That(typeof(DirtyTickEntry).GetField("DirtyEntities").FieldType, Is.EqualTo(typeof(List<object>)));
			Assert.That(typeof(DirtyTickEntry).GetField("DirtyCompIds").FieldType, Is.EqualTo(typeof(List<ushort>)));
			Assert.That(typeof(DirtyTickEntry).GetField("DeletedEntities").FieldType, Is.EqualTo(typeof(List<NetEntityID>)));
		}

		[Test]
		public void GameStatePackerBuildsTheGameStatePacketContract()
		{
			MethodInfo build = typeof(IGameStatePacker).GetMethod("Build");
			Assert.That(build, Is.Not.Null);
			Assert.That(build.ReturnType, Is.EqualTo(typeof(GameStatePacket)));

			Assert.That(typeof(GameStatePacket).GetField("FromTick").FieldType, Is.EqualTo(typeof(uint)));
			Assert.That(typeof(GameStatePacket).GetField("ToTick").FieldType, Is.EqualTo(typeof(uint)));
			Assert.That(typeof(GameStatePacket).GetField("LastInputAck").FieldType, Is.EqualTo(typeof(uint)));
			Assert.That(typeof(GameStatePacket).GetField("CreatedEntities").FieldType, Is.EqualTo(typeof(List<EntityState>)));
			Assert.That(typeof(GameStatePacket).GetField("UpdatedEntities").FieldType, Is.EqualTo(typeof(List<EntityState>)));
			Assert.That(typeof(GameStatePacket).GetField("DeletedEntities").FieldType, Is.EqualTo(typeof(List<NetEntityID>)));
		}

		[Test]
		public void EntityIdentityContractsBindToTheLandedEntitiesPackage()
		{
			MethodInfo isReplicated = typeof(IReplicationScopeFilter).GetMethod("IsReplicated");
			Assert.That(isReplicated.GetParameters()[0].ParameterType, Is.EqualTo(typeof(EntityRef)));

			MethodInfo track = typeof(IReplicationServer).GetMethod("TryTrackEntity");
			Assert.That(track.GetParameters()[0].ParameterType, Is.EqualTo(typeof(EntityRef)));

			MethodInfo untrack = typeof(IReplicationServer).GetMethod("TryUntrackEntity");
			Assert.That(untrack.GetParameters()[0].ParameterType, Is.EqualTo(typeof(EntityRef)));

			MethodInfo register = typeof(INetEntityRefMap).GetMethod("Register");
			Assert.That(register.GetParameters().Any(p => p.ParameterType == typeof(EntityRef)), Is.True);

			MethodInfo tryGetRef = typeof(INetEntityRefMap).GetMethod("TryGetRef");
			Assert.That(tryGetRef.GetParameters().Any(p => p.ParameterType.IsByRef && p.ParameterType.GetElementType() == typeof(EntityRef)), Is.True);
		}

		[Test]
		public void NetworkEntityManagerAggregatesTheRepositoryEventAndPrototypeContracts()
		{
			Type contract = typeof(INetworkEntityManager<,>);
			Assert.That(contract.IsInterface, Is.True);

			Assert.That(
				contract.GetInterfaces().Count(
					i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(INetworkEntityRepository<>)),
				Is.EqualTo(1),
				"INetworkEntityManager must derive from INetworkEntityRepository<TEntityID>.");
			Assert.That(contract.GetInterfaces(), Contains.Item(typeof(INetworkPrototypeEntityRepository)));
			Assert.That(contract.GetInterfaces(), Contains.Item(typeof(INetworkEventEntityManager)));
		}

		[Test]
		public void TransportContractsExposeThePeerConnectionAndPacketSurfaces()
		{
			Assert.That(typeof(INetworkPeer).GetMethod("Send"), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetMethod("Broadcast"), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetMethod("SendUnconnected"), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetMethod("Poll"), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetMethod("StartHost"), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetProperty(nameof(INetworkPeer.Status)), Is.Not.Null);
			Assert.That(typeof(INetworkPeer).GetProperty(nameof(INetworkPeer.Events)), Is.Not.Null);

			Assert.That(typeof(IConnection).GetProperty(nameof(IConnection.Id)), Is.Not.Null);
			Assert.That(typeof(IConnection).GetProperty(nameof(IConnection.RemoteEndPoint)), Is.Not.Null);
			Assert.That(typeof(IConnection).GetProperty(nameof(IConnection.Status)), Is.Not.Null);

			Assert.That(typeof(IRawPacket).GetProperty(nameof(IRawPacket.Channel)), Is.Not.Null);
			Assert.That(typeof(IRawPacket).GetProperty(nameof(IRawPacket.Intent)).PropertyType, Is.EqualTo(typeof(EDeliveryIntent)));
			Assert.That(typeof(INetEventListener).GetMethod("TryDequeue"), Is.Not.Null);
		}

		[Test]
		public void EcsDeliveryIntentIsIndependentOfTheNetworkingCoreEnum()
		{
			Type ecsIntent = typeof(EDeliveryIntent);
			Assert.That(ecsIntent.Namespace, Is.EqualTo("HereticalSolutions.Networking.ECS.Transport"));
			Assert.That(ecsIntent.FullName, Is.EqualTo("HereticalSolutions.Networking.ECS.Transport.EDeliveryIntent"));
			Assert.That(Enum.GetValues(ecsIntent).Length, Is.EqualTo(5));
		}

		[Test]
		public void GameModelStateValueTypesBehaveAsPinned()
		{
			Assert.That(NetEntityID.Invalid.IsValid, Is.False);
			Assert.That(new NetEntityID(7).IsValid, Is.True);
			Assert.That(new NetEntityID(7), Is.EqualTo(new NetEntityID(7)));
			Assert.That(new NetEntityID(7) == new NetEntityID(8), Is.False);

			Assert.That(NetEntityIdRanges.ServerRangeMin, Is.EqualTo((ushort)1));
			Assert.That(NetEntityIdRanges.PredictedRangeMin, Is.EqualTo((ushort)0xFC00));
			Assert.That(NetEntityIdRanges.PredictedRangeMax, Is.EqualTo((ushort)0xFFFE));

			Assert.That(typeof(HereticalSolutions.Networking.ECS.GameState.GameState).GetField("FromTick").FieldType, Is.EqualTo(typeof(uint)));
			Assert.That(typeof(EntityState).GetField("NetId").FieldType, Is.EqualTo(typeof(NetEntityID)));
			Assert.That(typeof(ComponentChange).GetField("Payload").FieldType, Is.EqualTo(typeof(byte[])));
		}

		[Test]
		public void ModeAndSessionContractsExposeTheRuntimeTopology()
		{
			Assert.That(typeof(ModeContext).GetInterfaces(), Contains.Item(typeof(IModeContext)));
			Assert.That(typeof(ModeContext).GetProperty(nameof(ModeContext.IsServer)), Is.Not.Null);
			Assert.That(typeof(INetworkRuntime).GetProperty(nameof(INetworkRuntime.Mode)).PropertyType, Is.EqualTo(typeof(ENetworkMode)));
			Assert.That(typeof(Session).GetField("SessionId").FieldType, Is.EqualTo(typeof(int)));
			Assert.That(typeof(Session).GetField("Connection").FieldType, Is.EqualTo(typeof(IConnection)));
			Assert.That(typeof(Session).GetField("Pvs").FieldType, Is.EqualTo(typeof(PvsSession)));
			Assert.That(typeof(PvsSession).GetField("Budget").FieldType, Is.EqualTo(typeof(PvsBudget)));
		}

		[Test]
		public void NoopPvsIsTheSealedLocalModeImplementation()
		{
			Assert.That(typeof(NoopPVS).IsSealed, Is.True);
			Assert.That(typeof(IPotentiallyVisibleSet).IsAssignableFrom(typeof(NoopPVS)), Is.True);
			Assert.That(NoopPVS.Instance, Is.Not.Null);
			Assert.That(NoopPVS.Instance.Name, Is.EqualTo("Noop"));
		}

		[Test]
		public void HandshakePacketsImplementTheMarkerInterface()
		{
			Type[] packets =
			{
				typeof(LoginStartPacket),
				typeof(LoginSuccessPacket),
				typeof(LoginRejectedPacket),
				typeof(ComponentRegistryPacket),
				typeof(ComponentRegistryAckPacket),
			};

			foreach (Type packet in packets)
			{
				Assert.That(packet.IsValueType, Is.True, $"{packet.Name} must be a struct.");
				Assert.That(typeof(IHandshakePacket).IsAssignableFrom(packet), Is.True, $"{packet.Name} must implement IHandshakePacket.");
			}

			Assert.That(typeof(IHandshakeProtocol).GetMethod("RunServer"), Is.Not.Null);
			Assert.That(typeof(IHandshakeProtocol).GetMethod("RunClient"), Is.Not.Null);
			Assert.That(typeof(IHandshakeIO).GetMethod("TryReceive"), Is.Not.Null);
		}

		[Test]
		public void NetworkedComponentAttributeDefaultsMatchThePin()
		{
			NetworkedComponentAttribute attribute = new NetworkedComponentAttribute();
			Assert.That(attribute.ReplicationChannel, Is.EqualTo(EChannel.GameState));
			Assert.That(attribute.DiffMode, Is.EqualTo(EDiffMode.None));
			Assert.That(attribute.OwnerOnly, Is.False);

			CustomAttributeData usage = CustomAttributeData
				.GetCustomAttributes(typeof(NetworkedComponentAttribute))
				.First(data => data.AttributeType == typeof(AttributeUsageAttribute));
			Assert.That(
				(AttributeTargets)Convert.ToInt32(usage.ConstructorArguments[0].Value),
				Is.EqualTo(AttributeTargets.Struct));
		}
	}
}
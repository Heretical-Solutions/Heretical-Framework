using System;
using System.IO;
using System.Linq;
using System.Reflection;

using HereticalSolutions.Metadata;
using HereticalSolutions.Persistence;

using NUnit.Framework;

namespace HereticalSolutions.Persistence.Interfaces.Tests
{
	[TestFixture]
	public class PersistenceInterfacesContractTests
	{
		private const string ContractNamespace = "HereticalSolutions.Persistence";

		private const string ContractAssemblyName = "HereticalSolutions.Persistence.Interfaces";

		private static Type Contract(string name)
		{
			var type = typeof(ISerializer).Assembly.GetType(ContractNamespace + "." + name);

			Assert.IsNotNull(type, name);

			return type;
		}

		private static string[] MethodNames(Type type)
		{
			return type
				.GetMethods()
				.Where(method => !method.IsSpecialName)
				.Select(method => method.Name)
				.Distinct()
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static string[] PropertyNames(Type type)
		{
			return type
				.GetProperties()
				.Select(property => property.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static string[] FieldNames(Type type)
		{
			return type
				.GetFields()
				.Select(field => field.Name)
				.OrderBy(name => name, StringComparer.Ordinal)
				.ToArray();
		}

		private static MethodInfo[] Overloads(Type type, string name)
		{
			return type
				.GetMethods()
				.Where(method => method.Name == name)
				.ToArray();
		}

		[Test]
		public void ContractAssembly_ExposesTheFullContractSurface()
		{
			var assembly = typeof(ISerializer).Assembly;

			Assert.AreEqual(ContractAssemblyName, assembly.GetName().Name);

			var surface = new[]
			{
				"IAppendArgument", "IBlockSerializationArgument", "IEmbeddingArgument",
				"IFallbackToSyncArgument", "IPathArgument", "IReadAndWriteAccessArgument",
				"ISequentialArgument", "ISourceByteArrayArgument",
				"DataConversionContext", "FormatContext", "ISerializationCommand",
				"IEmbeddedKeyValuePair", "KeyValuePairDTO", "RepositoryDTO",
				"IAsyncBlockDataConverter", "IAsyncDataConverter", "IBlockDataConverter",
				"IDataConverter", "IDataConverterDescriptor", "IDataConverterWrapper",
				"IAsyncBlockFormatSerializer", "IAsyncFormatSerializer", "IBinaryFormat",
				"IBlockFormatSerializer", "IFormat", "IFormatSerializer",
				"IFormatWithSurrogates", "IStringFormat",
				"EBufferRulesOfOperation", "EStreamMode",
				"IAsyncBlockSerializationMedium", "IAsyncSerializationMedium",
				"IBlockSerializationMedium", "IMediumWithStream", "IMediumWithTypeFilter",
				"ISerializationMedium",
				"IAsyncBlockSerializer", "IAsyncSerializer", "IBlockSerializer",
				"IHasIODestination", "IHasReadWriteControl", "ISerializationCommandBuilder",
				"ISerializer", "ISerializerWithCommandStack",
				"ISerializerWithCommandStackInternal", "ISerializerWithMediumControls",
				"IPathSettings", "ITypeResolver",
				"IAsyncBlockSerializationVisitable", "IAsyncBlockSerializationVisitor",
				"IAsyncSerializationVisitable", "IAsyncSerializationVisitor",
				"IBlockSerializationVisitable", "IBlockSerializationVisitor",
				"ISerializationVisitable", "ISerializationVisitor"
			};

			foreach (var name in surface)
			{
				Assert.IsNotNull(assembly.GetType(ContractNamespace + "." + name), name);
			}

			foreach (var type in assembly.GetExportedTypes())
			{
				Assert.AreEqual(ContractNamespace, type.Namespace, type.FullName);
			}

			var referenced = assembly.GetReferencedAssemblies().Select(a => a.Name).ToArray();

			Assert.Contains("HereticalSolutions.Metadata.Interfaces", referenced);
			Assert.Contains("HereticalSolutions.Asynchronous", referenced);
		}

		[Test]
		public void SerializerFamily_DeclaresWholeObjectAndBlockSurfaces()
		{
			var family = new[]
			{
				typeof(ISerializer), typeof(IBlockSerializer),
				typeof(IAsyncSerializer), typeof(IAsyncBlockSerializer)
			};

			foreach (var contract in family)
			{
				Assert.IsTrue(contract.IsInterface, contract.FullName);
				Assert.AreEqual(ContractAssemblyName, contract.Assembly.GetName().Name, contract.FullName);

				var inherited = contract.GetInterfaces();

				Assert.Contains(typeof(ISerializerWithMediumControls), inherited);
				Assert.Contains(typeof(ISerializerWithCommandStack), inherited);
				Assert.Contains(typeof(IHasIODestination), inherited);
				Assert.Contains(typeof(IHasReadWriteControl), inherited);
			}

			CollectionAssert.AreEquivalent(
				new[] { "Deserialize", "Populate", "Serialize" },
				MethodNames(typeof(ISerializer)));

			CollectionAssert.AreEquivalent(
				new[] { "DeserializeBlock", "PopulateBlock", "SerializeBlock" },
				MethodNames(typeof(IBlockSerializer)));

			CollectionAssert.AreEquivalent(
				new[] { "DeserializeAsync", "PopulateAsync", "SerializeAsync" },
				MethodNames(typeof(IAsyncSerializer)));

			CollectionAssert.AreEquivalent(
				new[] { "DeserializeBlockAsync", "PopulateBlockAsync", "SerializeBlockAsync" },
				MethodNames(typeof(IAsyncBlockSerializer)));

			Assert.AreEqual(2, Overloads(typeof(ISerializer), "Serialize").Length);
			Assert.AreEqual(2, Overloads(typeof(ISerializer), "Deserialize").Length);
			Assert.AreEqual(2, Overloads(typeof(ISerializer), "Populate").Length);
			Assert.AreEqual(2, Overloads(typeof(IBlockSerializer), "SerializeBlock").Length);
			Assert.AreEqual(2, Overloads(typeof(IAsyncBlockSerializer), "SerializeBlockAsync").Length);
		}

		[Test]
		public void SerializerSupportContracts_DeclareLifecycleAndMediumControls()
		{
			var commandStack = typeof(ISerializerWithCommandStack);

			CollectionAssert.AreEquivalent(new[] { "Modify", "New" }, MethodNames(commandStack));
			CollectionAssert.AreEquivalent(new[] { "CurrentCommand" }, PropertyNames(commandStack));
			Assert.AreEqual(typeof(ISerializationCommand), commandStack.GetProperty("CurrentCommand").PropertyType);
			Assert.AreEqual(typeof(ISerializationCommandBuilder), commandStack.GetMethod("New").ReturnType);
			Assert.AreEqual(typeof(ISerializationCommandBuilder), commandStack.GetMethod("Modify").ReturnType);

			var internalStack = typeof(ISerializerWithCommandStackInternal);

			CollectionAssert.AreEquivalent(
				new[] { "PopCommand", "PushCommand", "PushScopedCommand" },
				MethodNames(internalStack));
			Assert.AreEqual(typeof(bool), internalStack.GetMethod("PopCommand").ReturnType);
			Assert.AreEqual(typeof(IDisposable), internalStack.GetMethod("PushScopedCommand").ReturnType);

			CollectionAssert.AreEquivalent(
				new[]
				{
					"EnsureMediumFinalizedForDeserialization",
					"EnsureMediumFinalizedForSerialization",
					"EnsureMediumInitializedForDeserialization",
					"EnsureMediumInitializedForSerialization"
				},
				MethodNames(typeof(ISerializerWithMediumControls)));

			var ioDestination = typeof(IHasIODestination);

			CollectionAssert.AreEquivalent(
				new[] { "CreateIODestination", "EnsureIODestinationExists", "EraseIODestination", "IODestinationExists" },
				MethodNames(ioDestination));
			Assert.AreEqual(typeof(bool), ioDestination.GetMethod("IODestinationExists").ReturnType);
			Assert.AreEqual(typeof(void), ioDestination.GetMethod("CreateIODestination").ReturnType);

			var readWrite = typeof(IHasReadWriteControl);

			CollectionAssert.AreEquivalent(
				new[]
				{
					"FinalizeAppend", "FinalizeRead", "FinalizeReadAndWrite", "FinalizeWrite",
					"InitializeAppend", "InitializeRead", "InitializeReadAndWrite", "InitializeWrite"
				},
				MethodNames(readWrite));
			CollectionAssert.AreEquivalent(new[] { "SupportsSimultaneousReadAndWrite" }, PropertyNames(readWrite));
			Assert.AreEqual(typeof(bool), readWrite.GetProperty("SupportsSimultaneousReadAndWrite").PropertyType);
		}

		[Test]
		public void SerializationCommand_ExposesPipelineProperties()
		{
			var command = typeof(ISerializationCommand);

			CollectionAssert.AreEquivalent(
				new[] { "Arguments", "DataConverter", "FormatSerializer", "SerializationMedium", "Visitor" },
				PropertyNames(command));

			Assert.AreEqual(typeof(ISerializationVisitor), command.GetProperty("Visitor").PropertyType);
			Assert.AreEqual(typeof(IFormatSerializer), command.GetProperty("FormatSerializer").PropertyType);
			Assert.AreEqual(typeof(IDataConverter), command.GetProperty("DataConverter").PropertyType);
			Assert.AreEqual(typeof(ISerializationMedium), command.GetProperty("SerializationMedium").PropertyType);
			Assert.AreEqual(typeof(IMetadata), command.GetProperty("Arguments").PropertyType);

			foreach (var property in command.GetProperties())
			{
				Assert.IsTrue(property.CanRead && property.CanWrite, property.Name);
			}
		}

		[Test]
		public void CommandBuilder_DeclaresFluentCommandSurface()
		{
			var builder = typeof(ISerializationCommandBuilder);

			CollectionAssert.AreEquivalent(
				new[]
				{
					"AsBinaryFile", "AsCachedBytes", "AsCachedString", "AsMemoryStream", "AsMedium",
					"AsString", "AsTextFile", "BasedOnCurrentCommand", "Build", "BuildScoped",
					"EraseArguments", "EraseDataConverters", "EraseFormatSerializer", "EraseMedium",
					"EraseVisitor", "ModifyCommand", "NewCommand", "ToFormat", "ToRawObject",
					"ToSequentialBinary", "With", "WithAppend", "WithDataConverter", "WithEmbedding",
					"WithFallbackToSync", "WithPath", "WithReadWriteAccess", "WithVisitor", "Without"
				},
				MethodNames(builder));

			Assert.AreEqual(typeof(void), builder.GetMethod("Build").ReturnType);
			Assert.AreEqual(typeof(IDisposable), builder.GetMethod("BuildScoped").ReturnType);
			Assert.AreEqual(2, builder.GetMethod("With").GetGenericArguments().Length);
			Assert.AreEqual(1, builder.GetMethod("Without").GetGenericArguments().Length);
			Assert.AreEqual(
				typeof(ISerializerWithCommandStack),
				builder.GetMethod("Build").GetParameters()[0].ParameterType);
		}

		[Test]
		public void ArgumentContracts_DeclareMarkersAndCarriedValues()
		{
			var arguments = new[]
			{
				"IAppendArgument", "IBlockSerializationArgument", "IEmbeddingArgument",
				"IFallbackToSyncArgument", "IPathArgument", "IReadAndWriteAccessArgument",
				"ISequentialArgument", "ISourceByteArrayArgument"
			};

			foreach (var name in arguments)
			{
				Assert.IsTrue(Contract(name).IsInterface, name);
			}

			foreach (var marker in new[]
			{
				"IAppendArgument", "IBlockSerializationArgument", "IFallbackToSyncArgument",
				"IReadAndWriteAccessArgument", "ISequentialArgument"
			})
			{
				Assert.AreEqual(0, MethodNames(Contract(marker)).Length, marker);
				Assert.AreEqual(0, PropertyNames(Contract(marker)).Length, marker);
			}

			Assert.AreEqual(typeof(string), Contract("IPathArgument").GetProperty("Path").PropertyType);
			Assert.AreEqual(typeof(string), Contract("IEmbeddingArgument").GetProperty("InnerFormatId").PropertyType);
			Assert.AreEqual(typeof(byte[]), Contract("ISourceByteArrayArgument").GetProperty("Source").PropertyType);
		}

		[Test]
		public void FormatContracts_DeclareCapabilityFlagsAndSerializers()
		{
			CollectionAssert.AreEquivalent(
				new[]
				{
					"CanHandleCollections", "CanHandleDateTime", "CanHandleNull",
					"CanHandleObjects", "CanHandleTypes", "IsSequential"
				},
				PropertyNames(typeof(IFormat)));

			foreach (var property in typeof(IFormat).GetProperties())
			{
				Assert.AreEqual(typeof(bool), property.PropertyType, property.Name);
			}

			Assert.AreEqual(0, MethodNames(typeof(IBinaryFormat)).Length);
			Assert.AreEqual(0, MethodNames(typeof(IStringFormat)).Length);

			var serializers = new[]
			{
				typeof(IFormatSerializer), typeof(IBlockFormatSerializer),
				typeof(IAsyncFormatSerializer), typeof(IAsyncBlockFormatSerializer)
			};

			foreach (var serializer in serializers)
			{
				Assert.IsTrue(serializer.IsInterface, serializer.FullName);
				Assert.Contains(typeof(IFormat), serializer.GetInterfaces());
			}

			CollectionAssert.AreEquivalent(
				new[] { "Deserialize", "Populate", "Serialize" },
				MethodNames(typeof(IFormatSerializer)));
			CollectionAssert.AreEquivalent(
				new[] { "DeserializeBlock", "PopulateBlock", "SerializeBlock" },
				MethodNames(typeof(IBlockFormatSerializer)));
			CollectionAssert.AreEquivalent(
				new[] { "DeserializeAsync", "PopulateAsync", "SerializeAsync" },
				MethodNames(typeof(IAsyncFormatSerializer)));
			CollectionAssert.AreEquivalent(
				new[] { "DeserializeBlockAsync", "PopulateBlockAsync", "SerializeBlockAsync" },
				MethodNames(typeof(IAsyncBlockFormatSerializer)));

			CollectionAssert.AreEquivalent(
				new[] { "TryGetSurrogateType", "TryMapFromSurrogate", "TryMapToSurrogate" },
				MethodNames(typeof(IFormatWithSurrogates)));
		}

		[Test]
		public void MediumContracts_DeclareReadWriteAppendSurfaces()
		{
			CollectionAssert.AreEquivalent(
				new[] { "Append", "Read", "Write" },
				MethodNames(typeof(ISerializationMedium)));
			CollectionAssert.AreEquivalent(
				new[] { "AppendBlock", "ReadBlock", "WriteBlock" },
				MethodNames(typeof(IBlockSerializationMedium)));
			CollectionAssert.AreEquivalent(
				new[] { "AppendAsync", "ReadAsync", "WriteAsync" },
				MethodNames(typeof(IAsyncSerializationMedium)));
			CollectionAssert.AreEquivalent(
				new[] { "AppendBlockAsync", "ReadBlockAsync", "WriteBlockAsync" },
				MethodNames(typeof(IAsyncBlockSerializationMedium)));

			foreach (var name in new[] { "Append", "Read", "Write" })
			{
				Assert.AreEqual(2, Overloads(typeof(ISerializationMedium), name).Length, name);
			}

			var withStream = typeof(IMediumWithStream);

			CollectionAssert.AreEquivalent(
				new[] { "CurrentMode", "Stream", "StreamOpen" },
				PropertyNames(withStream));
			Assert.AreEqual(typeof(Stream), withStream.GetProperty("Stream").PropertyType);
			Assert.AreEqual(typeof(bool), withStream.GetProperty("StreamOpen").PropertyType);
			Assert.AreEqual(typeof(EStreamMode), withStream.GetProperty("CurrentMode").PropertyType);

			Assert.AreEqual(2, Overloads(typeof(IMediumWithTypeFilter), "AllowsType").Length);
		}

		[Test]
		public void EnumContracts_DeclareFlagAndStreamModeValues()
		{
			var bufferRules = typeof(EBufferRulesOfOperation);

			Assert.IsTrue(bufferRules.IsEnum);
			Assert.IsTrue(Attribute.IsDefined(bufferRules, typeof(FlagsAttribute)));

			Assert.AreEqual(0, (int)EBufferRulesOfOperation.NONE);
			Assert.AreEqual(1, (int)EBufferRulesOfOperation.REWIND_TO_POSITION_AFTER_COMPLETION);
			Assert.AreEqual(2, (int)EBufferRulesOfOperation.REWIND_TO_START_AFTER_COMPLETION);
			Assert.AreEqual(4, (int)EBufferRulesOfOperation.FLUSH_AFTER_COMPLETION);
			Assert.AreEqual(8, (int)EBufferRulesOfOperation.FINALIZE_AFTER_COMPLETION);
			Assert.AreEqual(16, (int)EBufferRulesOfOperation.ADJUST_BUFFER_SIZE_TO_CONTENTS);
			Assert.AreEqual(32, (int)EBufferRulesOfOperation.FAIL_IF_BUFFER_SIZE_MISMATCHED);

			Assert.IsFalse(Attribute.IsDefined(typeof(EStreamMode), typeof(FlagsAttribute)));

			Assert.AreEqual(0, (int)EStreamMode.NONE);
			Assert.AreEqual(1, (int)EStreamMode.READ);
			Assert.AreEqual(2, (int)EStreamMode.WRITE);
			Assert.AreEqual(3, (int)EStreamMode.APPEND);
			Assert.AreEqual(4, (int)EStreamMode.READ_WRITE);
		}

		[Test]
		public void DataConversionContracts_DeclareConverterSurfaces()
		{
			CollectionAssert.AreEquivalent(
				new[] { "ConvertAndAppend", "ConvertAndWrite", "ReadAndConvert" },
				MethodNames(typeof(IDataConverter)));
			CollectionAssert.AreEquivalent(
				new[] { "ConvertAndAppendBlock", "ConvertAndWriteBlock", "ReadAndConvertBlock" },
				MethodNames(typeof(IBlockDataConverter)));
			CollectionAssert.AreEquivalent(
				new[] { "ConvertAndAppendAsync", "ConvertAndWriteAsync", "ReadAndConvertAsync" },
				MethodNames(typeof(IAsyncDataConverter)));
			CollectionAssert.AreEquivalent(
				new[] { "ConvertAndAppendBlockAsync", "ConvertAndWriteBlockAsync", "ReadAndConvertBlockAsync" },
				MethodNames(typeof(IAsyncBlockDataConverter)));

			foreach (var name in new[] { "ConvertAndAppend", "ConvertAndWrite", "ReadAndConvert" })
			{
				Assert.AreEqual(2, Overloads(typeof(IDataConverter), name).Length, name);
			}

			var descriptor = typeof(IDataConverterDescriptor);

			CollectionAssert.AreEquivalent(new[] { "AcceptsInput", "Describe" }, MethodNames(descriptor));
			CollectionAssert.AreEquivalent(new[] { "OutputType" }, PropertyNames(descriptor));
			Assert.AreEqual(typeof(Type), descriptor.GetProperty("OutputType").PropertyType);
			Assert.AreEqual(typeof(string), descriptor.GetMethod("Describe").ReturnType);

			Assert.AreEqual(
				typeof(IDataConverter),
				typeof(IDataConverterWrapper).GetProperty("Inner").PropertyType);
		}

		[Test]
		public void VisitorContracts_DeclareCanVisitAndVisitSurfaces()
		{
			CollectionAssert.AreEquivalent(
				new[] { "CanVisit", "VisitLoad", "VisitPopulate", "VisitSave" },
				MethodNames(typeof(ISerializationVisitor)));
			CollectionAssert.AreEquivalent(
				new[] { "CanVisit", "VisitLoadBlock", "VisitPopulateBlock", "VisitSaveBlock" },
				MethodNames(typeof(IBlockSerializationVisitor)));
			CollectionAssert.AreEquivalent(
				new[] { "CanVisit", "VisitLoadAsync", "VisitPopulateAsync", "VisitSaveAsync" },
				MethodNames(typeof(IAsyncSerializationVisitor)));
			CollectionAssert.AreEquivalent(
				new[] { "CanVisit", "VisitLoadBlockAsync", "VisitPopulateBlockAsync", "VisitSaveBlockAsync" },
				MethodNames(typeof(IAsyncBlockSerializationVisitor)));

			foreach (var visitor in new[]
			{
				typeof(ISerializationVisitor), typeof(IBlockSerializationVisitor),
				typeof(IAsyncSerializationVisitor), typeof(IAsyncBlockSerializationVisitor)
			})
			{
				Assert.AreEqual(2, Overloads(visitor, "CanVisit").Length, visitor.FullName);
			}

			CollectionAssert.AreEquivalent(
				new[] { "AcceptPopulate", "AcceptSave" },
				MethodNames(typeof(ISerializationVisitable)));
			CollectionAssert.AreEquivalent(
				new[] { "AcceptPopulateBlock", "AcceptSaveBlock" },
				MethodNames(typeof(IBlockSerializationVisitable)));
			CollectionAssert.AreEquivalent(
				new[] { "AcceptPopulateAsync", "AcceptSaveAsync" },
				MethodNames(typeof(IAsyncSerializationVisitable)));
			CollectionAssert.AreEquivalent(
				new[] { "AcceptPopulateBlockAsync", "AcceptSaveBlockAsync" },
				MethodNames(typeof(IAsyncBlockSerializationVisitable)));

			Assert.AreEqual(
				typeof(bool),
				typeof(ISerializationVisitor).GetMethod("CanVisit", new[] { typeof(Type), typeof(object) }).ReturnType);
		}

		[Test]
		public void ContextStructs_CarryPipelineFields()
		{
			var dataConversion = typeof(DataConversionContext);

			Assert.IsTrue(dataConversion.IsValueType);
			CollectionAssert.AreEquivalent(new[] { "Arguments", "Medium" }, FieldNames(dataConversion));
			Assert.AreEqual(typeof(ISerializationMedium), dataConversion.GetField("Medium").FieldType);
			Assert.AreEqual(typeof(IReadOnlyMetadata), dataConversion.GetField("Arguments").FieldType);

			var format = typeof(FormatContext);

			Assert.IsTrue(format.IsValueType);
			CollectionAssert.AreEquivalent(new[] { "Arguments", "DataConverter", "Medium" }, FieldNames(format));
			Assert.AreEqual(typeof(IDataConverter), format.GetField("DataConverter").FieldType);
			Assert.AreEqual(typeof(ISerializationMedium), format.GetField("Medium").FieldType);
			Assert.AreEqual(typeof(IReadOnlyMetadata), format.GetField("Arguments").FieldType);
		}

		[Test]
		public void DtoContracts_CarrySerializableMembers()
		{
			var keyValuePair = typeof(KeyValuePairDTO);

			Assert.IsFalse(keyValuePair.IsValueType);
			Assert.IsTrue(Attribute.IsDefined(keyValuePair, typeof(SerializableAttribute)));
			CollectionAssert.AreEquivalent(
				new[] { "Key", "KeyTypeName", "Value", "ValueTypeName" },
				FieldNames(keyValuePair));
			Assert.AreEqual(typeof(object), keyValuePair.GetField("Key").FieldType);
			Assert.AreEqual(typeof(object), keyValuePair.GetField("Value").FieldType);
			Assert.AreEqual(typeof(string), keyValuePair.GetField("KeyTypeName").FieldType);
			Assert.AreEqual(typeof(string), keyValuePair.GetField("ValueTypeName").FieldType);

			var repository = typeof(RepositoryDTO);

			Assert.IsTrue(Attribute.IsDefined(repository, typeof(SerializableAttribute)));
			CollectionAssert.AreEquivalent(
				new[] { "Entries", "KeyTypeName", "ValueTypeName" },
				FieldNames(repository));
			Assert.AreEqual(typeof(KeyValuePairDTO[]), repository.GetField("Entries").FieldType);

			var embedded = typeof(IEmbeddedKeyValuePair);

			CollectionAssert.AreEquivalent(new[] { "Key", "Value" }, PropertyNames(embedded));
			Assert.AreEqual(typeof(string), embedded.GetProperty("Key").PropertyType);
			Assert.AreEqual(typeof(string), embedded.GetProperty("Value").PropertyType);
		}

		[Test]
		public void FactoryAndUtilityContracts_DeclareExpectedSurface()
		{
			var factory = typeof(ISerializationCommandFactory);

			CollectionAssert.AreEquivalent(
				new[]
				{
					"BuildBinaryFileMedium", "BuildCachedBytesMedium", "BuildCachedStringMedium",
					"BuildMediumFacade", "BuildMemoryStreamMedium", "BuildRawObjectSerializer",
					"BuildRootSerializerVisitor", "BuildSequentialBinaryFormatSerializer",
					"BuildStringMedium", "BuildTextFileMedium"
				},
				MethodNames(factory));

			Assert.AreEqual(typeof(IFormatSerializer), factory.GetMethod("BuildRawObjectSerializer").ReturnType);
			Assert.AreEqual(typeof(ISerializationMedium), factory.GetMethod("BuildMemoryStreamMedium").ReturnType);
			Assert.AreEqual(typeof(ISerializationVisitor), factory.GetMethod("BuildRootSerializerVisitor").ReturnType);
			Assert.AreEqual(typeof(IDataConverter), factory.GetMethod("BuildMediumFacade").ReturnType);

			var resolver = typeof(ITypeResolver);

			CollectionAssert.AreEquivalent(new[] { "Register", "Resolve" }, MethodNames(resolver));
			Assert.AreEqual(2, Overloads(resolver, "Resolve").Length);
			Assert.AreEqual(typeof(string), resolver.GetMethod("Resolve", new[] { typeof(Type) }).ReturnType);
			Assert.AreEqual(typeof(Type), resolver.GetMethod("Resolve", new[] { typeof(string) }).ReturnType);

			Assert.AreEqual(typeof(string), typeof(IPathSettings).GetProperty("FullPath").PropertyType);
		}

		[Test]
		public void Contracts_AreImplementableThroughTheDeclaredSurface()
		{
			IDataConverter converter = new IdentityConverter();

			Assert.IsTrue(converter.ConvertAndWrite(new DataConversionContext(null, null), 42));
			Assert.IsTrue(converter.ReadAndConvert(new DataConversionContext(null, null), out int value));
			Assert.AreEqual(0, value);

			ITypeResolver resolver = new AliasResolver();

			resolver.Register("int", typeof(int));

			Assert.AreEqual("int", resolver.Resolve(typeof(int)));
			Assert.AreEqual(typeof(int), resolver.Resolve("int"));

			IPathSettings settings = new PathSettings("root");

			Assert.AreEqual("root", settings.FullPath);
		}

		private sealed class IdentityConverter : IDataConverter
		{
			public bool ReadAndConvert<TValue>(DataConversionContext context, out TValue value)
			{
				value = default;

				return true;
			}

			public bool ReadAndConvert(DataConversionContext context, Type valueType, out object valueObject)
			{
				valueObject = null;

				return true;
			}

			public bool ConvertAndWrite<TValue>(DataConversionContext context, TValue value) => true;

			public bool ConvertAndWrite(DataConversionContext context, Type valueType, object valueObject) => true;

			public bool ConvertAndAppend<TValue>(DataConversionContext context, TValue value) => true;

			public bool ConvertAndAppend(DataConversionContext context, Type valueType, object valueObject) => true;
		}

		private sealed class AliasResolver : ITypeResolver
		{
			private readonly System.Collections.Generic.Dictionary<string, Type> aliases =
				new System.Collections.Generic.Dictionary<string, Type>();

			public string Resolve(Type type)
			{
				foreach (var pair in aliases)
				{
					if (pair.Value == type)
					{
						return pair.Key;
					}
				}

				return null;
			}

			public Type Resolve(string typeName)
			{
				return aliases.TryGetValue(typeName, out var type) ? type : null;
			}

			public void Register(string alias, Type type)
			{
				aliases[alias] = type;
			}
		}

		private sealed class PathSettings : IPathSettings
		{
			public PathSettings(string fullPath)
			{
				FullPath = fullPath;
			}

			public string FullPath { get; }
		}
	}
}

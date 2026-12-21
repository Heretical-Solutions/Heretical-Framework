using System;

using HereticalSolutions.Builders;
using HereticalSolutions.Logging;

using HereticalSolutions.Persistence.Factories;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Builders
{
	/// <summary>
	/// Fluent builder for serialization commands. Deferred delegates build the
	/// format/converter/medium at <see cref="Build"/> time so configuration
	/// order is flexible (e.g. path settings can be applied after the medium is
	/// chosen). <see cref="BuildScoped"/> pushes the command and returns an
	/// <see cref="IDisposable"/> scope that pops it on disposal.
	/// </summary>
	public class SerializationCommandBuilder
		: ABuilder<SerializationCommandBuilderContext>,
	  ISerializationCommandBuilder
	{
		private readonly ISerializationCommandFactory persistenceFactory;

		private readonly ILogger logger;

		public SerializationCommandBuilder(
			ISerializationCommandFactory persistenceFactory,
			ILogger logger)
		{
			this.persistenceFactory = persistenceFactory;

			this.logger = logger;

			context = CreateContext();
		}

		private SerializationCommandBuilderContext CreateContext()
		{
			return new SerializationCommandBuilderContext
			{
				Logger = logger
			};
		}

		/// <summary>
		/// Re-creates the context if a previous Build()/BuildScoped() cleaned it up
		/// (the builder is reusable across commands).
		/// </summary>
		private void EnsureContext()
		{
			if (context == null)
			{
				context = CreateContext();
			}
		}

		#region Command lifecycle

		/// <summary>Starts a fresh command.</summary>
		public ISerializationCommandBuilder NewCommand()
		{
			EnsureContext();

			context.SerializationCommand = new SerializationCommand();

			context.DeferredBuildFormatSerializerDelegate = null;

			context.DeferredBuildDataConverterDelegate = null;

			context.DeferredBuildSerializationMediumDelegate = null;

			return this;
		}

		/// <summary>Starts building a modification of an existing command.</summary>
		public ISerializationCommandBuilder ModifyCommand(
			ISerializationCommand existingCommand)
		{
			EnsureContext();

			context.SerializationCommand = new SerializationCommand
			{
				Visitor = existingCommand.Visitor,
				FormatSerializer = existingCommand.FormatSerializer,
				DataConverter = existingCommand.DataConverter,
				SerializationMedium = existingCommand.SerializationMedium,
				Arguments = existingCommand.Arguments
			};

			context.DeferredBuildFormatSerializerDelegate = null;

			context.DeferredBuildDataConverterDelegate = null;

			context.DeferredBuildSerializationMediumDelegate = null;

			return this;
		}

		/// <summary>Starts a new command copying the serializer's current command.</summary>
		public ISerializationCommandBuilder BasedOnCurrentCommand(
			ISerializerWithCommandStack serializer)
		{
			return ModifyCommand(serializer.CurrentCommand);
		}

		#endregion

		#region Visitor

		/// <summary>Sets the root visitor (replaces; no merging yet).</summary>
		public ISerializationCommandBuilder WithVisitor(
			ISerializationVisitor visitor,
			bool overwrite = false)
		{
			if (!overwrite
				&& context.SerializationCommand.Visitor != null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"VISITOR IS ALREADY PRESENT. PLEASE REMOVE IT BEFORE ADDING A NEW ONE"));
			}

			context.SerializationCommand.Visitor = visitor;

			return this;
		}

		/// <summary>Clears the visitor (the default root visitor is used at Build()).</summary>
		public ISerializationCommandBuilder EraseVisitor()
		{
			context.SerializationCommand.Visitor = null;

			return this;
		}

		#endregion

		#region Format

		/// <summary>Uses the Raw passthrough format.</summary>
		public ISerializationCommandBuilder ToRawObject()
		{
			EnsureNoDeferredFormat();

			context.DeferredBuildFormatSerializerDelegate = () =>
			{
				EnsureNoFormat();

				context.SerializationCommand.FormatSerializer =
					persistenceFactory.BuildRawObjectSerializer();
			};

			return this;
		}

		/// <summary>Uses the sequential binary format (member-by-member stream IO).</summary>
		public ISerializationCommandBuilder ToSequentialBinary()
		{
			EnsureNoDeferredFormat();

			context.DeferredBuildFormatSerializerDelegate = () =>
			{
				EnsureNoFormat();

				context.SerializationCommand.FormatSerializer =
					persistenceFactory.BuildSequentialBinaryFormatSerializer();
			};

			return this;
		}

		/// <summary>Uses a format built by a caller-provided factory delegate.</summary>
		public ISerializationCommandBuilder ToFormat(
			Func<IFormatSerializer> formatFactory)
		{
			EnsureNoDeferredFormat();

			context.DeferredBuildFormatSerializerDelegate = () =>
			{
				EnsureNoFormat();

				context.SerializationCommand.FormatSerializer = formatFactory();
			};

			return this;
		}

		/// <summary>Clears the format (Raw is the default at Build()).</summary>
		public ISerializationCommandBuilder EraseFormatSerializer()
		{
			context.SerializationCommand.FormatSerializer = null;

			context.DeferredBuildFormatSerializerDelegate = null;

			return this;
		}

		#endregion

		#region Data converter

		/// <summary>Adds a converter to the chain (wrapping the current head).</summary>
		public ISerializationCommandBuilder WithDataConverter(
			Func<IDataConverter, IDataConverter> converterWrapperFactory)
		{
			var previousDelegate = context.DeferredBuildDataConverterDelegate;

			context.DeferredBuildDataConverterDelegate = () =>
			{
				previousDelegate?.Invoke();

				context.SerializationCommand.DataConverter =
					converterWrapperFactory(
						context.SerializationCommand.DataConverter);
			};

			return this;
		}

		/// <summary>Clears the converter chain (MediumFacade is the default at Build()).</summary>
		public ISerializationCommandBuilder EraseDataConverters()
		{
			context.SerializationCommand.DataConverter = null;

			context.DeferredBuildDataConverterDelegate = null;

			return this;
		}

		#endregion

		#region Medium

		/// <summary>Uses a medium built by a caller-provided factory delegate.</summary>
		public ISerializationCommandBuilder AsMedium(
			Func<ISerializationMedium> mediumFactory)
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium = mediumFactory();
			};

			return this;
		}

		/// <summary>Uses a string-variable medium (delegate get/set).</summary>
		public ISerializationCommandBuilder AsString(
			Func<string> valueGetter,
			Action<string> valueSetter)
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildStringMedium(
						valueGetter,
						valueSetter);
			};

			return this;
		}

		/// <summary>Uses a cached string medium.</summary>
		public ISerializationCommandBuilder AsCachedString()
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildCachedStringMedium();
			};

			return this;
		}

		/// <summary>Uses a cached byte[] medium.</summary>
		public ISerializationCommandBuilder AsCachedBytes()
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildCachedBytesMedium();
			};

			return this;
		}

		/// <summary>Uses a text file medium (path applied from arguments at Build()).</summary>
		public ISerializationCommandBuilder AsTextFile()
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildTextFileMedium(
						ResolvePath());
			};

			return this;
		}

		/// <summary>Uses a binary file medium (path applied from arguments at Build()).</summary>
		public ISerializationCommandBuilder AsBinaryFile()
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildBinaryFileMedium(
						ResolvePath());
			};

			return this;
		}

		/// <summary>Uses a memory stream medium.</summary>
		public ISerializationCommandBuilder AsMemoryStream()
		{
			EnsureNoDeferredMedium();

			context.DeferredBuildSerializationMediumDelegate = () =>
			{
				EnsureNoMedium();

				context.SerializationCommand.SerializationMedium =
					persistenceFactory.BuildMemoryStreamMedium();
			};

			return this;
		}

		/// <summary>Clears the medium.</summary>
		public ISerializationCommandBuilder EraseMedium()
		{
			context.SerializationCommand.SerializationMedium = null;

			context.DeferredBuildSerializationMediumDelegate = null;

			return this;
		}

		#endregion

		#region Arguments

		/// <summary>Sets the target file path (applied to file mediums at Build()).</summary>
		public ISerializationCommandBuilder WithPath(
			string path)
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<IPathArgument>(
				new PathArgument(path));

			return this;
		}

		/// <summary>Marks the operation as append.</summary>
		public ISerializationCommandBuilder WithAppend()
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<IAppendArgument>(
				new AppendArgument());

			return this;
		}

		/// <summary>Marks the operation as read+write.</summary>
		public ISerializationCommandBuilder WithReadWriteAccess()
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<IReadAndWriteAccessArgument>(
				new ReadAndWriteAccessArgument());

			return this;
		}

		/// <summary>Allows fallback to the sync pipeline when a component lacks async support.</summary>
		public ISerializationCommandBuilder WithFallbackToSync()
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<IFallbackToSyncArgument>(
				new FallbackToSyncArgument());

			return this;
		}

		/// <summary>Requests nested-format embedding.</summary>
		public ISerializationCommandBuilder WithEmbedding(
			string innerFormatId)
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<IEmbeddingArgument>(
				new EmbeddingArgument(innerFormatId));

			return this;
		}

		/// <summary>Adds a custom argument.</summary>
		public ISerializationCommandBuilder With<TInterface, TArgument>(
			TArgument argument)
			where TArgument : class, TInterface
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Set<TInterface>(
				argument);

			return this;
		}

		/// <summary>Removes an argument by interface type.</summary>
		public ISerializationCommandBuilder Without<TInterface>()
		{
			context.EnsureArgumentsExist();

			context.SerializationCommand.Arguments.Remove<TInterface>();

			return this;
		}

		/// <summary>Clears all arguments.</summary>
		public ISerializationCommandBuilder EraseArguments()
		{
			context.SerializationCommand.Arguments = null;

			return this;
		}

		#endregion

		#region Build

		/// <summary>Assembles the command and pushes it onto the serializer's stack.</summary>
		public void Build(
			ISerializerWithCommandStack serializer)
		{
			AssembleContext();

			var serializerInternal = (ISerializerWithCommandStackInternal)serializer;

			serializerInternal.PushCommand(
				context.SerializationCommand);

			Cleanup();
		}

		/// <summary>
		/// Assembles the command, pushes it, and returns an
		/// <see cref="IDisposable"/> scope that pops it on dispose.
		/// </summary>
		public IDisposable BuildScoped(
			ISerializerWithCommandStack serializer)
		{
			AssembleContext();

			var serializerInternal = (ISerializerWithCommandStackInternal)serializer;

			var scope = serializerInternal.PushScopedCommand(
				context.SerializationCommand);

			Cleanup();

			return scope;
		}

		private void AssembleContext()
		{
			if (context.SerializationCommand == null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"SERIALIZER CONTEXT MISSING. CALL NewCommand() FIRST"));
			}

			context.EnsureArgumentsExist();

			context.DeferredBuildSerializationMediumDelegate?.Invoke();

			context.DeferredBuildFormatSerializerDelegate?.Invoke();

			if (context.SerializationCommand.FormatSerializer == null)
			{
				context.SerializationCommand.FormatSerializer =
					persistenceFactory.BuildRawObjectSerializer();
			}

			if (context.DeferredBuildDataConverterDelegate != null)
			{
				context.SerializationCommand.DataConverter =
					persistenceFactory.BuildMediumFacade();

				context.DeferredBuildDataConverterDelegate();
			}

			if (context.SerializationCommand.DataConverter == null)
			{
				context.SerializationCommand.DataConverter =
					persistenceFactory.BuildMediumFacade();
			}

			if (context.SerializationCommand.SerializationMedium == null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"SERIALIZATION MEDIUM MISSING. PLEASE SPECIFY A MEDIUM BEFORE BUILDING"));
			}

			if (context.SerializationCommand.Visitor == null)
			{
				context.SerializationCommand.Visitor =
					persistenceFactory.BuildRootSerializerVisitor();
			}

			ValidateFormatMediumCompatibility();
		}

		/// <summary>
		/// Validates format ↔ converter ↔ medium pairing:
		/// text format → binary medium requires a string-fallback converter;
		/// binary format → string medium requires a byte[]-fallback; Raw format
		/// requires a medium that accepts the value type directly. Errors name
		/// the broken link.
		/// </summary>
		private void ValidateFormatMediumCompatibility()
		{
			var format = context.SerializationCommand.FormatSerializer;

			var medium = context.SerializationCommand.SerializationMedium;

			var converter = context.SerializationCommand.DataConverter;

			bool mediumAcceptsString =
				medium is IMediumWithTypeFilter typeFilter
				&& typeFilter.AllowsType(typeof(string));

			bool mediumAcceptsBytes =
				medium is IMediumWithTypeFilter typeFilter2
					? typeFilter2.AllowsType(typeof(byte[]))
					: medium is IMediumWithStream;

			bool hasStringFallback = HasConverterOfType("StringFallbackConverter");

			bool hasByteArrayFallback = HasConverterOfType("ByteArrayFallbackConverter");

			if (format is IStringFormat)
			{
				if (!mediumAcceptsString && !hasStringFallback)
				{
					throw new Exception(
						logger.TryFormatException(
							GetType(),
							$"INCOMPATIBLE FORMAT AND MEDIUM: text format '{format.GetType().Name}' produces strings, "
							+ $"but medium '{medium.GetType().Name}' does not accept strings. "
							+ $"Use a string-compatible medium or add a string-fallback converter"));
				}
			}
			else if (format is IBinaryFormat && !format.IsSequential)
			{
				if (!mediumAcceptsBytes && !hasByteArrayFallback)
				{
					throw new Exception(
						logger.TryFormatException(
							GetType(),
							$"INCOMPATIBLE FORMAT AND MEDIUM: binary format '{format.GetType().Name}' produces byte[], "
							+ $"but medium '{medium.GetType().Name}' does not accept byte[]. "
							+ $"Use a byte-compatible medium or add a byte[]-fallback converter"));
				}
			}
		}

		private bool HasConverterOfType(
			string converterTypeName)
		{
			var current = context.SerializationCommand.DataConverter;

			while (current != null)
			{
				if (current.GetType().Name == converterTypeName)
				{
					return true;
				}

				// Walk wrapper chain via the descriptor's inner reference if present
				if (current is IDataConverterWrapper wrapper)
				{
					current = wrapper.Inner;
				}
				else
				{
					break;
				}
			}

			return false;
		}

		#endregion

		#region Guards

		private void EnsureNoDeferredFormat()
		{
			if (context.DeferredBuildFormatSerializerDelegate != null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FORMAT SERIALIZER IS ALREADY PRESENT. PLEASE REMOVE IT BEFORE ADDING A NEW ONE"));
			}
		}

		private void EnsureNoFormat()
		{
			if (context.SerializationCommand.FormatSerializer != null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"FORMAT SERIALIZER IS ALREADY PRESENT. PLEASE REMOVE IT BEFORE ADDING A NEW ONE"));
			}
		}

		private void EnsureNoDeferredMedium()
		{
			if (context.DeferredBuildSerializationMediumDelegate != null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"SERIALIZATION MEDIUM IS ALREADY PRESENT. PLEASE REMOVE IT BEFORE ADDING A NEW ONE"));
			}
		}

		private void EnsureNoMedium()
		{
			if (context.SerializationCommand.SerializationMedium != null)
			{
				throw new Exception(
					logger.TryFormatException(
						GetType(),
						"SERIALIZATION MEDIUM IS ALREADY PRESENT. PLEASE REMOVE IT BEFORE ADDING A NEW ONE"));
			}
		}

		private string ResolvePath()
		{
			context.EnsureArgumentsExist();

			if (context.SerializationCommand.Arguments.TryGet<IPathArgument>(out var pathArgument))
			{
				return pathArgument.Path;
			}

			throw new Exception(
				logger.TryFormatException(
					GetType(),
					"PATH MISSING. CALL WithPath() BEFORE BUILDING A FILE MEDIUM"));
		}

		#endregion
	}
}

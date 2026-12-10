using System;

using HereticalSolutions.Logging;

// Type aliases shorten the fully qualified references used throughout this file.

namespace HereticalSolutions.Persistence.Visitors
{
	/// <summary>
	/// Embedding visitor: serializes a value by pushing
	/// a scoped child command — format swapped per <see cref="IEmbeddingArgument"/>,
	/// medium swapped to a cached string medium — then writes the resulting string
	/// to the outer medium as a single value. Read mirrors. This is the
	/// command-stack pattern the architecture was designed for: cleanup is
	/// guaranteed because the scope is <see cref="IDisposable"/>.
	/// </summary>
	/// <remarks>
	/// Activates when the current command carries <see cref="IEmbeddingArgument"/>.
	/// The inner format is resolved from the argument's identifier by the factory
	/// (formats register their identifiers there).
	/// </remarks>
	public partial class EmbeddingVisitor
		: ISerializationVisitor
	{
		private readonly Func<string, IFormatSerializer> innerFormatResolver;

		private readonly ILogger logger;

		public EmbeddingVisitor(
			Func<string, IFormatSerializer> innerFormatResolver,
			ILogger logger = null)
		{
			this.innerFormatResolver = innerFormatResolver;

			this.logger = logger;
		}

		#region ISerializationVisitor

		#region CanVisit

		/// <inheritdoc/>
		public bool CanVisit<TVisitable>(
			TVisitable visitable)
		{
			return CanVisit(
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool CanVisit(
			Type visitableType,
			object visitableObject)
		{
			// Activates only when the current command requests embedding.
			// CanVisit has no serializer access (v2 ruling), so the activation
			// check happens in the Visit methods; CanVisit returns true and the
			// root visitor orders this visitor before the default.
			return true;
		}

		#endregion

		#region VisitSave

		/// <inheritdoc/>
		public bool VisitSave<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitSave(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitSave(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			var command = serializer.CurrentCommand;

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return false; // not an embedding operation — let the chain continue
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return false;
			}

			// Serialize the value into a cached string under the inner format
			string embeddedPayload = null;

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>() // prevent infinite re-embedding
				.BuildScoped(serializer))
			{
				if (!serializer.Serialize(
					visitableType,
					visitableObject))
				{
					return false;
				}

				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				embeddedPayload = cachedMedium?.Value;
			}

			if (embeddedPayload == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"EMBEDDING PRODUCED NO PAYLOAD FOR TYPE: {visitableType.Name}");

				return false;
			}

			// Write the payload to the outer medium as one string value
			return serializer.Serialize<string>(embeddedPayload);
		}

		#endregion

		#region VisitLoad

		/// <inheritdoc/>
		public bool VisitLoad<TVisitable>(
			ISerializer serializer,
			out TVisitable visitable)
		{
			var result = VisitLoad(
				serializer,
				typeof(TVisitable),
				out var visitableObject);

			visitable = result
				? (TVisitable)visitableObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool VisitLoad(
			ISerializer serializer,
			Type visitableType,
			out object visitableObject)
		{
			visitableObject = default;

			var command = serializer.CurrentCommand;

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return false;
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return false;
			}

			// Read the payload string from the outer medium
			if (!serializer.Deserialize<string>(out var embeddedPayload))
			{
				return false;
			}

			// Deserialize the value from the payload under the inner format
			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				if (cachedMedium == null)
				{
					return false;
				}

				cachedMedium.Value = embeddedPayload;

				return serializer.Deserialize(
					visitableType,
					out visitableObject);
			}
		}

		#endregion

		#region VisitPopulate

		/// <inheritdoc/>
		public bool VisitPopulate<TVisitable>(
			ISerializer serializer,
			TVisitable visitable)
		{
			return VisitPopulate(
				serializer,
				typeof(TVisitable),
				visitable);
		}

		/// <inheritdoc/>
		public bool VisitPopulate(
			ISerializer serializer,
			Type visitableType,
			object visitableObject)
		{
			var command = serializer.CurrentCommand;

			if (!(command.Arguments?.Has<IEmbeddingArgument>() ?? false))
			{
				return false;
			}

			var embeddingArgument = command.Arguments.Get<IEmbeddingArgument>();

			var innerFormat = innerFormatResolver?.Invoke(
				embeddingArgument.InnerFormatId);

			if (innerFormat == null)
			{
				logger?
					.Prepare(
						GetType(),
						ESeverity.ERROR)
					.LogError(
						$"UNKNOWN INNER FORMAT ID: {embeddingArgument.InnerFormatId}");

				return false;
			}

			if (!serializer.Deserialize<string>(out var embeddedPayload))
			{
				return false;
			}

			using (var scope = serializer
				.New()
				.BasedOnCurrentCommand(serializer)
				.ToFormat(() => innerFormat)
				.AsCachedString()
				.Without<IEmbeddingArgument>()
				.BuildScoped(serializer))
			{
				var cachedMedium = serializer
					.CurrentCommand
					.SerializationMedium as CachedStringMedium;

				if (cachedMedium == null)
				{
					return false;
				}

				cachedMedium.Value = embeddedPayload;

				return serializer.Populate(
					visitableType,
					visitableObject);
			}
		}

		#endregion

		#endregion
	}
}

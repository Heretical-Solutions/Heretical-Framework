using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Processing.Importers
{
	/// <summary>
	/// Importer registry: extension dispatch + Probe-based disambiguation +
	/// an explicit fallback slot. The <see cref="FallbackImporter"/> property
	/// receives sources no registered importer claims.
	/// </summary>
	public sealed class AssetImporterRegistry
	{
		/// <summary>Header bytes sampled for <see cref="IAssetImporter.Probe"/>.</summary>
		public const int ProbeHeaderLength = 64;

		private readonly List<IAssetImporter> importers = new List<IAssetImporter>();

		private readonly Dictionary<string, List<IAssetImporter>> byExtension
			= new Dictionary<string, List<IAssetImporter>>(StringComparer.Ordinal);

		private IAssetImporter fallbackImporter;

		/// <summary>All registered importers, in registration order.</summary>
		public IReadOnlyList<IAssetImporter> Importers
		{
			get { return importers; }
		}

		/// <summary>
		/// The fallback importer slot: receives sources no registered importer
		/// claims. Conventionally a <see cref="RawImporter"/> (Raw capability);
		/// when unset, importing an unknown extension throws
		/// <see cref="AssetImporterException"/> instead of guessing.
		/// </summary>
		public IAssetImporter FallbackImporter
		{
			get { return fallbackImporter; }
			set { fallbackImporter = value; }
		}

		/// <summary>
		/// Registers an importer. Throws <see cref="ArgumentException"/> when a
		/// DIFFERENT importer instance already claims one of its extensions —
		/// extension ownership is explicit, never silently shadowed.
		/// </summary>
		public void Register(IAssetImporter importer)
		{
			if (importer == null)
				throw new ArgumentNullException(nameof(importer));

			if (importer.HandledExtensions == null)
				throw new ArgumentException("HandledExtensions must not be null.", nameof(importer));

			for (int i = 0; i < importers.Count; i++)
			{
				if (ReferenceEquals(importers[i], importer))
					throw new ArgumentException("Importer is already registered.", nameof(importer));
			}

			for (int i = 0; i < importer.HandledExtensions.Count; i++)
			{
				string normalized = NormalizeExtension(importer.HandledExtensions[i]);

				List<IAssetImporter> candidates;

				if (!byExtension.TryGetValue(normalized, out candidates))
				{
					candidates = new List<IAssetImporter>();

					byExtension.Add(normalized, candidates);
				}
				else
				{
					for (int c = 0; c < candidates.Count; c++)
					{
						if (!ReferenceEquals(candidates[c], importer))
						{
							throw new ArgumentException(string.Format(
								"Extension '{0}' is already claimed by {1}; cannot also register {2}.",
								normalized,
								candidates[c].GetType().Name,
								importer.GetType().Name));
						}
					}
				}

				candidates.Add(importer);
			}

			importers.Add(importer);
		}

		/// <summary>
		/// Resolves the importer for <paramref name="source"/>: extension dispatch
		/// first, Probe-based disambiguation when several importers claim the
		/// extension, the fallback slot when no importer claims it. Returns false
		/// when no importer (including the fallback) accepts the source.
		/// </summary>
		public bool TryResolve(
			ImportSource source,
			out IAssetImporter importer,
			out string failure)
		{
			importer = null;
			failure = null;

			if (source == null)
			{
				failure = "Import source is null.";

				return false;
			}

			byte[] header = SampleHeader(source);

			string extension = source.Extension;

			List<IAssetImporter> candidates;

			if (extension.Length > 0 && byExtension.TryGetValue(extension, out candidates))
			{
				IAssetImporter probing = null;

				for (int i = 0; i < candidates.Count; i++)
				{
					if (!candidates[i].Probe(header))
						continue;

					if (probing != null)
					{
						failure = string.Format(
							"Ambiguous source '{0}': both {1} and {2} accept extension '{3}' by probe.",
							source.VirtualPath,
							probing.GetType().Name,
							candidates[i].GetType().Name,
							extension);

						return false;
					}

					probing = candidates[i];
				}

				if (probing != null)
				{
					importer = probing;

					return true;
				}

				failure = string.Format(
					"No importer accepted source '{0}': {1} candidate(s) for extension '{2}' rejected the header probe.",
					source.VirtualPath,
					candidates.Count,
					extension);

				return false;
			}

			// No registered importer claims the extension: the fallback slot
			// (Raw) takes it.
			if (fallbackImporter != null && fallbackImporter.Probe(header))
			{
				importer = fallbackImporter;

				return true;
			}

			failure = string.Format(
				"No importer registered for extension '{0}' (source: '{1}') and no fallback accepted it.",
				extension,
				source.VirtualPath);

			return false;
		}

		/// <summary>
		/// Resolves and imports <paramref name="source"/>. Throws
		/// <see cref="AssetImporterException"/> when no importer accepts it.
		/// </summary>
		public IImportedDocument Import(ImportSource source, IImportContext context)
		{
			IAssetImporter importer;
			string failure;

			if (!TryResolve(source, out importer, out failure))
				throw new AssetImporterException(failure);

			return importer.Import(source, context);
		}

		private static byte[] SampleHeader(ImportSource source)
		{
			long position = source.Stream.CanSeek ? source.Stream.Position : 0;

			byte[] header = new byte[ProbeHeaderLength];

			int read = 0;

			while (read < ProbeHeaderLength)
			{
				int chunk = source.Stream.Read(header, read, ProbeHeaderLength - read);

				if (chunk <= 0)
					break;

				read += chunk;
			}

			if (source.Stream.CanSeek)
				source.Stream.Position = position;

			if (read == ProbeHeaderLength)
				return header;

			byte[] trimmed = new byte[read];

			Buffer.BlockCopy(header, 0, trimmed, 0, read);

			return trimmed;
		}

		private static string NormalizeExtension(string extension)
		{
			if (string.IsNullOrEmpty(extension))
				return string.Empty;

			string withDot = extension[0] == '.' ? extension : "." + extension;

			return withDot.ToLowerInvariant();
		}
	}
}

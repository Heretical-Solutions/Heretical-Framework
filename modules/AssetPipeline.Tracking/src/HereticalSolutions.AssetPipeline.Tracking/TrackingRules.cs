using System;
using System.Collections.Generic;

namespace HereticalSolutions.AssetPipeline.Tracking
{
	/// <summary>
	/// Gitignore-style include/exclude rules governing which files under a
	/// tracker root are tracked. A path is tracked when it matches a
	/// force-include pattern, or (failing that) when it matches no exclude
	/// pattern.
	///
	/// <para>Pattern semantics (no Regex — globs in scan hot paths are an
	/// architectural non-goal; the matcher is allocation-free on the hot path):</para>
	/// <list type="bullet">
	/// <item><c>*</c> matches any run of characters except <c>/</c>;</item>
	/// <item><c>**</c> matches any run of characters including <c>/</c>;</item>
	/// <item><c>?</c> matches a single character except <c>/</c>;</item>
	/// <item>patterns containing <c>/</c> are anchored to the tracker root;
	/// patterns without <c>/</c> match against the file name only
	/// (gitignore convention — <c>*.tmp</c> excludes <c>tmp/</c> files at any
	/// depth).</item>
	/// </list>
	/// </summary>
	public sealed class TrackingRules
	{
		private static readonly string[] DefaultExcludes =
		{
			"*.meta",
			"*.assetmeta",
			".tracker-root",
		};

		private readonly List<string> excludePatterns = new List<string>();

		private readonly List<string> includePatterns = new List<string>();

		/// <summary>Creates the rule set with the default excludes.</summary>
		public TrackingRules()
		{
			for (int i = 0; i < DefaultExcludes.Length; i++)
				excludePatterns.Add(DefaultExcludes[i]);
		}

		/// <summary>Exclude (gitignore-style) glob patterns.</summary>
		public IReadOnlyList<string> ExcludePatterns
		{
			get { return excludePatterns; }
		}

		/// <summary>Force-include glob patterns (win over excludes).</summary>
		public IReadOnlyList<string> IncludePatterns
		{
			get { return includePatterns; }
		}

		/// <summary>Adds an exclude glob pattern.</summary>
		public TrackingRules Exclude(string pattern)
		{
			excludePatterns.Add(pattern);

			return this;
		}

		/// <summary>Adds a force-include glob pattern.</summary>
		public TrackingRules Include(string pattern)
		{
			includePatterns.Add(pattern);

			return this;
		}

		/// <summary>
		/// Returns true when <paramref name="relativePath"/> (relative to the
		/// tracker root, forward slashes) should be tracked.
		/// </summary>
		public bool ShouldTrack(string relativePath)
		{
			for (int i = 0; i < includePatterns.Count; i++)
			{
				if (GlobMatches(includePatterns[i], relativePath))
					return true;
			}

			for (int i = 0; i < excludePatterns.Count; i++)
			{
				if (GlobMatches(excludePatterns[i], relativePath))
					return false;
			}

			return true;
		}

		/// <summary>
		/// Matches a gitignore-style glob pattern against a root-relative,
		/// forward-slash path. Public so tests (and embedders writing custom
		/// rule sources) can exercise the matcher directly.
		/// </summary>
		public static bool GlobMatches(string pattern, string relativePath)
		{
			if (pattern == null)
				return false;

			if (pattern.IndexOf('/') < 0)
			{
				// No slash: match against the file name (gitignore convention).
				int lastSlash = relativePath.LastIndexOf('/');

				string fileName = lastSlash >= 0
					? relativePath.Substring(lastSlash + 1)
					: relativePath;

				return MatchSegments(pattern, 0, fileName, 0);
			}

			return MatchSegments(pattern, 0, relativePath, 0);
		}

		// Recursive wildcard matcher, backtracking bounded by the number of
		// stars in the pattern. Heap-allocation-free.
		private static bool MatchSegments(string pattern, int p, string str, int s)
		{
			while (true)
			{
				if (p >= pattern.Length)
					return s >= str.Length;

				char pc = pattern[p];

				if (pc == '*')
				{
					bool isDouble = p + 1 < pattern.Length && pattern[p + 1] == '*';

					int next = isDouble ? p + 2 : p + 1;

					// Try consuming 0..n characters with the star.
					for (int k = s;; k++)
					{
						if (MatchSegments(pattern, next, str, k))
							return true;

						if (k >= str.Length)
							return false;

						if (!isDouble && str[k] == '/')
							return false;
					}
				}

				if (s >= str.Length)
					return false;

				if (pc == '?')
				{
					if (str[s] == '/')
						return false;
				}
				else if (pc != str[s])
				{
					return false;
				}

				p++;
				s++;
			}
		}
	}
}

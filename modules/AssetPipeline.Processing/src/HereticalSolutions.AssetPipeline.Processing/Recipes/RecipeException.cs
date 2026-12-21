using System;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// Typed recipe failure: carries the recipe id and the input hashes of the
	/// failing run. The executor wraps any exception a recipe
	/// throws; the bake continues other branches and reports all failures at the
	/// end — a failed bake writes no archive.
	/// </summary>
	public class RecipeException : Exception
	{
		/// <summary>Creates the exception.</summary>
		/// <param name="recipeId">Id of the failing recipe.</param>
		/// <param name="nodeId">Graph node id of the failing run.</param>
		/// <param name="inputHashes">Upstream cache-key hashes of the run's inputs.</param>
		/// <param name="inner">The original failure, when any.</param>
		public RecipeException(
			string recipeId,
			string nodeId,
			ulong[] inputHashes,
			Exception inner = null)
			: base(
				FormatMessage(recipeId, nodeId, inputHashes, inner),
				inner)
		{
			RecipeId = recipeId ?? string.Empty;
			NodeId = nodeId ?? string.Empty;
			InputHashes = inputHashes != null ? (ulong[])inputHashes.Clone() : new ulong[0];
		}

		/// <summary>Id of the failing recipe.</summary>
		public string RecipeId { get; }

		/// <summary>Graph node id of the failing run.</summary>
		public string NodeId { get; }

		/// <summary>Upstream cache-key hashes of the run's inputs.</summary>
		public ulong[] InputHashes { get; }

		private static string FormatMessage(
			string recipeId,
			string nodeId,
			ulong[] inputHashes,
			Exception inner)
		{
			string hashList;

			if (inputHashes == null || inputHashes.Length == 0)
			{
				hashList = "<none>";
			}
			else
			{
				var builder = new System.Text.StringBuilder();

				for (int i = 0; i < inputHashes.Length; i++)
				{
					if (i > 0)
						builder.Append(',');

					builder.Append(inputHashes[i].ToString("x16", System.Globalization.CultureInfo.InvariantCulture));
				}

				hashList = builder.ToString();
			}

			return "Recipe '" + recipeId + "' (node '" + nodeId + "') failed; input hashes: ["
				+ hashList + "]"
				+ (inner != null ? " — " + inner.GetType().Name + ": " + inner.Message : string.Empty);
		}
	}

	/// <summary>
	/// A recipe-graph validation failure (duplicate node id, unknown upstream
	/// binding, cycle). Raised at registration — never mid-run.
	/// </summary>
	public class RecipeGraphException : Exception
	{
		/// <summary>Creates the exception.</summary>
		public RecipeGraphException(string message)
			: base(message)
		{
		}
	}
}

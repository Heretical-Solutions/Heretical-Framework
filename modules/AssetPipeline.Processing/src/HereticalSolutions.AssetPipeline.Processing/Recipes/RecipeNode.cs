using System;

namespace HereticalSolutions.AssetPipeline.Processing.Recipes
{
	/// <summary>
	/// One node of a recipe graph: a recipe instance bound to upstream nodes and
	/// a parameter string.
	/// </summary>
	public sealed class RecipeNode
	{
		private string[] upstreams = new string[0];

		/// <summary>Creates the node.</summary>
		public RecipeNode(string nodeId, IRecipe recipe, string parameters = null)
		{
			if (string.IsNullOrEmpty(nodeId))
				throw new ArgumentException("Node id must not be null or empty.", nameof(nodeId));

			NodeId = nodeId;
			Recipe = recipe ?? throw new ArgumentNullException(nameof(recipe));
			Parameters = parameters ?? string.Empty;
		}

		/// <summary>Stable node id (unique inside the graph).</summary>
		public string NodeId { get; }

		/// <summary>The recipe instance.</summary>
		public IRecipe Recipe { get; }

		/// <summary>Deterministic parameter string (part of the cache key).</summary>
		public string Parameters { get; }

		/// <summary>
		/// Node ids of the upstream nodes whose products this node consumes
		/// (empty for the root import node, which consumes the source directly).
		/// </summary>
		public string[] Upstreams
		{
			get { return upstreams; }
			internal set
			{
				upstreams = value != null ? (string[])value.Clone() : new string[0];
			}
		}
	}
}

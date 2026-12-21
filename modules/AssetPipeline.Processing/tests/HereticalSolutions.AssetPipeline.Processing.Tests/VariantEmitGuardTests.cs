using System;
using System.Collections.Generic;
using System.IO;

using HereticalSolutions.AssetPipeline.Processing.Importers;
using HereticalSolutions.AssetPipeline.Processing.Recipes;

using NUnit.Framework;

namespace HereticalSolutions.AssetPipeline.Processing.Tests
{
	/// <summary>
	/// Variant-emit parameter guard tests: malformed clauses (missing the
	/// "link=" prefix or the name/product separator) and non-integer variant
	/// priorities fail loudly as typed RecipeExceptions. (The valid-clause
	/// record writing and the missing-target failure are covered by the
	/// re-hosted engine tests.)
	/// </summary>
	[TestFixture]
	public class VariantEmitGuardTests
	{
		[Test]
		public void Clause_WithoutLinkPrefix_FailsLoudly()
		{
			string message = ExecuteAndFailMessage("hero:tex@0");

			StringAssert.Contains("malformed clause", message);
		}

		[Test]
		public void Clause_MissingColon_FailsLoudly()
		{
			string message = ExecuteAndFailMessage("link=hero@0");

			StringAssert.Contains("missing ':'", message);
		}

		[Test]
		public void Variant_NonIntegerPriority_FailsLoudly()
		{
			string message = ExecuteAndFailMessage("link=hero:tex@abc");

			StringAssert.Contains("non-integer priority", message);
		}

		private static string ExecuteAndFailMessage(string parameters)
		{
			var graph = new RecipeGraph();

			graph.Add(new VariantEmitRecipe(), "variant.emit", null, parameters);

			var executor = new RecipeExecutor();

			RecipeExecutor.ExecutionResult result = executor.Execute(
				graph,
				new ImportSource(
					"/src/hero.ppm",
					new MemoryStream(new byte[] { 1 }, false),
					ArchiveTestHelpers.DeterministicGuid(943)),
				null,
				null);

			Assert.IsFalse(result.Success);
			Assert.AreEqual(1, result.Failures.Count);
			Assert.IsInstanceOf<RecipeException>(result.Failures[0].Exception);

			return result.Failures[0].Exception.Message;
		}
	}
}
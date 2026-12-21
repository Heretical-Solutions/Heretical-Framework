using System;

namespace HereticalSolutions.AssetPipeline.Baking
{
	/// <summary>
	/// Bake validation failure: duplicate paths, dependency
	/// cycles, missing chainlink targets, dangling references. Carries the full
	/// error list — never a bare false.
	/// </summary>
	public class BakeValidationException : Exception
	{
		/// <summary>Creates the exception with the full error list.</summary>
		public BakeValidationException(string[] errors)
			: base("Bake validation failed: " + Join(errors))
		{
			Errors = errors != null ? (string[])errors.Clone() : new string[0];
		}

		/// <summary>All validation errors, deterministic order.</summary>
		public string[] Errors { get; }

		private static string Join(string[] errors)
		{
			if (errors == null || errors.Length == 0)
				return "<no errors listed>";

			var builder = new System.Text.StringBuilder();

			for (int i = 0; i < errors.Length; i++)
			{
				if (i > 0)
					builder.Append("; ");

				builder.Append(errors[i]);
			}

			return builder.ToString();
		}
	}

	/// <summary>
	/// Aggregate bake failure: raised by
	/// <see cref="AssetBake.BakeAndThrow"/> when any source or recipe failed.
	/// The bake continues other branches and reports ALL failures here; a failed
	/// bake writes no archive.
	/// </summary>
	public class BakeFailedException : Exception
	{
		/// <summary>Creates the exception wrapping the full bake report.</summary>
		public BakeFailedException(BakeReport report)
			: base(Format(report))
		{
			Report = report;
		}

		/// <summary>The full bake report (per-source failures, warnings, sizes).</summary>
		public BakeReport Report { get; }

		private static string Format(BakeReport report)
		{
			return "Bake failed with " + report.Failures.Count + " source failure(s); "
				+ "no archive was written.";
		}
	}
}

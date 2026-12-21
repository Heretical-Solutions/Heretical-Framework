using System;

using NUnit.Framework;

namespace HereticalSolutions.Linter.Tests
{
	[TestFixture]
	public class LinterModelTests
	{
		[Test]
		public void LinterResult_Defaults_AreEmptyAndUnsuccessful()
		{
			var result = new LinterResult();

			Assert.IsFalse(result.Success);
			Assert.IsNotNull(result.Errors);
			Assert.IsNotNull(result.Warnings);
			Assert.IsNotNull(result.FormattedFiles);
			Assert.IsEmpty(result.Errors);
			Assert.IsEmpty(result.Warnings);
			Assert.IsEmpty(result.FormattedFiles);
			Assert.IsNull(result.Output);
		}

		[Test]
		public void LinterSettings_Defaults_MatchSourceContract()
		{
			var settings = new LinterSettings();

			Assert.IsTrue(settings.AutoCleanup);
			Assert.IsNull(settings.CustomRulesetDirectory);
			Assert.IsTrue(settings.IncludeGenerated);
			Assert.AreEqual("info", settings.Severity);
			Assert.AreEqual("netstandard2.1", settings.TargetFramework);
		}

		[Test]
		public void ELinterPassMode_Members_ArePinnedInOrder()
		{
			Assert.AreEqual(0, (int)ELinterPassMode.FixedPasses);
			Assert.AreEqual(1, (int)ELinterPassMode.UntilClean);
			Assert.AreEqual(2, Enum.GetValues(typeof(ELinterPassMode)).Length);
		}
	}
}
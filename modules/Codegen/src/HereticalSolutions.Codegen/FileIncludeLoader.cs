using System;
using System.IO;
using System.Threading.Tasks;

using Scriban;
using Scriban.Parsing;
using Scriban.Runtime;

namespace HereticalSolutions.Codegen
{
	/// <summary>
	/// Template loader for Scriban that resolves include directives from the file system.
	/// </summary>
	public class FileIncludeLoader
		: ITemplateLoader
	{
		private readonly string basePath;

		/// <summary>
		/// Initializes a new instance of the <see cref="FileIncludeLoader"/> class.
		/// Creates a new FileIncludeLoader.
		/// </summary>
		/// <param name="basePath">Base directory path for resolving includes.</param>
		public FileIncludeLoader(string basePath)
		{
			this.basePath = basePath ?? throw new ArgumentNullException(nameof(basePath));
		}

		public string GetPath(
			TemplateContext context,
			SourceSpan callerSpan,
			string templateName)
		{
			return Path.Combine(
				basePath,
				templateName);
		}

		public string Load(
			TemplateContext context,
			SourceSpan callerSpan,
			string templatePath)
		{
			var fullPath = Path.Combine(
				basePath,
				templatePath);

			if (!File.Exists(fullPath))
			{
				throw new FileNotFoundException(
					$"Included template not found: {templatePath}",
					fullPath);
			}

			return File.ReadAllText(fullPath);
		}

		public ValueTask<string> LoadAsync(
			TemplateContext context,
			SourceSpan callerSpan,
			string templatePath)
		{
			return new ValueTask<string>(Load(
				context,
				callerSpan,
				templatePath));
		}
	}
}

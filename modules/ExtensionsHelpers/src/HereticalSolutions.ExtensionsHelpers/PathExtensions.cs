using System.Linq;
using System.Text.RegularExpressions;

namespace HereticalSolutions
{
	public static class PathExtensions
	{
		//According to: https://stackoverflow.com/questions/9118769/when-to-use-the-terms-delimiter-terminator-and-separator
		//
		//A delimiter denotes the limits of something, where it starts and where it ends.For 
		//example:
		//
		//"this is a string"
		//
		//has two delimiters, both of which happen to be the double-quote character.The 
		//delimiters indicate what's part of the thing, and what is not.
		//
		//A separator distinguishes two things in a sequence:
		//
		//one, two
		//1\t2
		//code();  // comment
		//
		//The role of a separator is to demarcate two distinct entities so that they can be 
		//distinguished. (Note that I say "two" because in computer science we're generally 
		//talking about processing a linear sequence of characters).
		//
		//A terminator indicates the end of a sequence.In a CSV, you could think of the 
		//newline as terminating the record on one line, or as separating one record from 
		//the next.
		//
		//
		//But according to: https://en.wikipedia.org/wiki/Delimiter
		//
		//A delimiter is a sequence of one or more characters for specifying the boundary 
		//between separate, independent regions in plain text, mathematical expressions or 
		//other data streams. An example of a delimiter is the comma character, which acts 
		//as a field delimiter in a sequence of comma-separated values.Another example of a 
		//delimiter is the time gap used to separate letters and words in the transmission 
		//of Morse code.
		//
		//So, I'll call those slashes separators until further notice

		public const string PATH_SEPARATOR = "/";

		public const char PATH_SEPARATOR_CHAR = '/';

		public const char PATH_WINDOWS_SEPARATOR_CHAR = '\\';

		public const string PATH_DOUBLE_SEPARATOR = "//";

		public const char PATH_SCHEMA_DELIMITER_CHAR = ':';

		public const string SAME_DIRECTORY = ".";

		public const string PARENT_DIRECTORY = "..";

		public static string SanitizePath(
			this string path)
		{
			if (string.IsNullOrEmpty(path))
				return string.Empty;

			// Replace backslashes with forward slashes
			path = path.Replace(PATH_WINDOWS_SEPARATOR_CHAR, PATH_SEPARATOR_CHAR);

			// Remove duplicate slashes
			while (path.Contains(PATH_DOUBLE_SEPARATOR))
				path = path.Replace(PATH_DOUBLE_SEPARATOR, PATH_SEPARATOR);

			// Remove trailing slash if present
			if (path.Length > 1 && path.EndsWith(PATH_SEPARATOR_CHAR))
				path = path.Substring(0, path.Length - 1);

			return path;
		}

		public static bool PathIsRelativeToLocalFolder(
			this string path)
		{
			return !path.StartsWith(PATH_SEPARATOR_CHAR);
		}

		public static string GetPathSchema(
			this string path)
		{
			int firstDelimiter = path.IndexOf(
				PATH_SCHEMA_DELIMITER_CHAR);

			if (firstDelimiter <= 0)
				return string.Empty;

			return path.Substring(
				0,
				firstDelimiter);
		}

		public static bool StartsWithSchema(
			this string path,
			string schema)
		{
			return path.GetPathSchema() == schema;
		}

		public static string GetDirectoryName(
			this string path)
		{
			path = path.SanitizePath();

			int lastSlash = path.LastIndexOf(
				PATH_SEPARATOR_CHAR);

			if (lastSlash <= 0)
				return string.Empty;

			return path.Substring(
				0,
				lastSlash);
		}

		public static string GetDirectoryPath(
			this string path)
		{
			var sanitizedPath = path.SanitizePath();

			int lastSlash = sanitizedPath.LastIndexOf(PATH_SEPARATOR_CHAR);

			if (lastSlash <= 0)
				return PATH_SEPARATOR;

			return sanitizedPath.Substring(
				0,
				lastSlash);
		}

		public static string GetFileName(
			this string path,
			bool pathWithoutSeparatorsIsFolder = false)
		{
			var sanitizedPath = path.SanitizePath();

			int lastSlash = sanitizedPath.LastIndexOf(
				PATH_SEPARATOR_CHAR);

			if (lastSlash < 0 || lastSlash >= sanitizedPath.Length - 1)
			{
				if (pathWithoutSeparatorsIsFolder)
					return "";

				return sanitizedPath;
			}

			return sanitizedPath.Substring(lastSlash + 1);
		}

		public static string[] SplitPath(
			this string path)
		{
			var sanitizedPath = path.SanitizePath();

			if (string.IsNullOrEmpty(sanitizedPath)
				|| sanitizedPath == PATH_SEPARATOR)
				return new string[0];

			// Remove leading slash if present
			if (sanitizedPath.StartsWith(PATH_SEPARATOR_CHAR))
				sanitizedPath = sanitizedPath.Substring(1);

			return sanitizedPath.Split(PATH_SEPARATOR_CHAR);
		}

		public static string CombinePath(
			this string basePath,
			string relativePath)
		{
			basePath = basePath.SanitizePath();

			if (string.IsNullOrEmpty(relativePath))
				return basePath;

			if (relativePath.StartsWith(PATH_SEPARATOR))
				return relativePath.SanitizePath();

			return ($"{basePath}{PATH_SEPARATOR_CHAR}{relativePath}").SanitizePath();
		}

		public static string CombinePath(
			this string[] parts)
		{
			if (parts == null || parts.Length == 0)
				return string.Empty;

			return PATH_SEPARATOR_CHAR + string.Join(
				PATH_SEPARATOR,
				parts.Select(
					SanitizePath));
		}

		public static string WildcardToRegex(
			this string pattern)
		{
			return "^" + Regex.Escape(pattern)
				.Replace("\\*", ".*")
				.Replace("\\?", ".")
				.Replace("\\[", "[")
				.Replace("\\]", "]") + "$";
		}
	}
}
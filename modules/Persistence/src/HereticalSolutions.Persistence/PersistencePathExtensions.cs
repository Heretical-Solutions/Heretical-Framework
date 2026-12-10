namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// Path-string normalization used by the path-settings types: converts
	/// Windows separators to forward slashes, collapses duplicate separators,
	/// and trims a trailing separator.
	/// </summary>
	internal static class PersistencePathExtensions
	{
		private const char PATH_WINDOWS_SEPARATOR_CHAR = '\\';

		private const char PATH_SEPARATOR_CHAR = '/';

		private const string PATH_DOUBLE_SEPARATOR = "//";

		private const string PATH_SEPARATOR = "/";

		/// <summary>
		/// Normalizes <paramref name="path"/>: backslashes become forward
		/// slashes, runs of separators collapse to one, and a single trailing
		/// separator is removed. Null or empty input yields an empty string.
		/// </summary>
		public static string SanitizePath(
			this string path)
		{
			if (string.IsNullOrEmpty(path))
				return string.Empty;

			path = path.Replace(
				PATH_WINDOWS_SEPARATOR_CHAR,
				PATH_SEPARATOR_CHAR);

			while (path.Contains(PATH_DOUBLE_SEPARATOR))
				path = path.Replace(
					PATH_DOUBLE_SEPARATOR,
					PATH_SEPARATOR);

			if (path.Length > 1 && path.EndsWith(PATH_SEPARATOR_CHAR))
				path = path.Substring(
					0,
					path.Length - 1);

			return path;
		}
	}
}

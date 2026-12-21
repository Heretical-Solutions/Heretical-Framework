using System.Globalization;

namespace HereticalSolutions.BlockoutBrush.IO
{
    /// <summary>Shared invariant-culture float format/parse for .bmap/.map
    /// (G9 round-trip precision is a correctness property — keep in one place).</summary>
    internal static class Formatting
    {
        public static string F(float v) => v.ToString("G9", CultureInfo.InvariantCulture);
        public static float N(string s) => float.Parse(s, CultureInfo.InvariantCulture);
    }
}

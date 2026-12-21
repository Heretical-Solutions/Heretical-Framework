using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Instance-keyed winding cache. Brushes are effectively immutable after
    /// construction (all ops clone before editing), so wound polygons can be
    /// cached per brush instance. Keyed weakly — entries die with the brush.
    /// </summary>
    public static class WindingCache
    {
        private sealed class Entry { public List<FacePolygon> Polygons; }
        private static readonly ConditionalWeakTable<Brush, Entry> _cache
            = new ConditionalWeakTable<Brush, Entry>();

        public static List<FacePolygon> Wind(Brush brush)
        {
            if (_cache.TryGetValue(brush, out var entry))
                return entry.Polygons;
            var polys = WindingSolver.Wind(brush);
            _cache.Remove(brush);
            _cache.Add(brush, new Entry { Polygons = polys });
            return polys;
        }

        public static void Invalidate(Brush brush) => _cache.Remove(brush);
    }
}

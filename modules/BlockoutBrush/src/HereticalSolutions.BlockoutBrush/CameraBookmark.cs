using System.Globalization;
using System.Numerics;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Camera bookmark value: SceneView pivot, rotation and
    /// size. Engine-free value + text round-trip; hosts persist it (Unity:
    /// EditorPrefs).
    /// </summary>
    public struct CameraBookmark
    {
        public Vector3 Pivot;
        public Quaternion Rotation;
        public float Size;

        /// <summary>Invariant-culture single line: px,py,pz rx,ry,rz,rw size.</summary>
        public string Format()
        {
            var inv = CultureInfo.InvariantCulture;
            return string.Format(inv, "{0},{1},{2} {3},{4},{5},{6} {7}",
                Pivot.X, Pivot.Y, Pivot.Z,
                Rotation.X, Rotation.Y, Rotation.Z, Rotation.W,
                Size);
        }

        public static bool TryParse(string value, out CameraBookmark bookmark)
        {
            bookmark = default;
            if (string.IsNullOrEmpty(value))
                return false;
            var parts = value.Split(' ');
            if (parts.Length != 3)
                return false;
            var pivot = parts[0].Split(',');
            var rotation = parts[1].Split(',');
            if (pivot.Length != 3 || rotation.Length != 4)
                return false;
            var inv = CultureInfo.InvariantCulture;
            if (!float.TryParse(pivot[0], NumberStyles.Float, inv, out float px)
                || !float.TryParse(pivot[1], NumberStyles.Float, inv, out float py)
                || !float.TryParse(pivot[2], NumberStyles.Float, inv, out float pz)
                || !float.TryParse(rotation[0], NumberStyles.Float, inv, out float rx)
                || !float.TryParse(rotation[1], NumberStyles.Float, inv, out float ry)
                || !float.TryParse(rotation[2], NumberStyles.Float, inv, out float rz)
                || !float.TryParse(rotation[3], NumberStyles.Float, inv, out float rw)
                || !float.TryParse(parts[2], NumberStyles.Float, inv, out float size))
                return false;
            bookmark = new CameraBookmark
            {
                Pivot = new Vector3(px, py, pz),
                Rotation = new Quaternion(rx, ry, rz, rw),
                Size = size,
            };
            return true;
        }
    }
}

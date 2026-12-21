using System.IO;

namespace HereticalSolutions.BlockoutBrush
{
    /// <summary>
    /// Rotating file backups for explicit document saves:
    /// before overwriting an existing asset file, bak1 -> bak2 -> bak3 rotate
    /// and the current file becomes bak1. Recovery is explicit: hosts warn
    /// when bak1 is newer than the asset; no auto-restore.
    /// </summary>
    public static class DocumentBackups
    {
        public const int BackupCount = 3;

        public static string BackupPath(string assetPath, int index)
            => $"{assetPath}.bak{index}";

        /// <summary>Rotates bak1..bak3 and copies assetPath to bak1 if it exists.</summary>
        public static void RotateBackups(string assetPath)
        {
            if (!File.Exists(assetPath))
                return;
            for (int i = BackupCount; i > 1; i--)
            {
                string older = BackupPath(assetPath, i - 1);
                if (File.Exists(older))
                    SafeCopy(older, BackupPath(assetPath, i));
            }
            SafeCopy(assetPath, BackupPath(assetPath, 1));
        }

        /// <summary>
        /// Copy that refuses to follow pre-planted symlinks at the
        /// destination: File.Copy(overwrite: true) truncates the symlink
        /// target, which would let a hostile project tree redirect the write.
        /// </summary>
        private static void SafeCopy(string source, string destination)
        {
            if (File.Exists(destination) &&
                (File.GetAttributes(destination) & FileAttributes.ReparsePoint) != 0)
                throw new IOException(
                    $"Refusing to overwrite symlinked backup file: {destination}");
            File.Copy(source, destination, overwrite: true);
        }

        /// <summary>True when bak1 exists and is newer than the asset file.</summary>
        public static bool HasNewerBackup(string assetPath)
        {
            string bak1 = BackupPath(assetPath, 1);
            return File.Exists(assetPath) && File.Exists(bak1)
                && File.GetLastWriteTimeUtc(bak1) > File.GetLastWriteTimeUtc(assetPath);
        }
    }
}

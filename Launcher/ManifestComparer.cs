using System.Security.Cryptography;

namespace ShroudedRuins.Launcher
{
    public sealed class UpdatePlan
    {
        public bool HasUpdate => FilesToDownload.Count > 0;
        public List<ManifestFileEntry> FilesToDownload { get; } = new();
        public long TotalDownloadBytes { get; set; }
        public bool RequiresUserConfirmation { get; set; }
    }

    /// <summary>
    /// Compares remote manifest against local files (size & SHA-256) and determines threshold behavior.
    /// </summary>
    public static class ManifestComparer
    {
        public static UpdatePlan BuildPlan(UpdateManifest remoteManifest, string gameDirectory)
        {
            var plan = new UpdatePlan();
            if (remoteManifest?.Files == null) return plan;

            string baseDir = Path.GetFullPath(gameDirectory);
            foreach (var entry in remoteManifest.Files)
            {
                if (string.IsNullOrWhiteSpace(entry.Path)) continue;

                string fullPath = Path.GetFullPath(Path.Combine(baseDir, entry.Path));
                if (!fullPath.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Unsafe manifest path rejected: {entry.Path}");
                }

                if (!IsLocalFileValid(fullPath, entry))
                {
                    plan.FilesToDownload.Add(entry);
                    plan.TotalDownloadBytes += Math.Max(0, entry.SizeBytes);
                }
            }

            plan.RequiresUserConfirmation = plan.HasUpdate && plan.TotalDownloadBytes >= remoteManifest.ConfirmationThresholdBytes;
            return plan;
        }

        public static bool IsLocalFileValid(string fullPath, ManifestFileEntry entry)
        {
            if (!File.Exists(fullPath)) return false;

            var info = new FileInfo(fullPath);
            if (entry.SizeBytes > 0 && info.Length != entry.SizeBytes) return false;

            if (!string.IsNullOrWhiteSpace(entry.Sha256))
            {
                string actualHash = ComputeSha256Hex(fullPath);
                return string.Equals(actualHash, entry.Sha256, StringComparison.OrdinalIgnoreCase);
            }

            return true;
        }

        public static string ComputeSha256Hex(string filePath)
        {
            using var stream = File.OpenRead(filePath);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }
    }
}

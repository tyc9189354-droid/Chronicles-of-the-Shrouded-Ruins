namespace ShroudedRuins.Launcher
{
    public sealed class UpdateProgress
    {
        public string CurrentFile { get; init; } = string.Empty;
        public long BytesDownloaded { get; init; }
        public long TotalBytes { get; init; }
        public int Percent => TotalBytes > 0 ? (int)Math.Clamp(BytesDownloaded * 100L / TotalBytes, 0L, 100L) : 100;
    }

    /// <summary>
    /// Downloads update files into .tmp, verifies SHA-256 checksums, and atomically replaces target files.
    /// </summary>
    public static class UpdateDownloader
    {
        public static async Task ApplyPlanAsync(
            HttpClient http,
            UpdateManifest remoteManifest,
            UpdatePlan plan,
            string gameDirectory,
            IProgress<UpdateProgress>? progress = null,
            CancellationToken cancellationToken = default)
        {
            string baseDir = Path.GetFullPath(gameDirectory);
            long completedBytesBeforeCurrent = 0;

            foreach (var entry in plan.FilesToDownload)
            {
                cancellationToken.ThrowIfCancellationRequested();

                string targetPath = Path.GetFullPath(Path.Combine(baseDir, entry.Path));
                string? targetDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);

                string tempPath = targetPath + ".tmp";
                try
                {
                    using (var response = await http.GetAsync(entry.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken))
                    {
                        response.EnsureSuccessStatusCode();
                        await using var remoteStream = await response.Content.ReadAsStreamAsync(cancellationToken);
                        await using var fileStream = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

                        byte[] buffer = new byte[81920];
                        long fileBytes = 0;
                        int read;
                        while ((read = await remoteStream.ReadAsync(buffer, cancellationToken)) > 0)
                        {
                            await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                            fileBytes += read;
                            progress?.Report(new UpdateProgress
                            {
                                CurrentFile = entry.Path,
                                BytesDownloaded = completedBytesBeforeCurrent + fileBytes,
                                TotalBytes = Math.Max(plan.TotalDownloadBytes, completedBytesBeforeCurrent + fileBytes)
                            });
                        }
                    }

                    // Strict integrity verification before replacing live file
                    if (!ManifestComparer.IsLocalFileValid(tempPath, entry))
                    {
                        throw new InvalidDataException($"Integrity verification (size/SHA-256) failed for '{entry.Path}'.");
                    }

                    File.Move(tempPath, targetPath, overwrite: true);
                    completedBytesBeforeCurrent += entry.SizeBytes;
                }
                catch
                {
                    if (File.Exists(tempPath)) File.Delete(tempPath);
                    throw;
                }
            }

            // Persist aligned local manifest.json after all files pass verification
            string localManifestPath = Path.Combine(baseDir, "manifest.json");
            string json = System.Text.Json.JsonSerializer.Serialize(remoteManifest, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            await File.WriteAllTextAsync(localManifestPath, json, cancellationToken);
        }
    }
}

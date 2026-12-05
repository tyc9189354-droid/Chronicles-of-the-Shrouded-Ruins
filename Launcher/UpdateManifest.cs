using System.Text.Json.Serialization;

namespace ShroudedRuins.Launcher
{
    public sealed class UpdateManifest
    {
        [JsonPropertyName("version")]
        public string Version { get; set; } = "0.0.0";

        [JsonPropertyName("executablePath")]
        public string ExecutablePath { get; set; } = "Chronicles of the Shrouded Ruins.exe";

        [JsonPropertyName("confirmationThresholdBytes")]
        public long ConfirmationThresholdBytes { get; set; } = 10 * 1024 * 1024;

        [JsonPropertyName("files")]
        public List<ManifestFileEntry> Files { get; set; } = new();
    }

    public sealed class ManifestFileEntry
    {
        [JsonPropertyName("path")]
        public string Path { get; set; } = string.Empty;

        [JsonPropertyName("sizeBytes")]
        public long SizeBytes { get; set; }

        [JsonPropertyName("sha256")]
        public string Sha256 { get; set; } = string.Empty;

        [JsonPropertyName("downloadUrl")]
        public string DownloadUrl { get; set; } = string.Empty;
    }

    public sealed class LauncherConfig
    {
        [JsonPropertyName("remoteManifestUrl")]
        public string RemoteManifestUrl { get; set; } = string.Empty;

        [JsonPropertyName("gameDirectory")]
        public string GameDirectory { get; set; } = ".";
    }
}

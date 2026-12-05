using System.Text.Json;

namespace ShroudedRuins.Launcher
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Contains("--self-test"))
            {
                return RunSelfTest();
            }

            string baseDir = AppContext.BaseDirectory;
            string configPath = Path.Combine(baseDir, "launcher.config.json");
            LauncherConfig config = File.Exists(configPath)
                ? JsonSerializer.Deserialize<LauncherConfig>(File.ReadAllText(configPath)) ?? new LauncherConfig()
                : new LauncherConfig();

            string remoteUrl = GetArg(args, "--manifest-url")
                ?? (string.IsNullOrWhiteSpace(config.RemoteManifestUrl)
                    ? "https://raw.githubusercontent.com/tyc9189354-droid/Chronicles-of-the-Shrouded-Ruins/main/Launcher/manifest.json"
                    : config.RemoteManifestUrl);

            string gameDir = GetArg(args, "--game-dir")
                ?? Path.GetFullPath(Path.Combine(baseDir, string.IsNullOrWhiteSpace(config.GameDirectory) ? "." : config.GameDirectory));

            ApplicationConfiguration.Initialize();
            Application.Run(new LauncherForm(remoteUrl, gameDir));
            return 0;
        }

        private static string? GetArg(string[] args, string key)
        {
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (string.Equals(args[i], key, StringComparison.OrdinalIgnoreCase))
                {
                    return args[i + 1];
                }
            }
            return null;
        }

        private static int RunSelfTest()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "ShroudedRuins_LauncherTest_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tempDir);
            try
            {
                string fileA = Path.Combine(tempDir, "game.exe");
                File.WriteAllText(fileA, "dummy-exe-v1");
                string hashA = ManifestComparer.ComputeSha256Hex(fileA);
                long sizeA = new FileInfo(fileA).Length;

                var manifest = new UpdateManifest
                {
                    Version = "0.2.0",
                    ExecutablePath = "game.exe",
                    ConfirmationThresholdBytes = 1000,
                    Files = new List<ManifestFileEntry>
                    {
                        new() { Path = "game.exe", SizeBytes = sizeA, Sha256 = hashA, DownloadUrl = "http://localhost/game.exe" },
                        new() { Path = "patch.pak", SizeBytes = 500, Sha256 = "abc", DownloadUrl = "http://localhost/patch.pak" }
                    }
                };

                // 1. Small update (< 1000 bytes): no confirmation required
                UpdatePlan smallPlan = ManifestComparer.BuildPlan(manifest, tempDir);
                if (!smallPlan.HasUpdate || smallPlan.FilesToDownload.Count != 1 || smallPlan.TotalDownloadBytes != 500 || smallPlan.RequiresUserConfirmation)
                {
                    Console.Error.WriteLine("Self-test failed on small update threshold check.");
                    return 1;
                }

                // 2. Large update (>= 1000 bytes): confirmation required
                manifest.Files[1].SizeBytes = 1200;
                UpdatePlan largePlan = ManifestComparer.BuildPlan(manifest, tempDir);
                if (!largePlan.RequiresUserConfirmation || largePlan.TotalDownloadBytes != 1200)
                {
                    Console.Error.WriteLine("Self-test failed on large update threshold check.");
                    return 2;
                }

                // 3. Up-to-date: no update
                manifest.Files.RemoveAt(1);
                UpdatePlan cleanPlan = ManifestComparer.BuildPlan(manifest, tempDir);
                if (cleanPlan.HasUpdate)
                {
                    Console.Error.WriteLine("Self-test failed on up-to-date check.");
                    return 3;
                }

                Console.WriteLine("ALL LAUNCHER SELF-TESTS PASSED");
                return 0;
            }
            finally
            {
                if (Directory.Exists(tempDir)) Directory.Delete(tempDir, true);
            }
        }
    }
}

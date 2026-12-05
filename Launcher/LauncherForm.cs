using System.Diagnostics;
using System.Text.Json;

namespace ShroudedRuins.Launcher
{
    public sealed class LauncherForm : Form
    {
        private readonly Label _statusLabel;
        private readonly ProgressBar _progressBar;
        private readonly Label _detailLabel;

        private readonly string _remoteManifestUrl;
        private readonly string _gameDirectory;
        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(20) };

        public LauncherForm(string remoteManifestUrl, string gameDirectory)
        {
            _remoteManifestUrl = remoteManifestUrl;
            _gameDirectory = gameDirectory;

            Text = "遮天墟紀 | Launcher";
            Size = new Size(520, 200);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Color.FromArgb(18, 16, 14);
            ForeColor = Color.FromArgb(215, 173, 92);

            _statusLabel = new Label
            {
                Text = "正在連線 GitHub 檢查版本...",
                Location = new Point(24, 24),
                Size = new Size(456, 28),
                Font = new Font("Microsoft JhengHei UI", 11f, FontStyle.Bold)
            };

            _progressBar = new ProgressBar
            {
                Location = new Point(24, 66),
                Size = new Size(456, 28),
                Minimum = 0,
                Maximum = 100,
                Value = 0
            };

            _detailLabel = new Label
            {
                Text = "等待遠端版本資訊...",
                Location = new Point(24, 108),
                Size = new Size(456, 36),
                Font = new Font("Microsoft JhengHei UI", 9.5f),
                ForeColor = Color.FromArgb(200, 195, 185)
            };

            Controls.Add(_statusLabel);
            Controls.Add(_progressBar);
            Controls.Add(_detailLabel);

            Shown += async (_, _) => await RunUpdateAndLaunchAsync();
        }

        private async Task RunUpdateAndLaunchAsync()
        {
            try
            {
                _statusLabel.Text = "正在對齊 GitHub 版本清單 (manifest.json)...";
                string cacheBuster = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString();
                string requestUrl = _remoteManifestUrl.Contains('?')
                    ? $"{_remoteManifestUrl}&t={cacheBuster}"
                    : $"{_remoteManifestUrl}?t={cacheBuster}";
                using var manifestRequest = new HttpRequestMessage(HttpMethod.Get, requestUrl);
                manifestRequest.Headers.CacheControl = new System.Net.Http.Headers.CacheControlHeaderValue { NoCache = true };
                using var manifestResponse = await _http.SendAsync(manifestRequest);
                manifestResponse.EnsureSuccessStatusCode();
                string manifestJson = await manifestResponse.Content.ReadAsStringAsync();
                var remoteManifest = JsonSerializer.Deserialize<UpdateManifest>(manifestJson)
                    ?? throw new InvalidDataException("無法解析遠端 manifest.json。");

                UpdatePlan plan = ManifestComparer.BuildPlan(remoteManifest, _gameDirectory);

                if (plan.HasUpdate)
                {
                    if (plan.RequiresUserConfirmation)
                    {
                        double mb = plan.TotalDownloadBytes / (1024.0 * 1024.0);
                        var confirm = MessageBox.Show(
                            $"偵測到大型版本更新（v{remoteManifest.Version}，共 {mb:0.00} MB，已達確認閾值）。\n是否立即下載並校驗更新？",
                            "版本更新確認",
                            MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question);

                        if (confirm != DialogResult.Yes)
                        {
                            _statusLabel.Text = "已取消更新，停止啟動。";
                            await Task.Delay(800);
                            Close();
                            return;
                        }
                    }

                    _statusLabel.Text = $"正在下載更新（v{remoteManifest.Version}）...";
                    var progress = new Progress<UpdateProgress>(p =>
                    {
                        _progressBar.Value = p.Percent;
                        _detailLabel.Text = $"{p.CurrentFile} ({p.Percent}% | {p.BytesDownloaded / 1024} KB / {p.TotalBytes / 1024} KB)";
                    });

                    await UpdateDownloader.ApplyPlanAsync(_http, remoteManifest, plan, _gameDirectory, progress);
                }

                _progressBar.Value = 100;
                _statusLabel.Text = "檔案校驗完成，正在啟動遊戲本體...";
                _detailLabel.Text = $"版本 v{remoteManifest.Version}";

                string exePath = Path.GetFullPath(Path.Combine(_gameDirectory, remoteManifest.ExecutablePath));
                if (!File.Exists(exePath))
                {
                    MessageBox.Show($"找不到遊戲執行檔：\n{exePath}\n\n請先建置 Unity 執行檔或確認 manifest.json 設定。",
                        "啟動失敗", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    Close();
                    return;
                }

                Process.Start(new ProcessStartInfo(exePath)
                {
                    WorkingDirectory = Path.GetDirectoryName(exePath) ?? _gameDirectory,
                    UseShellExecute = true
                });
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show($"版本更新或校驗失敗：\n{ex.Message}", "Launcher 錯誤", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _http.Dispose();
            base.Dispose(disposing);
        }
    }
}

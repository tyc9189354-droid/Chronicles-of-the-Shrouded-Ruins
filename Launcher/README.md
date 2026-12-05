# ShroudedRuins Launcher 與版本對齊規格（`manifest.json`）

獨立於 Unity 本體的輕量 C# Launcher 原型（`net8.0-windows`），負責在啟動遊戲前與 GitHub 遠端版本清單對齊並校驗檔案完整性。

## 1. `manifest.json` 規格

```json
{
  "version": "0.1.0",
  "executablePath": "Chronicles of the Shrouded Ruins.exe",
  "confirmationThresholdBytes": 10485760,
  "files": [
    {
      "path": "Chronicles of the Shrouded Ruins.exe",
      "sizeBytes": 12345678,
      "sha256": "<lowercase-sha256-hex>",
      "downloadUrl": "https://github.com/<owner>/<repo>/releases/latest/download/..."
    }
  ]
}
```

- `version`：遠端目標版本號。
- `executablePath`：校驗完成後要啟動的遊戲主程式相對路徑。
- `confirmationThresholdBytes`：更新總量確認閾值（預設 `10485760` = 10 MB）：
  - **更新量 `0`**：檔案皆符合 SHA-256 與大小，直接啟動遊戲。
  - **更新量 `< confirmationThresholdBytes`**：不彈確認視窗，直接顯示進度條視窗下載並校驗。
  - **更新量 `>= confirmationThresholdBytes`**：跳出確認視窗詢問玩家是否下載；若取消則不啟動遊戲。
- `files[]`：需同步與校驗的檔案清單；每個檔案先下載至 `.tmp`，驗證大小與 `sha256` 無誤後才原子覆蓋正式檔案，失敗時中止並禁止啟動遊戲。

## 2. 建置與測試

```powershell
# 建置 Launcher
dotnet build Launcher/ShroudedRuins.Launcher.csproj

# 執行內建離線自檢（驗證小更新/大更新閾值與 SHA-256 比對）
dotnet run --project Launcher/ShroudedRuins.Launcher.csproj -- --self-test
```

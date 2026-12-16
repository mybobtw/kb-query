# kb-query（KbQuery_x64）

本機執行的 Windows KB 更新查詢小工具。只使用 .NET 內建組件，不需第三方套件，不連網。

## 功能

- 合併兩個來源並依 KB 編號去重：WMI `Win32_QuickFixEngineering`（QFE）與 Windows Update 歷史紀錄（WUA，僅取 `ResultCode == 2`）。
- 視窗頂部顯示系統版本（`ProductName`、`DisplayVersion`、組建號與 `UBR`）。
- 關鍵字即時篩選、多筆 KB 批次比對（已安裝／未安裝）、點欄位標題排序、匯出 CSV（UTF-8 with BOM）。
- 系統匣：以 `--tray` 啟動時隱藏於系統匣；右鍵選單可開啟主視窗或結束。
- 開機自動啟動（主視窗底部核取方塊）：寫入 `HKCU\Software\Microsoft\Windows\CurrentVersion\Run`，以 `--tray` 參數啟動並直接隱藏至系統匣。
- 啟動環境檢查：偵測 WMI 與 Windows Update Agent，缺少時彈出視窗並提供修復指令。
- 單一執行個體：重複啟動時顯示提示後結束。

## 執行環境

| 項目 | 需求 |
|---|---|
| 作業系統 | Windows 10 / 11，64 位元 |
| 執行階段 | .NET Framework 4.5 以上即可（見 [docs/COMPLIANCE.md](docs/COMPLIANCE.md)）。Windows 10 / 11 皆已內建 4.6 以上，無需另外安裝 |
| 架構 | x64（編譯時指定 `/platform:x64`） |
| 權限 | 一般使用者即可；遇到權限受限的項目會略過，不會中斷 |
| 網路 | 不需要 |
| 相依服務 | WMI（Windows Management Instrumentation）與 Windows Update Agent（`Microsoft.Update.Session`） |

任一資料來源失敗時，狀態列會顯示警告，另一個來源的結果仍會顯示。

## 編譯環境

使用 Windows 內建編譯器，不需安裝 Visual Studio。編譯器為 .NET Framework 4.x 的 `csc.exe`，僅支援 C# 5。

專案檔案：

| 檔案 | 用途 |
|---|---|
| `KbQuery_x64.cs` | 完整原始碼（單一檔案） |
| `app.ico` | 執行檔圖示，編譯時以 `/win32icon` 嵌入 |
| `logo.png` | 視窗圖示與左上角 LOGO，編譯時以 `/resource` 嵌入 |
| `build.ps1` | 建置腳本（版本號、x64、簽章） |

建議使用建置腳本（產生時間戳記版本號 `YYYYMMDD_HHMMSS`、編譯為 x64、可選擇簽章）：

```powershell
.\build.ps1
```

簽章選項見 `build.ps1` 檔頭：`-Thumbprint <指紋>`（使用指定憑證）、`-CreateSelfSigned`（建立自簽憑證，僅自用）、`-TimestampServer <URL>`（加時間戳記，需連網）。未指定憑證時只編譯、不簽章。自簽憑證不被其他電腦信任，對外發佈請用 CA 核發的程式碼簽署憑證。

只想手動編譯（無版本號、不簽章）時，請在 PowerShell 執行（Git Bash 會把 `/` 開頭的參數誤判為路徑）：

```powershell
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /platform:x64 /out:KbQuery_x64.exe /win32icon:app.ico /resource:logo.png,logo.png /r:System.dll /r:System.Core.dll /r:System.Data.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll KbQuery_x64.cs
```

- `/codepage:65001` 不可省略，原始碼為無 BOM 的 UTF-8，省略會造成中文字串亂碼。
- `/resource` 的資源名稱必須是 `logo.png`，否則程式找不到 LOGO。
- 更換圖示後，Windows 可能因圖示快取而顯示舊圖示；重新釘選工作列或重新執行即可。

## 文件

- 異動紀錄：[docs/CHANGELOG.md](docs/CHANGELOG.md)
- 開發規範對照與 .NET 版本說明：[docs/COMPLIANCE.md](docs/COMPLIANCE.md)

# 開發規範對照（AGENTS.md）

對照 `D:\AI-Prg\AGENTS.md` 各項規範的實作狀態。

| # | 規範 | 狀態 | 說明 |
|---|---|---|---|
| 1–3 | 正體中文、技術資訊保留英文、`.md` 放 `docs\` | 已做 | 根目錄只保留 `README.md`（規範允許的例外） |
| 4 | MSVC、x64 | 部分 | 已編譯為 x64（`/platform:x64`）。**語言為 C#，使用 .NET Framework 內建 `csc.exe`，不是 MSVC（C++）**；這是專案一開始的需求，未改寫 |
| 5 | 啟動環境檢查 | 已做 | 檢查 64 位元 OS、WMI 可用、Windows Update Agent 已註冊；缺少時彈出視窗並提供指令，可一鍵複製 |
| 6 | GUI | 已做 | WinForms |
| 7 | 標籤、頁籤、按鈕色彩區分 | 已做 | 按鈕依功能分藍、綠、橙、紫、灰，標籤使用淡色底，表格標頭為青色。介面沒有頁籤 |
| 8 | 全域字型 14px | 已做 | `Font(..., 14f, GraphicsUnit.Pixel)` |
| 9 | 每日／每週排程 | **不實作** | 依使用者指示（2026-12-16）移除 |
| 10 | 系統匣駐留 | 部分 | 因排程不實作，「排程啟用時關閉視窗縮小至系統匣」不適用，關閉視窗即結束。系統匣仍用於開機自啟的隱藏待命，右鍵可開啟或結束 |
| 11 | 開機自動啟動 | 已做 | 主視窗底部核取方塊；`HKCU\...\Run`，參數 `--tray`，啟動後隱藏 |
| 12 | 版本號 `YYYYMMDD_HHMMSS` | 已做 | `build.ps1` 產生；寫入 `AssemblyInformationalVersion`（視窗標題與檔案屬性的「產品版本」可見）。檔案版本因 Win32 限制為 `年.月日.時分.秒` |
| 13 | 數位簽章 | 部分 | `build.ps1` 支援 `-Thumbprint`、`-CreateSelfSigned`、`-TimestampServer`。**目前沒有 CA 核發的程式碼簽署憑證，產出的 exe 未簽章**；自簽憑證不被其他電腦信任 |
| 14 | GitHub 發佈、MSVC/C++ `.gitignore` | 已做 | 私人 repo `kb-query`；`.gitignore` 含 MSVC/C++ 常見項目與 `BuildInfo.g.cs` |

## .NET Framework 版本

不一定要 4.8，可以降低。

- 程式使用 `async/await`、`Task.Run`（4.5 引入）與 `dynamic`（4.0 引入），沒有用到 4.6 以後才有的 API。因此**推測 4.5 以上即可執行**。
- 用內建 `csc.exe` 直接編譯時不會寫入目標框架屬性，執行檔不會被綁定在 4.8。
- Windows 10 全系列已內建 4.6 以上，Windows 11 內建 4.8，實務上不需要另外安裝。
- 未驗證：沒有在只裝 4.5／4.6 的機器上實測。要降到 4.0 需移除 `async/await` 與 `Task.Run`（改用 `Task.Factory.StartNew` 加 `ContinueWith`），影響 Windows 7 以前、只有 4.0 的環境，目前未做。

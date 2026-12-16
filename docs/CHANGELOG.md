# 異動紀錄

## 2026-12-16（補齊 AGENTS.md 規範）

- 新增系統匣（`--tray` 隱藏啟動）、開機自動啟動（主視窗底部核取方塊）、單一執行個體。排程（每日／每週）依指示不實作。
- 新增啟動環境檢查（WMI、Windows Update Agent），缺少時彈出視窗並提供修復指令。
- 按鈕、標籤、表格標頭採不同色彩；全域字型 14px。
- 新增 `build.ps1`：時間戳記版本號 `YYYYMMDD_HHMMSS`、x64 編譯、可選的數位簽章。預設不簽章，不會自動挑選憑證存放區內的憑證。
- `.gitignore` 擴充為 MSVC/C++ 範本，並排除 `BuildInfo.g.cs`。
- 新增 `docs/COMPLIANCE.md`：規範對照與 .NET 版本說明。

## 2026-12-16

- 專案更名為 `KbQuery_x64`：原始碼改為 `KbQuery_x64.cs`，輸出改為 `KbQuery_x64.exe`，`namespace` 改為 `KbQuery_x64`。
- 編譯參數加入 `/platform:x64`，強制編譯為 64 位元。
- ICON 與 LOGO 改用 `transform.svg` 轉出的 `logo.png`（256×256 透明背景），並重新產生 `app.ico`（16、32、48、256）。內嵌資源名稱由 `WRAP-logo.png` 改為 `logo.png`。
- 刪除不再使用的 `WRAP-logo.png` 與來源檔 `transform.svg`。

## 2026-12-10

- 新增 Windows KB 更新查詢工具（WinForms，.NET Framework 4.8，單一 `.cs`）：合併 WMI `Win32_QuickFixEngineering` 與 Windows Update 歷史紀錄，支援關鍵字篩選、批次比對、排序、匯出 CSV（UTF-8 with BOM）。
- 視窗圖示與左上角 LOGO 改用內嵌 PNG 產生，不依賴 `ExtractAssociatedIcon`。
- 建立 GitHub 私人儲存庫 `kb-query`。

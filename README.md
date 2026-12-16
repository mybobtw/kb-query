# kb-query

本機執行的 Windows KB 更新查詢小工具（WinForms，.NET Framework 4.8，單一 `.cs` 檔，不需第三方套件、不連網）。

資料來源：WMI `Win32_QuickFixEngineering`（QFE）與 Windows Update 歷史紀錄（WUA），依 KB 編號去重合併。支援關鍵字篩選、批次比對、排序與匯出 CSV（UTF-8 with BOM）。

## 編譯

使用 Windows 內建編譯器，不需安裝 Visual Studio（請在 PowerShell 執行）：

```powershell
& C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe /nologo /codepage:65001 /target:winexe /platform:x64 /out:KbQuery_x64.exe /win32icon:app.ico /resource:logo.png,logo.png /r:System.dll /r:System.Core.dll /r:System.Data.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Management.dll /r:Microsoft.CSharp.dll KbQuery_x64.cs
```

`/codepage:65001` 不可省略，否則中文字串會亂碼。



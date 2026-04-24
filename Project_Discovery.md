# 🚀 專案自動化排查與文件建立計畫 (Project Discovery Blueprint)

## 📋 執行目標
針對目前「未知的 C#/.NET 專案」進行深度掃描，自動產出結構化文件，以便後續上傳至 NotebookLM 進行架構分析。

---

## 🛠️ 第一階段：環境與結構偵察 (Discovery)
**請 AI 依序執行以下 PowerShell 指令：**

1. **目錄結構掃描**：
   - 指令：`powershell "Get-ChildItem -Recurse -Depth 3 | Select-Object FullName"`
   - 目的：產出 `Project_Structure.txt`，了解專案分層。

2. **依賴套件分析**：
   - 指令：`dotnet list package`
   - 目的：確認是否使用了 Entity Framework, MediatR, Dapper 等關鍵套件。

3. **專案屬性檢查**：
   - 指令：`powershell "Select-String -Path *.csproj -Pattern 'TargetFramework'"`
   - 目的：確認 .NET 版本（如 .NET 6, 7, 8）。

---

## 🔍 第二階段：核心邏輯提取 (Extraction)
**請 AI 自動讀取以下檔案內容並彙整：**

1. **啟動邏輯**：讀取 `Program.cs` 或 `Startup.cs`。
2. **組態設定**：讀取 `appsettings.json`（隱藏敏感資訊）。
3. **資料庫定義**：搜尋所有包含 `DbContext` 的檔案名稱。
4. **專案配置**：讀取主要的 `.csproj` 檔案。

---

## 📝 第三階段：產出 NotebookLM 專用報告
**請 AI 將上述搜集到的資訊，格式化產出為 `NotebookLM_Source.md`：**

### 報告格式規範：
1. **[Section 1: Project Metadata]**：列出 .NET 版本與核心 NuGet 套件。
2. **[Section 2: Architecture Layout]**：簡述目錄結構並預測採用的架構模式（如：微服務、三層式架構）。
3. **[Section 3: Core Logic Snippets]**：
   - 貼上 `Program.cs` 的核心註冊區塊。
   - 貼上 `appsettings.json` 的結構（刪除密碼）。
4. **[Section 4: Discovery Summary]**：AI 根據掃描結果，總結專案的進入點與核心業務邏輯所在位置。

---

## 🤖 執行規範（AI 自律守則）
- **模型調度**：上述指令請優先使用 `gemini-3-flash` 執行以節省配額。
- **自動化**：執行指令時請依照 `.antigravity` 白名單授權，無需逐項彈窗詢問。
- **安全性**：禁止讀取 `.env`、`secrets.json` 或任何包含金鑰的檔案。
- **完成通知**：所有檔案產出後，請列出產出清單並提供「上傳至 NotebookLM」的下一步建議。
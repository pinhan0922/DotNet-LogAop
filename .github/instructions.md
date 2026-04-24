\## 1. 語言與格式 (Language \& Format)

\- \*\*語言限制\*\*：所有回覆、技術分析、錯誤訊息，一律使用「繁體中文」。

\- \*\*代碼註解\*\*：必須使用 C# 標準的 \*\*XML 註解 (///)\*\*。

&#x20; - 每個方法 (Method) 頂部必須包含 `<summary>`、`<param>`、`<returns>`。

&#x20; - 關鍵邏輯必須有 `//` 行內註解說明「為什麼這麼設計」。



\## 2. 工程穩健性要求 (C# Specific Robustness)

\- \*\*錯誤處理\*\*：

&#x20; - 嚴禁空的 catch 區塊；必須使用 `ILogger` 記錄錯誤。

&#x20; - 涉及資料庫或外部 API 時，必須實作 `try-catch` 並考慮使用 `CancellationToken` 處理異步中斷。

\- \*\*異步標準\*\*：所有 I/O 操作必須使用 `async` / `await`。

\- \*\*相依性注入 (DI)\*\*：優先使用建構子注入 (Constructor Injection)，避免在函式內直接 `new` 實體。



\## 3. 調整功能的流程 (Standard Operating Procedure)

\- \*\*第一步：影響分析\*\*：掃描相關 `.cs` 檔案，找出所有引用該功能的地方（尤其是 Controller 或 Middleware）。

\- \*\*第二步：實作計畫\*\*：產出修改步驟，並註明是否需要變更 `appsettings.json` 或資料庫 Schema (Migration)。

\- \*\*第三步：執行修改\*\*：同步更新 XML 註解，並確保遵循 SOLID 原則。

\- \*\*第四步：本地驗證\*\*：

&#x20; - 執行 `dotnet build` 確保編譯成功。

&#x20; - 檢查是否有編譯警告 (Warnings)，並儘可能消除。


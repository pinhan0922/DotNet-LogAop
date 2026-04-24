# 🚀 LogAOP 開發與操作手冊 (User Manual)

本手冊提供給開發工程師，說明如何在各個 .NET 專案中快速導入並使用 **LogAOP** 類別庫，以實現零侵入式的錯誤攔截與效能監控。

---

## 1. 專案簡介
**LogAOP** 是一個基於 `AspectInjector` (編譯期 IL 注入) 的輕量級 AOP 類別庫（支援 .NET Standard 2.0）。
主要功能包含：
- 自動攔截並記錄方法拋出的例外（Exception）。
- 自動監控並記錄執行時間過長的方法（效能卡頓警告）。
- 支援參數內容的自動記錄與敏感資料（如密碼、Token）自動屏蔽。
- 支援 CorrelationId (追蹤 ID) 以利分散式追蹤。
- 支援 `ILogAOPSink` 擴充機制，可自訂 Log 輸出目標（例如寫入資料庫、傳送 Slack 通知）。

---

## 2. 快速安裝與註冊

### 2.1 引入類別庫
在你的應用程式專案（例如 ASP.NET Core Web API 或 Console App）中，加入對 `LogAOP.Core` 的專案參考或 NuGet 套件參考。

### 2.2 在 DI 容器中註冊
在應用程式的啟動檔（例如 `Program.cs` 或 `Startup.cs`）中註冊 LogAOP：

```csharp
using LogAOP.Core.Extensions;

var builder = WebApplication.CreateBuilder(args);

// 註冊 LogAOP 服務
builder.Services.AddErrorLogAOP(options =>
{
    options.EnableErrorLogging = true;
    options.EnablePerformanceLogging = true;
    options.SlowExecutionThresholdMs = 3000; // 3秒為慢速門檻
    options.EnableAutoMasking = true;
    options.EnableFileLogging = false;       // 是否輸出獨立 txt 檔案

    // 設定 CorrelationId 產生器 (例如與 HttpContext 整合)
    options.CorrelationIdFactory = () =>
        new HttpContextAccessor().HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N")[..8];
});
```

> **注意：** LogAOP 已支援 `IHostedService` 初始化，註冊後它會在應用程式完整啟動後自動與全域 `ILoggerFactory` 綁定。

---

## 3. 基本使用：如何攔截方法

LogAOP 的攔截有兩種觸發方式：

### 方式一：使用 `[ErrorLog]` 標記 (強烈建議)
在需要監控的方法或類別上加上 `[ErrorLog]` 屬性。

```csharp
using LogAOP.Core.Attributes;

// 標記在類別上，會攔截此類別下的所有公開方法
[ErrorLog(LogParameters = true)]
public class OrderService
{
    public void CreateOrder(OrderRequest request)
    {
        // 若此處拋出例外，LogAOP 會自動記錄 Error Log 並包含傳入參數
        throw new Exception("訂單建立失敗");
    }

    // 可自訂該方法的 Log 等級
    [ErrorLog(LogLevel = LogLevel.Critical)]
    public void DeleteOrder(int id)
    {
        // ...
    }
}
```

### 方式二：使用全域命名空間白名單
若不想在程式碼中四處加上 `[ErrorLog]`，可透過配置白名單來攔截特定命名空間下的所有方法。

```json
// appsettings.json
{
  "LogAOP": {
    "IncludeNamespaces": ["MyApp.Services", "MyApp.Controllers"],
    "ExcludeNamespaces": ["MyApp.Services.BackgroundJobs"]
  }
}
```
然後在註冊時綁定設定檔：
```csharp
builder.Services.AddErrorLogAOP(options => 
    builder.Configuration.GetSection("LogAOP").Bind(options));
```

---

## 4. 敏感資料屏蔽 (Data Masking)

在記錄錯誤或效能警告時，LogAOP 會自動將方法的傳入參數轉為字串記錄下來。為防止機密外洩，有兩種屏蔽方式：

### 1. 自動關鍵字屏蔽 (預設開啟)
只要參數名稱包含以下關鍵字（不分大小寫），其值就會自動被替換為 `[MASKED]`：
`password`, `pwd`, `token`, `secret`, `authorization`, `apikey`, `creditcard`, `cardno`

```csharp
// "password" 參數會被自動屏蔽
public void Login(string username, string password) { ... }
```

### 2. 標記 `[SensitiveData]` 屬性
對於名稱不在關鍵字清單內的敏感參數，可以手動標示 `[SensitiveData]`：

```csharp
using LogAOP.Core.Attributes;

public void ProcessPayment(string userId, [SensitiveData] string mySpecialKey) 
{ 
    // mySpecialKey 的值會被屏蔽
}
```

---

## 5. 進階擴充：自訂輸出 (ILogAOPSink)

LogAOP 預設會將資訊輸出到 .NET 的標準 `ILogger`。如果需要將錯誤直接寫入資料庫或發送通知給團隊，可以實作 `ILogAOPSink`。

### 步驟 1：實作介面
```csharp
using LogAOP.Core.Sinks;

public class SlackAlertSink : ILogAOPSink
{
    public void OnException(LogAOPContext context)
    {
        var msg = $"[錯誤] 方法 {context.MethodFullName} 發生例外: {context.Exception?.Message}";
        // ... 呼叫 Slack API 傳送 msg ...
    }

    public void OnSlowExecution(LogAOPContext context)
    {
        var msg = $"[效能] 方法 {context.MethodFullName} 執行緩慢，耗時 {context.ElapsedMs}ms";
        // ... 呼叫 Slack API 傳送 msg ...
    }
}
```

### 步驟 2：註冊 Sink
```csharp
builder.Services.AddErrorLogAOP(options =>
{
    options.Sinks.Add(new SlackAlertSink());
});
```

---

## 6. 配置選項總覽 (LogAOPOptions)

以下為支援的所有配置項目，皆可透過 `appsettings.json` 動態熱重載（免重啟）：

| 屬性名稱 | 預設值 | 說明 |
| :--- | :--- | :--- |
| `EnableErrorLogging` | `true` | 是否開啟例外攔截與紀錄 |
| `EnablePerformanceLogging` | `false` | 是否開啟慢速請求效能警告 |
| `SlowExecutionThresholdMs` | `3000` | 判定為慢速請求的毫秒門檻值 |
| `EnableAutoMasking` | `true` | 是否啟用根據參數名稱自動屏蔽敏感資料 |
| `SensitiveKeys` | `["password", "token"...]` | 自動屏蔽的參數名稱關鍵字清單 |
| `MaskText` | `"[MASKED]"` | 屏蔽時所取代的文字 |
| `ParameterMaxLength` | `2000` | 單一參數記錄的最大長度限制 |
| `EnableFileLogging` | `false` | 是否同時將 Log 寫入純文字檔案 |
| `LogFilePath` | `null` | Log 檔案的基礎路徑（會自動加上日期後綴） |
| `IncludeNamespaces` | `[]` | 白名單：需要全域攔截的命名空間前綴 |
| `ExcludeNamespaces` | `[]` | 黑名單：強制不攔截的命名空間前綴 |

---

## 7. 實際錯誤 Log 範本 (Error Log Examples)

LogAOP 會根據拋出的例外類型自動分類，並將完整的參數狀態、追蹤 ID、內部例外（InnerException）整理成易讀的格式。以下列舉幾種常見的錯誤呈現範本：

### 範例一：空值引用錯誤 (NullReferenceException)
最常見的程式錯誤，展示了帶有參數遮蔽（Token）的標準輸出：

```text
================================================================================
[觸發時間] 2026-04-24 15:30:45.123
[追蹤 ID]  4f8a9b2c
[錯誤位置] MyApp.Services.OrderService.CreateOrder
[錯誤分類] 空值引用錯誤 (Null Reference) - 程式試圖存取不存在的物件。
[錯誤類型] System.NullReferenceException
[傳入參數]
  - userId: user_7788
  - token: [MASKED]
[錯誤訊息]
  Object reference not set to an instance of an object.
[詳細堆疊]
   at MyApp.Services.OrderService.CreateOrder(String userId, String token) in C:\src\OrderService.cs:line 42
   at MyApp.Controllers.OrderController.Post(OrderRequest req)
================================================================================
```
*（結構化 Log 輸出：`[LogAOP] MyApp.Services.OrderService.CreateOrder 發生 NullReferenceException | 追蹤ID: 4f8a9b2c | 分類: 空值引用錯誤...`）*

### 範例二：連線逾時或資料庫錯誤 (TimeoutException / DbException)
展示包含 `InnerException`（內部原因）的詳細展開：

```text
================================================================================
[觸發時間] 2026-04-24 16:15:22.888
[追蹤 ID]  a1b2c3d4
[錯誤位置] MyApp.Repositories.UserRepository.GetUserByIdAsync
[錯誤分類] 資料庫錯誤 (SQL/Database Error) - 指令執行失敗或資料庫異常。
[錯誤類型] Microsoft.Data.SqlClient.SqlException
[傳入參數]
  - id: 9527
[錯誤訊息]
  A network-related or instance-specific error occurred while establishing a connection to SQL Server.
  └─ [內部原因 1] The wait operation timed out.
[詳細堆疊]
   at Microsoft.Data.SqlClient.SqlConnection.OnError(SqlException exception, Boolean breakConnection...)
   at MyApp.Repositories.UserRepository.GetUserByIdAsync(Int32 id) in C:\src\UserRepository.cs:line 88
================================================================================
```

### 範例三：權限不足 (UnauthorizedAccessException)
展示無傳入參數時的呈現狀態：

```text
================================================================================
[觸發時間] 2026-04-24 17:05:10.001
[追蹤 ID]  99x88y77
[錯誤位置] MyApp.Services.AdminService.DeleteSystemLog
[錯誤分類] 權限不足 (Access Denied) - 程式無權存取特定檔案或資源。
[錯誤類型] System.UnauthorizedAccessException
[傳入參數]
  (None)
[錯誤訊息]
  Access to the path 'C:\logs\system.log' is denied.
[詳細堆疊]
   at System.IO.FileStream.ValidateFileHandle(SafeFileHandle fileHandle)
   at MyApp.Services.AdminService.DeleteSystemLog() in C:\src\AdminService.cs:line 102
================================================================================
```

### 範例四：效能過慢警告 (Performance Warning)
當方法執行超過 `SlowExecutionThresholdMs` 門檻時，會觸發 Warning 等級的日誌：

```text
================================================================================
[效能過慢警告] 2026-04-24 18:20:00.555
[追蹤 ID]    e5f6g7h8
[執行位置]   MyApp.Services.ReportService.GenerateAnnualReport
[耗時]       4520 ms
[傳入參數]
  - year: 2025
  - includeDeleted: False
================================================================================
```
*（結構化 Log 輸出：`[LogAOP-Perf] MyApp.Services.ReportService.GenerateAnnualReport 執行 4520ms 超過門檻 | 追蹤ID: e5f6g7h8`）*

---

## 8. 常見問題 (FAQ)

**Q: 為什麼套用 `[ErrorLog]` 後沒有反應？**
A: 請確認你的專案中是否有安裝 `AspectInjector` NuGet 套件。因為 AOP 注入是在編譯期發生的，使用 LogAOP 的專案本身也必須能載入 `AspectInjector` 才能成功在編譯時將攔截程式碼織入（Weaving）。

**Q: 在非同步方法 (async Task) 中攔截準確嗎？**
A: 準確。LogAOP 會自動處理 `Task` 與 `Task<T>` 的狀態機，確保在非同步任務真正完成（或發生例外）時才停止計時器並記錄結果。

**Q: 日誌記錄的效能好嗎？**
A: LogAOP 內部已對核心的反射呼叫與泛型方法處理加入了 `ConcurrentDictionary` 快取，最大程度減少了高頻攔截時的效能損耗。建議在正式環境關閉不必要的方法參數記錄，以進一步提升效能。

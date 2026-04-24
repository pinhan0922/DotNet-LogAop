# 📦 NotebookLM 分析來源文件 — LogAOP 專案
> 本文件由 AI 自動產出，依照 `Project_Discovery.md` 計畫書執行深度掃描後彙整。
> 產出時間：2026-04-24

---

## [Section 1: Project Metadata]

### .NET 版本
| 項目 | 值 |
|:---|:---|
| 目標框架 | `netstandard2.0` |
| C# 語言版本 | `latest` |
| Nullable 參考型別 | ✅ 已啟用 |

### 核心 NuGet 套件
| 套件名稱 | 版本 | 用途說明 |
|:---|:---|:---|
| **AspectInjector** | 2.9.0 | 🔑 **核心引擎**：在編譯期透過 IL Weaving 注入 AOP 攔截邏輯，零執行時反射開銷 |
| **Microsoft.Extensions.Logging.Abstractions** | 10.0.5 | ILogger / ILoggerFactory 標準介面，解耦 Log 實作 |
| **Microsoft.Extensions.DependencyInjection** | 10.0.5 | DI 容器整合，提供 `IServiceCollection.AddErrorLogAOP()` 擴充方法 |
| **Microsoft.Extensions.Options** | 10.0.5 | `IOptionsMonitor<LogAOPOptions>` 熱重載設定支援 |
| **NETStandard.Library** | 2.0.3 | 自動參考的基礎程式庫（相容性保證）|

> ⚠️ 注意：此專案為 `netstandard2.0` 類別庫（非可執行程式），設計為被其他 ASP.NET Core 應用程式引用。

---

## [Section 2: Architecture Layout]

### 目錄結構
```
LogAOP/                              ← 解決方案根目錄
├── .antigravity                     ← AI 助理設定檔（角色、權限、自動化規則）
├── .github/
│   └── instructions.md             ← 開發規範（語言、XML 註解、工程穩健性）
├── LogAOP.sln                       ← 解決方案檔
├── Project_Discovery.md             ← 專案自動化排查計畫書
├── README_LogAOP.md                 ← 使用說明文件
└── src/
    └── LogAOP.Core/                 ← 唯一專案（.NET Standard 2.0 類別庫）
        ├── Aspects/
        │   └── ErrorLogAspect.cs   ← 🔑 核心攔截邏輯（Around Advice）
        ├── Attributes/
        │   ├── ErrorLogAttribute.cs     ← 使用者標記標籤
        │   └── SensitiveDataAttribute.cs ← 參數敏感資料屏蔽標籤
        ├── Extensions/
        │   └── ServiceCollectionExtensions.cs ← DI 擴充方法 (AddErrorLogAOP)
        ├── InternalFileLogger.cs    ← 獨立檔案寫入器（執行緒安全）
        ├── LogAOPConfig.cs          ← 全域靜態設定橋接器
        ├── LogAOPOptions.cs         ← 設定 POCO（可熱重載）
        └── LogAOP.Core.csproj       ← 專案設定檔
```

### 架構模式分析
此專案採用 **AOP（面向切面程式設計）+ 類別庫封裝** 的設計模式，具體特徵：

1. **Compile-Time Weaving（編譯期注入）**：使用 `AspectInjector` 在建置時將攔截邏輯直接植入 IL，避免了執行期 Proxy 的效能開銷（不同於 Castle DynamicProxy 方案）。
2. **橫切關注點（Cross-Cutting Concerns）分離**：錯誤記錄、效能監控等「橫切」邏輯完全從業務邏輯中分離，零侵入。
3. **Options Pattern（設定模式）**：採用 `IOptionsMonitor<LogAOPOptions>` 實現設定熱重載，無需重啟伺服器。
4. **靜態全域橋接**：`LogAOPConfig`（靜態類別）充當 AOP 攔截器與 DI 容器之間的橋樑，解決 AOP Aspect 無法直接透過 DI 取得服務的問題。

---

## [Section 3: Core Logic Snippets]

### 3-A：Program.cs 核心註冊區塊（引用端）
此專案本身為類別庫，以下為**消費端 ASP.NET Core 應用**的標準接入方式：

```csharp
// Program.cs（使用者的應用程式）
using LogAOP.Core.Extensions;

// Step 1: 在 DI 容器中一行完成所有設定
builder.Services.AddErrorLogAOP(options =>
{
    // 從 appsettings.json 熱重載
    builder.Configuration.GetSection("LogAOP").Bind(options);

    // 指定攔截命名空間（白名單），避免全域污染
    options.IncludeNamespaces = new List<string> { "MyApp.Services", "MyApp.Controllers" };
    options.ExcludeNamespaces = new List<string> { "MyApp.Models" };

    // 效能監控設定
    options.EnablePerformanceLogging = true;
    options.SlowExecutionThresholdMs = 2000; // 超過 2 秒記錄警告

    // 獨立檔案日誌
    options.EnableFileLogging = true;
    options.LogFilePath = "Logs/error_log.txt"; // 實際寫入：Logs/error_log_20240424.txt
});
```

### 3-B：appsettings.json 設定結構
```json
{
  "LogAOP": {
    "EnableErrorLogging": true,
    "EnablePerformanceLogging": true,
    "SlowExecutionThresholdMs": 3000,
    "EnableFileLogging": true,
    "LogFilePath": "Logs/error_log.txt",
    "ParameterMaxLength": 1000,
    "EnableAutoMasking": true,
    "MaskText": "[MASKED]",
    "SensitiveKeys": ["password", "pwd", "token", "secret", "apikey"],
    "IncludeNamespaces": ["MyApp.Services"],
    "ExcludeNamespaces": ["MyApp.Models"]
  }
}
```

### 3-C：核心 Aspect 攔截流程（ErrorLogAspect.cs 摘要）
```
Handle() [Around Advice]
│
├─ ShallIntercept() → 命名空間白/黑名單過濾
│
├─ 執行目標方法 target(args)
│
├─ 判斷返回值型別：
│   ├─ Task<T>       → WrapTaskGeneric<T>()（保留泛型型別）
│   ├─ Task          → WrapTask()（純 awaitable）
│   ├─ ValueTask<T>  → 轉 AsTask() 後再包裝
│   ├─ IEnumerable<Task> → 逐一包裝
│   └─ 其他同步返回值 → 直接回傳
│
├─ catch(Exception ex)
│   ├─ LogException() → 標準化格式寫入 ILogger + 獨立檔案
│   └─ throw;（不吞例外）
│
└─ CheckPerformance() → 若超過門檻，發出 LogWarning
```

### 3-D：LogAOPOptions 完整設定項
| 屬性 | 型別 | 預設值 | 說明 |
|:---|:---|:---|:---|
| `EnableErrorLogging` | bool | `true` | 總開關：例外攔截與記錄 |
| `EnablePerformanceLogging` | bool | `false` | 效能監控開關 |
| `SlowExecutionThresholdMs` | int | `3000` | 慢速警告門檻（毫秒）|
| `EnableAutoMasking` | bool | `true` | 關鍵字自動屏蔽 |
| `SensitiveKeys` | HashSet | password, token... | 敏感字段關鍵字清單 |
| `MaskText` | string | `[MASKED]` | 屏蔽後顯示文字 |
| `ParameterMaxLength` | int | `2000` | 單一參數最大記錄長度 |
| `EnableFileLogging` | bool | `false` | 是否寫入實體檔案 |
| `LogFilePath` | string? | `null` | 檔案路徑（自動加日期後綴）|
| `IncludeNamespaces` | List | `[]` | 攔截白名單（前綴比對）|
| `ExcludeNamespaces` | List | `[]` | 攔截黑名單（優先於白名單）|

---

## [Section 4: Discovery Summary]

### 專案定位
**LogAOP.Core** 是一個 **零侵入式、自動化日誌與效能監控的 .NET Standard 類別庫**，可被任意 .NET 應用程式（ASP.NET Core、Console App 等）引用。

### 各模組職責一覽
| 模組 | 檔案 | 核心職責 |
|:---|:---|:---|
| **攔截引擎** | `Aspects/ErrorLogAspect.cs` | Around Advice 主邏輯、同步/異步返回值處理、效能計時 |
| **觸發標籤** | `Attributes/ErrorLogAttribute.cs` | 使用者掛載標記，觸發 AspectInjector 注入 |
| **敏感屏蔽** | `Attributes/SensitiveDataAttribute.cs` | 標記參數為敏感資料，強制輸出為 [MASKED] |
| **全域橋接** | `LogAOPConfig.cs` | 靜態類別，解決 Aspect 無法 DI 注入的問題，橋接 ILoggerFactory |
| **設定模型** | `LogAOPOptions.cs` | 所有行為開關的 POCO，支援 IOptionsMonitor 熱重載 |
| **DI 擴充** | `Extensions/ServiceCollectionExtensions.cs` | 一行完成 `AddErrorLogAOP()` 註冊 |
| **檔案寫入** | `InternalFileLogger.cs` | Lock 保護的執行緒安全檔案寫入，自動日期後綴 |

### 關鍵設計決策
1. **為何選擇 `AspectInjector` 而非 `Castle DynamicProxy`？**
   → 編譯期注入，效能接近零損耗；Castle 需要虛擬方法且有執行期 Proxy 開銷。

2. **為何 `LogAOPConfig` 是靜態類別？**
   → AspectInjector 的 Aspect 類別由框架自動實例化，無法透過 DI 建構子注入，只能透過靜態全域存取 Logger。

3. **為何對 `Task<T>` 使用 Reflection 包裝？**
   → Around Advice 回傳型別固定為 `object`，必須透過 `MakeGenericMethod` 反射呼叫 `WrapTaskGeneric<T>()` 才能保留泛型型別資訊，避免丟失 `Task<T>` 的回傳值。

4. **命名空間過濾的優先順序**：
   `ExcludeNamespaces 黑名單` > `IncludeNamespaces 白名單` > `有 [ErrorLog] Attribute 強制攔截`

### 專案進入點與業務邏輯位置
- **此專案本身沒有程式進入點**（類別庫），沒有 `Program.cs`。
- **核心業務邏輯**位於 `Aspects/ErrorLogAspect.cs` 的 `Handle()` 方法（第 18 行起）。
- **使用者接入點**為 `Extensions/ServiceCollectionExtensions.cs` 的 `AddErrorLogAOP()` 方法。
- **設定變更進入點**為 `LogAOPOptions.cs` 各屬性與 `appsettings.json` 中的 `LogAOP` 區段。

### 潛在改善觀察點（供 NotebookLM 分析參考）
1. `ServiceCollectionExtensions.cs` 第 25 行呼叫了 `services.BuildServiceProvider()`，在 ASP.NET Core 中屬於**反模式（Anti-Pattern）**，可能造成 DI 容器重複建構問題。
2. `ErrorLogAspect` 目前的 `[Aspect(Scope.Global)]` 設定為全域注入，若命名空間過濾設定不當可能攔截到框架內部方法。
3. 尚未看到單元測試專案，建議後續補充 xUnit/NUnit 測試覆蓋。

---

*文件產出依照 `Project_Discovery.md` 三階段計畫執行。*

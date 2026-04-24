# 🚀 Project Discovery 報告 - LogAOP
*(自動產出，提供 NotebookLM 進行架構分析使用)*

## [Section 1: Project Metadata]
- **專案名稱**: LogAOP
- **核心定位**: 零侵入式 AOP 錯誤攔截與效能監控類別庫
- **目標框架 (TargetFramework)**: 
  - `LogAOP.Core`: `netstandard2.0` (確保最高相容性)
  - `LogAOP.Core.Tests`: `net8.0` (xUnit 測試環境)
- **核心 NuGet 依賴套件**:
  - `AspectInjector` (2.9.0) - 提供編譯期 IL 程式碼注入的 AOP 引擎
  - `Microsoft.Extensions.DependencyInjection` (10.0.5) - DI 支援
  - `Microsoft.Extensions.Logging.Abstractions` (10.0.5) - 抽象日誌支援
  - `Microsoft.Extensions.Hosting.Abstractions` (10.0.5) - 應用程式生命週期管理支援 (IHostedService)
  - `Microsoft.Extensions.Options` (10.0.5) - 配置支援

---

## [Section 2: Architecture Layout]
本專案採用典型的「類別庫 + 測試專案」雙層結構。

**目錄結構摘要：**
```text
c:\Harry\LogAOP\
 ├─ src\
 │   ├─ LogAOP.Core\                 (核心類別庫專案)
 │   │   ├─ Aspects\
 │   │   │   └─ ErrorLogAspect.cs    (核心 AOP 攔截器實作，包含同步/非同步的攔截與計時)
 │   │   ├─ Attributes\
 │   │   │   ├─ ErrorLogAttribute.cs (標記攔截目標)
 │   │   │   └─ SensitiveDataAttribute.cs (標記敏感參數)
 │   │   ├─ Extensions\
 │   │   │   └─ ServiceCollectionExtensions.cs (DI 註冊擴充方法)
 │   │   ├─ Sinks\
 │   │   │   ├─ ILogAOPSink.cs       (自訂輸出介面)
 │   │   │   └─ LogAOPContext.cs     (Sink 資料傳遞模型)
 │   │   ├─ LogAOPConfig.cs          (靜態全域配置，具 volatile 執行緒安全)
 │   │   ├─ LogAOPInitializer.cs     (IHostedService 實作，負責啟動後初始化靜態變數)
 │   │   └─ LogAOPOptions.cs         (所有可供使用者設定的選項參數)
 │   │
 │   └─ LogAOP.Core.Tests\           (xUnit 單元測試專案)
 │       ├─ Helpers\                 (測試輔助用的 FakeLogger 等)
 │       ├─ ErrorLogAspectTests.cs   (基本攔截邏輯測試)
 │       ├─ PerformanceLoggingTests.cs (效能監控測試)
 │       └─ SensitiveMaskingTests.cs (敏感資料屏蔽測試)
```

**架構模式預測：**
這是一個 **基礎建設組件 (Infrastructure Library)**。
採用了 **AOP (Aspect-Oriented Programming)** 設計模式，透過編譯期織入 (Compile-time Weaving) 實作橫切關注點 (Cross-cutting Concerns)，使得依賴此庫的應用程式可以在不修改既有商業邏輯的前提下，獲得全面的例外記錄與效能追蹤。

---

## [Section 3: Core Logic Snippets]

### 3.1 啟動與 DI 註冊邏輯 (`ServiceCollectionExtensions.cs`)
```csharp
public static IServiceCollection AddErrorLogAOP(
    this IServiceCollection services,
    Action<LogAOPOptions>? configure = null)
{
    // 套用使用者設定至 IOptions 體系（支援 IOptionsMonitor 熱重載）
    if (configure != null)
        services.Configure(configure);

    services.AddOptions<LogAOPOptions>();

    // 透過 IHostedService 延遲初始化，使用真實的完整 DI 容器
    // 避免 BuildServiceProvider() 導致 DI 容器重複建構的問題
    services.AddHostedService<LogAOPInitializer>();

    return services;
}
```

### 3.2 參數設定模型 (`LogAOPOptions.cs` 摘要)
```csharp
public class LogAOPOptions
{
    public bool EnableErrorLogging { get; set; } = true;
    public bool EnablePerformanceLogging { get; set; } = false;
    public int SlowExecutionThresholdMs { get; set; } = 3000;
    public HashSet<string> SensitiveKeys { get; set; } = new HashSet<string> { "password", "token", "secret" /* ... */ };
    public int ParameterMaxLength { get; set; } = 2000;
    public string MaskText { get; set; } = "[MASKED]";
    public bool EnableAutoMasking { get; set; } = true;
    public bool EnableFileLogging { get; set; } = false;
    public Func<string>? CorrelationIdFactory { get; set; }
    public List<ILogAOPSink> Sinks { get; set; } = new List<ILogAOPSink>();
}
```

### 3.3 AOP 攔截器核心邏輯 (`ErrorLogAspect.cs` 摘要)
```csharp
[Advice(Kind.Around, Targets = Target.Method)]
public object Handle(
    [Argument(Source.Target)] Func<object[], object> target,
    [Argument(Source.Arguments)] object[] args,
    [Argument(Source.Metadata)] MethodBase method,
    [Argument(Source.Triggers)] Attribute[] triggers)
{
    // 判斷是否需要攔截
    var options = LogAOPConfig.Options;
    if (!ShallIntercept(method, options, attribute != null))
        return target(args);

    // 啟動效能監控計時器
    var sw = options.EnablePerformanceLogging ? Stopwatch.StartNew() : null;

    try
    {
        var result = target(args);
        // 處理非同步 (Task / ValueTask) 的反射動態包裝
        if (result is Task task)
        {
             // 使用快取的 MethodInfo 進行泛型動態調用
             return GetWrapTaskGenericMethod(resultType).Invoke(this, ...);
        }
        
        CheckPerformance(sw, options, method, args, attribute);
        return result;
    }
    catch (Exception ex)
    {
        CheckPerformance(sw, options, method, args, attribute);
        if (options.EnableErrorLogging)
            LogException(ex, method, args, attribute, options); // 內部整合了 ILogAOPSink
        throw;
    }
}
```

---

## [Section 4: Discovery Summary]

**AI 專案探勘總結：**
1. **專案定位與現狀**：LogAOP 是一個高度完成且經過重構優化的 AOP 類別庫，目前版本 (v1.1.0) 已解決了依賴注入的反模式 (Anti-pattern)、執行緒安全問題 (volatile)、以及高頻調用下的效能瓶頸 (Reflection Cache)。
2. **核心擴充性**：專案透過 `ILogAOPSink` 介面實現了對外輸出的擴充性，同時支援透過 `CorrelationIdFactory` 來與 ASP.NET Core 的分散式追蹤 (Distributed Tracing) 進行整合。
3. **穩定度**：專案包含完整的 `xUnit` 測試覆蓋（12 個測試案例），涵蓋了非同步攔截、參數屏蔽、以及靜態全域變數防護等核心情境。
4. **進入點**：
   - **使用者端**：藉由呼叫 `AddErrorLogAOP()` 註冊，並透過在商業邏輯掛載 `[ErrorLog]` 來啟用監控。
   - **程式碼入口**：所有的請求執行都會進入 `ErrorLogAspect.Handle` 方法，該方法是整個 AOP 織入的靈魂所在。

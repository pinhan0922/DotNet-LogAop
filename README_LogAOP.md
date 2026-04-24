# 🛠️ LogAOP 使用與功能指南

這是一套基於 **AOP (Aspect-Oriented Programming)** 技術開發的自動化日誌與效能監控機制。它能讓您在不用撰寫重複 `try-catch` 的情況下，優雅地處理錯誤與監控系統效能。

---

## 🌟 核心功能與效果

| 功能項目 | 達成效果 |
| :--- | :--- |
| **自動例外攔截** | 只要掛上標籤，方法出錯時會自動記錄詳細堆疊、傳入參數，不再需要手動補 Log。 |
| **效能卡頓監控** | 自動偵測執行超過設定時間的方法，幫助您抓出隱形的 **Web Lock** 或慢速資料庫查詢。 |
| **動態熱開關** | 支援即時修改 `appsettings.json` 來控制 Log 開關，不需重啟或停止伺服器。 |
| **參數自動屏蔽** | 內建名稱過濾與 `[SensitiveData]` 標籤，確保密碼、個資等敏感內容不被寫入日誌。 |
| **標準化輸出** | 統一所有錯誤的日誌格式，包含「觸發時間」、「錯誤分類」與「完整內部例外原因」。 |

---

## 🚀 如何引用與安裝

### 1. 加入專案引用
將 `LogAOP.Core` 專案加入到您的解決方案中，並在您的主專案（例如 Web 專案）中：
1. **加入專案參考**：`Add Reference` 選取 `LogAOP.Core`。
2. **安裝必要套件**：透過 NuGet 安裝 `AspectInjector` (此為觸發攔截的核心)。

### 2. 在 DI 容器中註冊
在您的 `Program.cs` (or `Startup.cs`) 加入以下代碼：

```csharp
using LogAOP.Core.Extensions;

// 註冊 LogAOP 並綁定設定
builder.Services.AddErrorLogAOP(options => 
{
    // 您可以從 appsettings.json 讀取，也可以在程式中寫死
    builder.Configuration.GetSection("LogAOP").Bind(options);
    
    // 範例設定
    options.LogFilePath = "C:\\Logs\\YourAppLog.txt"; 
    options.EnablePerformanceLogging = true; // 開啟效能偵測
    options.SlowExecutionThresholdMs = 2000; // 超過 2 秒就記一筆警告
});
```

### 3. 設定 appsettings.json (可隨時動態修改)
```json
"LogAOP": {
  "EnableErrorLogging": true,
  "EnablePerformanceLogging": true,
  "SlowExecutionThresholdMs": 3000,
  "EnableFileLogging": true,
  "LogFilePath": "Logs/error_log.txt",
  "ParameterMaxLength": 1000
}
```

#### 設定項目說明：
| 屬性名稱 | 型別 | 說明 |
| :--- | :--- | :--- |
| **EnableErrorLogging** | bool | **總開關**：是否攔截並記錄 `Exception` 錯誤日誌。 |
| **EnablePerformanceLogging** | bool | **效能開關**：是否紀錄執行過慢 (Web Lock) 的方法。 |
| **SlowExecutionThresholdMs** | int | **門檻值**：執行超過此毫秒數即紀錄為「效能過慢警告」。 |
| **EnableFileLogging** | bool | **檔案開關**：是否要將日誌內容寫入到實體 `.txt` 檔案中。 |
| **LogFilePath** | string | **檔案路徑**：日誌檔案存放的位址。 |
| **ParameterMaxLength** | int | **長度限制**：紀錄參數時的最大字元數，防止 Log 檔案因參數過大而肥大。 |


---

## 📝 如何在程式中使用

### 基本用法：自動補捉錯誤與卡頓
只需在類別或特定的方法上掛上 `[ErrorLog]`。

```csharp
[ErrorLog] // 掛在類別上，該類別內所有方法都會被監控
public class AccountService 
{
    [ErrorLog(LogParameters = true)] // 也可以掛在單一方法，並開啟參數紀錄
    public void Login(string userId, string password) 
    {
        // 1. 如果這裡拋出 Exception，LogAOP 會自動記下 userID 與詳細錯誤
        // 2. 如果這裡跑了 5 秒，LogAOP 會主動發出 [效能過慢警告]
    }
}
```

### 安全性用法：屏蔽敏感資料
如果您不希望某個參數內容被寫進 Log（如身分證字號、密碼）：

```csharp
public void UpdateMember([SensitiveData] string password) 
{
    // 就算開啟了 LogParameters，password 的內容也會被顯示為 [MASKED]
}
```

---

## 💡 為什麼要用這套機制？ (Pain Point Solution)

1.  **解決「靈異現象」**：
    有些 Web Lock 只發生在大量連線時，且**沒有報錯**。開啟 `EnablePerformanceLogging` 後，這些「沒報錯但執行過慢」的過程會無所遁形。
2.  **節省 90% 的日誌程式碼**：
    您不再需要在每個 Controller 的 Action 裡寫 `try { ... } catch(Exception ex) { _logger.LogError(ex); }`。
3.  **輕鬆排查內部錯誤**：
    LogAOP 會自動展開 `InnerException`。例如資料庫執行失敗時，它會直接秀出底層最原始的 SQL 錯誤訊息，而不是只有外層的 "An error occurred"。

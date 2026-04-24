using System;
using System.Collections.Generic;
using LogAOP.Core.Sinks;

namespace LogAOP.Core
{
    /// <summary>
    /// LogAOP 的所有行為設定項目。
    /// 支援透過 <c>appsettings.json</c> 的 <c>LogAOP</c> 區段動態熱重載（無需重啟服務）。
    /// </summary>
    public class LogAOPOptions
    {
        /// <summary>
        /// 是否啟用例外錯誤攔截與紀錄。
        /// 預設：<c>true</c>
        /// </summary>
        public bool EnableErrorLogging { get; set; } = true;

        /// <summary>
        /// 是否啟動效能卡頓/慢速請求紀錄。
        /// 預設：<c>false</c>
        /// </summary>
        public bool EnablePerformanceLogging { get; set; } = false;

        /// <summary>
        /// 判定為慢速請求的毫秒數門檻值。
        /// 預設：3000 ms
        /// </summary>
        public int SlowExecutionThresholdMs { get; set; } = 3000;

        /// <summary>
        /// 自動屏蔽的參數名稱關鍵字清單（不分大小寫前綴/包含比對）。
        /// 符合的參數值將被替換為 <see cref="MaskText"/>。
        /// </summary>
        public HashSet<string> SensitiveKeys { get; set; } = new HashSet<string>
        {
            "password", "pwd", "token", "secret", "authorization", "apikey", "creditcard", "cardno"
        };

        /// <summary>
        /// 單一參數值記錄的最大字元數，防止 Log 因超大型物件而過於肥大。
        /// 預設：2000 字元
        /// </summary>
        public int ParameterMaxLength { get; set; } = 2000;

        /// <summary>
        /// 敏感資料屏蔽後顯示的替代文字。
        /// 預設：<c>[MASKED]</c>
        /// </summary>
        public string MaskText { get; set; } = "[MASKED]";

        /// <summary>
        /// 是否根據 <see cref="SensitiveKeys"/> 自動屏蔽參數值。
        /// 預設：<c>true</c>
        /// </summary>
        public bool EnableAutoMasking { get; set; } = true;

        /// <summary>
        /// 是否啟用獨立檔案紀錄（Log 內容寫入至實體 .txt 檔案）。
        /// 預設：<c>false</c>
        /// </summary>
        public bool EnableFileLogging { get; set; } = false;

        /// <summary>
        /// Log 檔案基礎路徑（<see cref="EnableFileLogging"/> 為 true 時有效）。
        /// 實際寫入時會自動加上日期後綴，例如 <c>error_log_20240424.txt</c>。
        /// </summary>
        public string? LogFilePath { get; set; }

        /// <summary>
        /// 需要攔截的命名空間白名單（前綴比對，例如 <c>MyApp.Services</c>）。
        /// 若清單為空，則不攔截任何沒有 <c>[ErrorLog]</c> Attribute 的方法。
        /// </summary>
        public List<string> IncludeNamespaces { get; set; } = new List<string>();

        /// <summary>
        /// 強制排除的命名空間黑名單（優先於 <see cref="IncludeNamespaces"/>）。
        /// 例如 <c>MyApp.Models</c> 可防止 Model 類別被攔截。
        /// </summary>
        public List<string> ExcludeNamespaces { get; set; } = new List<string>();

        // -------------------------------------------------------------------------
        // Issue #5：CorrelationId 追蹤支援
        // -------------------------------------------------------------------------

        /// <summary>
        /// 自訂追蹤 ID 產生器委派。
        /// 若未設定，則自動嘗試取得 <c>System.Diagnostics.Activity.Current?.TraceId</c>；
        /// 若 Activity 也不存在，則產生隨機短 ID。
        /// </summary>
        /// <example>
        /// <code>
        /// // 與 ASP.NET Core HttpContext 整合
        /// options.CorrelationIdFactory = () =>
        ///     httpContextAccessor.HttpContext?.TraceIdentifier ?? Guid.NewGuid().ToString("N")[..8];
        /// </code>
        /// </example>
        public Func<string>? CorrelationIdFactory { get; set; }

        // -------------------------------------------------------------------------
        // Issue #7：ILogAOPSink 可擴充輸出介面
        // -------------------------------------------------------------------------

        /// <summary>
        /// 自訂輸出 Sink 清單。
        /// 在標準 ILogger 輸出之後，LogAOP 還會依序呼叫每個 Sink 的對應方法。
        /// 可用於將事件推送至 Slack、資料庫、Email 等任意目標。
        /// </summary>
        public List<ILogAOPSink> Sinks { get; set; } = new List<ILogAOPSink>();
    }
}

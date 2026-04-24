using System;
using System.Collections.Generic;

namespace LogAOP.Core.Sinks
{
    /// <summary>
    /// 攔截事件的上下文資料，傳遞給所有已註冊的 <see cref="ILogAOPSink"/> 實作。
    /// 包含觸發事件的方法資訊、例外內容、效能耗時與追蹤 ID。
    /// </summary>
    public class LogAOPContext
    {
        /// <summary>被攔截方法的完整名稱（命名空間.類別.方法）。</summary>
        public string MethodFullName { get; set; } = string.Empty;

        /// <summary>本次請求的追蹤 ID，可對應至 Activity.TraceId 或自訂產生器。</summary>
        public string CorrelationId { get; set; } = string.Empty;

        /// <summary>發生的例外；若為效能事件則為 null。</summary>
        public Exception? Exception { get; set; }

        /// <summary>方法執行耗時（毫秒）。</summary>
        public long ElapsedMs { get; set; }

        /// <summary>已處理過敏感屏蔽後的參數鍵值字典（參數名稱 → 值字串）。</summary>
        public IReadOnlyDictionary<string, string> Parameters { get; set; }
            = new Dictionary<string, string>();

        /// <summary>事件觸發的本機時間。</summary>
        public DateTime Timestamp { get; set; } = DateTime.Now;

        /// <summary>錯誤分類描述文字（例如「資料庫錯誤」）。</summary>
        public string ErrorCategory { get; set; } = string.Empty;
    }
}

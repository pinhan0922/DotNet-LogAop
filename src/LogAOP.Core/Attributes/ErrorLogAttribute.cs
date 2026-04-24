using System;
using Microsoft.Extensions.Logging;
using AspectInjector.Broker;
using LogAOP.Core.Aspects;

namespace LogAOP.Core.Attributes
{
    /// <summary>
    /// 將 <see cref="ErrorLogAspect"/> 注入至標記的方法或類別。
    /// 標記後，LogAOP 將自動攔截例外、記錄傳入參數，並在啟用效能監控時發出慢速警告。
    /// </summary>
    /// <example>
    /// <code>
    /// [ErrorLog]                              // 類別層級：監控所有方法
    /// public class OrderService
    /// {
    ///     [ErrorLog(LogParameters = true)]    // 方法層級：記錄傳入參數
    ///     public void CreateOrder(string userId, [SensitiveData] string token) { ... }
    /// }
    /// </code>
    /// </example>
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
    [Injection(typeof(ErrorLogAspect))]
    public class ErrorLogAttribute : Attribute
    {
        /// <summary>
        /// 發生例外時記錄的 Log 等級。預設：<see cref="LogLevel.Error"/>
        /// </summary>
        public LogLevel LogLevel { get; set; } = LogLevel.Error;

        /// <summary>
        /// 是否在 Log 中記錄傳入參數（已套用敏感屏蔽）。預設：<c>true</c>
        /// </summary>
        public bool LogParameters { get; set; } = true;

        /// <summary>
        /// 自定義 Log 分類名稱（Category Name），若未設定則使用宣告類別的完整名稱。
        /// </summary>
        public string? CategoryName { get; set; }
    }
}

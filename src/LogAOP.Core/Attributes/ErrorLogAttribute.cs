using System;
using Microsoft.Extensions.Logging;
using AspectInjector.Broker;
using LogAOP.Core.Aspects;

namespace LogAOP.Core.Attributes
{
    [AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
    [Injection(typeof(ErrorLogAspect))]
    public class ErrorLogAttribute : Attribute
    {
        /// <summary>
        /// 發生異常時記錄的 Log 層級，預設為 Error
        /// </summary>
        public LogLevel LogLevel { get; set; } = LogLevel.Error;

        /// <summary>
        /// 是否記錄傳入參數
        /// </summary>
        public bool LogParameters { get; set; } = true;

        /// <summary>
        /// 自定義分類名稱 (Category Name)，若未設定則使用類別全名
        /// </summary>
        public string? CategoryName { get; set; }
    }
}

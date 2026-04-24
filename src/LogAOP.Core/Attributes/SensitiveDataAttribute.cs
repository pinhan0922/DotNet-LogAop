using System;

namespace LogAOP.Core.Attributes
{
    /// <summary>
    /// 標記此參數為敏感資料，攔截器將自動屏蔽其內容
    /// </summary>
    [AttributeUsage(AttributeTargets.Parameter, AllowMultiple = false)]
    public class SensitiveDataAttribute : Attribute
    {
    }
}

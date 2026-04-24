using System;
using System.Threading.Tasks;
using LogAOP.Core.Attributes;

namespace LogAOP.Core.Tests.Helpers
{
    /// <summary>
    /// 測試用服務類別，提供各種帶有 [ErrorLog] 的方法供 AspectInjector 在編譯期注入。
    /// </summary>
    public class TestService
    {
        /// <summary>拋出 ArgumentException 的同步方法。</summary>
        [ErrorLog(LogParameters = true)]
        public void ThrowSync(string input)
        {
            throw new ArgumentException("測試用 ArgumentException", nameof(input));
        }

        /// <summary>拋出例外的非同步 Task 方法。</summary>
        [ErrorLog(LogParameters = true)]
        public async Task ThrowAsync(string input)
        {
            await Task.Delay(1);
            throw new InvalidOperationException("測試用 InvalidOperationException");
        }

        /// <summary>拋出例外的 Task&lt;T&gt; 方法。</summary>
        [ErrorLog(LogParameters = true)]
        public async Task<int> ThrowAsyncGeneric(int value)
        {
            await Task.Delay(1);
            throw new TimeoutException("測試用 TimeoutException");
        }

        /// <summary>正常執行且回傳字串（不拋出例外）。</summary>
        [ErrorLog(LogParameters = true)]
        public string ReturnNormally(string input) => $"OK:{input}";

        /// <summary>含有敏感參數 password 的方法（應自動屏蔽）。</summary>
        [ErrorLog(LogParameters = true)]
        public void LoginWithPassword(string username, string password)
        {
            throw new UnauthorizedAccessException("登入失敗");
        }

        /// <summary>含有 [SensitiveData] 標記的方法。</summary>
        [ErrorLog(LogParameters = true)]
        public void WithSensitiveAttribute(string userId, [SensitiveData] string token)
        {
            throw new Exception("敏感資料測試例外");
        }

        /// <summary>執行速度很慢（超過門檻）的同步方法。</summary>
        [ErrorLog]
        public void SlowMethod()
        {
            System.Threading.Thread.Sleep(100); // 配合測試中設定的低門檻
        }
    }
}

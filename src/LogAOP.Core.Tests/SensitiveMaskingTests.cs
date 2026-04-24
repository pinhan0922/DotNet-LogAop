using System;
using System.Linq;
using LogAOP.Core.Tests.Helpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LogAOP.Core.Tests
{
    /// <summary>
    /// 驗證敏感資料屏蔽邏輯：SensitiveKeys 關鍵字自動遮蔽、[SensitiveData] Attribute 遮蔽。
    /// </summary>
    public class SensitiveMaskingTests
    {
        private readonly FakeLoggerFactory _fakeFactory;
        private readonly TestService _sut;

        public SensitiveMaskingTests()
        {
            _fakeFactory = new FakeLoggerFactory();
            LogAOPConfig.LoggerFactory = _fakeFactory;
            LogAOPConfig.ServiceProvider = null; // 清除 ServiceProvider
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,
                EnableAutoMasking = true,
                LogFilePath = null,
                EnableFileLogging = false,
                MaskText = "[MASKED]"
            };
            _sut = new TestService();
        }

        [Fact(DisplayName = "參數名稱含 'password' 關鍵字時，應自動屏蔽參數值")]
        public void Password_Param_ShouldBeMasked()
        {
            // Act：攔截器會在 Log 訊息中記錄參數，但 password 應被屏蔽
            Assert.Throws<UnauthorizedAccessException>(
                () => _sut.LoginWithPassword("harry", "SuperSecret123"));

            // Assert：確認有 Log 被記錄
            var entry = _fakeFactory.Logger.Entries.FirstOrDefault();
            Assert.NotNull(entry);
            // Log 訊息不應包含明文密碼
            Assert.DoesNotContain("SuperSecret123", entry.Message ?? string.Empty);
        }

        [Fact(DisplayName = "[SensitiveData] 標記的參數應被屏蔽，不論參數名稱")]
        public void SensitiveDataAttribute_ShouldMaskValue()
        {
            // Act
            Assert.Throws<Exception>(
                () => _sut.WithSensitiveAttribute("user123", "eyJhbGciOiJIUzI1NiJ9.secret"));

            // Assert
            var entry = _fakeFactory.Logger.Entries.FirstOrDefault();
            Assert.NotNull(entry);
            Assert.DoesNotContain("eyJhbGciOiJIUzI1NiJ9.secret", entry.Message ?? string.Empty);
        }

        [Fact(DisplayName = "停用 EnableAutoMasking 時，SensitiveKeys 不應屏蔽（但攔截仍運作）")]
        public void DisabledAutoMasking_SensitiveKeys_ShouldStillIntercept()
        {
            // Arrange：停用關鍵字自動屏蔽，但保持 ErrorLogging 開啟
            LogAOPConfig.LoggerFactory = _fakeFactory;
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,      // ← 必須開啟，否則不記錄
                EnableAutoMasking = false,
                EnableFileLogging = false
            };

            // Act & Assert
            Assert.Throws<UnauthorizedAccessException>(
                () => _sut.LoginWithPassword("harry", "pwd123"));

            // 攔截器仍應記錄 Log（只是不屏蔽）
            Assert.NotEmpty(_fakeFactory.Logger.Entries);
        }
    }
}

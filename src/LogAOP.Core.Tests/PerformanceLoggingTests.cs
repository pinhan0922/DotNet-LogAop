using System;
using System.Linq;
using LogAOP.Core.Tests.Helpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LogAOP.Core.Tests
{
    /// <summary>
    /// 驗證效能監控邏輯：慢速警告觸發、門檻設定、Stopwatch IsRunning guard。
    /// </summary>
    public class PerformanceLoggingTests
    {
        private readonly FakeLoggerFactory _fakeFactory;
        private readonly TestService _sut;

        public PerformanceLoggingTests()
        {
            _fakeFactory = new FakeLoggerFactory();
            LogAOPConfig.LoggerFactory = _fakeFactory;
            _sut = new TestService();
        }

        [Fact(DisplayName = "執行時間超過門檻時，應記錄 Warning 等級的效能警告")]
        public void SlowMethod_ShouldLog_PerformanceWarning()
        {
            // Arrange：設定極低門檻（1ms），確保 SlowMethod（Sleep 100ms）必定觸發
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,
                EnablePerformanceLogging = true,
                SlowExecutionThresholdMs = 1,     // 1ms 門檻，100ms Sleep 必定超過
                EnableFileLogging = false
            };

            // Act
            _sut.SlowMethod();

            // Assert：應有 Warning 等級 Log
            Assert.Contains(_fakeFactory.Logger.Entries, e => e.Level == LogLevel.Warning);
        }

        [Fact(DisplayName = "停用 EnablePerformanceLogging 時，慢速方法不應觸發警告")]
        public void DisabledPerformance_SlowMethod_ShouldNotWarn()
        {
            // Arrange
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,
                EnablePerformanceLogging = false,   // 關閉效能監控
                EnableFileLogging = false
            };

            // Act
            _sut.SlowMethod();

            // Assert
            Assert.DoesNotContain(_fakeFactory.Logger.Entries, e => e.Level == LogLevel.Warning);
        }

        [Fact(DisplayName = "執行時間未超過門檻時，不應觸發效能警告")]
        public void FastMethod_ShouldNotLog_PerformanceWarning()
        {
            // Arrange：設定超高門檻（10 秒），ReturnNormally 絕對不會超過
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,
                EnablePerformanceLogging = true,
                SlowExecutionThresholdMs = 10000,
                EnableFileLogging = false
            };

            // Act
            _sut.ReturnNormally("test");

            // Assert
            Assert.DoesNotContain(_fakeFactory.Logger.Entries, e => e.Level == LogLevel.Warning);
        }
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using LogAOP.Core.Tests.Helpers;
using Microsoft.Extensions.Logging;
using Xunit;

namespace LogAOP.Core.Tests
{
    /// <summary>
    /// 驗證 ErrorLogAspect 的核心攔截邏輯：例外捕捉、非同步支援、正常流程不影響。
    /// </summary>
    public class ErrorLogAspectTests
    {
        private readonly FakeLoggerFactory _fakeLoggerFactory;
        private readonly TestService _sut;

        public ErrorLogAspectTests()
        {
            _fakeLoggerFactory = new FakeLoggerFactory();

            // 每次測試都完整重設靜態設定，防止跨測試的靜態狀態污染
            LogAOPConfig.LoggerFactory = _fakeLoggerFactory;
            LogAOPConfig.ServiceProvider = null; // 清除 ServiceProvider，確保用靜態 Options
            LogAOPConfig.Options = new LogAOPOptions
            {
                EnableErrorLogging = true,
                EnablePerformanceLogging = false,
                EnableFileLogging = false
            };

            _sut = new TestService();
        }

        [Fact(DisplayName = "同步方法拋出例外時，ILogger 應被呼叫且記錄例外")]
        public void ThrowSync_ShouldLog_WithException()
        {
            // Act
            Assert.Throws<ArgumentException>(() => _sut.ThrowSync("testInput"));

            // Assert：確認 Log 被記錄，且例外型別正確
            // 備註：結構化 Log 的等級由 ErrorLogAttribute.LogLevel 決定（預設 Error）
            // 此處驗證攔截器確實呼叫了 ILogger（有 Log 項目 && 例外型別正確）
            Assert.NotEmpty(_fakeLoggerFactory.Logger.Entries);
            Assert.Contains(_fakeLoggerFactory.Logger.Entries,
                e => e.Exception is ArgumentException);
        }

        [Fact(DisplayName = "異步 Task 方法拋出例外時，ILogger 應被呼叫")]
        public async Task ThrowAsync_ShouldLog_WhenExceptionOccurs()
        {
            // Act
            await Assert.ThrowsAsync<InvalidOperationException>(
                () => _sut.ThrowAsync("asyncInput"));

            // Assert
            Assert.NotEmpty(_fakeLoggerFactory.Logger.Entries);
            Assert.Contains(_fakeLoggerFactory.Logger.Entries,
                e => e.Exception is InvalidOperationException);
        }

        [Fact(DisplayName = "異步 Task<T> 方法拋出例外時，ILogger 應被呼叫")]
        public async Task ThrowAsyncGeneric_ShouldLog_WhenExceptionOccurs()
        {
            // Act
            await Assert.ThrowsAsync<TimeoutException>(
                () => _sut.ThrowAsyncGeneric(42));

            // Assert
            Assert.Contains(_fakeLoggerFactory.Logger.Entries,
                e => e.Exception is TimeoutException);
        }

        [Fact(DisplayName = "正常執行的方法不應觸發任何 Log")]
        public void ReturnNormally_ShouldNotLog()
        {
            // Act
            var result = _sut.ReturnNormally("hello");

            // Assert
            Assert.Equal("OK:hello", result);
            Assert.Empty(_fakeLoggerFactory.Logger.Entries);
        }

        [Fact(DisplayName = "停用 EnableErrorLogging 時，例外應重新拋出但不記錄 Log")]
        public void DisabledErrorLogging_ShouldNotLog()
        {
            // Arrange
            LogAOPConfig.Options = new LogAOPOptions { EnableErrorLogging = false };

            // Act
            Assert.Throws<ArgumentException>(() => _sut.ThrowSync("input"));

            // Assert
            Assert.Empty(_fakeLoggerFactory.Logger.Entries);
        }
    }
}

using System;
using System.Collections.Generic;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core.Tests.Helpers
{
    /// <summary>
    /// 測試用 ILogger 實作，記錄所有 Log 呼叫供 Assert 驗證使用。
    /// </summary>
    public class FakeLogger : ILogger
    {
        public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = new();

        public IDisposable BeginScope<TState>(TState state) => NullScope.Instance;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add((logLevel, formatter(state, exception), exception));
        }

        private class NullScope : IDisposable
        {
            public static NullScope Instance { get; } = new NullScope();
            public void Dispose() { }
        }
    }

    /// <summary>
    /// 測試用 ILoggerFactory，回傳指定的 FakeLogger。
    /// </summary>
    public class FakeLoggerFactory : ILoggerFactory
    {
        public FakeLogger Logger { get; } = new FakeLogger();
        public void AddProvider(ILoggerProvider provider) { }
        public ILogger CreateLogger(string categoryName) => Logger;
        public void Dispose() { }
    }
}

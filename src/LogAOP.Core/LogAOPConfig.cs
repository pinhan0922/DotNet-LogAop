using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LogAOP.Core
{
    /// <summary>
    /// 全域設定，用於橋接 AOP 攔截器與 Logger
    /// </summary>
    public static class LogAOPConfig
    {
        private static ILoggerFactory _loggerFactory = NullLoggerFactory.Instance;
        private static LogAOPOptions _options = new LogAOPOptions();
        private static System.IServiceProvider? _serviceProvider;

        public static ILoggerFactory LoggerFactory
        {
            get => _loggerFactory;
            set => _loggerFactory = value;
        }

        public static System.IServiceProvider? ServiceProvider
        {
            get => _serviceProvider;
            set => _serviceProvider = value;
        }

        public static LogAOPOptions Options
        {
            get
            {
                if (_serviceProvider != null)
                {
                    var optionsMonitor = _serviceProvider.GetService(typeof(Microsoft.Extensions.Options.IOptionsMonitor<LogAOPOptions>)) as Microsoft.Extensions.Options.IOptionsMonitor<LogAOPOptions>;
                    if (optionsMonitor != null)
                    {
                        return optionsMonitor.CurrentValue;
                    }
                }
                return _options;
            }
            set => _options = value;
        }

        public static ILogger GetLogger(string categoryName) => _loggerFactory.CreateLogger(categoryName);
    }
}

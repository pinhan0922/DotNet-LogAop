using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace LogAOP.Core
{
    /// <summary>
    /// LogAOP 全域靜態設定橋接器。
    /// 由於 AspectInjector 的 Aspect 類別由框架自動實例化，無法透過 DI 建構子注入，
    /// 因此採用此靜態類別作為橋樑，在應用程式啟動後由 <see cref="LogAOPInitializer"/> 寫入。
    /// </summary>
    /// <remarks>
    /// Issue #6：所有靜態欄位均宣告為 <c>volatile</c>，確保多執行緒環境下的記憶體可見性，
    /// 防止 CPU 快取導致讀取到過期值的 Race Condition。
    /// </remarks>
    public static class LogAOPConfig
    {
        // Issue #6：加上 volatile 確保跨執行緒可見性
        private static volatile ILoggerFactory _loggerFactory = NullLoggerFactory.Instance;
        private static volatile LogAOPOptions _options = new LogAOPOptions();
        private static volatile System.IServiceProvider? _serviceProvider;

        /// <summary>
        /// 全域 Logger 工廠，由 <see cref="LogAOPInitializer"/> 在應用程式啟動後注入。
        /// 預設為 <see cref="NullLoggerFactory"/>（不輸出任何 Log）。
        /// </summary>
        public static ILoggerFactory LoggerFactory
        {
            get => _loggerFactory;
            set => _loggerFactory = value;
        }

        /// <summary>
        /// 全域 DI 服務提供者，由 <see cref="LogAOPInitializer"/> 在應用程式啟動後注入，
        /// 用於取得 <see cref="Microsoft.Extensions.Options.IOptionsMonitor{TOptions}"/> 以支援熱重載。
        /// </summary>
        public static System.IServiceProvider? ServiceProvider
        {
            get => _serviceProvider;
            set => _serviceProvider = value;
        }

        /// <summary>
        /// 目前生效的 <see cref="LogAOPOptions"/>。
        /// 若已注入 ServiceProvider，則優先從 <see cref="Microsoft.Extensions.Options.IOptionsMonitor{TOptions}"/>
        /// 取得最新設定（支援 appsettings.json 熱重載）；否則返回手動設定的靜態值。
        /// </summary>
        public static LogAOPOptions Options
        {
            get
            {
                if (_serviceProvider != null)
                {
                    var optionsMonitor = _serviceProvider.GetService(
                        typeof(Microsoft.Extensions.Options.IOptionsMonitor<LogAOPOptions>))
                        as Microsoft.Extensions.Options.IOptionsMonitor<LogAOPOptions>;

                    if (optionsMonitor != null)
                        return optionsMonitor.CurrentValue;
                }
                return _options;
            }
            set => _options = value;
        }

        /// <summary>
        /// 以指定的 Category Name 建立 <see cref="ILogger"/> 實例。
        /// </summary>
        /// <param name="categoryName">Log 分類名稱（通常為類別全名）。</param>
        /// <returns>對應的 <see cref="ILogger"/> 實例。</returns>
        public static ILogger GetLogger(string categoryName) =>
            _loggerFactory.CreateLogger(categoryName);
    }
}

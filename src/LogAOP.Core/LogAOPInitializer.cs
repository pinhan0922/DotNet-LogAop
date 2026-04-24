using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core
{
    /// <summary>
    /// LogAOP 啟動初始化器。
    /// 透過 <see cref="IHostedService"/> 在應用程式完整建構 DI 容器後，
    /// 才將 <see cref="ILoggerFactory"/> 與 <see cref="System.IServiceProvider"/>
    /// 注入至 <see cref="LogAOPConfig"/>，取代原本的 BuildServiceProvider() 反模式。
    /// </summary>
    internal sealed class LogAOPInitializer : IHostedService
    {
        private readonly ILoggerFactory _loggerFactory;
        private readonly System.IServiceProvider _serviceProvider;

        /// <summary>
        /// 建構子，由 DI 容器自動注入。
        /// </summary>
        /// <param name="loggerFactory">應用程式的 Logger 工廠。</param>
        /// <param name="serviceProvider">完整建構後的 DI 服務提供者。</param>
        public LogAOPInitializer(
            ILoggerFactory loggerFactory,
            System.IServiceProvider serviceProvider)
        {
            _loggerFactory = loggerFactory;
            _serviceProvider = serviceProvider;
        }

        /// <summary>
        /// 應用程式啟動時執行：將真實的 LoggerFactory 與 ServiceProvider 寫入全域設定。
        /// </summary>
        /// <param name="cancellationToken">啟動取消令牌。</param>
        /// <returns>已完成的 Task。</returns>
        public Task StartAsync(CancellationToken cancellationToken)
        {
            // 此處的 _serviceProvider 是應用程式完整的 DI 容器，不是預先 Build 的副本
            LogAOPConfig.LoggerFactory = _loggerFactory;
            LogAOPConfig.ServiceProvider = _serviceProvider;
            return Task.CompletedTask;
        }

        /// <summary>
        /// 應用程式停止時不需執行任何清理動作。
        /// </summary>
        /// <param name="cancellationToken">停止取消令牌。</param>
        /// <returns>已完成的 Task。</returns>
        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

using System;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace LogAOP.Core.Extensions
{
    /// <summary>
    /// 提供將 LogAOP 核心功能註冊至 DI 容器的擴充方法。
    /// </summary>
    public static class ServiceCollectionExtensions
    {
        /// <summary>
        /// 將 LogAOP 錯誤攔截與效能監控功能註冊至 DI 容器。
        /// </summary>
        /// <param name="services">DI 服務集合。</param>
        /// <param name="configure">用於設定 <see cref="LogAOPOptions"/> 的委派，可從 appsettings.json 綁定。</param>
        /// <returns>同一個 <see cref="IServiceCollection"/> 實例，支援鏈式呼叫。</returns>
        /// <remarks>
        /// Issue #1 修正：改用 <see cref="IHostedService"/> 在應用程式完整啟動後才初始化
        /// <see cref="LogAOPConfig"/>，避免 <c>BuildServiceProvider()</c> 導致 DI 容器重複建構的問題。
        /// 若宿主環境不支援 IHostedService（如純 Console App），
        /// 可在啟動後手動呼叫 <c>LogAOPConfig.LoggerFactory = app.Services.GetRequiredService&lt;ILoggerFactory&gt;();</c>
        /// </remarks>
        public static IServiceCollection AddErrorLogAOP(
            this IServiceCollection services,
            Action<LogAOPOptions>? configure = null)
        {
            // 套用使用者設定至 IOptions 體系（支援 IOptionsMonitor 熱重載）
            if (configure != null)
                services.Configure(configure);

            services.AddOptions<LogAOPOptions>();

            // Issue #1：透過 IHostedService 延遲初始化，使用真實的完整 DI 容器
            // 而非提前呼叫 BuildServiceProvider() 產生的副本容器
            services.AddHostedService<LogAOPInitializer>();

            return services;
        }
    }
}
